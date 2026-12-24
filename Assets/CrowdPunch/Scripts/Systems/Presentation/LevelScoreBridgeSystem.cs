using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using Unity.Entities;

namespace CrowdPunch.Systems.Presentation
{
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateBefore(typeof(GauntletCompletionSystem))]
    public partial class LevelScoreBridgeSystem : SystemBase
    {
        private readonly Dictionary<uint, int> defeatsByPunch = new();
        private readonly HashSet<uint> updatedPunches = new();
        private readonly List<uint> updateOrder = new();
        private uint restartSequence;

        protected override void OnCreate() => RequireForUpdate<LevelClearScore>();

        protected override void OnUpdate()
        {
            if (restartSequence != GameRestartRegistry.Sequence)
            {
                restartSequence = GameRestartRegistry.Sequence;
                defeatsByPunch.Clear();
            }

            var session = World == World.DefaultGameObjectInjectionWorld ? PlatformSession.Current : null;
            var achievements = session?.Achievements;
            EntityManager.CompleteDependencyBeforeRW<AchievementSignal>();
            if (SystemAPI.TryGetSingletonBuffer<AchievementSignal>(out var signals))
            {
                if (achievements != null)
                    foreach (var signal in signals) achievements.Observe(signal);
                signals.Clear();
            }
            var defeats = SystemAPI.GetSingletonBuffer<ScoredDefeat>();
            var score = SystemAPI.GetSingleton<LevelClearScore>();

            PlayerBridgeRegistry.TryGetBridge(out var bridge);
            if (bridge != null)
            {
                bridge.MinimalScoreHud = score.MinimalHud;
                bridge.LevelPoints = score.Points;
            }
            if (SystemAPI.TryGetSingletonBuffer<ShotScoreAward>(out var awards))
            {
                if (bridge != null)
                    foreach (var award in awards) bridge.ReceiveScoreAward(award.Position, award.Points);
                awards.Clear();
            }
            foreach (var defeat in defeats)
            {
                defeatsByPunch.TryGetValue(defeat.PunchSequence, out int count);
                defeatsByPunch[defeat.PunchSequence] = ++count;
                if (count >= 2 && updatedPunches.Add(defeat.PunchSequence))
                    updateOrder.Add(defeat.PunchSequence);
                if (bridge != null && !score.UsesObjectiveScoring)
                    bridge.ReceiveScoreAward(defeat.WorldPosition, LevelClearScore.PointsPerDefeat);
            }

            foreach (uint punch in updateOrder)
            {
                achievements?.Chain(defeatsByPunch[punch]);
                session?.Ranked?.Observe(restartSequence, defeatsByPunch[punch]);
                if (bridge != null) bridge.ReceivePunchChainScore(punch, defeatsByPunch[punch]);
            }

            updatedPunches.Clear();
            updateOrder.Clear();
            defeats.Clear();
        }
    }
}
