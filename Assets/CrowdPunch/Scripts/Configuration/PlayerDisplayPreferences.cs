using System.Linq;
using UnityEngine;

namespace CrowdPunch.Configuration
{
    internal static class PlayerDisplayPreferences
    {
        internal static Mode DefaultMode { get; private set; }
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

            internal bool Matches(Mode other) => Window == other.Window && Width == other.Width && Height == other.Height;

            internal bool Fits(Vector2Int desktop) =>
                Width > 0 && Height > 0 && Width <= desktop.x && Height <= desktop.y;

            internal bool CanKeep(Vector2Int desktop) =>
                Window is FullScreenMode.Windowed or FullScreenMode.FullScreenWindow && Fits(desktop);

            internal Mode ForDesktop(Vector2Int desktop) =>
                Window == FullScreenMode.Windowed && Fits(desktop) ? this
                    : new Mode(FullScreenMode.FullScreenWindow, desktop.x, desktop.y);

            internal void Apply() => Screen.SetResolution(Width, Height, Window);

            internal void Save()
            {
                PlayerPreferences.Set(PlayerPreference.WindowMode, (int)Window);
                PlayerPreferences.Set(PlayerPreference.Width, Width);
                PlayerPreferences.Set(PlayerPreference.Height, Height);
                PlayerPreferences.Save();
            }
        }

        internal static Vector2Int DesktopSize(DisplayInfo display)
        {
            if (display.width > 0 && display.height > 0) return new Vector2Int(display.width, display.height);
            var fallback = Screen.currentResolution;
            return new Vector2Int(fallback.width, fallback.height);
        }

        internal static Vector2Int[] Resolutions(DisplayInfo display, Mode current, Mode selection)
        {
            var desktop = DesktopSize(display);
            // DisplayInfo.resolutions can throw NotSupportedException even on Windows.
            return Screen.resolutions.Select(r => new Vector2Int(r.width, r.height))
                .Append(desktop)
                // Window clients can have sizes absent from the fullscreen mode list.
                .Append(new Vector2Int(current.Width, current.Height))
                .Append(new Vector2Int(selection.Width, selection.Height))
                .Where(r => r.x > 0 && r.y > 0 && r.x <= desktop.x && r.y <= desktop.y)
                .Distinct().OrderBy(r => r.x).ThenBy(r => r.y).ToArray();
        }

        internal static void ApplySaved()
        {
            DefaultMode = Mode.Current;
            ApplyTiming();
            int window = PlayerPreferences.Get(PlayerPreference.WindowMode);
            int width = PlayerPreferences.Get(PlayerPreference.Width);
            int height = PlayerPreferences.Get(PlayerPreference.Height);
            if (window == -1) return;
            var desktop = DesktopSize(Screen.mainWindowDisplayInfo);
            var saved = new Mode((FullScreenMode)window, width, height);
            // Allow OS-adjusted window sizes without restoring a corrupt, tiny client.
            if (saved.Window == FullScreenMode.Windowed && !saved.Matches(DefaultMode)
                && !Screen.resolutions.Any(r => r.width <= width && r.height <= height))
                saved = default;
            saved.ForDesktop(desktop).Apply();
        }

        internal static void ApplyTiming()
        {
            QualitySettings.vSyncCount = PlayerPreferences.Get(PlayerPreference.VSync);
            Application.targetFrameRate = PlayerPreferences.Get(PlayerPreference.FrameLimit);
        }
    }
}
