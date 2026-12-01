using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Movement;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>Resolves swept Dasher overlaps without using solver contacts against ordinary enemies.</summary>
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateBefore(typeof(ExplosionResolutionSystem))]
    [UpdateBefore(typeof(Physics.EnemyRecoverySystem))]
    public partial struct DasherEnemyImpactSystem : ISystem
    {
        // Boss parts retain solver collision (category 8). They are intentionally excluded from the
        // ordinary swept query, which would otherwise hit a head through its shielding hand.
        internal static bool ResolveBossContact(EntityManager em, Entity source, Entity part,
            float impulse, float minimumImpulse, double now, float3 point, float3 normal)
        {
            if (impulse < minimumImpulse) return false;
            return BossImpactResolution.TryHit(em, source, part, impulse,
                em.GetComponentData<DasherSettings>(source).BossDamage, now, point, normal);
        }
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            EntityQuery targetQuery = SystemAPI.QueryBuilder()
                .WithAll<Enemy, LocalTransform, EnemyContactDamageSettings, EnemyLaunchState, KnockbackResponse>()
                .WithNone<RespawnRequest>().Build();
            NativeArray<Entity> targets = targetQuery.ToEntityArray(Allocator.Temp);
            var armors = SystemAPI.GetComponentLookup<EnemyArmor>();
            var armorSettings = SystemAPI.GetComponentLookup<EnemyArmorSettings>(true);
            var armorHistory = SystemAPI.GetBufferLookup<ArmorHitHistory>();
            var velocities = SystemAPI.GetComponentLookup<Unity.Physics.PhysicsVelocity>();
            var commitments = SystemAPI.GetComponentLookup<CommittedLaunchFlight>();
            var launchSettings = SystemAPI.HasSingleton<EnemyLaunchSettings>() ? SystemAPI.GetSingleton<EnemyLaunchSettings>() : default;
            var feedbacks = SystemAPI.GetComponentLookup<EnemyImpactFeedback>();
            double elapsed = SystemAPI.Time.ElapsedTime;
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

            foreach ((RefRO<DasherSettings> settings, RefRO<DasherState> dash,
                         RefRO<EnemyLaunchState> sourceLaunch, RefRO<LocalTransform> sourceTransform,
                         RefRO<EnemyContactDamageSettings> sourceRadius, DynamicBuffer<DasherHitHistory> history,
                         Entity source) in
                     SystemAPI.Query<RefRO<DasherSettings>, RefRO<DasherState>, RefRO<EnemyLaunchState>,
                             RefRO<LocalTransform>, RefRO<EnemyContactDamageSettings>, DynamicBuffer<DasherHitHistory>>()
                         .WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (sourceLaunch.ValueRO.Phase != EnemyLaunchPhase.Launched) continue;
                if (sourceLaunch.ValueRO.Owner == EnemyLaunchOwner.Player
                    && !DasherMovementSystem.IsPlayerDash(dash.ValueRO, sourceLaunch.ValueRO)) continue;

                float3 start = dash.ValueRO.PreviousPosition;
                float3 end = sourceTransform.ValueRO.Position;
                start.y = end.y;
                for (int i = 0; i < targets.Length; i++)
                {
                    Entity target = targets[i];
                    if (target == source || state.EntityManager.HasComponent<BossPart>(target)) continue;
                    if (SnakeHitRules.Protected(state.EntityManager, target)) continue;
                    float combinedRadius = math.max(0f, sourceRadius.ValueRO.ContactRadius)
                        + math.max(0f, radii[target].ContactRadius);
                    if (DistanceSqToSegment(transforms[target].Position, start, end) > combinedRadius * combinedRadius) continue;
                    ResolveImpact(source, target, sourceTransform.ValueRO.Position,
                        transforms[target].Position, dash.ValueRO, settings.ValueRO, history,
                        ref launches, ref tiers, ref enemyTiers, ref health, ref damageRequests, ref impulses,
                        ref explosiveStates, ref detonationRequests, ref feedbacks, elapsed,
                        ref armors, ref armorSettings, ref armorHistory, ref velocities, launchSettings, ref commitments);
                }
            }
            targets.Dispose();
        }

        private static void ResolveImpact(Entity source, Entity target,
            float3 sourcePosition, float3 targetPosition, DasherState dash,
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
            ref ComponentLookup<CommittedLaunchFlight> commitments)
        {
            EnemyLaunchState targetLaunch = launches[target];
            if (targetLaunch.Phase != EnemyLaunchPhase.Active && targetLaunch.Phase != EnemyLaunchPhase.Recovering) return;
            uint sequence = launches[source].LaunchSequence;
            const byte actionKind = 1;
            for (int i = 0; i < history.Length; i++)
                if (history[i].Target == target && history[i].Sequence == sequence && history[i].ActionKind == actionKind) return;
            history.Add(new DasherHitHistory { Target = target, Sequence = sequence, ActionKind = actionKind });
            if (math.length(dash.PreservedLaunchedVelocity) >= math.max(.01f, launchSettings.UsefulMomentumSpeed))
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

            if (explosiveStates.HasComponent(target)
                && explosiveStates[target].HasExploded == 0
                && detonationRequests.HasComponent(target) && !detonationRequests.IsComponentEnabled(target))
            {
                detonationRequests[target] = new ExplosiveDetonationRequest { PunchSequence = launches[source].OriginatingPunchSequence };
                detonationRequests.SetComponentEnabled(target, true);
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
                if (armor.Stages > 0 && math.length(dash.PreservedLaunchedVelocity) < math.max(.01f, launchSettings.UsefulMomentumSpeed)) return;
                var outcome = ArmorHitResolution.Resolve(ref armor, armorSettings[target], armorHistory[target],
                    source, sequence, elapsed, damage);
                armors[target] = armor;
                if (outcome == ArmorHitOutcome.Blocked) return;
                if (outcome == ArmorHitOutcome.Absorbed)
                {
                    var velocity = velocities[target];
                    velocity.Linear.xz = math.normalizesafe(dash.PreservedLaunchedVelocity.xz, new float2(0, 1))
                        * armorSettings[target].KnockbackSpeed;
                    velocities[target] = velocity;
                    return;
                }
            }
            if (enemyTiers.HasComponent(target) && EnemyLaunchTransition.IsLaunchable(enemyTiers[target]))
            {
                EnemyLaunchTransition.Begin(
                    ref targetLaunch,
                    EnemyLaunchCause.EnemyCollision,
                    damage,
                    launches[source].Owner, launches[source].OriginatingPunchSequence);
                targetLaunch.FeedbackChainDepth = math.min(64, launches[source].FeedbackChainDepth + 1);
                launches[target] = targetLaunch;
            }
            if (feedbacks.HasComponent(target))
            {
                var feedback = feedbacks[target];
                var significance = launches[source];
                significance.FeedbackChainDepth = math.min(64, significance.FeedbackChainDepth + 1);
                ImpactFeedbackRecording.Record(ref feedback, CombatImpactKind.EnemyCollision,
                    (sourcePosition + targetPosition) * .5f, dash.PreservedLaunchedVelocity,
                    math.length(dash.PreservedLaunchedVelocity), knockback, significance, elapsed);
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
            if (knockback > 0f && tier != KnockbackResponseTier.PlayerElite)
            {
                float3 travelDirection = math.normalizesafe(dash.PreservedLaunchedVelocity);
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

        private static float DistanceSqToSegment(float3 point, float3 start, float3 end)
        {
            point.y = start.y;
            float3 segment = end - start;
            float lengthSq = math.lengthsq(segment);
            float t = lengthSq <= 0.0001f ? 0f : math.saturate(math.dot(point - start, segment) / lengthSq);
            return math.lengthsq(point - (start + segment * t));
        }
    }
}
