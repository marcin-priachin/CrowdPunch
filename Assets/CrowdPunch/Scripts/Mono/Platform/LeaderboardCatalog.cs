using System;
using System.Globalization;
using CrowdPunch.Components;

namespace CrowdPunch.Mono.Platform
{
    // Board numbers are stable V1 identifiers, independent of display order or translated titles.
    internal static class LeaderboardCatalog
    {
        internal const int Campaign = 0, Levels = 81, Biggest = 82, Count = 83;
        internal const int Radix = 10000, MaxPoints = 214747;
        internal static bool IsLevel(int board) => board >= 1 && board <= Levels;
        internal static string Name(int board) => board switch
        {
            Campaign => "CP_CAMPAIGN_V1",
            Biggest => "CP_BIGGEST_PUNCH_V1",
            >= 1 and <= Levels => "CP_LEVEL_" + board.ToString("D3", CultureInfo.InvariantCulture) + "_V1",
            _ => throw new ArgumentOutOfRangeException(nameof(board))
        };

        internal static int Number(string id) =>
            id != null && id.Length == 6 && id.StartsWith("cp-", StringComparison.Ordinal)
            && int.TryParse(id.Substring(3), NumberStyles.None, CultureInfo.InvariantCulture, out int n)
            && IsLevel(n) ? n : -1;

        // SCORE-001: only ordinary wave clears, with first-life eligibility owned by ECS.
        internal static bool ChainSource(int n) => n is
            1 or 2 or 3 or 5 or 8 or 9 or 11 or 14 or 15 or 16 or 18 or 21 or 23 or 25 or 27 or 28 or
            31 or 33 or 35 or 37 or 38 or 41 or 43 or 45 or 48 or 49 or 52 or 55 or 58 or 59 or 61 or
            63 or 65 or 67 or 68 or 71 or 73 or 78 or 79;

        internal static RankedScore Level(int board, in LevelClearScore score, int chain)
        {
            if (!IsLevel(board) || !score.IsScored || score.Defeats < 0 || score.Punches < 0
                || score.Punches >= Radix || chain < 0) return null;
            long points = score.UsesObjectiveScoring ? score.ObjectivePoints : (long)score.Defeats * LevelClearScore.PointsPerDefeat;
            if (points < 0 || points > MaxPoints) return null;
            int key = checked((int)(points * Radix + Radix - 1 - score.Punches));
            return new RankedScore(board, key, new[] { 1, board, (int)points, score.Punches, score.Defeats, chain, 1 });
        }

        internal static RankedScore Punch(int board, int chain, bool won) =>
            ChainSource(board) && chain >= 2 && chain <= MaxPoints / LevelClearScore.PointsPerDefeat
                ? new RankedScore(Biggest, chain, new[] { 1, board, won ? 1 : 0, 1 }) : null;

        internal static RankedScore Total(RankedScore[] confirmed, RankedScore[] pending = null)
        {
            int[] d = { 1, 0, 0, 0, 0, 1 };
            long points = 0;
            for (int i = 1; i <= Levels; i++)
            {
                var best = confirmed[i];
                if (pending?[i] != null && (best == null || pending[i].Key > best.Key)) best = pending[i];
                if (best == null) continue;
                d[1]++;
                d[2 + (i - 1) / 32] |= 1 << ((i - 1) % 32);
                points += best.Key / Radix;
            }
            return d[1] == 0 ? null : new RankedScore(Campaign, checked((int)points), d);
        }
    }

    [Serializable]
    internal sealed class RankedScore
    {
        public int Board, Key;
        public int[] Details;
        internal RankedScore(int board, int key, int[] details) => (Board, Key, Details) = (board, key, details);
        internal int Points => Key / LeaderboardCatalog.Radix;
        internal int Punches => LeaderboardCatalog.Radix - 1 - Key % LeaderboardCatalog.Radix;

        internal bool Valid(int board)
        {
            var d = Details;
            if (board != Board || Key < 0 || d == null || d.Length < 4 || d[0] != 1 || d[d.Length - 1] != 1) return false;
            if (LeaderboardCatalog.IsLevel(board))
                return d.Length == 7 && d[1] == board && Points <= LeaderboardCatalog.MaxPoints
                    && d[2] == Points && d[3] == Punches && d[4] >= 0 && d[5] >= 0 && d[5] <= d[4];
            if (board == LeaderboardCatalog.Biggest)
                return d.Length == 4 && d[2] is 0 or 1 && LeaderboardCatalog.Punch(d[1], Key, d[2] == 1) != null;
            if (board != LeaderboardCatalog.Campaign || d.Length != 6 || d[1] < 1 || (d[4] & ~0x1ffff) != 0) return false;
            int count = 0;
            for (int i = 0; i < LeaderboardCatalog.Levels; i++)
                if ((d[2 + i / 32] & (1 << (i % 32))) != 0) count++;
            return d[1] == count && Key <= count * LeaderboardCatalog.MaxPoints;
        }
    }
}
