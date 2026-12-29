using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    // DRAGON-001/004. Face exactly once, after physical launch and before the flame cone.
    // Other archetypes still face after recovery, firing decisions and respawn.
    [BurstCompile, UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(ExplosionResolutionSystem)), UpdateBefore(typeof(DragonFlameDamageSystem))]
    public partial struct DragonFacingSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<DragonTuning>();
            state.RequireForUpdate<PlayerSnapshot>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var player = SystemAPI.GetSingleton<PlayerSnapshot>();
            bool defending = SystemAPI.HasSingleton<ProtectedPoint>();
            var movements = SystemAPI.GetComponentLookup<DesiredMovement>(true);
            foreach (var (pose, velocity, launch, dragon, entity) in
                SystemAPI.Query<RefRW<LocalTransform>, RefRW<PhysicsVelocity>, RefRO<EnemyLaunchState>, RefRO<DragonTuning>>()
                    .WithAll<Enemy>().WithNone<RespawnRequest>().WithEntityAccess())
            {
                bool flying = launch.ValueRO.Phase == EnemyLaunchPhase.Launched;
                if (!flying && (!player.IsAvailable || launch.ValueRO.Phase == EnemyLaunchPhase.Defeated)) continue;
                float2 toward = flying ? velocity.ValueRO.Linear.xz : (player.Position - pose.ValueRO.Position).xz;
                if (!flying && defending && movements.TryGetComponent(entity, out var movement) && movement.Speed > 0)
                    toward = movement.Direction.xz;
                if (math.lengthsq(toward) <= .0001f) continue;
                pose.ValueRW.Rotation = flying
                    ? quaternion.LookRotationSafe(new float3(toward.x, 0, toward.y), math.up())
                    : EnemyFacingSystem.TurnPlanar(pose.ValueRO.Rotation, toward,
                        math.radians(dragon.ValueRO.TurnDegreesPerSecond) * SystemAPI.Time.DeltaTime);
                velocity.ValueRW.Angular.y = 0;
            }
        }
    }
}
