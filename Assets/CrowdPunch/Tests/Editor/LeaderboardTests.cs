using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static CrowdPunch.Mono.Platform.LeaderboardCatalog;
using Object = UnityEngine.Object;

namespace CrowdPunch.Tests.Editor
{
    public sealed class LeaderboardTests
    {
        private string directory;
        private CampaignCatalog catalog;
        private static LevelClearScore Wave(int defeats, int punches) =>
            new() { IsScored = true, Defeats = defeats, Punches = punches };

        [SetUp]
        public void SetUp()
        {
            directory = Path.GetFullPath("Temp/LeaderboardTests/" + Guid.NewGuid());
            catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CrowdPunch.Editor.CampaignBuildRegistration.CatalogPath);
        }

        [TearDown]
        public void TearDown()
        {
            if (!Directory.Exists(directory)) return;
            foreach (var file in Directory.GetFiles(directory)) File.Delete(file);
            Directory.Delete(directory);
        }

        [Test]
        public void Score001_All83BoardsRoundTripAndOnlyOrdinaryWavesQualify()
        {
            Assert.That(catalog.Count, Is.EqualTo(Levels));
            Assert.That(catalog.chapterNames.Length, Is.EqualTo(9));
            var names = new HashSet<string>();
            var store = new MockLeaderboardTransport();
            var outbox = new LeaderboardOutbox(1, null);
            long now = 0;
            using var boards = new CampaignLeaderboards(store, outbox, () => now);
            for (int i = 1; i <= Levels; i++)
            {
                var stage = catalog.Get(i - 1);
                Assert.That(Number(stage.id), Is.EqualTo(i));
                Assert.That(ChainSource(i), Is.EqualTo(stage.objective == "Clear the waves"), stage.id);
                Assert.That(Name(i), Is.EqualTo($"CP_LEVEL_{i:D3}_V1"));
                Assert.That(boards.Submit(Level(i, Wave(30, 5), 10)), Is.True);
            }
            Assert.That(boards.Submit(Punch(8, 24, true)), Is.True);
            for (int i = 0; i < 250; i++) { now += 61; boards.Pump(i); }
            for (int i = 0; i < Count; i++)
            {
                Assert.That(names.Add(Name(i)), Is.True);
                Assert.That(boards.Pending(i), Is.False);
                Assert.That(boards.Best(i)?.Valid(i), Is.True, Name(i));
                store.Read(i, BoardView.Global, 0, (_, rows) =>
                    Assert.That(rows.Single().Score.Key, Is.EqualTo(boards.Best(i).Key)));
            }
            Assert.That(names.Count, Is.EqualTo(83));
            Assert.That(boards.Best(Campaign).Key, Is.EqualTo(243000));
            Assert.That(boards.Best(Campaign).Details[1], Is.EqualTo(81));
            Assert.That(Enumerable.Range(1, Levels).Count(ChainSource), Is.EqualTo(39));
            Assert.That(Number("cp-082"), Is.EqualTo(-1));
            Assert.That(Number("cp-1"), Is.EqualTo(-1));
        }

        [Test]
        public void Score001_PackingPreservesComparisonAndRejectsOverflow()
        {
            var random = new System.Random(5756220);
            LevelClearScore Shot(int points, int punches) => new()
                { IsScored = true, UsesObjectiveScoring = true, ObjectivePoints = points, Punches = punches };
            for (int i = 0; i < 1000; i++)
            {
                int points = random.Next(MaxPoints);
                var a = Shot(points, random.Next(Radix));
                var b = Shot(points + i % 2, random.Next(Radix));
                Assert.That(Level(4, a, 0).Key > Level(4, b, 0).Key, Is.EqualTo(a.IsBetterThan(b)));
            }
            Assert.That(Level(1, Shot(MaxPoints, 0), 0).Key, Is.EqualTo(2147479999));
            Assert.That(Level(1, Shot(0, 9999), 0).Key, Is.Zero);
            Assert.That(Level(1, Shot(MaxPoints + 1, 0), 0), Is.Null);
            Assert.That(Level(1, Wave(int.MaxValue, 2), 0), Is.Null);
            Assert.That(Level(1, Wave(50, 10000), 0), Is.Null);
            Assert.That(Level(1, Wave(50, -1), 0), Is.Null);
            Assert.That(new RankedScore(2, 1, new[] { 1 }).Valid(2), Is.False);
        }

        [Test]
        public void Loop007_OldLocalBestDoesNotBlockOrSeedFirstRankedReplay()
        {
            var progress = new CampaignProgress(Path.Combine(directory, "campaign.json"));
            Assert.That(progress.Complete("cp-008", Wave(50, 5)), Is.True);
            var records = new LeaderboardOutbox(1, directory);
            using var boards = new CampaignLeaderboards(new MockLeaderboardTransport(), records);
            Assert.That(boards.Projected, Is.Null);
            var attempt = new RankedAttempt(boards);
            attempt.Begin("cp-008", 1, null);
            foreach (int n in new[] { 3, 7, 10, 4 }) attempt.Observe(1, n);
            attempt.FreezeWave();
            attempt.Observe(1, 18);
            attempt.Finish(1, true, Wave(40, 8));
            attempt.Finish(1, true, Wave(45, 5));
            Assert.That(records.Pending[8].Points, Is.EqualTo(4000));
            Assert.That(progress.GetBestClear("cp-008").Points, Is.EqualTo(5000));
            Assert.That(records.Pending[Biggest].Key, Is.EqualTo(10));
            boards.Pump(0);
            boards.Pump(1);
            boards.Pump(2);
            boards.Pump(3);
            Assert.That(records.Confirmed[Campaign].Key, Is.EqualTo(4000));
            attempt.Begin("cp-008", 2, null);
            attempt.Observe(1, 100);
            attempt.Finish(2, true, Wave(40, 6));
            boards.Pump(4);
            Assert.That(records.Confirmed[8].Punches, Is.EqualTo(6));
            Assert.That(records.Pending[Campaign], Is.Null);
            attempt.Begin("cp-008", 3, null);
            attempt.Observe(3, 12);
            attempt.Finish(3, false);
            Assert.That(records.Pending[Biggest].Key, Is.EqualTo(12));
            Assert.That(records.Pending[8], Is.Null);
            Assert.That(boards.Projected.Key, Is.EqualTo(4000));
        }

        [Test]
        public void Ach001_DebugAbandonmentAndRestartCannotLeakRecords()
        {
            var root = new GameObject("Test player");
            try
            {
                var player = root.AddComponent<PlayerHealth>();
                var records = new LeaderboardOutbox(1, null);
                using var boards = new CampaignLeaderboards(new MockLeaderboardTransport(), records);
                var attempt = new RankedAttempt(boards);
                attempt.Begin("cp-018", 1, player);
                player.DebugInvincible = true;
                player.DebugInvincible = false;
                attempt.Observe(1, 30);
                attempt.Finish(1, true, Wave(40, 2));
                attempt.Begin("cp-018", 2, null);
                attempt.Observe(2, 15);
                attempt.Cancel();
                attempt.Finish(2, true, Wave(20, 2));
                attempt.Begin("cp-018", 3, null);
                attempt.Finish(4, true, Wave(40, 4));
                attempt.Begin("cp-024", 5, null);
                attempt.Observe(5, 25);
                attempt.Finish(5, false);
                Assert.That(records.Pending.All(x => x == null), Is.True);
            }
            finally { Object.DestroyImmediate(root); }
        }

        [Test]
        public void PendingScoresAndRateLimitSurviveRestartAndRemainAccountBound()
        {
            var records = new LeaderboardOutbox(1, directory);
            var old = Level(8, Wave(20, 10), 0);
            records.Offer(old);
            for (int i = 0; i < 10; i++) records.Dispatched(100 + i);
            var restored = new LeaderboardOutbox(1, directory);
            Assert.That(restored.CanUpload(699), Is.False);
            Assert.That(restored.CanUpload(700), Is.True);
            Assert.That(restored.Pending[8].Punches, Is.EqualTo(10));
            Assert.That(new LeaderboardOutbox(2, directory).Pending[8], Is.Null);
            restored.Offer(Level(8, Wave(20, 9), 0));
            restored.Confirm(old);
            Assert.That(restored.Pending[8].Punches, Is.EqualTo(9));
        }

        [Test]
        public void OfflineReconnectAndAnotherDeviceKeepTheHigherContribution()
        {
            var remote = new MockLeaderboardTransport();
            remote.Upload(Level(1, Wave(16, 5), 0), (_, _, _, _) => { });
            remote.Upload(Level(2, Wave(20, 5), 0), (_, _, _, _) => { });
            remote.Online = false;
            var records = new LeaderboardOutbox(3, null);
            using var boards = new CampaignLeaderboards(remote, records);
            boards.Submit(Level(1, Wave(4, 2), 0));
            boards.Pump(1);
            Assert.That(boards.Pending(1), Is.True);
            remote.Online = true;
            for (int i = 2; i < 20; i++) boards.Pump(i);
            Assert.That(boards.Best(1).Points, Is.EqualTo(1600));
            Assert.That(boards.Best(Campaign).Key, Is.EqualTo(3600));
            remote.CurrentAccount = false;
            boards.Pump(21);
            Assert.That(boards.Submit(Level(3, Wave(10, 3), 0)), Is.False);
            Assert.That(boards.Page(1, BoardView.Global), Is.Null);
        }

        [Test]
        public void Loop007_AHigherPartialSumWaitsForContributionsOnAnotherDevice()
        {
            var other = new LeaderboardOutbox(1, null);
            var remote = new MockLeaderboardTransport();
            other.Confirm(Level(2, Wave(1, 1), 0));
            remote.Upload(other.Confirmed[2], (_, _, _, _) => { });
            remote.Upload(Total(other.Confirmed), (_, _, _, _) => { });
            var local = new LeaderboardOutbox(1, null);
            using var boards = new CampaignLeaderboards(remote, local);
            boards.Submit(Level(1, Wave(20, 1), 0));
            boards.Pump(0);
            boards.Pump(1);
            Assert.That(boards.Pending(Campaign), Is.False);
            Assert.That(boards.Best(Campaign).Key, Is.EqualTo(100));
            boards.Page(2, BoardView.Personal);
            boards.Pump(2);
            boards.Pump(3);
            Assert.That(boards.Best(Campaign).Key, Is.EqualTo(2100));
        }

        [Test]
        public void Loop007_ReadOnlyPreflightPreservesBacklogAndStillReadsSteam()
        {
            var records = new LeaderboardOutbox(1, null);
            records.Offer(Level(8, Wave(30, 8), 0));
            var steam = new MockLeaderboardTransport();
            steam.Upload(Level(1, Wave(10, 4), 0), (_, _, _, _) => { });
            using var boards = new CampaignLeaderboards(steam, records);
            boards.PauseUploads();
            for (int i = 0; i < 10; i++) boards.Pump(i);
            Assert.That(boards.Pending(8), Is.True);
            Assert.That(boards.Best(1).Points, Is.EqualTo(1000));
            Assert.That(boards.Best(Campaign), Is.Null);
            steam.Read(8, BoardView.Global, 0, (_, rows) => Assert.That(rows, Is.Empty));
        }

        private sealed class DelayedSteam : ILeaderboardTransport
        {
            public bool Online => true;
            public bool CurrentAccount { get; set; } = true;
            internal int Calls;
            internal Action<BoardError, bool, int, int> Reply;
            public void Read(int board, BoardView view, int page, Action<BoardError, BoardEntry[]> done)
                => done(BoardError.None, Array.Empty<BoardEntry>());
            public void Upload(RankedScore score, Action<BoardError, bool, int, int> done)
            {
                Calls++;
                Reply = done;
            }
            public void Dispose() { }
        }

        [Test]
        public void Loop007_TimeoutCannotOverwriteNewerScoreOrAcknowledgeAnotherAccount()
        {
            var steam = new DelayedSteam();
            var records = new LeaderboardOutbox(3, null);
            using var boards = new CampaignLeaderboards(steam, records);
            boards.Submit(Level(8, Wave(20, 6), 0));
            boards.Pump(0);
            boards.Pump(1);
            boards.Submit(Level(8, Wave(20, 5), 0));
            boards.Pump(45);
            Assert.That(steam.Calls, Is.EqualTo(1));
            steam.Reply(BoardError.None, true, 10, 5);
            Assert.That(records.Pending[8].Punches, Is.EqualTo(5));
            boards.Pump(46);
            Assert.That(steam.Calls, Is.EqualTo(2));
            steam.CurrentAccount = false;
            steam.Reply(BoardError.None, true, 5, 4);
            Assert.That(records.Confirmed[8].Punches, Is.EqualTo(6));
            Assert.That(records.Pending[8].Punches, Is.EqualTo(5));
            Assert.That(boards.Best(8), Is.Null);
        }

        [Test]
        public void Loop007_PanelBuildsAndRespectsLockedLevels()
        {
            var root = new GameObject("Leaderboard", typeof(RectTransform));
            try
            {
                root.SetActive(false);
                var sequence = root.AddComponent<GauntletSequence>();
                typeof(GauntletSequence).GetField("campaign", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(sequence, catalog);
                typeof(GauntletSequence).GetProperty("Progress").SetValue(sequence,
                    new CampaignProgress(Path.Combine(directory, "campaign.json")));
                var panel = new LeaderboardPanel((RectTransform)root.transform, sequence, 0, () => { }, () => { }, null);
                Assert.That(panel.First.name, Is.EqualTo("LEVEL"));
                var buttons = root.GetComponentsInChildren<Button>(true);
                var play = buttons.Single(x => x.name == "Play");
                Assert.That(play.gameObject.activeSelf, Is.True);
                buttons.Single(x => x.name == ">").onClick.Invoke();
                Assert.That(play.gameObject.activeSelf, Is.False);
                buttons.Single(x => x.name == "Friends").onClick.Invoke();
                Assert.That(panel.Preference, Is.EqualTo(BoardView.Friends));
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
