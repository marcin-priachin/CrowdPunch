using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Physics;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile]
    [UpdateInGroup(typeof(GamePrePhysicsGroup), OrderLast = true)]
    [UpdateAfter(typeof(EnemyGroundConstraintSystem))]
    public partial struct DefeatedEnemyColliderSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var respawnRequests = SystemAPI.GetComponentLookup<RespawnRequest>();
            foreach (var (launch, collider, enemy) in
                     SystemAPI.Query<RefRO<EnemyLaunchState>, RefRW<PhysicsCollider>>()
                         .WithAll<Enemy>().WithAny<DeathRequest, RespawnRequest>().WithEntityAccess())
            {
                if (launch.ValueRO.Phase != EnemyLaunchPhase.Defeated || !collider.ValueRO.IsValid
                    || !respawnRequests.HasComponent(enemy)) continue;

                // COMBAT-010/011: the solver still integrates the visible defeat slide.
                // Keep the original blob (including any per-instance filter) for the next life.
                respawnRequests.GetRefRW(enemy).ValueRW.SuspendedCollider = collider.ValueRO;
                collider.ValueRW = default;
            }
        }

        internal static void RestoreCollider(EntityManager em, Entity enemy, ref RespawnRequest request)
        {
            if (!request.SuspendedCollider.IsValid) return;
            em.SetComponentData(enemy, request.SuspendedCollider);
            request.SuspendedCollider = default;
        }
    }
}
