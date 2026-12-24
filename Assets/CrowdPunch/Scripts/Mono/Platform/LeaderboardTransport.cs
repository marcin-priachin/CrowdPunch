using System;

namespace CrowdPunch.Mono.Platform
{
    internal enum BoardView { Global, Nearby, Friends, Personal }
    internal enum BoardError { None, Temporary, Configuration }

    internal sealed class BoardEntry
    {
        internal readonly RankedScore Score;
        internal readonly string Name;
        internal readonly int Rank;
        internal readonly bool Mine;
        internal BoardEntry(RankedScore score, string name, int rank, bool mine) =>
            (Score, Name, Rank, Mine) = (score, name, rank, mine);
    }

    internal interface ILeaderboardTransport : IDisposable
    {
        bool CurrentAccount { get; }
        bool Online { get; }
        void Read(int board, BoardView view, int page, Action<BoardError, BoardEntry[]> done);
        void Upload(RankedScore score, Action<BoardError, bool, int, int> done);
    }

    // Session-local, including the mock's own records. No synthetic scores reach Steam.
    internal sealed class MockLeaderboardTransport : ILeaderboardTransport
    {
        private readonly RankedScore[] rows = new RankedScore[LeaderboardCatalog.Count];
        public bool CurrentAccount { get; set; } = true;
        public bool Online { get; set; } = true;

        public void Read(int board, BoardView view, int page, Action<BoardError, BoardEntry[]> done)
        {
            var score = rows[board];
            done(BoardError.None, score == null || page != 0 ? Array.Empty<BoardEntry>()
                : new[] { new BoardEntry(score, "Mock Steam", 1, true) });
        }

        public void Upload(RankedScore score, Action<BoardError, bool, int, int> done)
        {
            var old = rows[score.Board];
            bool change = old == null || score.Key > old.Key;
            if (change) rows[score.Board] = score;
            done(BoardError.None, change, old == null ? 0 : 1, 1);
        }

        public void Dispose() { }
    }
}
