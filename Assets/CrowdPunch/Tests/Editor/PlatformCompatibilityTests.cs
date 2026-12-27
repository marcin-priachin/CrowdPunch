using System;
using System.IO;
using System.Reflection;
using CrowdPunch.Configuration;
using CrowdPunch.Editor;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Localization;
using UnityEditor.PackageManager;
using UnityEngine;
using Mode = CrowdPunch.Configuration.PlayerDisplayPreferences.Mode;

namespace CrowdPunch.Tests.Editor
{
    public sealed class PlatformCompatibilityTests
    {
        private static readonly Vector2Int Desktop = new Vector2Int(1920, 1080);
        private static readonly Mode Client = new Mode(FullScreenMode.Windowed, 1366, 768);

        [TestCase(0u, 300)]
        [TestCase(1000u, 100)]
        [TestCase(2500u, 200)]
        [TestCase(6000u, 480)]
        [TestCase(7500u, 500)]
        public void Loop007_WindowsWhiteUsesDisplayUnitsAndSliderLimits(uint raw, int expected)
        {
            Assert.That(GameplayGraphics.ResolvePaperWhite(WindowsSdrWhite.ToNits(raw)), Is.EqualTo(expected));
        }

        [Test]
        public void Loop007_ManualBrightnessCanReturnToTheDisplayDefault()
        {
            bool automatic = GameplayGraphics.AutomaticPaperWhite;
            int original = GameplayGraphics.PaperWhiteNits;
            try
            {
                GameplayGraphics.UseAutomaticPaperWhite();
                int baseline = GameplayGraphics.PaperWhiteNits;
                GameplayGraphics.SetPaperWhite(480);
                Assert.That(GameplayGraphics.AutomaticPaperWhite, Is.False);
                Assert.That(GameplayGraphics.PaperWhiteNits, Is.EqualTo(480));
                GameplayGraphics.UseAutomaticPaperWhite();
                Assert.That(GameplayGraphics.AutomaticPaperWhite, Is.True);
                Assert.That(GameplayGraphics.PaperWhiteNits, Is.EqualTo(baseline));
            }
            finally
            {
                if (automatic) GameplayGraphics.UseAutomaticPaperWhite();
                else GameplayGraphics.SetPaperWhite(original);
            }
        }

        [Test]
        public void Loop007_HdrProfilesIsolateMatchingModelsAndRetainAutomaticChannels()
        {
            string path = "DISPLAY#SameModel#" + Guid.NewGuid().ToString("N");
            string a = HdrDisplayPreferences.KeyFor(path + "#1");
            string b = HdrDisplayPreferences.KeyFor(path + "#2");
            Assert.That(a, Is.Not.EqualTo(b));
            Assert.That(HdrDisplayPreferences.KeyFor(path.ToLowerInvariant() + "#1"), Is.EqualTo(a));
            Assert.That(HdrDisplayPreferences.KeyFor("  "), Is.Null);
            try
            {
                Assert.That(HdrDisplayPreferences.Enabled(a), Is.Null);
                HdrDisplayPreferences.SaveEnabled(a, false);
                HdrDisplayPreferences.SaveCalibration(a, 287, 259, 386);
                HdrDisplayPreferences.SaveEnabled(b, true);
                HdrDisplayPreferences.SaveCalibration(b, null, 200, null);
                Assert.That(HdrDisplayPreferences.Enabled(a), Is.False);
                Assert.That(HdrDisplayPreferences.Enabled(b), Is.True);
                Assert.That(HdrDisplayPreferences.LoadCalibration(a), Is.EqualTo(((int?)287, (int?)259, (int?)386)));
                HdrDisplayPreferences.SaveCalibration(a, null, null, null);
                Assert.That(HdrDisplayPreferences.Enabled(a), Is.False);
                Assert.That(HdrDisplayPreferences.LoadCalibration(a), Is.EqualTo(HdrDisplayPreferences.LoadCalibration(null)));
                var other = HdrDisplayPreferences.LoadCalibration(b);
                Assert.That(other.scene, Is.Null);
                Assert.That(other.ui, Is.EqualTo(200));
                Assert.That(other.peak, Is.Null);
            }
            finally
            {
                foreach (string key in new[] { a, b })
                {
                    HdrDisplayPreferences.SaveCalibration(key, null, null, null);
                    HdrDisplayPreferences.SaveEnabled(key, null);
                }
            }
        }

        [Test]
        public void Loop007_InvalidLocalHdrValuesFallBackIndependently()
        {
            string key = HdrDisplayPreferences.KeyFor(Guid.NewGuid().ToString());
            try
            {
                HdrDisplayPreferences.SaveCalibration(key, 99, 500, 5001);
                var loaded = HdrDisplayPreferences.LoadCalibration(key);
                Assert.That(loaded.scene, Is.Null);
                Assert.That(loaded.ui, Is.EqualTo(500));
                Assert.That(loaded.peak, Is.Null);
            }
            finally { HdrDisplayPreferences.SaveCalibration(key, null, null, null); }
        }

        [Test]
        public void Loop007_CalibrationSeparatesSceneUiAndPeakAndRestoresAutomaticValues()
        {
            int? paper = GameplayGraphics.AutomaticPaperWhite ? null : GameplayGraphics.PaperWhiteNits;
            int? ui = GameplayGraphics.AutomaticUiWhite ? null : GameplayGraphics.UiWhiteNits;
            int? peak = GameplayGraphics.AutomaticPeak ? null : GameplayGraphics.PeakNits;
            try
            {
                GameplayGraphics.ResetCalibration();
                int baseline = GameplayGraphics.PaperWhiteNits;
                int detected = GameplayGraphics.PeakNits;
                GameplayGraphics.SetPaperWhite(200);
                Assert.That(GameplayGraphics.UiWhiteNits, Is.EqualTo(baseline));
                GameplayGraphics.SetUiWhite(400);
                GameplayGraphics.SetPeak(1200);
                Assert.That(GameplayGraphics.PaperWhiteNits, Is.EqualTo(200));
                Assert.That(GameplayGraphics.UiWhiteNits, Is.EqualTo(400));
                Assert.That(GameplayGraphics.PeakNits, Is.EqualTo(1200));
                Assert.That(HdrUiPass.LevelsFor(200, 400, 1200), Is.EqualTo(new Vector4(2, 6, .005f, 0)));
                GameplayGraphics.SetUiWhite(0);
                Assert.That(GameplayGraphics.UiWhiteNits, Is.EqualTo(50));
                GameplayGraphics.SetPeak(250);
                GameplayGraphics.SetPaperWhite(480);
                Assert.That(GameplayGraphics.PeakNits, Is.GreaterThan(GameplayGraphics.PaperWhiteNits));
                GameplayGraphics.ResetCalibration();
                Assert.That(GameplayGraphics.AutomaticPaperWhite && GameplayGraphics.AutomaticUiWhite
                    && GameplayGraphics.AutomaticPeak, Is.True);
                Assert.That(GameplayGraphics.PaperWhiteNits, Is.EqualTo(baseline));
                Assert.That(GameplayGraphics.UiWhiteNits, Is.EqualTo(baseline));
                Assert.That(GameplayGraphics.PeakNits, Is.EqualTo(detected));
            }
            finally
            {
                GameplayGraphics.ResetCalibration();
                if (paper.HasValue) GameplayGraphics.SetPaperWhite(paper.Value);
                if (ui.HasValue) GameplayGraphics.SetUiWhite(ui.Value);
                if (peak.HasValue) GameplayGraphics.SetPeak(peak.Value);
            }
        }

        [Test]
        public void Loop007_DevelopmentShortcutWaitsForRuntimeSupportAndAnIdleDisplay()
        {
            const HDRDisplaySupportFlags flags = HDRDisplaySupportFlags.Supported | HDRDisplaySupportFlags.RuntimeSwitchable;
            Assert.That(PlayerDisplayPreferences.CanSwitchHdr(true, false, flags, false), Is.True);
            Assert.That(PlayerDisplayPreferences.CanSwitchHdr(false, false, flags, false), Is.False);
            Assert.That(PlayerDisplayPreferences.CanSwitchHdr(true, true, flags, false), Is.False);
            Assert.That(PlayerDisplayPreferences.CanSwitchHdr(true, false, flags, true), Is.False);
            Assert.That(PlayerDisplayPreferences.CanSwitchHdr(true, false, HDRDisplaySupportFlags.Supported, false), Is.False);
        }

        [TestCase(480, 486, true)]
        [TestCase(287, 386, false)]
        [TestCase(400, 500, true)]
        [TestCase(399, 500, false)]
        public void Loop007_HighlightWarningUsesSceneWhiteAndPeak(int white, int peak, bool warn)
        {
            Assert.That(HdrCalibrationPanel.LowHeadroom(white, peak), Is.EqualTo(warn));
        }

        [Test]
        public void Loop007_CalibrationShaderAndLabelsAreAvailable()
        {
            var shader = Resources.Load<Shader>("Shaders/HdrUi");
            Assert.That(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), Is.True);
            var collection = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName);
            foreach (var table in collection.StringTables)
                foreach (string key in new[] { "UI Brightness (nits)", "Peak Brightness (nits)", "HDR Calibration",
                             HdrCalibrationPanel.SceneHint, HdrCalibrationPanel.PeakHint, HdrCalibrationPanel.Warning,
                             HdrCalibrationPanel.WindowsWhite, HdrCalibrationPanel.DisplayPeak })
                    Assert.That(table.GetEntry(key)?.LocalizedValue, Is.Not.Null.And.Not.Empty, table.LocaleIdentifier + " " + key);
        }

        [Test]
        public void Loop006_RequirePatchedLoaderForWin64Releases()
        {
            Assert.That(EntitiesLoaderBuildCheck.Required(BuildTarget.StandaloneWindows64, BuildOptions.None), Is.True);
            Assert.That(EntitiesLoaderBuildCheck.Required(BuildTarget.StandaloneWindows64, BuildOptions.Development), Is.False);
            Assert.That(EntitiesLoaderBuildCheck.Required(BuildTarget.StandaloneLinux64, BuildOptions.None), Is.False);
        }

        [Test]
        public void Loop006_RejectUnresolvedMissingOrModifiedLoader()
        {
            string root = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            string file = Path.Combine(root, EntitiesLoaderBuildCheck.Loader);
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            try
            {
                void Check(PackageSource source, string version) =>
                    EntitiesLoaderBuildCheck.Verify("com.unity.entities", version, source, root);
                Assert.Throws<BuildFailedException>(() => Check(PackageSource.Embedded, "6.6.0"));
                File.WriteAllText(file, "// wrong loader");
                Assert.That(Assert.Throws<BuildFailedException>(() => Check(PackageSource.BuiltIn, "6.6.0")).Message,
                    Does.Contain("requires embedded"));
                Assert.That(Assert.Throws<BuildFailedException>(() => Check(PackageSource.Embedded, "6.7.0")).Message,
                    Does.Contain("requires embedded"));
                Assert.That(Assert.Throws<BuildFailedException>(() => Check(PackageSource.Embedded, "6.6.0")).Message,
                    Does.Contain("SHA-256 mismatch"));
            }
            finally { Directory.Delete(root, true); }
        }

        [Test]
        public void Loop006_RendererFailureBlocksEntryBeforeProgressExists()
        {
            var root = new GameObject("Unsupported renderer");
            root.SetActive(false);
            try
            {
                var sequence = root.AddComponent<GauntletSequence>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(GauntletSequence).GetField("campaign", flags).SetValue(sequence,
                    AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath));
                typeof(GauntletSequence).GetProperty("CrowdRenderingUnavailable", flags).SetValue(sequence, true);
                Assert.That(sequence.Campaign.Get(0).Available, Is.True);
                Assert.That(sequence.Progress, Is.Null);
                Assert.That(sequence.CanSelect(0), Is.False);
                Assert.That(sequence.NextUnfinished, Is.EqualTo(-1));
                Assert.That(sequence.ClearCampaignProgress(), Is.False);
                sequence.ContinueCampaign();
                sequence.SelectLevel(0);
                Assert.That(sequence.TransitionInProgress, Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void Loop006_RendererMessageExistsInEveryUiLanguage()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName);
            Assert.That(collection.StringTables.Count, Is.EqualTo(31));
            foreach (var table in collection.StringTables)
                Assert.That(table.GetEntry(CampaignMenu.GraphicsError)?.LocalizedValue,
                    Is.Not.Null.And.Not.Empty, table.LocaleIdentifier.ToString());
        }

        [Test]
        public void Loop007_RefreshPreservesOnlyUnappliedValidChoices()
        {
            var draft = new Mode(FullScreenMode.Windowed, 1600, 900);
            Assert.That(RingsideSettings.ReconcileDisplay(null, Client, Desktop), Is.Null);
            Assert.That(RingsideSettings.ReconcileDisplay(draft, Client, Desktop), Is.EqualTo(draft));
            Assert.That(RingsideSettings.ReconcileDisplay(draft, draft, Desktop), Is.Null);
            Assert.That(RingsideSettings.ReconcileDisplay(draft, Client, new Vector2Int(1280, 800)), Is.Null);
        }

        [Test]
        public void Loop007_BorderlessAndInvalidRollbackFollowNewDesktop()
        {
            var monitor = new Vector2Int(1280, 800);
            var borderless = new Mode(FullScreenMode.FullScreenWindow, 3840, 2160);
            var fallback = new Mode(FullScreenMode.FullScreenWindow, 1280, 800);
            Assert.That(RingsideSettings.ReconcileDisplay(borderless, Client, monitor), Is.EqualTo(fallback));
            Assert.That(Client.ForDesktop(monitor), Is.EqualTo(fallback));
            Assert.That(Client.ForDesktop(Desktop), Is.EqualTo(Client));
            Assert.That(default(Mode).ForDesktop(monitor), Is.EqualTo(fallback));
            Assert.That(Client.CanKeep(monitor), Is.False);
            Assert.That(fallback.CanKeep(monitor), Is.True);
            Assert.That(new Mode(FullScreenMode.ExclusiveFullScreen, 1280, 800).CanKeep(monitor), Is.False);
        }

        [Test]
        public void Loop007_DeckCorrectsSquareOrRotatedPanelWithoutOverridingDockedDisplay()
        {
            var panel = new Vector2Int(1280, 800);
            var square = new Vector2Int(800, 800);
            var portrait = new Vector2Int(800, 1280);
            Assert.That(PlayerDisplayPreferences.ResolveDesktop(square, true), Is.EqualTo(panel));
            Assert.That(PlayerDisplayPreferences.ResolveDesktop(portrait, true), Is.EqualTo(panel));
            Assert.That(PlayerDisplayPreferences.ResolveDesktop(Desktop, true), Is.EqualTo(Desktop));
            Assert.That(PlayerDisplayPreferences.ResolveDesktop(square, false), Is.EqualTo(square));
            Assert.That(PlayerDisplayPreferences.ResolveDesktop(portrait, false), Is.EqualTo(portrait));
        }

        [TestCase(FullScreenMode.FullScreenWindow)]
        [TestCase(FullScreenMode.Windowed)]
        public void Loop007_DeckRecoversSquareStartupAndOffersLandscapeChoices(FullScreenMode window)
        {
            var panel = new Vector2Int(1280, 800);
            var square = new Mode(window, 800, 800);
            var native = new Mode(FullScreenMode.FullScreenWindow, 1280, 800);
            var reported = new[] { new Resolution { width = 800, height = 800 } };
            Assert.That(PlayerDisplayPreferences.StartupMode(panel, square, null, false, reported), Is.EqualTo(native));
            Assert.That(PlayerDisplayPreferences.StartupMode(panel, native, square, false, reported), Is.EqualTo(native));
            Assert.That(square.CanKeep(panel), Is.False);
            Assert.That(PlayerDisplayPreferences.Resolutions(panel, square, square, reported),
                Is.EqualTo(new[] { new Vector2Int(1280, 720), panel }));
            Assert.That(PlayerDisplayPreferences.StartupMode(Desktop, square, null, false, reported), Is.EqualTo(square));
        }

        [TestCase(FullScreenMode.FullScreenWindow)]
        [TestCase(FullScreenMode.Windowed)]
        public void Loop007_DeckCanSelectRestoreAndRevert720pWithoutEnumeratedModes(FullScreenMode window)
        {
            var panel = new Vector2Int(1280, 800);
            var native = new Mode(window, 1280, 800);
            var lower = new Mode(window, 1280, 720);
            var empty = Array.Empty<Resolution>();
            Assert.That(PlayerDisplayPreferences.Resolutions(panel, native, native, empty), Does.Contain(lower.Size));
            Assert.That(RingsideSettings.ReconcileDisplay(lower, native, panel), Is.EqualTo(lower));
            Assert.That(PlayerDisplayPreferences.StartupMode(panel, native, lower,
                window == FullScreenMode.FullScreenWindow, empty), Is.EqualTo(lower));
            Assert.That(lower.ForDesktop(panel), Is.EqualTo(lower));
            Assert.That(PlayerDisplayPreferences.StartupMode(panel, lower, null, false, empty), Is.EqualTo(lower));
        }

        [Test]
        public void Loop007_LegacyBorderlessFollowsDesktopWhileConfirmedCustomSizePersists()
        {
            var native = new Mode(FullScreenMode.FullScreenWindow, Desktop.x, Desktop.y);
            var lower = new Mode(FullScreenMode.FullScreenWindow, 1280, 800);
            var reported = new[] { new Resolution { width = 1280, height = 800 } };
            Assert.That(PlayerDisplayPreferences.StartupMode(Desktop, lower, lower, false, reported), Is.EqualTo(native));
            Assert.That(PlayerDisplayPreferences.StartupMode(Desktop, native, lower, true, reported), Is.EqualTo(lower));
        }

        [Test]
        public void Loop007_ListIncludesCustomClientAndDraftWithoutInvalidModes()
        {
            var display = Screen.mainWindowDisplayInfo;
            var desktop = PlayerDisplayPreferences.DesktopSize(display);
            if (desktop.x < 3 || desktop.y < 3) Assert.Ignore("No display attached.");
            var custom = new Mode(FullScreenMode.Windowed, desktop.x - 1, desktop.y - 1);
            var draft = new Mode(FullScreenMode.Windowed, desktop.x - 2, desktop.y - 2);
            var sizes = PlayerDisplayPreferences.Resolutions(display, custom, draft);
            Assert.That(sizes, Does.Contain(desktop - Vector2Int.one));
            Assert.That(sizes, Does.Contain(desktop - 2 * Vector2Int.one));
            Assert.That(sizes, Is.Unique);
            foreach (var size in sizes)
                Assert.That(size.x > 0 && size.y > 0 && size.x <= desktop.x && size.y <= desktop.y);
        }
    }
}
