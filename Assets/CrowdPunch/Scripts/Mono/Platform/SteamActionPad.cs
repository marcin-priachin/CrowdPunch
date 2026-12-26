using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace CrowdPunch.Mono.Platform
{
    // PLAYER-010: keep the Gamepad contract for stick processing, ownership, disconnects
    // and Nice Vibrations. The ordinary Gamepad controls stay neutral, so a saved
    // <Gamepad>/... override cannot reinterpret an already remapped Steam action.
    [InputControlLayout(stateType = typeof(SteamPadState), displayName = "Steam Input")]
    internal sealed class SteamActionPad : Gamepad
    {
        internal ControllerGlyphs Glyphs { get; set; }
        internal bool OwnsInput { get; set; }
        internal Func<bool> OpenBindings;
        internal Func<bool> HasGyroBinding;
        internal Action<float, float> Vibrate;
        private float low, high;
        private bool paused;

        internal static void Register() => InputSystem.RegisterLayout<SteamActionPad>();

        public override void SetMotorSpeeds(float lowFrequency, float highFrequency)
        {
            low = Mathf.Clamp01(lowFrequency);
            high = Mathf.Clamp01(highFrequency);
            if (!paused) Vibrate?.Invoke(low, high);
        }

        public override void PauseHaptics()
        {
            paused = true;
            Vibrate?.Invoke(0, 0);
        }

        public override void ResumeHaptics()
        {
            paused = false;
            Vibrate?.Invoke(low, high);
        }

        public override void ResetHaptics()
        {
            paused = false;
            SetMotorSpeeds(0, 0);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SteamPadState : IInputStateTypeInfo
    {
        public FourCC format => GamepadState.Format;
        // Reserve the inherited Gamepad layout, including its stock sticks and triggers.
        private GamepadState gamepad;

        [InputControl(layout = "Stick", processors = "stickDeadzone")]
        public Vector2 move;
        [InputControl(layout = "Stick", processors = "stickDeadzone")]
        public Vector2 rotate;
        [InputControl(layout = "Button")]
        public float punchPressure;
        [InputControl(layout = "Button")]
        public float dashPressure;
        [InputControl(layout = "Stick", processors = "stickDeadzone")]
        public Vector2 navigate;
        [InputControl(layout = "Stick", processors = "stickDeadzone")]
        public Vector2 navigateRight;

        [InputControl(name = "punch", layout = "Button", bit = 0)]
        [InputControl(name = "dash", layout = "Button", bit = 1)]
        [InputControl(name = "pause", layout = "Button", bit = 2)]
        [InputControl(name = "confirm", layout = "Button", bit = 3, usage = "Submit")]
        [InputControl(name = "menuBack", layout = "Button", bit = 4, usage = "Cancel")]
        [InputControl(name = "focusChapters", layout = "Button", bit = 5)]
        [InputControl(name = "previousChapter", layout = "Button", bit = 6)]
        [InputControl(name = "nextChapter", layout = "Button", bit = 7)]
        [InputControl(name = "menuUp", layout = "Button", bit = 8)]
        [InputControl(name = "menuDown", layout = "Button", bit = 9)]
        [InputControl(name = "menuLeft", layout = "Button", bit = 10)]
        [InputControl(name = "menuRight", layout = "Button", bit = 11)]
        [InputControl(name = "resume", layout = "Button", bit = 12)]
        public uint buttons;

        [InputControl(layout = "Axis")]
        public float gyroLook;

        internal bool SameAs(in SteamPadState other) =>
            buttons == other.buttons && gyroLook == other.gyroLook && move.Equals(other.move) && rotate.Equals(other.rotate)
            && punchPressure == other.punchPressure && dashPressure == other.dashPressure
            && navigate.Equals(other.navigate) && navigateRight.Equals(other.navigateRight);
    }
}
