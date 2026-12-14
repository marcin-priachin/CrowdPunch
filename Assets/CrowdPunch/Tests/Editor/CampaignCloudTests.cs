using System;
using System.IO;
using System.Reflection;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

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
            Assert.That(new CampaignProgress(DeviceB).Error, Does.Contain("recovered from the backup"));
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
            Assert.That(progress.Error, Does.Contain("newer Steam Cloud campaign reset"));
            Assert.That(progress.IsComplete("cp-002"), Is.False);
            Assert.That(progress.GetBestClear("cp-002").IsScored, Is.False);
            Assert.That(new CampaignProgress(DeviceA).IsComplete("cp-002"), Is.False);
            Assert.That(cloud.Writes, Is.Zero);

            Assert.That(progress.Complete("cp-002", score), Is.True, "A fresh attempt uses the reconciled campaign.");
            Assert.That(progress.Error, Is.Null);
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
                Assert.That(progress.Error, Does.Contain("newer Steam Cloud campaign reset"));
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
    }
}
