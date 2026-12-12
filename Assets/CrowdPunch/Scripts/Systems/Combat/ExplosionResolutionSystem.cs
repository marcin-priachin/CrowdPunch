using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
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

            bool resolvedExplosion;
            do
            {
                resolvedExplosion = false;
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
                    ResolveExplosion(explosive, transform.ValueRO.Position, settings.ValueRO, player, trigger,
                        launch.LaunchSequence, invincibilitySeconds);
                    resolvedExplosion = true;
                }
            } while (resolvedExplosion);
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
            PlayerSnapshot player, in LaunchChainAttribution trigger, uint blastSequence, float invincibilitySeconds)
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
                        TrackObjectHitResolution.TryHit(EntityManager, target, explosive, blastSequence,
                            wallTransform.ValueRO.Position - center, true, SystemAPI.Time.ElapsedTime, point, scoringPunch);
                    else if (SystemAPI.HasComponent<ShellTarget>(target))
                        ShellHitResolution.Explosion(EntityManager, target, settings.Damage, SystemAPI.Time.ElapsedTime,
                            point, explosive, invincibilitySeconds, scoringPunch);
                    else BarricadeHitResolution.TryHit(EntityManager, target, explosive, blastSequence, SystemAPI.Time.ElapsedTime,
                        point, invincibilitySeconds: invincibilitySeconds, punch: scoringPunch);
                }
            }

            foreach ((RefRO<LocalTransform> transform,
                         RefRW<EnemyLaunchState> launchState,
                         Entity target) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRW<EnemyLaunchState>>()
                         .WithAll<Enemy>()
                         .WithNone<RespawnRequest>()
                         .WithEntityAccess())
            {
                if (SystemAPI.HasComponent<BossPart>(target) || target == explosive || launchState.ValueRO.Phase == EnemyLaunchPhase.Defeated
                    || math.distancesq(transform.ValueRO.Position, center) > radiusSquared)
                {
                    continue;
                }

                if (SnakeHitRules.Attached(EntityManager, target))
                {
                    var segment = SystemAPI.GetComponent<SnakeSegment>(target);
                    if (SystemAPI.GetComponent<SnakeTuning>(segment.Head).ExplosionResponse == SnakeExplosionResponse.IgnoreAttachedOrbs) continue;
                }
                float3 armorDirection = math.normalizesafe(new float3(transform.ValueRO.Position.x - center.x, 0,
                    transform.ValueRO.Position.z - center.z), new float3(0, 0, 1));
                var armorOutcome = ArmorHitResolution.Resolve(EntityManager, target, explosive, blastSequence,
                    SystemAPI.Time.ElapsedTime, settings.Damage);
                if (armorOutcome == ArmorHitOutcome.Blocked) continue;
                if (armorOutcome == ArmorHitOutcome.Absorbed)
                {
                    var velocity = EntityManager.GetComponentData<Unity.Physics.PhysicsVelocity>(target);
                    velocity.Linear.xz = armorDirection.xz * SystemAPI.GetComponent<EnemyArmorSettings>(target).KnockbackSpeed;
                    EntityManager.SetComponentData(target, velocity);
                    continue;
                }
                QueueDamage(target, settings.Damage, trigger.PunchSequence);

                float3 direction = transform.ValueRO.Position - center;
                direction.y = 0f;
                direction = math.normalizesafe(direction, new float3(0f, 0f, 1f));
                bool isElite = SystemAPI.HasComponent<EnemyTier>(target)
                    && SystemAPI.GetComponent<EnemyTier>(target).Value == EnemyCombatTier.Elite;
                float knockback = isElite
                    ? settings.PlayerEliteKnockbackForce
                    : settings.NormalEnemyKnockbackForce;
                QueueImpulse(target, direction * math.max(0f, knockback));

                if (!isElite)
                {
                    EnemyLaunchState nextLaunchState = launchState.ValueRO;
                    EnemyLaunchTransition.BeginFromChain(ref nextLaunchState, EnemyLaunchCause.Explosion, settings.Damage, trigger);
                    launchState.ValueRW = nextLaunchState;
                    EnemyLaunchTransition.QueueLaunchAttack(EntityManager, target, transform.ValueRO.Position, direction, nextLaunchState);
                }

                if (SystemAPI.HasComponent<ExplosiveEnemyState>(target)
                    && SystemAPI.GetComponent<ExplosiveEnemyState>(target).HasExploded == 0)
                {
                    // Capture the new launch before another overlapping blast can replace it.
                    var chain = isElite ? trigger : EnemyLaunchTransition.CaptureChain(EntityManager, target, launchState.ValueRO);
                    RequestDetonation(EntityManager, target, chain);
                }
            }

            DefeatExplosive(explosive, trigger.PunchSequence);
            AffectPlayer(center, radiusSquared, settings, player);
            if (PlayerBridgeRegistry.TryGetBridge(out PlayerEcsBridge bridge))
            {
                bridge.ReceiveExplosion(center, radius, settings.VisualDuration, settings.VisualSizeMultiplier);
            }
        }

        internal static void RequestDetonation(EntityManager entityManager, Entity enemy, in LaunchChainAttribution trigger, bool fromTether = false)
        {
            if (entityManager.IsComponentEnabled<ExplosiveDetonationRequest>(enemy)
                && !PreferPlayerTrigger(entityManager.GetComponentData<ExplosiveDetonationRequest>(enemy), trigger)) return;
            entityManager.SetComponentData(enemy, new ExplosiveDetonationRequest { Trigger = trigger, TriggeredByTether = fromTether });
            entityManager.SetComponentEnabled<ExplosiveDetonationRequest>(enemy, true);
        }

        internal static void RequestDetonation(ref ComponentLookup<ExplosiveDetonationRequest> requests, Entity enemy,
            in LaunchChainAttribution trigger)
        {
            if (requests.IsComponentEnabled(enemy) && !PreferPlayerTrigger(requests[enemy], trigger)) return;
            requests[enemy] = new ExplosiveDetonationRequest { Trigger = trigger };
            requests.SetComponentEnabled(enemy, true);
        }

        private static bool PreferPlayerTrigger(in ExplosiveDetonationRequest pending, in LaunchChainAttribution incoming)
            => pending.Trigger.Owner != EnemyLaunchOwner.Player && incoming.Owner == EnemyLaunchOwner.Player;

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
