using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Mono.Player;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Rendering;
using Unity.Transforms;
namespace CrowdPunch.Systems.Presentation
{
    [UpdateInGroup(typeof(GamePresentationGroup))]
    public partial struct DinoPresentationSystem : ISystem
    {
        private bool wasDashing;

        public void OnUpdate(ref SystemState state)
        {
            PublishDash(ref state);
            TintPillars(ref state);
        }

        private void PublishDash(ref SystemState state)
        {
            if (!PlayerBridgeRegistry.TryGetBridge(out var bridge))
            {
                wasDashing = false;
                return;
            }

            if (!FeedbackTimeController.IsSuspended && SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var floor))
            {
                foreach (var (boss, tuning, pose, velocity) in
                         SystemAPI.Query<RefRO<DinoBoss>, RefRO<DinoTuning>, RefRO<LocalTransform>, RefRO<PhysicsVelocity>>())
                {
                    if (boss.ValueRO.Phase != DinoPhase.Burst) continue;
                    float3 ground = pose.ValueRO.Position;
                    ground.y = floor.SurfaceHeight;
                    float3 direction = new float3(velocity.ValueRO.Linear.x, 0f, velocity.ValueRO.Linear.z);
                    bridge.ReceiveDinoDash(ground, math.normalizesafe(direction, boss.ValueRO.Direction), tuning.ValueRO.BodyRadius);
                    wasDashing = true;
                    return;
                }
            }
            if (wasDashing) bridge.ReceiveDinoDash(default, default, 0f);
            wasDashing = false;
        }

        private void TintPillars(ref SystemState state)
        {
            float now=(float)SystemAPI.Time.ElapsedTime;
            foreach(var (owner,color) in SystemAPI.Query<RefRO<PillarVisualOwner>,RefRW<URPMaterialPropertyBaseColor>>())
            {
                if(!SystemAPI.HasComponent<FallingPillar>(owner.ValueRO.Value)) continue;
                var p=SystemAPI.GetComponent<FallingPillar>(owner.ValueRO.Value);
                float flash=math.saturate(1-(now-(float)p.LastEvent)*3);
                float3 tint=p.Phase==PillarPhase.Falling?math.lerp(new float3(1,.65f,.25f),new float3(1.8f,1.6f,1),flash):
                    math.lerp(new float3(.7f,.8f,.85f),new float3(.4f,1.5f,1.3f),flash);
                color.ValueRW.Value=new float4(tint,1);
            }
        }
    }
}
