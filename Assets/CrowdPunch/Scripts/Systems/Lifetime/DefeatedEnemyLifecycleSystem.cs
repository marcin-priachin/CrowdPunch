using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Burst;
using Unity.Deformations;
using Unity.Entities;
using Unity.Transforms;

namespace CrowdPunch.Systems.Lifetime
{
    /// <summary>
    /// Hands newly defeated enemies to the existing pool and respawn lifecycle once.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyRecoverySystem))]
    [UpdateBefore(typeof(EnemyRespawnSystem))]
    public partial struct DefeatedEnemyLifecycleSystem : ISystem
    {
        private const double MaximumDefeatTravelSeconds = 3d;

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            double elapsedTime = SystemAPI.Time.ElapsedTime;

            foreach ((RefRW<RespawnRequest> respawnRequest,
                         EnabledRefRW<RespawnRequest> respawnRequestEnabled,
                         EnabledRefRW<DeathRequest> deathRequestEnabled, Entity enemy) in
                     SystemAPI.Query<RefRW<RespawnRequest>, EnabledRefRW<RespawnRequest>, EnabledRefRW<DeathRequest>>()
                         .WithAll<Enemy>()
                         .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
            {
                if (!deathRequestEnabled.ValueRO)
                {
                    continue;
                }

                double landingDuration = 0d;
                bool elite = IsElite(state.EntityManager, enemy);
                if (SystemAPI.HasComponent<EnemyLandingAnimation>(enemy))
                {
                    var animation = SystemAPI.GetComponent<EnemyLandingAnimation>(enemy);
                    // Exploders use the detonation clip after an explosion and Die for ordinary defeats.
                    bool detonated = SystemAPI.HasComponent<ExplosiveEnemyState>(enemy)
                        && SystemAPI.GetComponent<ExplosiveEnemyState>(enemy).HasExploded != 0;
                    landingDuration = !elite && !detonated && animation.OrdinaryDefeatDuration > 0f
                        ? animation.OrdinaryDefeatDuration : animation.Duration;
                }
                respawnRequest.ValueRW = new RespawnRequest
                {
                    ForcePoolAt = elapsedTime + (elite && landingDuration > 0d ? landingDuration : MaximumDefeatTravelSeconds),
                    PoolNotBefore = elapsedTime + landingDuration,
                    WaitForDefeatAnimation = (byte)(landingDuration > 0d ? 1 : 0),
                    SuspendedCollider = respawnRequest.ValueRO.SuspendedCollider
                };
                respawnRequestEnabled.ValueRW = true;
                deathRequestEnabled.ValueRW = false;
            }
        }

        internal static bool TryGetDefeatPlayback(EntityManager em, Entity enemy, out EnemyAnimationPlayback playback)
        {
            playback = default;
            if (!em.HasComponent<EnemyLandingAnimation>(enemy)
                || !em.HasComponent<EnemyLaunchState>(enemy)
                || em.GetComponentData<EnemyLaunchState>(enemy).Phase != EnemyLaunchPhase.Defeated) return false;

            Entity visual = em.GetComponentData<EnemyLandingAnimation>(enemy).Visual;
            if (!em.HasComponent<EnemyAnimation>(visual) || !em.HasComponent<EnemyAnimationPlayback>(visual)
                || em.HasComponent<Disabled>(visual) || !em.HasBuffer<SkinMatrix>(visual)
                || !em.HasComponent<DesiredMovement>(enemy) || !em.HasComponent<EnemyMovementSettings>(enemy)
                || !em.HasComponent<LocalTransform>(enemy)) return false;
            var animation = em.GetComponentData<EnemyAnimation>(visual);
            if (animation.Owner != enemy || !animation.Samples.IsCreated
                || em.GetBuffer<SkinMatrix>(visual, true).Length != animation.Samples.Value.BoneCount) return false;
            playback = em.GetComponentData<EnemyAnimationPlayback>(visual);
            return true;
        }

        internal static bool IsElite(EntityManager em, Entity enemy) => em.HasComponent<EnemyTier>(enemy)
            && em.GetComponentData<EnemyTier>(enemy).Value == EnemyCombatTier.Elite;
    }
}
