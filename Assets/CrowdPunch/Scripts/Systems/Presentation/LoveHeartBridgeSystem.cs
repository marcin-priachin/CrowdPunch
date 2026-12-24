using CrowdPunch.Components;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Presentation
{
    [UpdateInGroup(typeof(GamePresentationGroup))]
    public partial struct LoveHeartBridgeSystem : ISystem
    {
        private Entity announced;

        public void OnCreate(ref SystemState state) => state.RequireForUpdate<LoveHeart>();

        public void OnUpdate(ref SystemState state)
        {
            if (state.World != World.DefaultGameObjectInjectionWorld ||
                !PlayerBridgeRegistry.TryGetBridge(out var player)) return;

            ref var heart = ref SystemAPI.GetSingletonRW<LoveHeart>().ValueRW;
            if (heart.Phase == LoveHeartPhase.Waiting)
            {
                announced = Entity.Null;
                LoveHeartView.Active?.ResetEntrance();
                return;
            }
            if (heart.Phase == LoveHeartPhase.Spent) return;
            bool cancelled = player.PlayerDefeated || FeedbackTimeController.IsTransitioning ||
                FeedbackTimeController.IsLevelClear;
            var view = LoveHeartView.Active;
            if (cancelled)
            {
                if (view != null) view.Hide();
                heart.Phase = LoveHeartPhase.Spent;
                return;
            }

            // Legacy 35 starts in flight. Announce both entrances once per attempt.
            if (heart.Phase is LoveHeartPhase.Spawning or LoveHeartPhase.Flying)
            {
                var entity = SystemAPI.GetSingletonEntity<LoveHeart>();
                if (announced != entity && !FeedbackTimeController.IsSuspended)
                {
                    announced = entity;
                    player.ReceiveGameplaySfx(GameplaySfxCue.LoveHeartSpawn, heart.Position);
                }
            }

            float t = heart.ReturnProgress;
            float3 destination = player.Position + new float3(0, .65f, 0);
            float3 particle = math.lerp(heart.Position, destination, t);
            particle.y += 12f * t * (1f - t);
            if (view != null) view.Present(heart, particle, player.Position);

            if (heart.Phase != LoveHeartPhase.Arrived && heart.Phase != LoveHeartPhase.Expired) return;
            bool arrived = heart.Phase == LoveHeartPhase.Arrived;
            heart.Phase = LoveHeartPhase.Spent;
            if (arrived) player.ReceiveLoveHeart();
        }
    }
}
