using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile, UpdateInGroup(typeof(GamePrePhysicsGroup), OrderLast = true)]
    public partial struct EnemyPerimeterCaptureSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<ArenaPerimeter>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state) => new CaptureJob().ScheduleParallel();

        [BurstCompile, WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)]
        private partial struct CaptureJob : IJobEntity
        {
            private void Execute(ref EnemyPerimeterStep step, in LocalTransform pose, in RespawnRequest respawn)
            {
                if (respawn.IsPooled == 0) step.Start = pose.Position.xz;
            }
        }
    }
}
