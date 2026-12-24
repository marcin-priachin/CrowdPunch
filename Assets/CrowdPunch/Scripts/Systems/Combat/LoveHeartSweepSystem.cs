using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    // Save real pre-solver positions. Reconstructing from exit velocity would
    // reverse the sweep on a bank or a rebound off a second body.
    [BurstCompile]
    [UpdateInGroup(typeof(GamePrePhysicsGroup), OrderLast = true)]
    public partial struct LoveHeartSweepSystem : ISystem
    {
        // Use the shot's resolved path, already clipped by cover and consuming hits.
        // Each bounce has its own time interval. A beam ray is instantaneous.
        internal static void RecordProjectile(DynamicBuffer<LoveHeartSweep> sweeps, float3 start, float3 end,
            float radius, float from, float to)
        {
            sweeps.Add(new LoveHeartSweep
            {
                Start = start.xz, End = end.xz, Radius = radius, Interval = math.saturate(new float2(from, to))
            });
        }

        [BurstCompile]
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<LoveHeart>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var sweeps = SystemAPI.GetSingletonBuffer<LoveHeartSweep>();
            sweeps.Clear();
            if (SystemAPI.GetSingleton<LoveHeart>().Phase != LoveHeartPhase.Flying) return;

            foreach (var (launch, pose, contact, body) in
                     SystemAPI.Query<RefRO<EnemyLaunchState>, RefRO<LocalTransform>, RefRO<EnemyContactDamageSettings>>()
                         .WithAll<Enemy>().WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (launch.ValueRO.Phase != EnemyLaunchPhase.Launched ||
                    launch.ValueRO.Owner != EnemyLaunchOwner.Player) continue;
                sweeps.Add(new LoveHeartSweep
                {
                    Body = body, Start = pose.ValueRO.Position.xz, Radius = contact.ValueRO.ContactRadius,
                    Interval = new float2(0, 1)
                });
            }
        }
    }
}
