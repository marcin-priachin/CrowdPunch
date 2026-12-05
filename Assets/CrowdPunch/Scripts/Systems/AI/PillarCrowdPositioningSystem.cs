using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Initialization;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
namespace CrowdPunch.Systems.AI
{
    [BurstCompile,UpdateInGroup(typeof(GamePrePhysicsGroup)),UpdateAfter(typeof(EnemyChaseSystem))]
    [UpdateBefore(typeof(EnemyNavigationSystem))]
    public partial struct PillarCrowdPositioningSystem : ISystem
    {
        [BurstCompile] public void OnUpdate(ref SystemState state)
        {
            foreach(var (member,pose,launch,movement,desired,intent) in SystemAPI.Query<RefRW<PillarCrowdMember>,RefRO<LocalTransform>,RefRO<EnemyLaunchState>,
                RefRO<EnemyMovementSettings>,RefRW<DesiredMovement>,RefRW<NavigationIntent>>().WithNone<RespawnRequest>())
            {
                ref var local = ref member.ValueRW;
                if (launch.ValueRO.Phase != EnemyLaunchPhase.Active)
                {
                    local.DetourSide = 0;
                    local.ReturningToRadius = false;
                    continue;
                }
                if(!SystemAPI.HasComponent<FallingPillar>(local.Pillar)) continue;
                var pillar=SystemAPI.GetComponent<FallingPillar>(local.Pillar);
                if(!SystemAPI.HasComponent<DinoBoss>(pillar.Boss)) continue;
                var boss=SystemAPI.GetComponent<DinoBoss>(pillar.Boss); var tuning=SystemAPI.GetComponent<DinoTuning>(pillar.Boss);
                if(!PillarCrowdPlacement.Needed(pillar,boss,tuning)) continue;
                var pt=SystemAPI.GetComponent<PillarTuning>(local.Pillar);
                var previous=intent.ValueRO;
                float distanceSq = math.distancesq(pose.ValueRO.Position.xz, pt.InitialPosition.xz);
                float returnRadius = tuning.PillarCrowdRadius * .9f;
                local.ReturningToRadius = distanceSq > math.square(tuning.PillarCrowdRadius)
                    || local.ReturningToRadius && distanceSq > math.square(returnRadius + .15f);
                if (previous.Mode == NavigationMode.Hold && !local.ReturningToRadius)
                    continue;

                float3 target=Destination(pt,tuning,pose.ValueRO.Position,previous.Destination,
                    pillar.Phase==PillarPhase.Upright,ref local);
                bool redirected=local.ReturningToRadius || math.distancesq(target.xz,previous.Destination.xz)>.0001f;
                if(!redirected) continue; // Normal chase, speed, separation and contact wind-up stay authoritative.
                float3 offset=target-pose.ValueRO.Position; offset.y=0;
                previous.Destination=target;
                if(local.ReturningToRadius) { previous.Speed=movement.ValueRO.MoveSpeed; previous.ArrivalDistance=.1f; }
                // A detour/return uses navigation rather than a committed straight dash through the shaft or boundary.
                previous.Mode=NavigationMode.Travel;
                intent.ValueRW=previous;
                desired.ValueRW=new DesiredMovement { Direction=math.normalizesafe(math.normalizesafe(offset)+previous.Separation),
                    Speed=math.lengthsq(offset)>math.square(previous.ArrivalDistance)?previous.Speed:0 };
            }
        }
        internal static float3 Destination(in PillarTuning pillar,in DinoTuning boss,float3 position,float3 desired,
            bool solid,ref PillarCrowdMember member)
        {
            float radius=boss.PillarCrowdRadius;
            float3 target=desired; target.y=position.y;
            float2 offset=target.xz-pillar.InitialPosition.xz;
            target.xz=pillar.InitialPosition.xz+math.normalizesafe(offset)*math.min(radius,math.length(offset));
            float2 current=position.xz-pillar.InitialPosition.xz,goal=target.xz-pillar.InitialPosition.xz;
            if (member.ReturningToRadius)
            {
                member.DetourSide = 0;
                return new float3(pillar.InitialPosition.x+math.normalizesafe(current).x*radius*.9f,position.y,
                    pillar.InitialPosition.z+math.normalizesafe(current).y*radius*.9f);
            }
            if (!solid)
            {
                member.DetourSide = 0;
                return target;
            }
            float clearance=math.min(radius,pillar.Width*.71f+.8f);
            if(math.lengthsq(goal)<clearance*clearance)
            { goal=math.normalizesafe(goal,math.normalizesafe(current,new float2(1,0)))*clearance; target.xz=pillar.InitialPosition.xz+goal; }
            float angle=math.atan2(current.x*goal.y-current.y*goal.x,math.dot(current,goal));
            float2 delta=goal-current;
            float fraction=math.saturate(-math.dot(current,delta)/math.max(.0001f,math.lengthsq(delta)));
            bool detouring = member.DetourSide != 0;
            float routeClearance = detouring ? clearance + .15f : clearance;
            float minimumAngle = math.radians(detouring ? 20f : 35f);
            if (math.lengthsq(current+delta*fraction) < math.square(routeClearance) && math.abs(angle) > minimumAngle)
            {
                // Keep going around the same side when the goal crosses behind the shaft.
                if (!detouring) member.DetourSide = (sbyte)(angle < 0f ? -1 : 1);
                float turn = member.DetourSide * math.min(math.abs(angle), math.radians(30f));
                var dir=math.normalizesafe(current,new float2(1,0));
                float detourRadius=math.min(radius,math.max(clearance+.25f,math.length(current)));
                target.xz=pillar.InitialPosition.xz+new float2(dir.x*math.cos(turn)-dir.y*math.sin(turn),dir.x*math.sin(turn)+dir.y*math.cos(turn))*detourRadius;
            }
            else member.DetourSide = 0;
            return target;
        }
    }
}
