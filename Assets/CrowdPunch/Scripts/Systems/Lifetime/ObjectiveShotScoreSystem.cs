using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Lifetime
{
    // Resolve each punch before the result is captured, including delayed progress and KOs.
    [UpdateInGroup(typeof(GamePostPhysicsGroup), OrderLast = true)]
    [UpdateAfter(typeof(EnemyWaveDefeatCountSystem))]
    public partial class ObjectiveShotScoreSystem : SystemBase
    {
        private struct Shot
        {
            public bool Qualified;
            public int UnpaidDefeats;
            public double PendingPoints;
            public float3 Position;
        }

        private readonly Dictionary<uint, Shot> shots = new();
        private readonly HashSet<uint> changed = new();
        private double exactPoints;
        private uint restart;

        protected override void OnCreate() => RequireForUpdate<LevelClearScore>();

        protected override void OnUpdate()
        {
            if (restart != GameRestartRegistry.Sequence)
            {
                shots.Clear();
                exactPoints = 0;
                restart = GameRestartRegistry.Sequence;
            }
            var score = SystemAPI.GetSingletonRW<LevelClearScore>();
            if (!score.ValueRO.UsesObjectiveScoring) return;
            foreach (var events in SystemAPI.Query<DynamicBuffer<ObjectiveScoreHit>>())
            {
                foreach (var hit in events)
                {
                    shots.TryGetValue(hit.PunchSequence, out var shot);
                    if (hit.Points > 0)
                    {
                        shot.Qualified = true;
                        shot.PendingPoints += hit.Points;
                        shot.Position = hit.Position;
                    }
                    else shot.UnpaidDefeats++;
                    shots[hit.PunchSequence] = shot;
                    changed.Add(hit.PunchSequence);
                }
                events.Clear();
            }
            var awards = SystemAPI.GetSingletonBuffer<ShotScoreAward>();
            foreach (uint punch in changed)
            {
                var shot = shots[punch];
                if (!shot.Qualified) continue;
                exactPoints += shot.PendingPoints + shot.UnpaidDefeats * LevelClearScore.PointsPerDefeat;
                int total = (int)math.round(exactPoints);
                int added = total - score.ValueRO.ObjectivePoints;
                if (added > 0) awards.Add(new ShotScoreAward { Points = added, Position = shot.Position });
                score.ValueRW.ObjectivePoints = total;
                shot.PendingPoints = 0;
                shot.UnpaidDefeats = 0;
                shots[punch] = shot;
            }
            changed.Clear();
        }
    }
}
