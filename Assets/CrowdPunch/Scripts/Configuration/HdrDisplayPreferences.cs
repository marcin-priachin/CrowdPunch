using UnityEngine;

namespace CrowdPunch.Configuration
{
    // Machine-local settings, independent of the campaign, Steam account and Cloud payload.
    internal static class HdrDisplayPreferences
    {
        internal static string KeyFor(string devicePath) => string.IsNullOrWhiteSpace(devicePath)
            ? null
            : "CrowdPunch.Settings.HDR." + Hash128.Compute(devicePath.Trim().ToUpperInvariant());

        internal static string Identify(System.IntPtr monitor, out int windowsWhite)
        {
            windowsWhite = WindowsSdrWhite.ReadNits(monitor, out var path);
#if !UNITY_STANDALONE_WIN && !UNITY_EDITOR_WIN
            // Unity exposes a display name but no Windows device path on other platforms.
            var displays = new System.Collections.Generic.List<DisplayInfo>();
            Screen.GetDisplayLayout(displays);
            string name = Screen.mainWindowDisplayInfo.name;
            int matches = 0;
            foreach (var display in displays)
                if (display.name == name) matches++;
            if (matches == 1) path = name;
#endif
            return KeyFor(path);
        }

        internal static bool? Enabled(string key) => Read(key, ".Enabled", 0, 1) switch
        {
            0 => false,
            1 => true,
            _ => null
        };

        internal static void SaveEnabled(string key, bool? enabled)
        {
            if (key == null) return;
            Write(key + ".Enabled", enabled.HasValue ? (enabled.Value ? 1 : 0) : (int?)null);
            PlayerPreferences.Save();
        }

        internal static void SaveCalibration(string key, int? scene, int? ui, int? peak)
        {
            if (key == null) return;
            Write(key + ".Scene", scene);
            Write(key + ".UI", ui);
            Write(key + ".Peak", peak);
            PlayerPreferences.Save();
        }

        internal static (int? scene, int? ui, int? peak) LoadCalibration(string key) =>
            (Read(key, ".Scene", MinScene, MaxWhite), Read(key, ".UI", MinUi, MaxWhite),
                Read(key, ".Peak", MinPeak, MaxPeak));

        internal const int MinScene = 100, MinUi = 50, MaxWhite = 500, MinPeak = 250, MaxPeak = 5000;

        private static int? Read(string key, string suffix, int min, int max)
        {
            if (key == null) return null;
            int value = PlayerPrefs.GetInt(key + suffix, -1);
            return value >= min && value <= max ? value : (int?)null;
        }

        // A missing value follows the display on every launch, even if its reported limits change.
        private static void Write(string key, int? value)
        {
            if (value.HasValue) PlayerPrefs.SetInt(key, value.Value);
            else PlayerPrefs.DeleteKey(key);
        }
    }
}
