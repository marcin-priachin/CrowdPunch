using Lofelt.NiceVibrations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CrowdPunch.Configuration
{
    internal enum PlayerPreference
    {
        MouseSensitivity, ControllerSensitivity, ReverseMouse, ReverseController, StickDeadZone,
        Master, Music, Effects, CrowdImpacts, MenuSounds,
        CameraMotion, ReducedFlashes,
        VSync, FrameLimit, WindowMode, Width, Height, CustomBorderless,
        RenderScale, AntiAliasing, ReducedEffects, Haptics, GyroSensitivity
    }

    internal static class PlayerPreferences
    {
        internal static readonly int[] FrameRates = { -1, 30, 60, 90, 120, 144, 165, 240 };
        internal static readonly int[] RenderScales = { 100, 85, 70 };
        private const string Prefix = "CrowdPunch.Settings.";
        private static readonly int?[] Values = new int?[(int)PlayerPreference.GyroSensitivity + 1];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => System.Array.Clear(Values, 0, Values.Length);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyStartup()
        {
            AudioListener.volume = Gain(PlayerPreference.Master);
            HapticController.Init();
            HapticController.hapticsEnabled = Enabled(PlayerPreference.Haptics);
            PlayerDisplayPreferences.ApplyTiming();
        }

        internal static int Default(PlayerPreference option) => option switch
        {
            PlayerPreference.MouseSensitivity or PlayerPreference.ControllerSensitivity or PlayerPreference.Master
                or PlayerPreference.Music or PlayerPreference.Effects or PlayerPreference.CrowdImpacts
                or PlayerPreference.MenuSounds or PlayerPreference.RenderScale or PlayerPreference.GyroSensitivity => 100,
            PlayerPreference.StickDeadZone => Mathf.Clamp(Mathf.RoundToInt(InputSystem.settings.defaultDeadzoneMin * 100), 0, MaxDeadZone),
            PlayerPreference.VSync or PlayerPreference.CameraMotion or PlayerPreference.Haptics => 1,
            PlayerPreference.AntiAliasing => 2,
            PlayerPreference.FrameLimit or PlayerPreference.WindowMode => -1,
            _ => 0
        };

        internal static int MaxDeadZone => Mathf.Clamp(Mathf.CeilToInt(InputSystem.settings.defaultDeadzoneMax * 100) - 1, 0, 40);

        internal static int Validate(PlayerPreference option, int value)
        {
            bool valid = option switch
            {
                PlayerPreference.MouseSensitivity or PlayerPreference.ControllerSensitivity => value is >= 25 and <= 250,
                PlayerPreference.GyroSensitivity => value is >= 0 and <= 250,
                PlayerPreference.StickDeadZone => value >= 0 && value <= MaxDeadZone,
                PlayerPreference.Master or PlayerPreference.Music or PlayerPreference.Effects
                    or PlayerPreference.CrowdImpacts or PlayerPreference.MenuSounds => value is >= 0 and <= 100,
                PlayerPreference.FrameLimit => System.Array.IndexOf(FrameRates, value) >= 0,
                PlayerPreference.RenderScale => System.Array.IndexOf(RenderScales, value) >= 0,
                PlayerPreference.AntiAliasing => value is >= 0 and <= 2,
                PlayerPreference.WindowMode => value == -1 || value == (int)FullScreenMode.FullScreenWindow
                    || value == (int)FullScreenMode.Windowed,
                // ApplySaved checks the pair against the resolutions on this display.
                PlayerPreference.Width or PlayerPreference.Height => value >= 0,
                _ => value is 0 or 1
            };
            return valid ? value : Default(option);
        }

        internal static int Get(PlayerPreference option) => Values[(int)option] ??= Load(option);

        private static int Load(PlayerPreference option)
        {
            string key = Prefix + option;
            if (option == PlayerPreference.CameraMotion && !PlayerPrefs.HasKey(key)
                && (PlayerPrefs.GetInt(Prefix + "ReducedMotion") == 1 || PlayerPrefs.GetInt(Prefix + "ImpactMotion", 100) == 0))
            {
                PlayerPrefs.SetInt(key, 0);
                return 0;
            }
            int value = PlayerPrefs.GetInt(key, Default(option));
            // Old saves used -1 to inherit the quality preset. The shipped preset enabled VSync.
            if (option == PlayerPreference.VSync && value != 0 && value != 1)
            {
                value = Default(option);
                PlayerPrefs.SetInt(key, value);
            }
            return Validate(option, value);
        }

        internal static bool Enabled(PlayerPreference option) => Get(option) == 1;

        internal static float Gain(PlayerPreference option) => Get(option) / 100f;

        internal static Vector2 ReadStick(InputAction action, Vector2 value, out InputDevice device)
        {
            var control = action?.activeControl;
            device = control?.device;
            if (action == null || Get(PlayerPreference.StickDeadZone) == Default(PlayerPreference.StickDeadZone)) return value;
            if (control is StickControl stick && device is Gamepad) return ScaleStick(stick.ReadUnprocessedValue());
            if (control != null) return value;
            // The Input System can leave the action idle below its built-in dead zone.
            foreach (var bound in action.controls)
            {
                if (bound is not StickControl candidate || candidate.device is not Gamepad) continue;
                Vector2 raw = ScaleStick(candidate.ReadUnprocessedValue());
                if (raw.sqrMagnitude <= value.sqrMagnitude) continue;
                value = raw;
                device = candidate.device;
            }
            return value;
        }

        private static Vector2 ScaleStick(Vector2 value)
        {
            float magnitude = value.magnitude;
            if (magnitude <= 0f) return Vector2.zero;
            float max = Mathf.Max(.01f, InputSystem.settings.defaultDeadzoneMax);
            float min = Mathf.Min(Gain(PlayerPreference.StickDeadZone), max - .01f);
            return value / magnitude * Mathf.InverseLerp(min, max, magnitude);
        }

        internal static void Set(PlayerPreference option, int value)
        {
            value = Validate(option, value);
            if (value == Get(option)) return;
            Values[(int)option] = value;
            PlayerPrefs.SetInt(Prefix + option, value);
            if (option == PlayerPreference.Master) AudioListener.volume = Gain(option);
            if (option == PlayerPreference.Haptics) HapticController.hapticsEnabled = Enabled(option);
        }

        internal static string LoadBindings(string name) => PlayerPrefs.GetString(Prefix + "Binding." + name);

        internal static void SaveBindings(string name, string json) => PlayerPrefs.SetString(Prefix + "Binding." + name, json);

        internal static void Save() => PlayerPrefs.Save();
    }
}
