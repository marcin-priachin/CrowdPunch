#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using Steamworks;

namespace CrowdPunch.Mono.Platform
{
    // One instance per authenticated session. The caller serializes work across all boards.
    internal sealed class SteamLeaderboardStore : ILeaderboardTransport
    {
        private readonly CSteamID account;
        private readonly Dictionary<int, SteamLeaderboard_t> handles = new();
        private readonly CallResult<LeaderboardFindResult_t> find = CallResult<LeaderboardFindResult_t>.Create();
        private readonly CallResult<LeaderboardScoresDownloaded_t> read = CallResult<LeaderboardScoresDownloaded_t>.Create();
        private readonly CallResult<LeaderboardScoreUploaded_t> upload = CallResult<LeaderboardScoreUploaded_t>.Create();

        internal SteamLeaderboardStore(ulong id) => account = new CSteamID(id);
        public bool CurrentAccount => SteamUser.GetSteamID() == account;
        public bool Online => SteamUser.BLoggedOn();

        private void Resolve(int board, Action<SteamLeaderboard_t> ready, Action<BoardError> fail)
        {
            if (handles.TryGetValue(board, out var cached)) { ready(cached); return; }
            string name = LeaderboardCatalog.Name(board);
            var call = SteamUserStats.FindLeaderboard(name);
            if (call == SteamAPICall_t.Invalid) { fail(BoardError.Temporary); return; }
            find.Set(call, (result, io) =>
            {
                if (io || !CurrentAccount || !Online) { fail(BoardError.Temporary); return; }
                var handle = result.m_hSteamLeaderboard;
                if (result.m_bLeaderboardFound == 0 || SteamUserStats.GetLeaderboardName(handle) != name
                    || SteamUserStats.GetLeaderboardSortMethod(handle) != ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending
                    || SteamUserStats.GetLeaderboardDisplayType(handle) != ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric)
                {
                    fail(BoardError.Configuration);
                    return;
                }
                handles.Add(board, handle);
                ready(handle);
            });
        }

        public void Upload(RankedScore score, Action<BoardError, bool, int, int> done)
        {
            void Fail(BoardError e) => done(e, false, 0, 0);
            Resolve(score.Board, handle =>
            {
                var call = SteamUserStats.UploadLeaderboardScore(handle,
                    ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodKeepBest,
                    score.Key, score.Details, score.Details.Length);
                if (call == SteamAPICall_t.Invalid) { Fail(BoardError.Temporary); return; }
                upload.Set(call, (result, io) =>
                {
                    if (io || !CurrentAccount || result.m_bSuccess == 0 || result.m_hSteamLeaderboard != handle
                        || result.m_nScore != score.Key) { Fail(BoardError.Temporary); return; }
                    done(BoardError.None, result.m_bScoreChanged != 0, result.m_nGlobalRankPrevious, result.m_nGlobalRankNew);
                });
            }, Fail);
        }

        public void Read(int board, BoardView view, int page, Action<BoardError, BoardEntry[]> done)
        {
            void Fail(BoardError e) => done(e, null);
            Resolve(board, handle =>
            {
                var call = view switch
                {
                    BoardView.Personal => SteamUserStats.DownloadLeaderboardEntriesForUsers(handle, new[] { account }, 1),
                    BoardView.Friends => SteamUserStats.DownloadLeaderboardEntries(handle,
                        ELeaderboardDataRequest.k_ELeaderboardDataRequestFriends, 0, 0),
                    BoardView.Nearby => SteamUserStats.DownloadLeaderboardEntries(handle,
                        ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobalAroundUser, -5, 5),
                    _ => SteamUserStats.DownloadLeaderboardEntries(handle,
                        ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, page * 20 + 1, page * 20 + 20)
                };
                if (call == SteamAPICall_t.Invalid) { Fail(BoardError.Temporary); return; }
                read.Set(call, (result, io) =>
                {
                    if (io || !CurrentAccount || result.m_hSteamLeaderboard != handle) { Fail(BoardError.Temporary); return; }
                    var rows = new List<BoardEntry>();
                    for (int i = 0; i < result.m_cEntryCount; i++)
                    {
                        var details = new int[7];
                        if (!SteamUserStats.GetDownloadedLeaderboardEntry(result.m_hSteamLeaderboardEntries, i,
                            out var entry, details, details.Length)) { Fail(BoardError.Temporary); return; }
                        bool mine = entry.m_steamIDUser == account;
                        if (view == BoardView.Personal && !mine) { Fail(BoardError.Temporary); return; }
                        Array.Resize(ref details, entry.m_cDetails is >= 0 and <= 7 ? entry.m_cDetails : 0);
                        var score = new RankedScore(board, entry.m_nScore, details);
                        var name = SteamFriends.GetFriendPersonaName(entry.m_steamIDUser);
                        rows.Add(new BoardEntry(score, name, entry.m_nGlobalRank, mine));
                    }
                    rows.Sort((a, b) => a.Rank.CompareTo(b.Rank));
                    done(BoardError.None, rows.ToArray());
                });
            }, Fail);
        }

        public void Dispose()
        {
            find.Dispose();
            read.Dispose();
            upload.Dispose();
            handles.Clear();
        }
    }
}
#endif
