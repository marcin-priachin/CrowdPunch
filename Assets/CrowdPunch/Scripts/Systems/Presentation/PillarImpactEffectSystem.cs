using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Presentation
{
    // PILLAR-003/005/006: discrete visual events follow authoritative contact and fall state.
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateBefore(typeof(GauntletCompletionSystem))]
    public partial struct PillarImpactEffectSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            bool available = PlayerBridgeRegistry.TryGetBridge(out var bridge);
            foreach (var (pillar, tuning, feedback) in SystemAPI.Query<RefRO<FallingPillar>, RefRO<PillarTuning>, RefRW<PillarFeedbackState>>())
            {
                var p = pillar.ValueRO;
                var t = tuning.ValueRO;
                ref var shown = ref feedback.ValueRW;
                if (p.FallSequence != shown.FallSequence || p.Phase == PillarPhase.Upright)
                    shown = new PillarFeedbackState { FallSequence = p.FallSequence };
                if (p.FallSequence == 0 || p.Phase == PillarPhase.Upright) continue;
                if (p.HitBoss != 0 && shown.BossShown == 0)
                {
                    shown.BossShown = 1;
                    if (available)
                        bridge.ReceivePillarImpact(p.BossImpactPosition, p.Direction, t.Width, t.Height, bossHit: true);
                }
                if (p.Angle >= math.PI * .5f - .0001f && shown.GroundShown == 0)
                {
                    shown.GroundShown = 1;
                    if (available)
                        bridge.ReceivePillarImpact(t.InitialPosition + math.up() * .24f,
                            p.Direction, t.Width, t.Height, bossHit: false);
                }
            }
        }
    }
}
