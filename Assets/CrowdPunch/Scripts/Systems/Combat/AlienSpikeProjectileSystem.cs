using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(AlienSpikeEmissionSystem)), UpdateBefore(typeof(ExplosionResolutionSystem))]
    [UpdateBefore(typeof(EnemyRecoverySystem))]
    public partial struct AlienSpikeProjectileSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<AlienSpikeProjectile>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager;
            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            SystemAPI.TryGetSingleton<PlayerSnapshot>(out var player);
            float dt = SystemAPI.Time.DeltaTime;
            double now = SystemAPI.Time.ElapsedTime;
            PlayerBridgeRegistry.TryGetBridge(out var bridge);
            using var commands = new EntityCommandBuffer(Allocator.Temp);

            var collector = Contacts(ref state);
            var heartSweeps = SystemAPI.TryGetSingleton<LoveHeart>(out var heart) && heart.Phase == LoveHeartPhase.Flying
                ? SystemAPI.GetSingletonBuffer<LoveHeartSweep>() : default;
            foreach (var (projectile, pose, entity) in
                SystemAPI.Query<RefRW<AlienSpikeProjectile>, RefRW<LocalTransform>>().WithEntityAccess())
            {
                ref var shot = ref projectile.ValueRW;
                if (!IsWaveShotActive(em, shot.Wave))
                {
                    commands.DestroyEntity(entity);
                    continue;
                }

                float time = math.min(dt, shot.Remaining);
                shot.Remaining -= time;
                float3 start = pose.ValueRO.Position;
                float3 displacement = shot.Velocity * time;
                var contact = AlienSpikeShotContact.Sweep(world, collector, shot, player, start, displacement);
                pose.ValueRW.Position += displacement * contact.MaxFraction;
                if (heartSweeps.IsCreated && shot.PlayerOwned != 0 && time > 0f)
                    LoveHeartSweepSystem.RecordProjectile(heartSweeps, start, pose.ValueRO.Position,
                        shot.Tuning.Radius, 0f, contact.MaxFraction * time / dt);
                if (contact.Kind == AlienSpikeContactKind.Player)
                    bridge?.ReceiveEnemyHit(shot.PlayerOwned != 0 ? shot.Tuning.BurstDamage : shot.Tuning.NormalDamage,
                        shot.Tuning.PlayerProtection, float3.zero);
                else if (contact.Kind == AlienSpikeContactKind.Enemy)
                    ApplyHit(em, contact.Target, shot, now);

                if (contact.Kind != AlienSpikeContactKind.None)
                    bridge?.ReceiveProjectileBurst(ProjectileVisualKind.AlienSpike, contact.Position, contact.Normal,
                        owner: shot.PlayerOwned != 0 ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Enemy);

                if (contact.Kind != AlienSpikeContactKind.None || shot.Remaining <= 0)
                    commands.DestroyEntity(entity);
            }
            commands.Playback(em);
        }

        private static AlienSpikeShotContact Contacts(ref SystemState state)
        {
            var em = state.EntityManager;
            em.CompleteDependencyBeforeRO<Enemy>();
            em.CompleteDependencyBeforeRO<EnemyTier>();
            em.CompleteDependencyBeforeRO<EnemyLaunchState>();
            em.CompleteDependencyBeforeRO<Health>();
            em.CompleteDependencyBeforeRO<RespawnRequest>();
            em.CompleteDependencyBeforeRO<SnakeHead>();
            em.CompleteDependencyBeforeRO<SnakeSegment>();
            em.CompleteDependencyBeforeRO<ExplosiveEnemyState>();
            return new AlienSpikeShotContact
            {
                Enemies = state.GetComponentLookup<Enemy>(true),
                Tiers = state.GetComponentLookup<EnemyTier>(true),
                Launches = state.GetComponentLookup<EnemyLaunchState>(true),
                Health = state.GetComponentLookup<Health>(true),
                Respawns = state.GetComponentLookup<RespawnRequest>(true),
                SnakeHeads = state.GetComponentLookup<SnakeHead>(true),
                SnakeSegments = state.GetComponentLookup<SnakeSegment>(true),
                Exploders = state.GetComponentLookup<ExplosiveEnemyState>(true)
            };
        }

        private static bool IsWaveShotActive(EntityManager em, in EnemyWaveOwnership wave)
        {
            if (wave.Sequence == Entity.Null) return true;
            if (!em.HasComponent<EnemyWaveSequence>(wave.Sequence)) return false;
            var sequence = em.GetComponentData<EnemyWaveSequence>(wave.Sequence);
            if (sequence.RunGeneration != wave.RunGeneration || sequence.Phase == EnemyWaveRuntimePhase.Complete
                || wave.WaveIndex > sequence.CurrentWaveIndex) return false;
            if (wave.WaveIndex == sequence.CurrentWaveIndex) return true;

            // Timed reinforcements overlap earlier combat. A clear checkpoint still
            // removes shots left in flight, as in the legacy Alien Spike introduction.
            if (!em.HasBuffer<EnemyWaveDefinition>(wave.Sequence)) return false;
            var definitions = em.GetBuffer<EnemyWaveDefinition>(wave.Sequence, true);
            if (wave.WaveIndex < 0 || sequence.CurrentWaveIndex >= definitions.Length) return false;
            for (int index = wave.WaveIndex; index < sequence.CurrentWaveIndex; index++)
                if (definitions[index].ActivationMode != (byte)EnemyWaveActivationMode.DurationElapsed) return false;
            return true;
        }

        internal static void ApplyHit(EntityManager em, Entity target, in AlienSpikeProjectile shot, double now)
        {
            if (ArmorHitResolution.IsProtected(em, target)
                || em.HasComponent<EnemyArmor>(target) && now < em.GetComponentData<EnemyArmor>(target).ProtectedUntil) return;
            var trigger = new LaunchChainAttribution
            {
                Owner = EnemyLaunchOwner.Player,
                PunchSequence = shot.PunchSequence,
                FallbackChain = shot.PunchSequence == 0
                    ? new LaunchChainOrigin { Source = shot.Source, Lifetime = shot.SourceLifetime, Sequence = shot.LaunchSequence } : default,
                Depth = shot.ChainDepth
            };
            if (shot.Tuning.ExploderMode == AlienSpikeExploderMode.DetonateOnHit
                && em.HasComponent<ExplosiveDetonationRequest>(target))
            {
                ExplosionResolutionSystem.RequestDetonation(em, target, trigger);
                return;
            }

            EnemyDamageResolution.ApplyPending(em, target, now);
            float remainingHealth = em.GetComponentData<Health>(target).Current;
            if (remainingHealth <= 0f || shot.Tuning.BurstDamage <= 0f) return;
            var damage = new DamageRequest();
            damage.Add(shot.Tuning.BurstDamage, remainingHealth, shot.PunchSequence, playDefeatAnimation: true);
            em.SetComponentData(target, damage);
            em.SetComponentEnabled<DamageRequest>(target, true);
            EnemyDamageResolution.ApplyPending(em, target, now, EnemyLaunchOwner.Player, shot.Source,
                shot.ChainDepth, shot.SourceLifetime, trigger);
            if (em.GetComponentData<Health>(target).Current <= 0f)
                AchievementRecording.Unlock(em, CampaignAchievement.Needlework);
        }
    }
}

