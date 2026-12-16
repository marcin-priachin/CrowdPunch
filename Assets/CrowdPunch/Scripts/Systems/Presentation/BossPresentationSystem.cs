using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.AI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Movement;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Presentation
{
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateBefore(typeof(GauntletCompletionSystem))]
    public partial struct BossPresentationSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            float groundHeight = SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var ground) ? ground.SurfaceHeight : -1f;
            PlayerBridgeRegistry.TryGetBridge(out var bridge);
            BossAttackTelegraphs.BeginFrame();
            foreach (var (part, feedback, pose, entity) in
                SystemAPI.Query<RefRO<BossPart>, RefRW<BossImpactFeedback>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                var body = part.ValueRO;
                BossAttackTelegraphs.KeepEncounter();
                var hit = feedback.ValueRO;
                if (hit.Hit != BossHitCue.None)
                {
                    feedback.ValueRW.Hit = BossHitCue.None;
                    BossAttackTelegraphs.Hit(hit.Position, hit.Direction, hit.Hit);
                    if (body.Kind != BossPartKind.Head)
                        bridge?.ReceiveGameplaySfx(GameplaySfxCue.GatekeeperHandHit, hit.Position);
                }
                if (!SystemAPI.HasComponent<BossHand>(entity)) continue;
                var boss = SystemAPI.GetComponent<BossEncounter>(body.Encounter);
                if (boss.Cycle == BossCycle.Defeated || boss.Cycle == BossCycle.Transition) continue;
                var hand = SystemAPI.GetComponent<BossHand>(entity);
                var tuning = SystemAPI.GetComponent<BossTuning>(body.Encounter);
                var attack = BossHandCoordinationSystem.AttackTuning(hand.Attack, tuning);
                float3 position = pose.ValueRO.Position;
                FixedList512Bytes<float2> path = default;
                if (hand.Phase == BossHandPhase.Anticipation && hand.Attack != BossAttack.Slam)
                {
                    float clampRadius = BossHandCoordinationSystem.HandRadius(state.EntityManager, entity);
                    SampleStrike(hand, attack, tuning, clampRadius, ref path);
                }
                float reach = BossPlayerImpactSystem.StrikeRadius(hand.Attack, body.Radius, tuning.Lunge.Width);
                BossAttackTelegraphs.Publish(body.Kind == BossPartKind.LeftHand ? 0 : 1, hand.Target, path,
                    hand.Direction, position, attack.Width, reach, hand.Attack, hand.Phase, hand.AttackSequence,
                    1 - math.saturate(hand.Remaining / math.max(.01f, hand.Duration)), groundHeight);

                if (hand.AttackSequence == 0 || hand.AttackSequence == hit.AttackEffectSequence) continue;
                if (!TryResolveStrike(hand, position, tuning.HandHeight, out var strike, out bool contact)) continue;
                feedback.ValueRW.AttackEffectSequence = hand.AttackSequence;
                strike.y = groundHeight + .12f;
                float3 direction = hand.Attack == BossAttack.Sweep ? math.cross(math.up(), hand.Direction) : hand.Direction;
                BossAttackTelegraphs.Strike(hand.Attack, strike, direction, attack.Width, contact);
                bridge?.ReceiveGatekeeperStrike(hand.Attack, strike, direction, contact);
                bridge?.ReceiveBossAttack(strike, attack.Width);
            }
        }

        internal static void SampleStrike(in BossHand hand, in BossAttackTuning attack, in BossTuning tuning,
            float clampRadius, ref FixedList512Bytes<float2> path)
        {
            const int steps = 32;
            path.Clear();
            for (int i = 0; i <= steps; i++)
            {
                float3 point = BossHandCoordinationSystem.StrikePosition(hand, attack, i / (float)steps);
                path.Add(BossPerimeterRoute.ClampHand(point, tuning, clampRadius).xz);
            }
        }

        private static bool TryResolveStrike(in BossHand hand, float3 position, float restingHeight,
            out float3 strike, out bool contact)
        {
            contact = hand.Attack == BossAttack.Slam ? BossPlayerImpactSystem.SlamReachedGround(position.y, restingHeight)
                : hand.StrikeContactSequence == hand.AttackSequence;
            strike = contact && hand.Attack != BossAttack.Slam ? hand.StrikeContactPosition : position;
            return hand.Phase == BossHandPhase.Recovery || hand.Phase == BossHandPhase.Active && contact;
        }
    }
}
