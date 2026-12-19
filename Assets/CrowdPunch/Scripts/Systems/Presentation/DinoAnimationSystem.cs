using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Deformations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
namespace CrowdPunch.Systems.Presentation
{
    [BurstCompile,UpdateInGroup(typeof(GamePresentationGroup)),UpdateAfter(typeof(EnemyAnimationSystem))]
    public partial struct DinoAnimationSystem : ISystem
    {
        [BurstCompile] public void OnUpdate(ref SystemState state)
        {
            state.Dependency=new Animate { Bosses=SystemAPI.GetComponentLookup<DinoBoss>(true),
                Tuning=SystemAPI.GetComponentLookup<DinoTuning>(true),
                Grounding=SystemAPI.GetComponentLookup<EnemyAnimationGrounding>(true),
                Equipment=SystemAPI.GetComponentLookup<DinoEquipmentGrounding>(true),
                Velocities=SystemAPI.GetComponentLookup<PhysicsVelocity>(true),
                Transforms=SystemAPI.GetComponentLookup<LocalTransform>(true),Delta=SystemAPI.Time.DeltaTime }.ScheduleParallel(state.Dependency);
        }
        [BurstCompile] private partial struct Animate : IJobEntity
        {
            [ReadOnly] public ComponentLookup<DinoBoss> Bosses;
            [ReadOnly] public ComponentLookup<DinoTuning> Tuning;
            [ReadOnly] public ComponentLookup<EnemyAnimationGrounding> Grounding;
            [ReadOnly] public ComponentLookup<DinoEquipmentGrounding> Equipment;
            [ReadOnly] public ComponentLookup<PhysicsVelocity> Velocities;
            [ReadOnly] public ComponentLookup<LocalTransform> Transforms;
            public float Delta;
            public void Execute(Entity entity,in EnemyAnimation animation,in BossAnimationAnchor anchor,ref EnemyAnimationPlayback playback,ref DynamicBuffer<SkinMatrix> skin)
            {
                if(!Bosses.HasComponent(animation.Owner) || !animation.Samples.IsCreated) return;
                var b=Bosses[animation.Owner]; var t=Tuning[animation.Owner]; ref var data=ref animation.Samples.Value;
                if(skin.Length!=data.BoneCount) return;
                int motion=b.Phase==DinoPhase.Warning?2:b.Phase==DinoPhase.Stagger?3:b.Phase==DinoPhase.Defeated?4:0;
                bool initialized=playback.Initialized!=0;
                if(playback.Initialized!=(byte)(motion+1)) { playback.Phase=0; playback.Initialized=(byte)(motion+1); }
                bool loop=motion<2;
                if(motion==2) playback.Phase=1-math.saturate(b.Remaining/math.max(.01f,t.WarningDuration));
                else if(motion==3) playback.Phase=1-math.saturate(b.Remaining/math.max(.01f,t.StaggerDuration));
                else playback.Phase=loop?math.frac(playback.Phase+Delta/math.max(.01f,data.Durations[motion]))
                    :math.saturate(playback.Phase+Delta/math.max(.01f,data.Durations[motion]));
                float blend=!initialized || animation.BlendResponse<=0?1:1-math.exp(-animation.BlendResponse*Delta);
                // Blend the raw rig pose before reapplying this frame's floor correction.
                Entity support = Equipment.TryGetComponent(entity, out var equipment) ? equipment.Body : entity;
                if (blend < 1f && Grounding.TryGetComponent(support, out var grounding))
                    EnemyAnimationGroundingSystem.Translate(ref skin, -grounding.Offset);
                // PILLAR-006: set the shield early and hold Block through the last part of the tell.
                float pose = motion == 2 ? BossPoseTiming.Brace(playback.Phase)
                    : motion == 3 ? BossPoseTiming.Recoil(playback.Phase) : playback.Phase;
                ChickenSkinPose.Sample(ref data,ref skin,motion,pose,loop,blend);
                if(motion<3 && animation.JogSamples.IsCreated && Velocities.HasComponent(animation.Owner) && Transforms.HasComponent(animation.Owner))
                {
                    // Physics owns movement. Compose directional jogs below the authored upper-body pose.
                    float3 local=math.rotate(math.inverse(Transforms[animation.Owner].Rotation),Velocities[animation.Owner].Linear);
                    float speed=math.length(local.xz);
                    // Fade the stride in as the body starts moving or presses against a pillar.
                    float fullStrideSpeed = math.max(1f, t.ChaseSpeeds.x * .5f);
                    playback.Movement=speed>.03f?local.xz/math.max(speed, fullStrideSpeed):float2.zero;
                    // The boss outruns the clip even in stage one. Reserve the top cadence for a full burst.
                    float peakSpeed = math.max(1f, math.cmax(t.ChaseSpeeds) * t.BurstMultiplier);
                    float cadenceLimit = animation.MaxLegAnimationSpeed * math.sqrt(math.saturate(speed / peakSpeed));
                    ChickenSkinPose.Jog(ref animation.JogSamples.Value,ref skin,ref playback,Delta,speed,cadenceLimit);
                }
                else { playback.Movement=0;playback.JogPhase=0; }
            }
        }
    }
}
