using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Editor;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Localization;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrowdPunch.Tests
{
    public sealed class DemoCampaignTests
    {
        private CampaignCatalog source;
        private DemoCampaign config;
        private string[] original;
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [SetUp]
        public void Setup()
        {
            source = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DemoCampaign>(WindowsReleaseBuild.DemoPath));
            original = EditorBuildSettings.scenes.Select(s => s.path).ToArray();
        }

        [TearDown]
        public void Cleanup()
        {
            PlatformSession.DemoScenesForTest = null;
            Object.DestroyImmediate(config);
            CollectionAssert.AreEqual(original, EditorBuildSettings.scenes.Select(s => s.path));
        }

        [Test]
        public void Demo001_EmptySourceChaptersAfterReloadKeepFullCampaign()
        {
            var catalog = Object.Instantiate(source);
            try
            {
                catalog.SourceChapters = Array.Empty<int>();
                Assert.IsFalse(catalog.IsDemo);
                Assert.AreEqual(1, catalog.SourceChapterFor(10));
            }
            finally
            {
                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void Loop007_ReleaseOptionsAreIsolatedEvenAfterAnInvalidDemo()
        {
            var demo = WindowsReleaseBuild.Options("CrowdPunchDemo.exe", config);
            Assert.That(demo.target, Is.EqualTo(BuildTarget.StandaloneWindows64));
            Assert.That(demo.options.HasFlag(BuildOptions.Development), Is.False);
            CollectionAssert.AreEqual(new[] { WindowsReleaseBuild.DemoDefine }, demo.extraScriptingDefines);
            CollectionAssert.AreEqual(new[] { CampaignBuildRegistration.BootstrapPath }
                .Concat(source.levels.Take(10).Select(l => l.scenePath)), demo.scenes);
            foreach (var invalid in new[] { Array.Empty<string>(), new[] { "cp-001", "cp-001" },
                new[] { "cp-999" }, new[] { "" }, source.levels.Take(11).Select(l => l.id).ToArray() })
            {
                config.levelIds = invalid;
                Assert.Throws<BuildFailedException>(() => WindowsReleaseBuild.Options("bad.exe", config));
            }
            var copy = Object.Instantiate(source);
            try
            {
                copy.Get(0).scenePath = "";
                Assert.Throws<InvalidOperationException>(() => DemoCampaign.Resolve(copy, new[] { "cp-001" }));
                copy.Get(0).scenePath = "missing.unity";
                Assert.Throws<BuildFailedException>(() => CampaignBuildRegistration.ValidateCampaign(copy));
            }
            finally { Object.DestroyImmediate(copy); }
            var full = WindowsReleaseBuild.Options("CrowdPunch.exe", null);
            Assert.That(full.extraScriptingDefines, Is.Empty);
            Assert.That(full.scenes.Length, Is.EqualTo(82));
            CollectionAssert.AreEqual(source.levels.Select(l => l.scenePath), full.scenes.Skip(1));
            Assert.That(PlatformSession.SteamAppId, Is.EqualTo(5756220u));
        }

        [TestCase("cp-011,cp-010,cp-005")]
        [TestCase("cp-081")]
        [TestCase(null)]
        public void Loop006_OnlyLastSlotEndsDemoAndReplaysKeepUnlocks(string order)
        {
            if (order != null) config.levelIds = order.Split(',');
            var scenes = WindowsReleaseBuild.Options("test.exe", config).scenes.Skip(1).ToArray();
            var catalog = DemoCampaign.FromScenes(source, scenes);
            var root = new GameObject("Demo fixture");
            root.SetActive(false);
            try
            {
                var seq = root.AddComponent<GauntletSequence>();
                typeof(GauntletSequence).GetField("campaign", Private).SetValue(seq, catalog);
                var progress = CampaignProgress.ForDemo();
                typeof(GauntletSequence).GetProperty("Progress").SetValue(seq, progress);
                Assert.That(seq.NextUnfinished, Is.Zero);
                Assert.That(seq.CanSelect(-1) || seq.CanSelect(catalog.Count), Is.False);
                var score = new LevelClearScore { IsScored = true, Defeats = 10, Punches = 3 };
                for (int i = 0; i < catalog.Count; i++)
                {
                    var level = catalog.Get(i);
                    Assert.That(level.id, Is.EqualTo(config.levelIds[i]));
                    Assert.That(level.scenePath, Is.EqualTo(scenes[i]));
                    Assert.That(GameText.CampaignLevelTag(catalog, i), Is.EqualTo(GameText.Format("LEVEL {0:00}", i + 1)));
                    Assert.That(seq.CanSelect(i), Is.True);
                    Assert.That(seq.CanSelect(i + 1), Is.False);
                    Assert.That(progress.Complete(level.id, score), Is.True);
                    typeof(GauntletSequence).GetField("currentLevelIndex", Private).SetValue(seq, i);
                    var result = typeof(GauntletSequence).GetMethod("CompletedScreen", Private).Invoke(seq, null);
                    Assert.That(result, Is.EqualTo(i == catalog.Count - 1 ? CampaignScreen.DemoComplete : CampaignScreen.LevelComplete));
                    Assert.That(progress.Complete(catalog.Get(0).id), Is.True);
                    Assert.That(seq.NextUnfinished, Is.EqualTo(i + 1));
                    Assert.That(progress.GetBestClear(level.id).Defeats, Is.EqualTo(10));
                }
                if (order == "cp-011,cp-010,cp-005")
                {
                    CollectionAssert.AreEqual(new[] { 1, 0, 0 }, catalog.SourceChapters);
                    Assert.That(HarvestPrint.IsFoundry(catalog, 0) && HarvestPrint.IsVillage(catalog, 1), Is.True);
                    Assert.That(catalog.Get(0).title, Is.EqualTo("First Fuse"));
                    Assert.That(catalog.Get(2).title, Is.EqualTo("Crossfire"));
                }
                Assert.That(progress.Reset() || progress.NeedsLocalRetry || progress.SyncPending, Is.False);
                Assert.That(CampaignProgress.ForDemo().NextUnfinished(catalog), Is.Zero);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(catalog); }
        }

        [Test]
        public void Loop007_MockDemoSkipsAccountServicesAndIgnoresExistingProgress()
        {
            string path = Path.GetFullPath($"Temp/{Guid.NewGuid()}/campaign-v1.json");
            var root = new GameObject("Mock platform");
            try
            {
                var full = new CampaignProgress(path);
                Assert.That(full.Complete("cp-001"), Is.True);
                string saved = File.ReadAllText(path);
                PlatformSession.DemoScenesForTest = new[] { source.Get(0).scenePath };
                Assert.That(PlatformSession.SteamAppId, Is.EqualTo(5964740u));
                Assert.That(SteamSession.MatchesApp(PlatformSession.SteamAppId, 5756220), Is.False);
                Assert.That(SteamSession.MatchesApp(PlatformSession.SteamAppId, 5964741), Is.False);
                Assert.That(SteamSession.MatchesApp(PlatformSession.SteamAppId, 5964740), Is.True);
                Assert.That(PlatformSession.StoreUrl, Is.EqualTo("https://store.steampowered.com/app/5756220/"));
                var session = root.AddComponent<PlatformSession>();
                session.InitializeMock(new MockSteamSession("english", false, false, _ => { }));
                Assert.That(session.Status, Is.EqualTo("Mock Steam"));
                Assert.That(session.Achievements, Is.Null);
                Assert.That(session.Ranked, Is.Null);
                Assert.That(session.Leaderboards, Is.Null);
                Assert.That(session.CampaignCloud, Is.Null);
                var demo = CampaignProgress.ForDemo();
                Assert.That(demo.HasCompletedLevels, Is.False);
                demo.Complete("cp-002");
                Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
                PlatformSession.DemoScenesForTest = null;
                var normal = root.AddComponent<PlatformSession>();
                normal.InitializeMock(new MockSteamSession("english", false, false, _ => { }));
                Assert.That(normal.Achievements, Is.Not.Null);
                Assert.That(normal.Leaderboards, Is.Not.Null);
                Assert.That(normal.Ranked, Is.Not.Null);
                Assert.That(new CampaignProgress(path).NextUnfinished(source), Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(root);
                if (Directory.Exists(Path.GetDirectoryName(path))) Directory.Delete(Path.GetDirectoryName(path), true);
            }
        }

        [Test]
        public void Loop007_AllDemoLabelsTranslated()
        {
            var tables = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName).StringTables;
            Assert.That(tables.Count, Is.EqualTo(31));
            foreach (var table in tables)
                foreach (string key in new[] { "DEMO", "Play Demo", "Wishlist on Steam", "DEMO COMPLETE",
                    "Replay Levels", "Demo progress resets when you exit." })
                    Assert.That(table.GetEntry(key)?.LocalizedValue, Is.Not.Null.And.Not.Empty, table.name + key);
        }
    }
}
