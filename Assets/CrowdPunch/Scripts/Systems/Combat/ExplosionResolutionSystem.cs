using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>Resolves queued explosions to a fixed point so overlap-driven chain reactions complete this frame.</summary>
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyLaunchCollisionSystem))]
    [UpdateBefore(typeof(CrowdPunch.Systems.Physics.EnemyRecoverySystem))]
    public partial class ExplosionResolutionSystem : SystemBase
    {
        private EntityQuery pendingDetonations;

        private struct Blast : System.IComparable<Blast>
        {
            public Entity Source;
            public float3 Center;
            public ExplosiveEnemySettings Settings;
            public LaunchChainAttribution Trigger;
            public uint Sequence;

            public int CompareTo(Blast other)
            {
                // ENEMY-013 already prefers player triggers for the same pending detonation.
                int order = CompareTriggers(Trigger, other.Trigger);
                if (order != 0) return order;
                order = other.Settings.Damage.CompareTo(Settings.Damage);
                if (order != 0) return order;
                order = other.Settings.NormalEnemyKnockbackForce.CompareTo(Settings.NormalEnemyKnockbackForce);
                return order != 0 ? order : ImpactPriority.ComparePosition(Center, other.Center);
            }
        }

        protected override void OnCreate()
        {
            RequireForUpdate<ExplosiveEnemySettings>();
            RequireForUpdate<PlayerSnapshot>();
            pendingDetonations = GetEntityQuery(ComponentType.ReadOnly<ExplosiveDetonationRequest>(),
                ComponentType.ReadOnly<ExplosiveEnemySettings>(), ComponentType.ReadOnly<Enemy>());
        }

        protected override void OnUpdate()
        {
            PlayerSnapshot player = SystemAPI.GetSingleton<PlayerSnapshot>();
            RequestPlayerContactDetonations(player);
            ResolvePending(player);
        }

        internal void ResolvePending(in PlayerSnapshot player)
        {
            if (pendingDetonations.IsEmpty) return;
            float invincibilitySeconds = SystemAPI.TryGetSingleton<ObjectiveDamageSettings>(out var objectiveSettings)
                ? objectiveSettings.HitInvincibilitySeconds : ObjectiveDamageSettings.DefaultHitInvincibilitySeconds;

            using var trackHits = new NativeList<TrackObjectHitResolution.Impact>(Allocator.Temp);
            using var wave = new NativeList<Blast>(Allocator.Temp);
            while (true)
            {
                // Freeze triggers and source sequences before splash can touch another bomb.
                wave.Clear();
                trackHits.Clear();
                foreach ((RefRO<LocalTransform> transform,
                             RefRO<ExplosiveEnemySettings> settings,
                             RefRW<ExplosiveEnemyState> explosiveState,
                             RefRW<ExplosiveDetonationRequest> request,
                             EnabledRefRW<ExplosiveDetonationRequest> requestEnabled,
                             Entity explosive) in
                         SystemAPI.Query<RefRO<LocalTransform>, RefRO<ExplosiveEnemySettings>,
                                 RefRW<ExplosiveEnemyState>, RefRW<ExplosiveDetonationRequest>, EnabledRefRW<ExplosiveDetonationRequest>>()
                             .WithAll<Enemy>()
                             .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)
                             .WithEntityAccess())
                {
                    if (!requestEnabled.ValueRO)
                    {
                        continue;
                    }

                    requestEnabled.ValueRW = false;
                    var trigger = request.ValueRO.Trigger;
                    bool fromTether = request.ValueRO.TriggeredByTether;
                    request.ValueRW = default;
                    if (explosiveState.ValueRO.HasExploded != 0)
                    {
                        continue;
                    }

                    explosiveState.ValueRW.HasExploded = 1;
                    var launch = SystemAPI.GetComponent<EnemyLaunchState>(explosive);
                    if (trigger.Owner == EnemyLaunchOwner.None && launch.Phase == EnemyLaunchPhase.Launched)
                        trigger = EnemyLaunchTransition.CaptureChain(EntityManager, explosive, launch);
                    if (trigger.Owner == EnemyLaunchOwner.Player)
                    {
                        if (fromTether) AchievementRecording.Unlock(EntityManager, CampaignAchievement.CutTheCord);
                        if (trigger.PunchSequence != 0) AchievementRecording.Record(EntityManager,
                            new AchievementSignal { Event = AchievementEvent.Explosion, Punch = trigger.PunchSequence });
                    }
                    wave.Add(new Blast { Source = explosive, Center = transform.ValueRO.Position,
                        Settings = settings.ValueRO, Trigger = trigger, Sequence = launch.LaunchSequence });
                }
                if (wave.IsEmpty) break;
                if (wave.Length > 1) wave.AsArray().Sort();
                foreach (var blast in wave)
                    ResolveExplosion(blast.Source, blast.Center, blast.Settings, player, blast.Trigger,
                        blast.Sequence, invincibilitySeconds, trackHits);
                TrackObjectHitResolution.Resolve(EntityManager, trackHits, SystemAPI.Time.ElapsedTime);
                ResolveCrowd(wave.AsArray());
            }
        }

        private void RequestPlayerContactDetonations(PlayerSnapshot player)
        {
            bool defending = SystemAPI.HasSingleton<ProtectedPoint>();
            var attackers = defending ? SystemAPI.GetSingletonBuffer<ProtectedPointAttacker>(true).AsNativeArray() : default;
            if (!player.IsAvailable)
            {
                return;
            }

            foreach ((RefRO<LocalTransform> transform,
                         RefRO<EnemyContactDamageSettings> contact,
                         RefRO<EnemyLaunchState> launchState,
                         RefRO<ExplosiveEnemyState> explosiveState,
                         Entity entity) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRO<EnemyContactDamageSettings>,
                             RefRO<EnemyLaunchState>, RefRO<ExplosiveEnemyState>>()
                         .WithAll<Enemy, ExplosiveDetonationRequest>()
                         .WithNone<RespawnRequest>()
                         .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
            {
                if (defending && !ProtectedPointAttacker.Contains(attackers, entity)) continue;
                if (explosiveState.ValueRO.HasExploded != 0
                    || launchState.ValueRO.Phase != EnemyLaunchPhase.Active)
                {
                    continue;
                }

                if (math.distancesq(transform.ValueRO.Position.xz, player.Position.xz) <= contact.ValueRO.ContactDistanceSq(player.Radius))
                {
                    RequestDetonation(EntityManager, entity, new LaunchChainAttribution { Owner = EnemyLaunchOwner.Enemy });
                }
            }
        }

        private void ResolveExplosion(
            Entity explosive,
            float3 center,
            ExplosiveEnemySettings settings,
            PlayerSnapshot player, in LaunchChainAttribution trigger, uint blastSequence, float invincibilitySeconds,
            NativeList<TrackObjectHitResolution.Impact> trackHits)
        {
            uint scoringPunch = trigger.Owner == EnemyLaunchOwner.Player ? trigger.PunchSequence : 0;
            float radius = math.max(0f, settings.Radius);
            float radiusSquared = radius * radius;

            foreach (var (rolling, rollingPose, target) in
                SystemAPI.Query<RefRO<RollingTuning>, RefRO<LocalTransform>>().WithAll<RollingBoss>().WithEntityAccess())
            {
                float reach=radius+rolling.ValueRO.BodyRadius;
                if(math.distancesq(rollingPose.ValueRO.Position,center)<=reach*reach)
                    RollingDamageResolution.Queue(EntityManager,target,explosive,blastSequence,settings.Damage, scoringPunch);
            }
            foreach (var (chicken, chickenPose, target) in
                SystemAPI.Query<RefRO<ChickenTuning>, RefRO<LocalTransform>>().WithAll<ChickenBoss>().WithEntityAccess())
            {
                float reach = radius + chicken.ValueRO.BodyRadius;
                if (math.distancesq(chickenPose.ValueRO.Position, center) <= reach * reach)
                    ChickenDamageResolution.Queue(EntityManager, target, explosive, blastSequence, settings.Damage, punch: scoringPunch);
            }
            foreach (var (wall, wallTransform, target) in
                SystemAPI.Query<RefRO<Barricade>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                float3 point = BarricadeHitResolution.ClosestPoint(wall.ValueRO, wallTransform.ValueRO, center);
                if (wall.ValueRO.HitsRemaining > 0 && math.distancesq(point, center) <= radiusSquared
                    && BarricadeHitResolution.AllowsExplosion(EntityManager, wall.ValueRO, explosive, center))
                {
                    if (SystemAPI.HasComponent<FinaleBoss>(target))
                        FinaleHitResolution.Damage(EntityManager, target, explosive, settings.Damage, true, point, scoringPunch);
                    else if (SystemAPI.HasComponent<TrackObject>(target))
                        TrackObjectHitResolution.Collect(EntityManager, trackHits, target, explosive, blastSequence,
                            wallTransform.ValueRO.Position - center, true, point, scoringPunch);
                    else if (SystemAPI.HasComponent<ShellTarget>(target))
                        ShellHitResolution.Explosion(EntityManager, target, settings.Damage, SystemAPI.Time.ElapsedTime,
                            point, explosive, invincibilitySeconds, scoringPunch);
                    else BarricadeHitResolution.TryHit(EntityManager, target, explosive, blastSequence, SystemAPI.Time.ElapsedTime,
                        point, invincibilitySeconds: invincibilitySeconds, punch: scoringPunch);
                }
            }

            DefeatExplosive(explosive, trigger.PunchSequence);
            AffectPlayer(center, radiusSquared, settings, player);
            if (PlayerBridgeRegistry.TryGetBridge(out PlayerEcsBridge bridge))
            {
                bridge.ReceiveExplosion(center, radius, settings.VisualDuration, settings.VisualSizeMultiplier);
            }
        }

        private void ResolveCrowd(NativeArray<Blast> wave)
        {
            foreach (var (transform, launchState, target) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRW<EnemyLaunchState>>()
                         .WithAll<Enemy>().WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (launchState.ValueRO.Phase == EnemyLaunchPhase.Defeated || SystemAPI.HasComponent<BossPart>(target))
                    continue;

                float3 position = transform.ValueRO.Position;
                bool elite = SystemAPI.HasComponent<EnemyTier>(target)
                    && SystemAPI.GetComponent<EnemyTier>(target).Value == EnemyCombatTier.Elite;
                int winner = -1;
                float damage = 0f;
                float3 impulse = default;
                for (int i = 0; i < wave.Length; i++)
                {
                    var blast = wave[i];
                    var settings = blast.Settings;
                    float radius = math.max(0f, settings.Radius);
                    if (math.distancesq(position, blast.Center) > radius * radius) continue;
                    if (SnakeHitRules.Attached(EntityManager, target))
                    {
                        var segment = SystemAPI.GetComponent<SnakeSegment>(target);
                        if (SystemAPI.GetComponent<SnakeTuning>(segment.Head).ExplosionResponse ==
                            SnakeExplosionResponse.IgnoreAttachedOrbs) continue;
                    }
                    var outcome = ArmorHitResolution.Resolve(EntityManager, target, blast.Source, blast.Sequence,
                        SystemAPI.Time.ElapsedTime, settings.Damage);
                    if (outcome == ArmorHitOutcome.Blocked) continue;
                    float3 offset = position - blast.Center;
                    offset.y = 0f;
                    float3 direction = math.normalizesafe(offset, math.forward());
                    if (outcome == ArmorHitOutcome.Absorbed)
                    {
                        var velocity = EntityManager.GetComponentData<Unity.Physics.PhysicsVelocity>(target);
                        velocity.Linear.xz = direction.xz * SystemAPI.GetComponent<EnemyArmorSettings>(target).KnockbackSpeed;
                        EntityManager.SetComponentData(target, velocity);
                        continue;
                    }

                    if (winner < 0) winner = i;
                    damage += math.max(0f, settings.Damage);
                    float force = elite ? settings.PlayerEliteKnockbackForce : settings.NormalEnemyKnockbackForce;
                    impulse += direction * math.max(0f, force);
                }

                if (winner < 0) continue;
                // One causal launch and lethal credit per wave, with all independent splash and push retained.
                var cause = wave[winner];
                var chain = cause.Trigger;
                QueueDamage(target, damage, chain.PunchSequence);
                QueueImpulse(target, impulse);
                if (!elite)
                {
                    var launch = launchState.ValueRO;
                    EnemyLaunchTransition.BeginFromChain(ref launch, EnemyLaunchCause.Explosion, cause.Settings.Damage, chain);
                    launchState.ValueRW = launch;
                    float3 fallback = position - cause.Center;
                    fallback.y = 0f;
                    EnemyLaunchTransition.QueueLaunchAttack(EntityManager, target, position,
                        math.normalizesafe(impulse, math.normalizesafe(fallback, math.forward())), launch);
                    chain = EnemyLaunchTransition.CaptureChain(EntityManager, target, launch);
                }
                if (SystemAPI.HasComponent<ExplosiveEnemyState>(target)
                    && SystemAPI.GetComponent<ExplosiveEnemyState>(target).HasExploded == 0)
                    RequestDetonation(EntityManager, target, chain);
            }
        }

        internal static void RequestDetonation(EntityManager entityManager, Entity enemy, in LaunchChainAttribution trigger, bool fromTether = false)
        {
            if (entityManager.IsComponentEnabled<ExplosiveDetonationRequest>(enemy)
                && !PreferTrigger(entityManager.GetComponentData<ExplosiveDetonationRequest>(enemy), trigger)) return;
            entityManager.SetComponentData(enemy, new ExplosiveDetonationRequest { Trigger = trigger, TriggeredByTether = fromTether });
            entityManager.SetComponentEnabled<ExplosiveDetonationRequest>(enemy, true);
        }

        internal static void RequestDetonation(ref ComponentLookup<ExplosiveDetonationRequest> requests, Entity enemy,
            in LaunchChainAttribution trigger)
        {
            if (requests.IsComponentEnabled(enemy) && !PreferTrigger(requests[enemy], trigger)) return;
            requests[enemy] = new ExplosiveDetonationRequest { Trigger = trigger };
            requests.SetComponentEnabled(enemy, true);
        }

        private static bool PreferTrigger(in ExplosiveDetonationRequest pending, in LaunchChainAttribution incoming)
            => CompareTriggers(incoming, pending.Trigger) < 0;

        private static int CompareTriggers(in LaunchChainAttribution a, in LaunchChainAttribution b)
        {
            int order = ImpactPriority.OwnerRank(a.Owner).CompareTo(ImpactPriority.OwnerRank(b.Owner));
            if (order != 0) return order;
            order = b.PunchSequence.CompareTo(a.PunchSequence);
            return order != 0 ? order : a.Depth.CompareTo(b.Depth);
        }

        private void QueueDamage(Entity target, float amount, uint punchSequence)
        {
            DamageRequest request = SystemAPI.IsComponentEnabled<DamageRequest>(target)
                ? SystemAPI.GetComponent<DamageRequest>(target)
                : default;
            request.Add(math.max(0f, amount), SystemAPI.GetComponent<Health>(target).Current, punchSequence);
            SystemAPI.SetComponent(target, request);
            SystemAPI.SetComponentEnabled<DamageRequest>(target, true);
        }

        private void QueueImpulse(Entity target, float3 value)
        {
            ExternalImpulse impulse = SystemAPI.IsComponentEnabled<ExternalImpulse>(target)
                ? SystemAPI.GetComponent<ExternalImpulse>(target)
                : default;
            impulse.Value += value;
            SystemAPI.SetComponent(target, impulse);
            SystemAPI.SetComponentEnabled<ExternalImpulse>(target, true);
        }

        private void DefeatExplosive(Entity explosive, uint punchSequence)
        {
            EnemyLaunchState state = SystemAPI.GetComponent<EnemyLaunchState>(explosive);
            if (SystemAPI.GetComponent<Health>(explosive).Current > 0)
            {
                var damage = SystemAPI.GetComponent<EnemyDamageState>(explosive);
                damage.DefeatedAt = SystemAPI.Time.ElapsedTime;
                damage.DefeatPunchSequence = punchSequence;
                SystemAPI.SetComponent(explosive, damage);
            }
            state.Phase = EnemyLaunchPhase.Defeated;
            state.BelowUsefulMomentumSeconds = 0f;
            state.RecoverySecondsRemaining = 0f;
            SystemAPI.SetComponent(explosive, state);
            SystemAPI.SetComponentEnabled<DeathRequest>(explosive, true);
            SystemAPI.SetComponentEnabled<DamageRequest>(explosive, false);
            SystemAPI.SetComponentEnabled<ExternalImpulse>(explosive, false);
        }

        private static void AffectPlayer(
            float3 center,
            float radiusSquared,
            ExplosiveEnemySettings settings,
            PlayerSnapshot player)
        {
            if (!player.IsAvailable || math.distancesq(player.Position, center) > radiusSquared
                || !PlayerBridgeRegistry.TryGetBridge(out PlayerEcsBridge bridge))
            {
                return;
            }

            float3 direction = player.Position - center;
            direction.y = 0f;
            direction = math.normalizesafe(direction, -math.normalizesafe(player.Forward, new float3(0f, 0f, 1f)));
            bridge.ReceiveEnemyHit(
                math.max(0f, settings.Damage),
                math.max(0f, settings.PlayerInvincibilitySeconds),
                direction * math.max(0f, settings.PlayerEliteKnockbackForce));
        }
    }
}
