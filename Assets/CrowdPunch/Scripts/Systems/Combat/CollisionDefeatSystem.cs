using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Burst;
using Unity.Entities;

namespace CrowdPunch.Systems.Combat
{
    // COMBAT-010..012. Wait for all launches and blasts before settling grounded kills.
    // Surviving hits and continuous flights keep the normal pre-physics damage timing.
    [BurstCompile, UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyAttackDetonationSystem))]
    [UpdateBefore(typeof(PlayerContactDamageSystem)), UpdateBefore(typeof(EnemyRecoverySystem))]
    public partial struct CollisionDefeatSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var (launch, entity) in SystemAPI.Query<RefRO<EnemyLaunchState>>()
                .WithAll<Enemy, Health>().WithAll<EnemyDamageState, DamageRequest>()
                .WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (launch.ValueRO.Phase is EnemyLaunchPhase.Active or EnemyLaunchPhase.Recovering)
                    EnemyDamageResolution.ApplyPending(state.EntityManager, entity, SystemAPI.Time.ElapsedTime,
                        lethalOnly: true);
            }
        }
    }
}
