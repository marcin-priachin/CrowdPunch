using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Movement;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyLaunchCollisionSystem))]
    [UpdateAfter(typeof(AlienSpikeProjectileSystem))]
    [UpdateAfter(typeof(SporellaProjectileSystem))]
    [UpdateAfter(typeof(ChickenProjectileSystem))]
    [UpdateAfter(typeof(MushroomBeamSystem))]
    [UpdateBefore(typeof(Physics.EnemyRecoverySystem))]
    public partial struct LoveHeartSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<LoveHeart>();
            state.RequireForUpdate<ArenaBounds>();
            state.RequireForUpdate<PlayerSnapshot>();
        }

        public void OnUpdate(ref SystemState state)
        {
            ref var heart = ref SystemAPI.GetSingletonRW<LoveHeart>().ValueRW;
            if (heart.Phase >= LoveHeartPhase.Arrived) return;
            var player = SystemAPI.GetSingleton<PlayerSnapshot>();
            if (!player.IsAvailable || FeedbackTimeController.IsMenuPreview) return;
            float dt = SystemAPI.Time.DeltaTime;
            if (heart.Phase == LoveHeartPhase.Waiting && SystemAPI.HasSingleton<LoveHeartSpawn>()) return;
            if (heart.Phase == LoveHeartPhase.Spawning)
            {
                heart.Age += dt;
                if (heart.Age >= SystemAPI.GetSingleton<LoveHeartSpawn>().Duration)
                {
                    heart.Phase = LoveHeartPhase.Flying;
                    heart.Age = 0;
                }
                return;
            }
            if (heart.Phase == LoveHeartPhase.Returning)
            {
                heart.ReturnProgress = math.saturate(heart.ReturnProgress + dt / heart.ReturnDuration);
                if (heart.ReturnProgress >= 1f) heart.Phase = LoveHeartPhase.Arrived;
                return;
            }

            float reach = PlayerBridgeRegistry.TryGetBridge(out var bridge) ? PunchReach(bridge, player.Position) : 0f;

            heart.Phase = LoveHeartPhase.Flying;
            float2 start = heart.Position.xz;
            SystemAPI.TryGetSingleton<NavigationGrid>(out var grid);
            LoveHeartFlight.Move(ref heart, SystemAPI.GetSingleton<ArenaBounds>(), player.Position.xz, reach, dt, grid);
            var entity = SystemAPI.GetSingletonEntity<LoveHeart>();
            if (SystemAPI.HasComponent<LocalTransform>(entity))
                SystemAPI.GetComponentRW<LocalTransform>(entity).ValueRW.Position = heart.Position;

            // COMBAT-018: grounded bodies hit the horizontal footprint below the wings.
            // Test relative motion so a fast launch cannot tunnel past a moving heart.
            foreach (var sweep in SystemAPI.GetSingletonBuffer<LoveHeartSweep>(true))
            {
                float2 end = sweep.End;
                if (sweep.Body != Entity.Null)
                {
                    if (!SystemAPI.HasComponent<LocalTransform>(sweep.Body)) continue;
                    end = SystemAPI.GetComponent<LocalTransform>(sweep.Body).Position.xz;
                }
                float2 from = math.lerp(start, heart.Position.xz, sweep.Interval.x);
                float2 to = math.lerp(start, heart.Position.xz, sweep.Interval.y);
                if (!TryHit(sweep.Start, end, from, to, heart.Radius + sweep.Radius, out float t))
                    continue;
                heart.Position.xz = math.lerp(from, to, t);
                heart.Phase = LoveHeartPhase.Returning;
                heart.ReturnDuration = math.clamp(math.distance(heart.Position, player.Position) / 38f, .4f, 1.15f);
                return;
            }

            heart.Remaining -= dt;
            if (heart.Remaining <= 0f) heart.Phase = LoveHeartPhase.Expired;
        }

        internal static float PunchReach(PlayerEcsBridge bridge, float3 player) =>
            math.length(new float2(bridge.PunchPreviewRange, bridge.PunchPreviewRadius))
            + (bridge.IsPunchPreviewAvailable ? math.distance(bridge.PunchPreviewOrigin.xz, player.xz) : 0f);

        internal static bool TryHit(float2 bodyStart, float2 bodyEnd, float2 heartStart, float2 heartEnd,
            float radius, out float t)
        {
            float2 offset = bodyStart - heartStart;
            float2 travel = bodyEnd - heartEnd - offset;
            t = math.saturate(-math.dot(offset, travel) / math.max(.000001f, math.lengthsq(travel)));
            return math.lengthsq(offset + t * travel) <= radius * radius;
        }
    }
}
