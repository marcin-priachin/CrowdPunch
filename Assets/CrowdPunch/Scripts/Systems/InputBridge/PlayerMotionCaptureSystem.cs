using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.InputBridge
{
    // COMBAT-015: record the resolved frame before the fixed group replaces the world's clock.
    [UpdateInGroup(typeof(SimulationSystemGroup), OrderFirst = true)]
    [UpdateAfter(typeof(PlayerObstacleCollisionSystem))]
    [UpdateBefore(typeof(FixedStepSimulationSystemGroup))]
    public partial struct PlayerMotionCaptureSystem : ISystem
    {
        private uint lastMovement;

        public void OnCreate(ref SystemState state) => state.RequireForUpdate<PlayerMotionSample>();

        public void OnUpdate(ref SystemState state)
        {
            var samples = SystemAPI.GetSingletonBuffer<PlayerMotionSample>();
            if (!PlayerBridgeRegistry.TryGetBridge(out var bridge) || bridge.PlayerDefeated
                || FeedbackTimeController.IsLevelClear || FeedbackTimeController.IsTransitioning)
            {
                samples.Clear();
                lastMovement = 0;
                return;
            }

            var time = SystemAPI.Time;
            if (time.DeltaTime <= 0f) return;
            double start = time.ElapsedTime - time.DeltaTime;
            bool moved = bridge.MovementSequence != lastMovement && bridge.MovementDeltaTime > 0f
                && math.lengthsq(bridge.Velocity) > 0f;
            lastMovement = bridge.MovementSequence;
            float3 position = moved ? bridge.MovementStart : bridge.Position;
            if (samples.Length > 0)
            {
                // A restart or teleport must not sweep from a stale position on a zero-step frame.
                var previous = samples[samples.Length - 1];
                if (math.abs(previous.EndTime - start) > .00001 || math.distancesq(previous.End, position) > 1e-8f)
                    samples.Clear();
            }

            samples.Add(new PlayerMotionSample
            {
                StartTime = start, EndTime = time.ElapsedTime,
                Start = position, End = bridge.Position
            });
        }
    }
}
