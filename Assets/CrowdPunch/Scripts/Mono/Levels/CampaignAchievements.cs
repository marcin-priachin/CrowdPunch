using System;
using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using Unity.Entities;

namespace CrowdPunch.Mono.Levels
{
    // ACH-001. Clear milestones follow saved progress. All feats belong to one playable attempt.
    internal sealed class CampaignAchievements
    {
        private readonly Action<CampaignAchievement> award;
        private readonly Dictionary<uint, int> explosions = new();
        private readonly Dictionary<(uint punch, Entity emitter, uint life), int> sweepKills = new();
        private string level;
        private int downings;
        private bool reversed;
        private PlayerHealth player;
        internal int Earned { get; private set; }

        internal CampaignAchievements(Action<CampaignAchievement> award) => this.award = award;

        private void Grant(CampaignAchievement id)
        {
            int bit = 1 << (int)id;
            if ((Earned & bit) != 0) return;
            Earned |= bit;
            award?.Invoke(id);
        }

        internal void Restore(CampaignCatalog catalog, CampaignProgress progress)
        {
            for (int i = 0; i < catalog.Count; i++)
            {
                string id = catalog.Get(i).id;
                if (progress.IsComplete(id) && (id != "cp-081" || progress.NextUnfinished(catalog) == catalog.Count))
                    Milestone(id);
            }
        }

        private void Milestone(string id)
        {
            Grant(CampaignAchievement.FirstImpressions);
            switch (id)
            {
                case "cp-010": case "cp-050": Grant(CampaignAchievement.TheBiggerTheyAre); break;
                case "cp-020": case "cp-060": Grant(CampaignAchievement.StopDropAndRoll); break;
                case "cp-030": case "cp-070": Grant(CampaignAchievement.SpellBroken); break;
                case "cp-040": case "cp-080": Grant(CampaignAchievement.KnockKnock); break;
                case "cp-081": Grant(CampaignAchievement.BringDownTheSky); break;
            }
        }

        internal void Begin(string id, PlayerHealth health)
        {
            level = id;
            player = health;
            reversed = false;
            downings = 0;
            explosions.Clear();
            sweepKills.Clear();
        }

        internal void End()
        {
            if (level != null) Begin(null, null);
        }
        private bool Eligible => level != null && (player == null || !player.UsedDebugInvincibility);

        internal void Chain(int count)
        {
            if (!Eligible) return;
            if (count >= 3) Grant(CampaignAchievement.ThreeForOne);
            if (count >= 10) Grant(CampaignAchievement.CrowdControl);
            if (count >= 25) Grant(CampaignAchievement.WholesaleViolence);
        }

        internal void Observe(in AchievementSignal signal)
        {
            if (!Eligible) return;
            switch (signal.Event)
            {
                case AchievementEvent.Unlock:
                    Grant(signal.Award);
                    break;
                case AchievementEvent.CargoReversed:
                    reversed = true;
                    break;
                case AchievementEvent.WraithDowning:
                    downings++;
                    break;
                case AchievementEvent.Explosion when signal.Punch != 0:
                    explosions.TryGetValue(signal.Punch, out int blasts);
                    explosions[signal.Punch] = ++blasts;
                    if (blasts == 3) Grant(CampaignAchievement.ChainReaction);
                    break;
                case AchievementEvent.SporellaKnockout when signal.Punch != 0:
                    var key = (signal.Punch, signal.Emitter, signal.Lifetime);
                    sweepKills.TryGetValue(key, out int kills);
                    sweepKills[key] = ++kills;
                    if (kills == 3) Grant(CampaignAchievement.FriendlyFire);
                    break;
            }
        }

        internal void Clear(GauntletCompletionKind kind, in LevelClearScore score)
        {
            CommitClear(kind, score, true);
            End();
        }

        internal void CommitClear(GauntletCompletionKind kind, in LevelClearScore score, bool campaignComplete)
        {
            if (Eligible && (level != "cp-081" || campaignComplete))
            {
                Milestone(level);
                // TRACK-006 excludes the straight introduction. LOOP-008 defines the eight large arenas.
                if (!reversed && level is "cp-019" or "cp-026" or "cp-032" or "cp-039" or "cp-046" or "cp-054" or "cp-069")
                    Grant(CampaignAchievement.SpecialDelivery);
                if (kind == GauntletCompletionKind.Gauntlet && score.IsScored && score.Punches > 0
                    && score.Defeats >= 2L * score.Punches)
                    Grant(CampaignAchievement.EconomyOfMotion);
                if (player != null && !player.TookDamage && level is "cp-008" or "cp-018" or "cp-028" or "cp-038"
                    or "cp-048" or "cp-058" or "cp-068" or "cp-078")
                    Grant(CampaignAchievement.Untouchable);
                if (level == "cp-081" && downings is >= 1 and <= 4)
                    Grant(CampaignAchievement.Grounded);
            }
        }
    }
}
