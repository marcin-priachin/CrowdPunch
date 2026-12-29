using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile, UpdateInGroup(typeof(GamePrePhysicsGroup), OrderLast = true)]
    public partial struct ImpactVelocityCaptureSystem : ISystem
    {
        [BurstCompile] public void OnUpdate(ref SystemState state)
        {
            foreach (var (feedback, velocity) in SystemAPI.Query<RefRW<EnemyImpactFeedback>, RefRO<PhysicsVelocity>>()
                         .WithNone<RespawnRequest>())
                feedback.ValueRW.IncomingVelocity = velocity.ValueRO.Linear;

            // Reconstructing from the outgoing velocity invents a path on a rebound.
            foreach (var (step, launch, pose) in
                     SystemAPI.Query<RefRW<LaunchedBodyStep>, RefRO<EnemyLaunchState>, RefRO<LocalTransform>>()
                         .WithNone<RespawnRequest>())
            {
                step.ValueRW.InFlight = launch.ValueRO.Phase == EnemyLaunchPhase.Launched;
                if (!step.ValueRO.InFlight) continue;
                step.ValueRW.Start = pose.ValueRO.Position;
                step.ValueRW.Sequence = launch.ValueRO.LaunchSequence;
            }
        }
    }
}
