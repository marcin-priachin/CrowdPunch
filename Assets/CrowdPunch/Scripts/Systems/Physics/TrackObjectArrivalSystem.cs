using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Burst;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup), OrderFirst = true)]
    public partial struct TrackObjectArrivalSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var paths = SystemAPI.GetBufferLookup<TrackPathPoint>(true);
            foreach (var (track, motion, pose, velocity, wall, entity) in
                SystemAPI.Query<RefRO<TrackObject>, RefRW<TrackObjectState>, RefRW<LocalTransform>, RefRW<PhysicsVelocity>, RefRW<Barricade>>().WithEntityAccess())
            {
                if (SystemAPI.HasComponent<FinaleAnchor>(entity)) {
                    var anchor = SystemAPI.GetComponent<FinaleAnchor>(entity);
                    if (anchor.Spent != 0 || SystemAPI.GetComponent<FinaleBoss>(anchor.Boss).Phase != FinalePhase.Flying) continue;
                }
                // Kinematic integration owns the slide. Remove only floating-point drift from its rail.
                motion.ValueRW.Distance = motion.ValueRO.NextDistance;
                paths.TryGetBuffer(entity, out var path);
                pose.ValueRW.Position = TrackPathGeometry.Position(track.ValueRO, path, motion.ValueRO.Distance);
                int steps = track.ValueRO.RequiredNetHits;
                if (steps > 0 && track.ValueRO.Length > 0 && state.EntityManager.HasBuffer<TrackStepCredit>(entity))
                {
                    var credits = state.EntityManager.GetBuffer<TrackStepCredit>(entity);
                    while (motion.ValueRO.HighestReachedStep < steps)
                    {
                        int index = motion.ValueRO.HighestReachedStep;
                        if (motion.ValueRO.Distance < track.ValueRO.Length * (index + 1) / steps) break;
                        motion.ValueRW.HighestReachedStep++;
                        if (index < credits.Length)
                            Combat.ObjectiveScoreCredit.Record(state.EntityManager, entity, credits[index].PunchSequence,
                                Combat.ObjectiveScoreCredit.RailStep, pose.ValueRO.Position);
                    }
                }
                velocity.ValueRW = default;
                if (motion.ValueRO.Moving == 0 || motion.ValueRO.Elapsed < track.ValueRO.SlideDuration
                    || math.abs(motion.ValueRO.Distance - track.ValueRO.Length * motion.ValueRO.TargetStep / track.ValueRO.RequiredNetHits) > .00001f) continue;
                motion.ValueRW.Moving = 0;
                if (motion.ValueRO.TargetStep != track.ValueRO.RequiredNetHits) continue;
                motion.ValueRW.Locked = 1;
                // Reuse the objective completion/replenishment flag, but keep the solid collider intact.
                wall.ValueRW.HitsRemaining = 0;
                Combat.FinaleHitResolution.CompleteAnchor(state.EntityManager, entity);
            }
        }
    }
}
