using System;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace CrowdPunch.Tests
{
    public sealed class CampaignCloudTests
    {
        private sealed class Cloud : ICampaignCloud
        {
            public string Json;
            public bool Readable = true;
            public bool Writable = true;
            public int Writes;

            public bool TryRead(out string json)
            {
                json = Json;
                return Readable;
            }

            public bool TryWrite(string json)
            {
                if (!Writable) return false;
                Json = json;
                Writes++;
                return true;
            }
        }

        private string directory;
        private string DeviceA => Path.Combine(directory, "A.json");
        private string DeviceB => Path.Combine(directory, "B.json");
        private Cloud cloud;

        [SetUp]
        public void SetUp()
        {
            directory = Path.GetFullPath(Path.Combine("Temp", "CampaignCloudTests", Guid.NewGuid().ToString("N")));
            Directory.CreateDirectory(directory);
            cloud = new Cloud();
        }

        [TearDown]
        public void TearDown() => Directory.Delete(directory, true);

        [Test]
        public void Loop007_LocalSaveStatusDistinguishesReadAndWriteFailuresAndClearsAfterRecovery()
        {
            File.WriteAllText(DeviceA, "{}");
            var progress = new CampaignProgress(DeviceA);
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.Unreadable));
            Assert.That(File.ReadAllText(DeviceA), Is.EqualTo("{}"));

            using (new FileStream(DeviceA + ".tmp", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                LogAssert.Expect(LogType.Error, new Regex("^Progress could not be saved:"));
                Assert.That(progress.Complete("cp-001"), Is.False);
            }

            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.WriteFailed));
            Assert.That(progress.IsComplete("cp-001"), Is.False);
            Assert.That(progress.Complete("cp-001"), Is.True);
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.Ready));
            Assert.That(new CampaignProgress(DeviceA).IsComplete("cp-001"), Is.True);
        }

        [Test]
        public void Loop007_FailedLocalWriteDoesNotTreatTheCloudResetAsApplied()
        {
            cloud.Readable = false;
            var progress = new CampaignProgress(DeviceA, cloud);
            Assert.That(progress.Complete("cp-001"), Is.True);
            cloud.Json = "{\"version\":1,\"resetTicks\":1,\"completed\":[]}";
            cloud.Readable = true;

            using (new FileStream(DeviceA + ".bak.tmp", FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                LogAssert.Expect(LogType.Error, new Regex("^The campaign reset could not be saved:"));
                Assert.That(progress.Complete("cp-001", default, out _, out bool superseded), Is.False);
                Assert.That(superseded, Is.False);
            }

            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.WriteFailed));
            Assert.That(progress.IsComplete("cp-001"), Is.True);
        }

        [Test]
        public void Loop007_LegacyLocalAndRemoteClearsUnlockTheNextChapterOnBothDevices()
        {
            File.WriteAllText(DeviceA, "{\"version\":1,\"completed\":[\"cp-001\"],\"resolution\":1440}");
            var first = new CampaignProgress(DeviceA, cloud);
            Assert.That(cloud.Json, Does.Not.Contain("resolution"));
            for (int i = 2; i < 10; i++) first.Complete($"cp-{i:000}");
            new CampaignProgress(DeviceB).Complete("cp-010");
            var second = new CampaignProgress(DeviceB, cloud);
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CrowdPunch.Editor.CampaignBuildRegistration.CatalogPath);
            Assert.That(second.NextUnfinished(catalog), Is.EqualTo(10));
            Assert.That(new CampaignProgress(DeviceA, cloud).IsUnlocked(catalog, 10), Is.True);
            Assert.That(new CampaignProgress(DeviceA).IsComplete("cp-010"), Is.True);
        }

        [Test]
        public void Score001_DivergentDevicesKeepHighestPointsAndFewestPunches()
        {
            var first = new CampaignProgress(DeviceA, cloud);
            first.Complete("cp-001", new LevelClearScore { IsScored = true, Defeats = 10, Punches = 4 });
            first.Complete("cp-002", new LevelClearScore { IsScored = true, Defeats = 7, Punches = 1 });
            var second = new CampaignProgress(DeviceB);
            second.Complete("cp-001", new LevelClearScore { IsScored = true, Defeats = 10, Punches = 2 });
            second.Complete("cp-002", new LevelClearScore
                { IsScored = true, UsesObjectiveScoring = true, ObjectivePoints = 680, Defeats = 20 });
            second = new CampaignProgress(DeviceB, cloud);
            Assert.That(second.GetBestClear("cp-002").Points, Is.EqualTo(700));
            int writes = cloud.Writes;
            var restored = new CampaignProgress(DeviceA, cloud);
            Assert.That(restored.GetBestClear("cp-001").Punches, Is.EqualTo(2));
            restored.Complete("cp-002");
            Assert.That(cloud.Writes, Is.EqualTo(writes));
        }

        [Test]
        public void Loop007_OfflineResetSupersedesOldClearsAndScoresAfterReconnect()
        {
            var first = new CampaignProgress(DeviceA, cloud);
            first.Complete("cp-010", new LevelClearScore { IsScored = true, Defeats = 3 });
            var second = new CampaignProgress(DeviceB, cloud);
            cloud.Readable = false;
            Assert.That(first.Reset(), Is.True);
            first.Complete("cp-001");
            cloud.Readable = true;
            new CampaignProgress(DeviceA, cloud);
            Assert.That(second.Complete("cp-011"), Is.False);
            Assert.That(second.IsComplete("cp-001"), Is.True);
            Assert.That(second.IsComplete("cp-010"), Is.False);
            Assert.That(second.GetBestClear("cp-010").IsScored, Is.False);
            Assert.That(new CampaignProgress(DeviceB).IsComplete("cp-011"), Is.False);
        }

        [Test]
        public void Loop007_ReconnectingAfterPrimaryCorruptionDoesNotRestorePreResetCloudProgress()
        {
            var progress = new CampaignProgress(DeviceA, cloud);
            Assert.That(progress.Complete("cp-001", new LevelClearScore { IsScored = true, Defeats = 4 }), Is.True);
            Assert.That(progress.Complete("cp-002"), Is.True);
            cloud.Readable = false;
            Assert.That(progress.Reset(), Is.True);

            File.WriteAllText(DeviceA, "{}");
            var offline = new CampaignProgress(DeviceA, cloud);
            Assert.That(offline.HasCompletedLevels, Is.False);
            Assert.That(offline.GetBestClear("cp-001").IsScored, Is.False);
            cloud.Readable = true;
            var reconnected = new CampaignProgress(DeviceA, cloud);
            Assert.That(reconnected.HasCompletedLevels, Is.False);
            Assert.That(new CampaignProgress(DeviceB, cloud).HasCompletedLevels, Is.False);

            // Adopting a newer reset from the cloud also leaves a local backup for offline recovery.
            File.WriteAllText(DeviceB, "{}");
            Assert.That(new CampaignProgress(DeviceB).HasCompletedLevels, Is.False);
            Assert.That(new CampaignProgress(DeviceB).Status, Is.EqualTo(CampaignSaveStatus.RecoveredBackup));
        }

        [Test]
        public void Loop007_ReconnectingOnClearReportsTheNewerReset()
        {
            cloud.Json = "{\"version\":1,\"resetTicks\":1,\"completed\":[\"cp-001\"]}";
            cloud.Readable = false;
            var progress = new CampaignProgress(DeviceA, cloud);
            Assert.That(progress.Complete("cp-001"), Is.True);

            cloud.Readable = true;
            var score = new LevelClearScore { IsScored = true, Defeats = 4, Punches = 2 };
            Assert.That(progress.Complete("cp-002", score), Is.False);
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.ClearSuperseded));
            Assert.That(progress.IsComplete("cp-002"), Is.False);
            Assert.That(progress.GetBestClear("cp-002").IsScored, Is.False);
            Assert.That(new CampaignProgress(DeviceA).IsComplete("cp-002"), Is.False);
            Assert.That(cloud.Writes, Is.Zero);

            Assert.That(progress.Complete("cp-002", score), Is.True, "A fresh attempt uses the reconciled campaign.");
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.Ready));
            Assert.That(new CampaignProgress(DeviceA).GetBestClear("cp-002").Points, Is.EqualTo(400));
            Assert.That(new CampaignProgress(DeviceB, cloud).IsComplete("cp-002"), Is.True);
        }

        [Test]
        public void Loop007_CloudResetDoesNotResaveAnObjectiveDuringTheResultsDelay()
        {
            cloud.Json = "{\"version\":1,\"resetTicks\":1,\"completed\":[\"cp-001\"]}";
            cloud.Readable = false;
            var progress = new CampaignProgress(DeviceA, cloud);
            var root = new GameObject("Cloud conflict result");
            var settings = ScriptableObject.CreateInstance<GameRuntimeSettings>();
            try
            {
                using var settingsFields = new SerializedObject(settings);
                settingsFields.FindProperty("objectiveEndScreenDelaySeconds").floatValue = .5f;
                settingsFields.ApplyModifiedPropertiesWithoutUndo();
                var sequence = root.AddComponent<GauntletSequence>();
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(GauntletSequence);
                var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CrowdPunch.Editor.CampaignBuildRegistration.CatalogPath);
                type.GetField("campaign", fields).SetValue(sequence, catalog);
                type.GetField("gameSettings", fields).SetValue(sequence, settings);
                type.GetField("currentLevelIndex", fields).SetValue(sequence, 9);
                type.GetField("observedFailureSequence", fields).SetValue(sequence, GauntletFailureRegistry.Sequence);
                type.GetProperty(nameof(GauntletSequence.Progress)).SetValue(sequence, progress);
                type.GetProperty(nameof(GauntletSequence.Screen)).SetValue(sequence, CampaignScreen.Playing);
                var update = type.GetMethod("Update", fields);

                cloud.Readable = true;
                var score = new LevelClearScore { IsScored = true, UsesObjectiveScoring = true, ObjectivePoints = 500 };
                GauntletCompletionRegistry.ReportCompletion(score, kind: GauntletCompletionKind.Objective);
                update.Invoke(sequence, null);
                Assert.That(sequence.Screen, Is.EqualTo(CampaignScreen.Playing));
                type.GetField("endScreenAt", fields).SetValue(sequence, Time.unscaledTimeAsDouble);
                update.Invoke(sequence, null);

                Assert.That(sequence.Screen, Is.EqualTo(CampaignScreen.LevelComplete));
                Assert.That(sequence.CanRetryCurrentLevel, Is.False);
                Assert.That(sequence.LastClearIsBest, Is.False);
                Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.ClearSuperseded));
                Assert.That(progress.IsComplete("cp-010"), Is.False);
                Assert.That(cloud.Writes, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Loop007_UnavailableCloudKeepsLocalClearAndRetriesOnReplay()
        {
            var progress = new CampaignProgress(DeviceA, cloud);
            Assert.That(cloud.Writes, Is.Zero);
            cloud.Writable = false;
            Assert.That(progress.Complete("cp-001"), Is.True);
            Assert.That(new CampaignProgress(DeviceA).IsComplete("cp-001"), Is.True);
            cloud.Writable = true;
            progress.Complete("cp-001");
            Assert.That(new CampaignProgress(DeviceB, cloud).IsComplete("cp-001"), Is.True);
        }

        [TestCase("broken json")]
        [TestCase("{\"version\":2,\"completed\":[]}")]
        [TestCase("{}")]
        public void Loop007_UnreadableCloudPreservesBothCopies(string unreadable)
        {
            cloud.Json = unreadable;
            var progress = new CampaignProgress(DeviceA, cloud);
            progress.Complete("cp-002");
            Assert.That(new CampaignProgress(DeviceA).IsComplete("cp-002"), Is.True);
            Assert.That(cloud.Json, Is.EqualTo(unreadable));
        }

        [TestCase("{\"version\":1,\"resetTicks\":1}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":null}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":42}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":[\"cp-001\",42]}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":[\"\"]}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"resetTicks\":2,\"completed\":[]}")]
        [TestCase("{\"version\":1,\"version\":1,\"resetTicks\":1,\"completed\":[]}")]
        [TestCase("{\"version\":1.0,\"resetTicks\":1,\"completed\":[]}")]
        [TestCase("{\"version\":1,\"resetTicks\":null,\"completed\":[]}")]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":[]}{}")]
        public void Loop007_MalformedCloudResetLeavesBothLocalFilesByteForByte(string malformed)
        {
            const string primary = "{\"version\":1,\"completed\":[\"cp-001\",\"cp-002\"]}";
            const string backup = "{\"version\":1,\"completed\":[\"cp-001\"]}";
            File.WriteAllText(DeviceA, primary);
            File.WriteAllText(DeviceA + ".bak", backup);
            byte[] primaryBytes = File.ReadAllBytes(DeviceA);
            byte[] backupBytes = File.ReadAllBytes(DeviceA + ".bak");
            cloud.Json = malformed;

            var progress = new CampaignProgress(DeviceA, cloud);
            Assert.That(progress.IsComplete("cp-002"), Is.True);
            Assert.That(progress.Complete("cp-002"), Is.True);
            Assert.That(File.ReadAllBytes(DeviceA), Is.EqualTo(primaryBytes));
            Assert.That(File.ReadAllBytes(DeviceA + ".bak"), Is.EqualTo(backupBytes));
            Assert.That(cloud.Json, Is.EqualTo(malformed));
            Assert.That(cloud.Writes, Is.Zero);
        }

        [Test]
        public void Loop007_ExplicitEmptyCloudResetReplacesThePreviousGeneration()
        {
            var progress = new CampaignProgress(DeviceA);
            Assert.That(progress.Complete("cp-001"), Is.True);
            Assert.That(progress.Complete("cp-002"), Is.True);
            cloud.Json = "{\"version\":1,\"resetTicks\":638000000000000001,\"completed\":[]}";

            var synced = new CampaignProgress(DeviceA, cloud);
            Assert.That(synced.IsComplete("cp-001"), Is.False);
            Assert.That(File.ReadAllText(DeviceA), Does.Contain("638000000000000001"));
            Assert.That(File.ReadAllText(DeviceA + ".bak"), Is.EqualTo(File.ReadAllText(DeviceA)));
            Assert.That(cloud.Writes, Is.Zero);
        }

        [TestCase(null, false)]
        [TestCase("{\"version\":1,\"completed\":[\"cp-001\"]}", false)]
        [TestCase("{\"version\":1,\"resetTicks\":1,\"completed\":[]}", true)]
        public void Loop007_LockedCopiesDeferCloudUntilLocalProgressCanBeReconciled(string remote, bool resetWins)
        {
            var original = new CampaignProgress(DeviceA);
            Assert.That(original.Complete("cp-001"), Is.True);
            Assert.That(original.Complete("cp-002", new LevelClearScore { IsScored = true, Defeats = 12 }), Is.True);
            string originalPrimary = File.ReadAllText(DeviceA);
            string originalBackup = File.ReadAllText(DeviceA + ".bak");
            cloud.Json = remote;

            CampaignProgress progress;
            using (File.Open(DeviceA, FileMode.Open, FileAccess.Read, FileShare.None))
            using (File.Open(DeviceA + ".bak", FileMode.Open, FileAccess.Read, FileShare.None))
            {
                progress = new CampaignProgress(DeviceA, cloud);
                Assert.That(progress.Complete("cp-003"), Is.False);
                Assert.That(cloud.Json, Is.EqualTo(remote));
                Assert.That(cloud.Writes, Is.Zero);
            }

            Assert.That(File.ReadAllText(DeviceA), Is.EqualTo(originalPrimary));
            Assert.That(File.ReadAllText(DeviceA + ".bak"), Is.EqualTo(originalBackup));
            Assert.That(progress.RetryPendingClears(out bool superseded), Is.EqualTo(!resetWins));
            Assert.That(superseded, Is.EqualTo(resetWins));
            var reloaded = new CampaignProgress(DeviceA);
            Assert.That(reloaded.IsComplete("cp-002"), Is.EqualTo(!resetWins));
            Assert.That(reloaded.IsComplete("cp-003"), Is.EqualTo(!resetWins));
            Assert.That(reloaded.GetBestClear("cp-002").Points, Is.EqualTo(resetWins ? 0 : 1200));
            if (resetWins)
            {
                Assert.That(File.ReadAllText(DeviceA + ".bak"), Is.EqualTo(File.ReadAllText(DeviceA)));
                Assert.That(cloud.Writes, Is.Zero);
            }
            else
            {
                Assert.That(cloud.Writes, Is.EqualTo(1));
                Assert.That(new CampaignProgress(DeviceB, cloud).IsComplete("cp-003"), Is.True);
            }
        }

        [Test]
        public void Loop007_UnsupportedLocalFormatPreventsCloudReplacement()
        {
            const string future = "{\"version\":2,\"completed\":[\"cp-001\",\"cp-002\"]}";
            File.WriteAllText(DeviceA, future);
            const string remote = "{\"version\":1,\"completed\":[\"cp-001\"]}";
            cloud.Json = remote;

            var progress = new CampaignProgress(DeviceA, cloud);
            Assert.That(progress.Status, Is.EqualTo(CampaignSaveStatus.Unsupported));
            Assert.That(progress.Complete("cp-001"), Is.False);
            Assert.That(progress.Reset(), Is.False);
            Assert.That(File.ReadAllText(DeviceA), Is.EqualTo(future));
            Assert.That(File.Exists(DeviceA + ".bak"), Is.False);
            Assert.That(cloud.Json, Is.EqualTo(remote));
            Assert.That(cloud.Writes, Is.Zero);
        }

        [Test]
        public void Loop007_ResultScreenRetriesQueuedClearWithoutReplaying()
        {
            var progress = new CampaignProgress(DeviceA, cloud);
            for (int level = 1; level < 10; level++) Assert.That(progress.Complete($"cp-{level:000}"), Is.True);
            var root = new GameObject("Deferred campaign save result");
            try
            {
                var sequence = root.AddComponent<GauntletSequence>();
                const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
                var type = typeof(GauntletSequence);
                var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CrowdPunch.Editor.CampaignBuildRegistration.CatalogPath);
                type.GetField("campaign", fields).SetValue(sequence, catalog);
                type.GetField("currentLevelIndex", fields).SetValue(sequence, 9);
                type.GetProperty(nameof(GauntletSequence.Progress)).SetValue(sequence, progress);
                type.GetProperty(nameof(GauntletSequence.Screen)).SetValue(sequence, CampaignScreen.Playing);
                using (File.Open(DeviceA, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    var score = new LevelClearScore { IsScored = true, Defeats = 7 };
                    type.GetMethod("RecordClear", fields).Invoke(sequence, new object[] { score });
                    type.GetMethod("ShowCompletion", fields).Invoke(sequence, null);
                    Assert.That(sequence.Screen, Is.EqualTo(CampaignScreen.LevelComplete));
                    Assert.That(progress.HasPendingClear("cp-010"), Is.True);
                    Assert.That(sequence.CanSelect(10), Is.False);
                }

                type.GetField("nextLocalSaveRetry", fields).SetValue(sequence, 0d);
                type.GetMethod("Update", fields).Invoke(sequence, null);
                Assert.That(sequence.LocalSaveRevision, Is.EqualTo(1));
                Assert.That(sequence.Screen, Is.EqualTo(CampaignScreen.ChapterComplete));
                Assert.That(sequence.CanSelect(10), Is.True);
                Assert.That(sequence.LastClearIsBest, Is.True);
                Assert.That(new CampaignProgress(DeviceA).IsComplete("cp-010"), Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void Loop007_OnlyTheFirstSteamAccountInheritsTheLocalSave()
        {
            new CampaignProgress(DeviceA).Complete("cp-009");
            Assert.That(CampaignSavePath.ForSteamAccount(DeviceA, 42), Is.EqualTo(DeviceA));
            string other = CampaignSavePath.ForSteamAccount(DeviceA, 43);
            Assert.That(new CampaignProgress(other, cloud).IsComplete("cp-009"), Is.False);
            Assert.That(cloud.Writes, Is.Zero);
            Assert.That(CampaignSavePath.ForSteamAccount(DeviceA, 42), Is.EqualTo(DeviceA));
        }

        [Test]
        public void Loop007_UnclaimedOfflineProgressRemainsAvailableForFirstSteamLogin()
        {
            string offlinePath = CampaignSavePath.ForPlayer(DeviceA, 0, false, out bool offlineGuest);
            Assert.That(offlinePath, Is.EqualTo(DeviceA));
            Assert.That(offlineGuest, Is.False);
            var offline = new CampaignProgress(offlinePath);
            Assert.That(offline.Complete("cp-001"), Is.True);
            Assert.That(offline.Complete("cp-002"), Is.True);
            string backup = File.ReadAllText(offlinePath + ".bak");

            string firstAccount = CampaignSavePath.ForPlayer(DeviceA, 42, false, out bool firstGuest);
            Assert.That(firstAccount, Is.EqualTo(offlinePath));
            Assert.That(firstGuest, Is.False);
            Assert.That(new CampaignProgress(firstAccount).IsComplete("cp-002"), Is.True);
            Assert.That(File.ReadAllText(firstAccount + ".bak"), Is.EqualTo(backup));
            Assert.That(File.ReadAllText(DeviceA + ".owner"), Is.EqualTo("42"));
        }

        [Test]
        public void Loop007_UnknownIdentityCannotWriteOrResetTheOwnedSave()
        {
            string accountPath = CampaignSavePath.ForPlayer(DeviceA, 42, false, out _);
            var account = new CampaignProgress(accountPath, cloud);
            Assert.That(account.Complete("cp-001"), Is.True);
            Assert.That(account.Complete("cp-002", new LevelClearScore { IsScored = true, Defeats = 4 }), Is.True);
            string primaryBefore = File.ReadAllText(accountPath);
            string backupBefore = File.ReadAllText(accountPath + ".bak");
            string cloudBefore = cloud.Json;

            string guestPath = CampaignSavePath.ForPlayer(DeviceA, 0, false, out bool guest);
            Assert.That(guest, Is.True, "The owner marker protects the account even without the preference.");
            Assert.That(guestPath, Is.Not.EqualTo(accountPath));
            var offlineGuest = new CampaignProgress(guestPath);
            Assert.That(offlineGuest.HasCompletedLevels, Is.False);
            Assert.That(offlineGuest.Complete("cp-001"), Is.True);
            Assert.That(offlineGuest.Complete("cp-003"), Is.True);

            string reloadedPath = CampaignSavePath.ForPlayer(DeviceA, 0, true, out bool guestAgain);
            Assert.That(reloadedPath, Is.EqualTo(guestPath));
            Assert.That(guestAgain, Is.True);
            var reloaded = new CampaignProgress(reloadedPath);
            Assert.That(reloaded.IsComplete("cp-003"), Is.True);
            Assert.That(reloaded.Reset(), Is.True);
            Assert.That(new CampaignProgress(guestPath).HasCompletedLevels, Is.False);

            Assert.That(File.ReadAllText(accountPath), Is.EqualTo(primaryBefore));
            Assert.That(File.ReadAllText(accountPath + ".bak"), Is.EqualTo(backupBefore));
            Assert.That(File.ReadAllText(DeviceA + ".owner"), Is.EqualTo("42"));
            Assert.That(cloud.Json, Is.EqualTo(cloudBefore));
            Assert.That(new CampaignProgress(accountPath).GetBestClear("cp-002").Points, Is.EqualTo(400));
        }

        [Test]
        public void Loop007_MissingOwnerMarkerDoesNotLetAnotherAccountInheritTheSave()
        {
            var original = new CampaignProgress(DeviceA);
            Assert.That(original.Complete("cp-001"), Is.True);
            string originalJson = File.ReadAllText(DeviceA);

            string guestPath = CampaignSavePath.ForPlayer(DeviceA, 0, true, out bool guest);
            Assert.That(guest, Is.True);
            Assert.That(guestPath, Is.Not.EqualTo(DeviceA));
            Assert.That(new CampaignProgress(guestPath).Reset(), Is.True);

            string nextAccount = CampaignSavePath.ForPlayer(DeviceA, 43, true, out bool nextGuest);
            Assert.That(nextGuest, Is.False);
            Assert.That(nextAccount, Is.EqualTo(Path.Combine(directory, "43", Path.GetFileName(DeviceA))));
            Assert.That(new CampaignProgress(nextAccount).HasCompletedLevels, Is.False);
            Assert.That(File.Exists(DeviceA + ".owner"), Is.False);
            Assert.That(File.ReadAllText(DeviceA), Is.EqualTo(originalJson));
        }

        [Test]
        public void Loop007_AccountSwitchAndOfflineReconnectKeepProgressInTheRightProfile()
        {
            string firstPath = CampaignSavePath.ForPlayer(DeviceA, 42, false, out _);
            var first = new CampaignProgress(firstPath, cloud);
            Assert.That(first.Complete("cp-001", new LevelClearScore { IsScored = true, Defeats = 4 }), Is.True);
            Assert.That(first.Complete("cp-002"), Is.True);
            string remoteBeforeOffline = cloud.Json;

            var secondCloud = new Cloud();
            string secondPath = CampaignSavePath.ForPlayer(DeviceA, 43, true, out bool secondGuest);
            Assert.That(secondGuest, Is.False);
            Assert.That(secondPath, Is.Not.EqualTo(firstPath));
            var second = new CampaignProgress(secondPath, secondCloud);
            Assert.That(second.HasCompletedLevels, Is.False);
            Assert.That(second.Reset(), Is.True);
            Assert.That(second.Complete("cp-003"), Is.True);
            string secondPrimary = File.ReadAllText(secondPath);
            string secondBackup = File.ReadAllText(secondPath + ".bak");
            string secondRemote = secondCloud.Json;

            string firstOfflinePath = CampaignSavePath.ForPlayer(DeviceA, 42, true, out bool firstOfflineGuest);
            Assert.That(firstOfflineGuest, Is.False);
            Assert.That(firstOfflinePath, Is.EqualTo(firstPath));
            var firstOffline = new CampaignProgress(firstOfflinePath);
            Assert.That(firstOffline.IsComplete("cp-002"), Is.True);
            Assert.That(firstOffline.Complete("cp-001", new LevelClearScore { IsScored = true, Defeats = 6 }), Is.True);
            Assert.That(cloud.Json, Is.EqualTo(remoteBeforeOffline));

            var reconnected = new CampaignProgress(firstOfflinePath, cloud);
            Assert.That(reconnected.GetBestClear("cp-001").Points, Is.EqualTo(600));
            Assert.That(new CampaignProgress(DeviceB, cloud).IsComplete("cp-002"), Is.True);
            Assert.That(reconnected.IsComplete("cp-003"), Is.False);
            Assert.That(File.ReadAllText(secondPath), Is.EqualTo(secondPrimary));
            Assert.That(File.ReadAllText(secondPath + ".bak"), Is.EqualTo(secondBackup));
            Assert.That(secondCloud.Json, Is.EqualTo(secondRemote));
        }
    }
}
