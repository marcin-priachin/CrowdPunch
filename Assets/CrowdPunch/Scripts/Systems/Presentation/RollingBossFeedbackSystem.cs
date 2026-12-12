using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Presentation
{
    // ROLL-001/007: visual cues follow the committed roll and accepted damage.
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateBefore(typeof(GauntletCompletionSystem))]
    public partial struct RollingBossFeedbackSystem : ISystem
    {
        private bool wasSpinning;
        private Entity observedBoss;
        private uint observedRoll;
        private int observedBounces;

        public void OnUpdate(ref SystemState state)
        {
            bool available = PlayerBridgeRegistry.TryGetBridge(out var bridge);
            bool showSpin = available && !FeedbackTimeController.IsSuspended;
            float spinRadius = 0f;
            float3 spinGround = default, spinDirection = default;
            foreach (var (bossRef, tuning, pose, entity) in
                SystemAPI.Query<RefRW<RollingBoss>, RefRO<RollingTuning>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                var boss = bossRef.ValueRO;
                var body = tuning.ValueRO;
                float3 center = pose.ValueRO.Position;
                if (boss.Phase == RollingPhase.Roll && boss.RollSequence != 0
                    && (entity != observedBoss || boss.RollSequence != observedRoll || boss.Bounces > observedBounces))
                    bridge?.ReceiveBossAttack(center, body.BodyRadius);
                observedBoss = entity;
                observedRoll = boss.RollSequence;
                observedBounces = boss.Bounces;

                if (boss.HitEffectPending != 0)
                {
                    bossRef.ValueRW.HitEffectPending = 0;
                    if (available)
                        bridge.ReceiveImpact(new CombatFeedbackMessage
                        {
                            Kind = CombatImpactKind.BossHit,
                            Position = center + boss.HitDirection * (body.BodyRadius * .86f)
                                - math.up() * (body.BodyHeight * .11f),
                            Direction = boss.HitDirection,
                            Intensity = 1f
                        });
                }

                if (!showSpin || boss.Phase != RollingPhase.Roll) continue;
                spinGround = center - math.up() * math.max(body.BodyRadius, body.BodyHeight * .5f);
                spinDirection = boss.Direction;
                spinRadius = body.BodyRadius;
            }
            if (spinRadius > 0f || wasSpinning)
                bridge?.ReceiveRollingBossSpin(spinGround, spinDirection, spinRadius);
            wasSpinning = spinRadius > 0f;
        }
    }
}
