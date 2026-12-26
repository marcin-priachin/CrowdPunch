using System.Linq;
using UnityEngine;

namespace CrowdPunch.Configuration
{
    internal static class PlayerDisplayPreferences
    {
        private static readonly Vector2Int DeckPanel = new Vector2Int(1280, 800);
        private static readonly Vector2Int Hd = new Vector2Int(1280, 720);
        private static bool isSteamDeck;
        internal static bool ConfirmingDisplay { get; set; }

        internal static Mode Native(Vector2Int desktop) =>
            new Mode(FullScreenMode.FullScreenWindow, desktop.x, desktop.y);

        internal readonly struct Mode
        {
            internal readonly FullScreenMode Window;
            internal readonly int Width, Height;

            internal Mode(FullScreenMode window, int width, int height)
            {
                Window = window;
                Width = width;
                Height = height;
            }

            internal static Mode Current => new Mode(Screen.fullScreenMode, Screen.width, Screen.height);
            internal Vector2Int Size => new Vector2Int(Width, Height);

            internal bool Matches(Mode other) => Window == other.Window && Width == other.Width && Height == other.Height;

            internal bool Fits(Vector2Int desktop) =>
                Width > 0 && Height > 0 && Width <= desktop.x && Height <= desktop.y;

            internal bool CanKeep(Vector2Int desktop) =>
                Window is FullScreenMode.Windowed or FullScreenMode.FullScreenWindow
                && Fits(desktop) && !BrokenDeckSize(Size, desktop);

            internal Mode ForDesktop(Vector2Int desktop) => CanKeep(desktop) ? this : Native(desktop);

            internal void Apply() => Screen.SetResolution(Width, Height, Window);

            internal void Save(Vector2Int desktop)
            {
                PlayerPreferences.Set(PlayerPreference.WindowMode, (int)Window);
                PlayerPreferences.Set(PlayerPreference.Width, Width);
                PlayerPreferences.Set(PlayerPreference.Height, Height);
                // Native and legacy borderless selections follow the desktop after docking.
                PlayerPreferences.Set(PlayerPreference.CustomBorderless,
                    Window == FullScreenMode.FullScreenWindow && !Matches(Native(desktop)) ? 1 : 0);
                PlayerPreferences.Save();
            }
        }

        internal static Vector2Int DesktopSize(DisplayInfo display)
        {
            var size = new Vector2Int(display.width, display.height);
            if (size.x <= 0 || size.y <= 0)
            {
                var fallback = Screen.currentResolution;
                size = new Vector2Int(fallback.width, fallback.height);
            }
            return ResolveDesktop(size, isSteamDeck);
        }

        internal static Vector2Int ResolveDesktop(Vector2Int size, bool steamDeck) =>
            steamDeck && size.x == 800 && size.y is 800 or 1280 ? DeckPanel : size;

        private static bool BrokenDeckSize(Vector2Int size, Vector2Int desktop) =>
            desktop == DeckPanel && size.x == 800 && size.y is 800 or 1280;

        internal static Vector2Int[] Resolutions(DisplayInfo display, Mode current, Mode selection)
        {
            // DisplayInfo.resolutions can throw NotSupportedException even on Windows.
            return Resolutions(DesktopSize(display), current, selection, Screen.resolutions);
        }

        internal static Vector2Int[] Resolutions(Vector2Int desktop, Mode current, Mode selection, Resolution[] reported)
        {
            var sizes = reported.Select(r => new Vector2Int(r.width, r.height));
            // Some handhelds enumerate only one mode. Both window types support a scaled client.
            if (desktop == DeckPanel) sizes = sizes.Append(Hd);
            return sizes
                .Append(desktop)
                // Window clients can have sizes absent from the fullscreen mode list.
                .Append(current.Size)
                .Append(selection.Size)
                .Where(r => r.x > 0 && r.y > 0 && r.x <= desktop.x && r.y <= desktop.y && !BrokenDeckSize(r, desktop))
                .Distinct().OrderBy(r => r.x).ThenBy(r => r.y).ToArray();
        }

        internal static void ApplySaved(bool steamDeck)
        {
            LogHdr("Startup");
            isSteamDeck = steamDeck;
            var current = Mode.Current;
            int window = PlayerPreferences.Get(PlayerPreference.WindowMode);
            var desktop = DesktopSize(Screen.mainWindowDisplayInfo);
            Mode? saved = window == -1 ? null : new Mode((FullScreenMode)window,
                PlayerPreferences.Get(PlayerPreference.Width), PlayerPreferences.Get(PlayerPreference.Height));
            var target = StartupMode(desktop, current, saved, PlayerPreferences.Enabled(PlayerPreference.CustomBorderless),
                Screen.resolutions);
            if (!target.Matches(current) && target.Fits(desktop)) target.Apply();
        }

        internal static System.Collections.IEnumerator CheckStartupHdr()
        {
            // Let the saved window mode take effect before checking the player's output.
            yield return null;
            LogHdr("First frame");
            var output = HDROutputSettings.main;
            if (output.available)
            {
                // Unity may already be switching to HDR when a saved Off needs to be restored.
                double deadline = Time.unscaledTimeAsDouble + 2;
                while (output.HDRModeChangeRequested && Time.unscaledTimeAsDouble < deadline)
                    yield return null;
                var key = HdrDisplayPreferences.Identify(WindowsSdrWhite.GameMonitor(), out _);
                ApplyHdrPreference(key, true);
            }

            yield return new WaitForSecondsRealtime(2);
            LogHdr("Startup result");
        }

        internal static void ApplyHdrPreference(string key, bool startup)
        {
            var output = HDROutputSettings.main;
            if (!CanSwitchHdr(output.available, output.HDRModeChangeRequested, SystemInfo.hdrDisplaySupportFlags, ConfirmingDisplay))
                return;
            // Preserve first-launch auto HDR. An unconfigured monitor hop leaves the current mode alone.
            bool enable = HdrDisplayPreferences.Enabled(key) ?? (startup || output.active);
            if (enable == output.active) return;
            output.RequestHDRModeChange(enable);
            LogHdr($"Requested HDR={enable} for {(startup ? "startup" : "monitor change")}");
        }

        internal static bool CanSwitchHdr(bool available, bool pending, HDRDisplaySupportFlags flags, bool confirming) =>
            available && !pending && !confirming && (flags & HDRDisplaySupportFlags.RuntimeSwitchable) != 0;

        internal static void ToggleDevelopmentHdr()
        {
            if (!Debug.isDebugBuild || Application.isEditor) return;
            var output = HDROutputSettings.main;
            if (!CanSwitchHdr(output.available, output.HDRModeChangeRequested, SystemInfo.hdrDisplaySupportFlags, ConfirmingDisplay))
            {
                LogHdr("F10 ignored");
                return;
            }
            bool enable = !output.active;
            output.RequestHDRModeChange(enable);
            LogHdr($"F10 requested HDR={enable}");
        }

        internal static void LogHdr(string reason)
        {
            if (Application.isEditor) return;

            var output = HDROutputSettings.main;
            var display = Screen.mainWindowDisplayInfo;
            string details = output.available
                ? $"pending={output.HDRModeChangeRequested}, gamut={output.displayColorGamut}, format={output.graphicsFormat}"
                : "HDR output unavailable";
            Debug.Log($"[CrowdPunch HDR] {reason} | available={output.available}, active={output.active}, {details}, "
                + $"display={display.name} ({display.width}x{display.height}), window={Screen.fullScreenMode} "
                + $"{Screen.width}x{Screen.height}, flags={SystemInfo.hdrDisplaySupportFlags}, "
                + $"API={SystemInfo.graphicsDeviceType}, GPU={SystemInfo.graphicsDeviceName}");
        }

        internal static Mode StartupMode(Vector2Int desktop, Mode current, Mode? saved, bool customBorderless,
            Resolution[] reported)
        {
            var mode = saved ?? current;
            if (BrokenDeckSize(mode.Size, desktop)) return Native(desktop);
            if (!saved.HasValue) return current;
            if (mode.Window == FullScreenMode.FullScreenWindow && !customBorderless) return Native(desktop);
            // Allow OS-adjusted window sizes without restoring a corrupt, tiny client.
            if (!mode.Matches(current) && !(desktop == DeckPanel && mode.Size == Hd)
                && !reported.Any(r => r.width <= mode.Width && r.height <= mode.Height))
                return Native(desktop);
            return mode.ForDesktop(desktop);
        }

        internal static void ApplyTiming()
        {
            QualitySettings.vSyncCount = PlayerPreferences.Get(PlayerPreference.VSync);
            Application.targetFrameRate = PlayerPreferences.Get(PlayerPreference.FrameLimit);
        }
    }
}
