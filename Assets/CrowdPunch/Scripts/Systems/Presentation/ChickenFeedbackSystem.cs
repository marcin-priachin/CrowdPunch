using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using Unity.Entities;

namespace CrowdPunch.Systems.Presentation
{
    // CHICKEN-002/004/007: the cast, teleport and returned-orb damage are still simulation-owned.
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateBefore(typeof(GauntletCompletionSystem))]
    public partial struct ChickenFeedbackSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            PlayerBridgeRegistry.TryGetBridge(out var bridge);
            foreach (var bossRef in SystemAPI.Query<RefRW<ChickenBoss>>())
            {
                var boss = bossRef.ValueRO;
                if (boss.TeleportEffectPending != 0)
                {
                    bossRef.ValueRW.TeleportEffectPending = 0;
                    bridge?.ReceiveImpact(new CombatFeedbackMessage
                    {
                        Kind = CombatImpactKind.OrbBlinkDeparture, Position = boss.TeleportDeparture, Intensity = 1f
                    });
                    bridge?.ReceiveImpact(new CombatFeedbackMessage
                    {
                        Kind = CombatImpactKind.OrbBlinkArrival, Position = boss.TeleportArrival, Intensity = 1f
                    });
                }

                var hit = boss.ReturnedOrbImpact;
                if (hit.Pending == 0) continue;
                bossRef.ValueRW.ReturnedOrbImpact = default;
                bridge?.ReceiveImpact(new CombatFeedbackMessage
                {
                    Kind = CombatImpactKind.OrbReturnHit, Position = hit.Position, Direction = hit.Normal, Intensity = 1f
                });
            }
        }
    }
}
