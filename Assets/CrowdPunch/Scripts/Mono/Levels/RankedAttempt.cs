using CrowdPunch.Components;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;

namespace CrowdPunch.Mono.Levels
{
    // One instance per platform session. Entry and restart tokens delimit the presentation feed.
    internal sealed class RankedAttempt
    {
        private readonly CampaignLeaderboards boards;
        private PlayerHealth player;
        private int board, maximum;
        private uint restart;
        private bool frozen;
        internal bool NewPunch { get; private set; }
        internal bool OutsideRange { get; private set; }
        internal int Maximum => maximum;

        internal RankedAttempt(CampaignLeaderboards boards) => this.boards = boards;

        internal void Begin(string id, uint token, PlayerHealth health)
        {
            board = LeaderboardCatalog.Number(id);
            restart = token;
            maximum = 0;
            player = health;
            frozen = NewPunch = OutsideRange = false;
        }

        internal void Cancel()
        {
            board = -1;
            player = null;
            NewPunch = OutsideRange = false;
        }

        internal void Observe(uint token, int count)
        {
            if (board > 0 && !frozen && token == restart && count > maximum) maximum = count;
        }

        internal void FreezeWave() => frozen = true;

        internal void Finish(uint token, bool won, LevelClearScore score = default)
        {
            if (board <= 0) return;
            int id = board;
            board = -1;
            if (token != restart || player != null && player.UsedDebugInvincibility) return;
            if (won)
            {
                if (!score.IsScored) return;
                var entry = LeaderboardCatalog.Level(id, score, maximum);
                OutsideRange = entry == null || !entry.Valid(id);
                if (!OutsideRange) boards.Submit(entry);
            }
            NewPunch = boards.Submit(LeaderboardCatalog.Punch(id, maximum, won));
        }
    }
}
