using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Movement;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>Resolves swept Dasher overlaps without using solver contacts against ordinary enemies.</summary>
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    // Physical launches already confirmed by the solver take precedence over swept-only contacts.
    [UpdateAfter(typeof(EnemyLaunchCollisionSystem))]
    [UpdateBefore(typeof(ExplosionResolutionSystem))]
    [UpdateBefore(typeof(Physics.EnemyRecoverySystem))]
    public partial struct DasherEnemyImpactSystem : ISystem
    {
        private struct SweepHit : System.IComparable<SweepHit>
        {
            public Entity Source, Target;
            public float3 End, Incoming, Normal;
            public float VelocityScale;
            public ImpactPriority Priority;
            public int CompareTo(SweepHit other) => Priority.CompareTo(other.Priority);
        }

        // Boss parts retain solver collision (category 8). They are intentionally excluded from the
        // ordinary swept query, which would otherwise hit a head through its shielding hand.
        internal static bool ResolveBossContact(EntityManager em, Entity source, Entity part,
            float impulse, float minimumImpulse, double now, float3 point, float3 normal)
        {
            float damage = BossContactDamage(em, source, impulse, minimumImpulse);
            return damage > 0f && BossImpactResolution.TryHit(em, source, part, impulse, damage, now, point, normal);
        }

        internal static float BossContactDamage(EntityManager em, Entity source, float impulse, float minimumImpulse) =>
            impulse >= minimumImpulse ? em.GetComponentData<DasherSettings>(source).BossDamage : 0f;

        public void OnCreate(ref SystemState state) => state.RequireForUpdate<DasherState>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            EntityQuery targetQuery = SystemAPI.QueryBuilder()
                .WithAll<Enemy, LocalTransform, EnemyContactDamageSettings, EnemyLaunchState, KnockbackResponse>()
                .WithNone<RespawnRequest>().Build();
            using var targets = targetQuery.ToEntityArray(Allocator.Temp);
            using var hits = new NativeList<SweepHit>(Allocator.Temp);
            using var shooterWalls = SystemAPI.QueryBuilder()
                .WithAll<LocalTransform, EnemyContactDamageSettings, EnemyLaunchState, KnockbackResponse>()
                .WithAny<MushroomBodyHit, SporellaSettings>()
                .WithNone<RespawnRequest>().Build().ToEntityArray(Allocator.Temp);
            SystemAPI.TryGetSingleton<PlayerSnapshot>(out var player);
            var armors = SystemAPI.GetComponentLookup<EnemyArmor>();
            var armorSettings = SystemAPI.GetComponentLookup<EnemyArmorSettings>(true);
            var armorHistory = SystemAPI.GetBufferLookup<ArmorHitHistory>();
            var velocities = SystemAPI.GetComponentLookup<Unity.Physics.PhysicsVelocity>();
            var commitments = SystemAPI.GetComponentLookup<CommittedLaunchFlight>();
            var stationaryMushrooms = SystemAPI.GetBufferLookup<MushroomBodyHit>(true);
            var mushroomImpacts = SystemAPI.GetBufferLookup<MushroomBeamImpact>();
            var spikeBursts = SystemAPI.GetBufferLookup<AlienSpikeBurst>();
            var spikeHistory = SystemAPI.GetBufferLookup<AlienSpikeBurstHistory>();
            var launchSettings = SystemAPI.HasSingleton<EnemyLaunchSettings>() ? SystemAPI.GetSingleton<EnemyLaunchSettings>() : default;
            var feedbacks = SystemAPI.GetComponentLookup<EnemyImpactFeedback>();
            double elapsed = SystemAPI.Time.ElapsedTime;
            float inverseStep = 1f / math.max(.0001f, SystemAPI.Time.DeltaTime);
            ComponentLookup<LocalTransform> transforms = SystemAPI.GetComponentLookup<LocalTransform>(true);
            ComponentLookup<EnemyContactDamageSettings> radii = SystemAPI.GetComponentLookup<EnemyContactDamageSettings>(true);
            ComponentLookup<KnockbackResponse> tiers = SystemAPI.GetComponentLookup<KnockbackResponse>(true);
            ComponentLookup<EnemyLaunchState> launches = SystemAPI.GetComponentLookup<EnemyLaunchState>();
            ComponentLookup<EnemyTier> enemyTiers = SystemAPI.GetComponentLookup<EnemyTier>(true);
            var health = SystemAPI.GetComponentLookup<Health>(true);
            ComponentLookup<DamageRequest> damageRequests = SystemAPI.GetComponentLookup<DamageRequest>();
            ComponentLookup<ExternalImpulse> impulses = SystemAPI.GetComponentLookup<ExternalImpulse>();
            ComponentLookup<ExplosiveEnemyState> explosiveStates = SystemAPI.GetComponentLookup<ExplosiveEnemyState>(true);
            ComponentLookup<ExplosiveDetonationRequest> detonationRequests =
                SystemAPI.GetComponentLookup<ExplosiveDetonationRequest>();

            foreach ((RefRW<DasherState> dash,
                         RefRO<EnemyLaunchState> sourceLaunch, RefRW<LocalTransform> sourceTransform,
                         RefRO<EnemyContactDamageSettings> sourceRadius,
                         Entity source) in
                     SystemAPI.Query<RefRW<DasherState>, RefRO<EnemyLaunchState>,
                             RefRW<LocalTransform>, RefRO<EnemyContactDamageSettings>>()
                         .WithAll<DasherSettings, DasherHitHistory>()
                         .WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (sourceLaunch.ValueRO.Phase != EnemyLaunchPhase.Launched) continue;
                if (sourceLaunch.ValueRO.Owner == EnemyLaunchOwner.Player
                    && !DasherMovementSystem.IsPlayerDash(dash.ValueRO, sourceLaunch.ValueRO)) continue;

                float3 start = dash.ValueRO.PreviousPosition;
                float3 end = sourceTransform.ValueRO.Position;
                start.y = end.y;
                Entity wall = Entity.Null;
                float fraction = 1f;
                float3 normal = default;
                float3 travel = end - start;
                var em = state.EntityManager;
                foreach (var shooter in shooterWalls)
                {
                    if (shooter == source || !AuthoritativeLaunchPlan.PlantedShooter(em, shooter))
                        continue;
                    float radius = math.max(0f, sourceRadius.ValueRO.ContactRadius) + math.max(0f, radii[shooter].ContactRadius);
                    float3 center = transforms[shooter].Position;
                    if (!MushroomShotGeometry.SweepPlayer(start, travel, center, radius, out float hit) || hit > fraction) continue;
                    float3 outward = MushroomShotGeometry.Horizontal(start + travel * hit - center, -math.normalizesafe(travel));
                    if (math.dot(travel, outward) >= -.00001f) continue;
                    if (hit == fraction && wall != Entity.Null && shooter.Index >= wall.Index) continue;
                    wall = shooter;
                    fraction = hit;
                    normal = outward;
                }
                bool hasIncomingVelocity = math.lengthsq(dash.ValueRO.PreservedLaunchedVelocity.xz) > .0001f;
                float3 incoming = hasIncomingVelocity ? dash.ValueRO.PreservedLaunchedVelocity : travel;
                if (AuthoritativeLaunchPlan.Owns(em, source, sourceLaunch.ValueRO))
                {
                    var path = em.GetComponentData<AuthoritativeLaunchPath>(source);
                    incoming = path.IncomingVelocity;
                    hasIncomingVelocity = true;
                    if (wall == Entity.Null && AuthoritativeLaunchPlan.PlantedShooter(em, path.Contact)
                        && LaunchContactResponse.Meaningful(path.ContactNormal, path.ContactImpulse, .01f))
                    {
                        wall = path.Contact;
                        normal = path.ContactNormal;
                    }
                }
                end = start + travel * fraction;
                for (int i = 0; i < targets.Length; i++)
                {
                    Entity target = targets[i];
                    if (target == source || state.EntityManager.HasComponent<BossPart>(target)) continue;
                    if (SnakeHitRules.Protected(state.EntityManager, target)) continue;
                    float combinedRadius = math.max(0f, sourceRadius.ValueRO.ContactRadius)
                        + math.max(0f, radii[target].ContactRadius);
                    float3 center = transforms[target].Position;
                    center.y = start.y;
                    float entry = fraction;
                    if (target != wall && (!MushroomShotGeometry.SweepPlayer(start, travel, center, combinedRadius,
                        out entry) || entry > fraction)) continue;

                    var launch = sourceLaunch.ValueRO;
                    hits.Add(new SweepHit
                    {
                        Source = source, Target = target, End = end, Incoming = incoming,
                        Normal = target == wall ? normal : default,
                        VelocityScale = hasIncomingVelocity ? 1f : inverseStep,
                        Priority = new ImpactPriority
                        {
                            Fraction = entry, Strength = math.lengthsq(dash.ValueRO.PreservedLaunchedVelocity.xz),
                            Damage = launch.LaunchDamage, Owner = launch.Owner, Punch = launch.OriginatingPunchSequence,
                            Depth = launch.FeedbackChainDepth, Position = start, Direction = dash.ValueRO.PreservedLaunchedVelocity
                        }
                    });
                }
                if (wall != Entity.Null && velocities.TryGetComponent(source, out var velocity))
                {
                    var launch = launches[source];
                    velocity.Linear = LaunchContactResponse.PlantedShooterRebound(velocity.Linear, incoming, end, normal, player);
                    DasherMovementSystem.LockDirection(ref dash.ValueRW, MushroomShotGeometry.Horizontal(velocity.Linear, normal));
                    dash.ValueRW.PreservedLaunchedVelocity = velocity.Linear;
                    sourceTransform.ValueRW.Position.xz = (end + normal * .002f).xz;
                    velocities[source] = velocity;
                    LaunchAimPrediction.StopHoming(ref launch);
                    launches[source] = launch;
                    AuthoritativeLaunchPlan.Release(em, source);
                }
            }
            // ENEMY-007: resolve after all paths are known. Retain the pre-rebound velocity
            // and let the existing per-launch history and target gates reject ineligible sweeps.
            if (hits.Length > 1) hits.AsArray().Sort();
            foreach (var hit in hits)
            {
                ResolveImpact(state.EntityManager, hit.Source, hit.Target, hit.End, hit.Incoming, hit.Normal,
                    hit.VelocityScale, transforms[hit.Target], hit.Priority.Direction,
                    SystemAPI.GetComponent<DasherSettings>(hit.Source), SystemAPI.GetBuffer<DasherHitHistory>(hit.Source),
                    ref launches, ref tiers, ref enemyTiers, ref health, ref damageRequests, ref impulses,
                    ref explosiveStates, ref detonationRequests, ref feedbacks, elapsed,
                    ref armors, ref armorSettings, ref armorHistory, ref velocities, launchSettings, ref commitments,
                    stationaryMushrooms, mushroomImpacts, spikeBursts, spikeHistory);
            }
        }

        private static void ResolveImpact(EntityManager em, Entity source, Entity target,
            float3 sourcePosition, float3 incoming, float3 contactNormal, float incomingToVelocity,
            in LocalTransform targetPose, float3 preservedVelocity,
            DasherSettings settings, DynamicBuffer<DasherHitHistory> history,
            ref ComponentLookup<EnemyLaunchState> launches, ref ComponentLookup<KnockbackResponse> tiers,
            ref ComponentLookup<EnemyTier> enemyTiers,
            ref ComponentLookup<Health> health, ref ComponentLookup<DamageRequest> damageRequests, ref ComponentLookup<ExternalImpulse> impulses,
            ref ComponentLookup<ExplosiveEnemyState> explosiveStates,
            ref ComponentLookup<ExplosiveDetonationRequest> detonationRequests,
            ref ComponentLookup<EnemyImpactFeedback> feedbacks, double elapsed,
            ref ComponentLookup<EnemyArmor> armors, ref ComponentLookup<EnemyArmorSettings> armorSettings,
            ref BufferLookup<ArmorHitHistory> armorHistory,
            ref ComponentLookup<Unity.Physics.PhysicsVelocity> velocities, EnemyLaunchSettings launchSettings,
            ref ComponentLookup<CommittedLaunchFlight> commitments, BufferLookup<MushroomBodyHit> stationaryMushrooms,
            BufferLookup<MushroomBeamImpact> mushroomImpacts, BufferLookup<AlienSpikeBurst> spikeBursts,
            BufferLookup<AlienSpikeBurstHistory> spikeHistory)
        {
            float3 targetPosition = targetPose.Position;
            EnemyLaunchState targetLaunch = launches[target];
            // The sweep is already clipped by blocking shooters. Two flying bodies can
            // trigger an explosion, but never spend an ordinary damage receipt.
            if (targetLaunch.Phase == EnemyLaunchPhase.Defeated) return;
            if (explosiveStates.TryGetComponent(target, out var bomb) && bomb.HasExploded == 0
                && detonationRequests.HasComponent(target))
            {
                Entity trigger = EnemyLaunchTransition.UseOtherTrigger(targetLaunch, launches[source]) ? source : target;
                ExplosionResolutionSystem.RequestDetonation(ref detonationRequests, target,
                    EnemyLaunchTransition.CaptureChain(em, trigger, launches[trigger]));
            }
            if (targetLaunch.Phase != EnemyLaunchPhase.Active && targetLaunch.Phase != EnemyLaunchPhase.Recovering) return;
            uint sequence = launches[source].LaunchSequence;
            const byte actionKind = 1;
            for (int i = 0; i < history.Length; i++)
                if (history[i].Target == target && history[i].Sequence == sequence && history[i].ActionKind == actionKind) return;
            history.Add(new DasherHitHistory { Target = target, Sequence = sequence, ActionKind = actionKind });
            if (math.length(preservedVelocity) >= math.max(.01f, launchSettings.UsefulMomentumSpeed))
            {
                var incomingLaunch = launches[source];
                LaunchAimPrediction.StopHoming(ref incomingLaunch);
                if (commitments.HasComponent(source) && commitments.IsComponentEnabled(source)
                    && commitments[source].LaunchSequence == incomingLaunch.LaunchSequence)
                {
                    var flight = commitments[source];
                    CommittedLaunchPlan.Cancel(ref flight, ref incomingLaunch);
                    commitments[source] = flight;
                }
                launches[source] = incomingLaunch;
            }

            KnockbackResponseTier tier = tiers[target].Tier;
            float damage = tier == KnockbackResponseTier.Boss ? settings.BossDamage
                : tier == KnockbackResponseTier.PlayerElite ? settings.EliteDamage
                : settings.LaunchedEnemyDamage;
            float knockback = tier == KnockbackResponseTier.Boss ? settings.BossKnockback
                : tier == KnockbackResponseTier.PlayerElite ? settings.EliteKnockback
                : settings.LaunchedEnemyKnockback;

            if (armors.HasComponent(target))
            {
                var armor = armors[target];
                if (armor.Stages > 0 && math.length(preservedVelocity) < math.max(.01f, launchSettings.UsefulMomentumSpeed)) return;
                var outcome = ArmorHitResolution.Resolve(ref armor, armorSettings[target], armorHistory[target],
                    source, sequence, elapsed, damage);
                armors[target] = armor;
                if (outcome == ArmorHitOutcome.Blocked) return;
                if (outcome == ArmorHitOutcome.Absorbed)
                {
                    var velocity = velocities[target];
                    velocity.Linear.xz = math.normalizesafe(preservedVelocity.xz, new float2(0, 1))
                        * armorSettings[target].KnockbackSpeed;
                    velocities[target] = velocity;
                    return;
                }
            }
            var sourceLaunch = launches[source];
            if (sourceLaunch.Owner == EnemyLaunchOwner.Player && spikeBursts.TryGetBuffer(target, out var bursts))
                AlienSpikeBurstRecording.Queue(bursts, spikeHistory[target], targetPose, source, sourceLaunch,
                    CommittedLaunchPlan.Generation(em, source));

            bool mushroomInPlace = stationaryMushrooms.HasBuffer(target);
            bool sporellaInPlace = EnemyLaunchTransition.SporellaResistsBodyImpact(em, target);
            bool firesInPlace = mushroomInPlace || sporellaInPlace;
            if (firesInPlace)
            {
                float3 outward = MushroomShotGeometry.Horizontal(targetPosition - sourcePosition, math.forward());
                float3 direction = MushroomShotGeometry.Horizontal(incoming, outward);
                if (health[target].Current > 0f)
                {
                    // A planted shooter behaves as a wall when estimating the contact impulse.
                    float3 normal = math.normalizesafe(contactNormal, -outward);
                    float inverseMass = em.HasComponent<PhysicsMass>(source)
                        ? em.GetComponentData<PhysicsMass>(source).InverseMass : 1f;
                    float closingSpeed = math.max(0f, -math.dot(incoming, normal)) * incomingToVelocity;
                    float impulse = closingSpeed / math.max(.0001f, inverseMass);
                    if (mushroomInPlace)
                        MushroomShooterAttackSystem.RecordStationaryBodyHit(mushroomImpacts[target], targetPosition,
                            direction, sourceLaunch, impulse);
                    else if (sourceLaunch.Owner == EnemyLaunchOwner.Player
                        && em.GetComponentData<SporellaSettings>(target).CanEmitOnLaunch(EnemyLaunchCause.EnemyCollision))
                    {
                        var burst = em.GetComponentData<SporellaImpactBurst>(target);
                        SporellaImpactRecording.QueueInPlace(ref burst, em.GetBuffer<SporellaImpactHistory>(target),
                            source, CommittedLaunchPlan.Generation(em, source), sourceLaunch, direction,
                            math.min(64, sourceLaunch.FeedbackChainDepth + 1), impulse);
                        em.SetComponentData(target, burst);
                    }
                }
                var velocity = velocities[target];
                velocity.Linear.xz = float2.zero;
                velocities[target] = velocity;
            }
            else if (enemyTiers.HasComponent(target) && EnemyLaunchTransition.IsLaunchable(enemyTiers[target]))
            {
                var trigger = EnemyLaunchTransition.CaptureChain(em, source, sourceLaunch);
                EnemyLaunchTransition.BeginFromChain(ref targetLaunch, EnemyLaunchCause.EnemyCollision, sourceLaunch.LaunchDamage, trigger);
                launches[target] = targetLaunch;
                if (em.HasComponent<LinkedPairEndpoint>(target))
                {
                    var endpoint = em.GetComponentData<LinkedPairEndpoint>(target);
                    if (endpoint.Pair != Entity.Null)
                    {
                        endpoint.BodySwing = LinkedPairLaunchResolution.CreateBodySwing(targetLaunch.LaunchSequence, incoming);
                        em.SetComponentData(target, endpoint);
                    }
                }
                EnemyLaunchTransition.QueueLaunchAttack(em, target, targetPosition, incoming, targetLaunch);
            }
            if (feedbacks.HasComponent(target))
            {
                var feedback = feedbacks[target];
                var significance = launches[source];
                significance.FeedbackChainDepth = math.min(64, significance.FeedbackChainDepth + 1);
                ImpactFeedbackRecording.Record(ref feedback, CombatImpactKind.EnemyCollision,
                    (sourcePosition + targetPosition) * .5f, preservedVelocity,
                    math.length(preservedVelocity), knockback, significance, elapsed);
                feedbacks[target] = feedback;
            }
            if (damage > 0f && health.HasComponent(target) && damageRequests.HasComponent(target)
                && (!enemyTiers.TryGetComponent(target, out var targetTier)
                    || EnemyCollisionDamage.CanDamage(targetTier.Value, launches[source].Owner)))
            {
                DamageRequest pending = damageRequests.IsComponentEnabled(target) ? damageRequests[target] : default;
                pending.Add(damage, health[target].Current, launches[source].OriginatingPunchSequence, playDefeatAnimation: true);
                damageRequests[target] = pending;
                damageRequests.SetComponentEnabled(target, true);
            }
            if (!firesInPlace && knockback > 0f && tier != KnockbackResponseTier.PlayerElite)
            {
                float3 travelDirection = math.normalizesafe(preservedVelocity);
                travelDirection.y = 0f;
                travelDirection = math.normalizesafe(travelDirection, new float3(0f, 0f, 1f));
                float3 hitSideDirection = targetPosition - sourcePosition;
                hitSideDirection.y = 0f;
                hitSideDirection = math.normalizesafe(hitSideDirection, travelDirection);
                float positionWeight = math.saturate(settings.LaunchedImpactPositionWeight);
                float3 direction = math.normalizesafe(
                    math.lerp(travelDirection, hitSideDirection, positionWeight),
                    travelDirection);
                impulses[target] = new ExternalImpulse { Value = direction * knockback };
                impulses.SetComponentEnabled(target, true);
            }
        }
    }
}
