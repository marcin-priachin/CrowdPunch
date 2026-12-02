using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Presentation
{
    [BurstCompile, UpdateInGroup(typeof(GamePresentationGroup))]
    public partial struct GatekeeperHandTintSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            foreach (var (visual, tint) in SystemAPI.Query<RefRO<BossVisualOwner>, RefRW<GatekeeperHandStunTint>>())
            {
                var owner = visual.ValueRO.Value;
                float4 value = default;
                if (SystemAPI.HasComponent<BossEncounter>(owner))
                {
                    var boss = SystemAPI.GetComponent<BossEncounter>(owner);
                    if (boss.Cycle is not (BossCycle.Transition or BossCycle.Defeated))
                    {
                        if (SystemAPI.HasComponent<BossHand>(boss.LeftHand))
                            value.x = SystemAPI.GetComponent<BossHand>(boss.LeftHand).Phase == BossHandPhase.Staggered ? 1f : 0f;
                        if (SystemAPI.HasComponent<BossHand>(boss.RightHand))
                            value.y = SystemAPI.GetComponent<BossHand>(boss.RightHand).Phase == BossHandPhase.Staggered ? 1f : 0f;
                    }
                }
                if (!tint.ValueRO.Value.Equals(value)) tint.ValueRW.Value = value;
            }
        }
    }
}
