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
        private Entity observedBoss;
        private uint observedShot;

        public void OnUpdate(ref SystemState state)
        {
            PlayerBridgeRegistry.TryGetBridge(out var bridge);
            foreach (var (bossRef, entity) in SystemAPI.Query<RefRW<ChickenBoss>>().WithEntityAccess())
            {
                var boss = bossRef.ValueRO;
                // The targeted orb release and committed rush share the same simulation step.
                if (bridge != null && boss.ShotSequence != 0 && (entity != observedBoss || boss.ShotSequence != observedShot))
                    bridge.ReceiveBossAttack(bridge.Position, 0f);
                observedBoss = entity;
                observedShot = boss.ShotSequence;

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
                if (hit.Pending == 0 && boss.OrbContactPending == 0) continue;
                bossRef.ValueRW.ReturnedOrbImpact = default;
                bossRef.ValueRW.OrbContactPending = 0;
                bridge?.ReceiveImpact(new CombatFeedbackMessage
                {
                    Kind = hit.Pending != 0 ? CombatImpactKind.OrbReturnHit : CombatImpactKind.OrbBossContact,
                    Position = hit.Position,
                    Direction = hit.Normal,
                    Intensity = 1f
                });
            }
        }
    }
}
