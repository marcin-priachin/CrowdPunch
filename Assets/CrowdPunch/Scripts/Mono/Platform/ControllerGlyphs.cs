using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Switch;
using UnityEngine.InputSystem.XInput;

namespace CrowdPunch.Mono.Platform
{
    internal enum GlyphFamily { Keyboard, Generic, Xbox, PlayStation, Switch, Switch2, SteamController, SteamDeck, SteamFrame, MobileTouch }
    internal enum FaceButton { South, East, North, West }

    internal readonly struct ControllerGlyphs : IEquatable<ControllerGlyphs>
    {
        internal ControllerGlyphs(GlyphFamily family, FaceButton confirm = FaceButton.South,
            FaceButton back = FaceButton.East, FaceButton chapters = FaceButton.North,
            Texture2D confirmIcon = null, Texture2D backIcon = null, Texture2D chaptersIcon = null)
        {
            Family = family;
            Confirm = confirm;
            Back = back;
            Chapters = chapters;
            ConfirmIcon = confirmIcon;
            BackIcon = backIcon;
            ChaptersIcon = chaptersIcon;
        }

        internal GlyphFamily Family { get; }
        internal FaceButton Confirm { get; }
        internal FaceButton Back { get; }
        internal FaceButton Chapters { get; }
        internal Texture2D ConfirmIcon { get; }
        internal Texture2D BackIcon { get; }
        internal Texture2D ChaptersIcon { get; }
        internal bool IsGamepad => Family != GlyphFamily.Keyboard;

        internal static ControllerGlyphs ForDevice(InputDevice device)
        {
            if (device is not Gamepad pad || !pad.added) return new ControllerGlyphs(GlyphFamily.Keyboard);
            if (pad is SteamActionPad native) return native.Glyphs;
            if (pad is DualShockGamepad) return new ControllerGlyphs(GlyphFamily.PlayStation);
            if (pad is SwitchProController) return new ControllerGlyphs(GlyphFamily.Switch);
            if (pad is XInputController)
                return PlatformSession.Current?.EmulatedGamepadGlyphs() ?? new ControllerGlyphs(GlyphFamily.Xbox);
            return new ControllerGlyphs(GlyphFamily.Generic);
        }

        // Unity's Windows XInput device exposes no slot number. A mix can only share glyphs
        // when all Unity devices in that backend can be accounted for and share a layout.
        internal static ControllerGlyphs ResolveEmulated(int unityXInputCount, int steamSlotCount,
            ControllerGlyphs first, bool differentLayouts)
        {
            if (steamSlotCount == 0) return new ControllerGlyphs(GlyphFamily.Xbox);
            return unityXInputCount == steamSlotCount && !differentLayouts
                ? first : new ControllerGlyphs(GlyphFamily.Generic);
        }

        internal static FaceButton FaceForOrigin(GlyphFamily family, string origin, FaceButton fallback)
        {
            string button = origin.Substring(origin.LastIndexOf('_') + 1);
            return family switch
            {
                GlyphFamily.PlayStation => button switch
                {
                    "X" or "Cross" => FaceButton.South, "Circle" => FaceButton.East,
                    "Triangle" => FaceButton.North, "Square" => FaceButton.West, _ => fallback
                },
                GlyphFamily.Switch or GlyphFamily.Switch2 => button switch
                {
                    "B" => FaceButton.South, "A" => FaceButton.East,
                    "X" => FaceButton.North, "Y" => FaceButton.West, _ => fallback
                },
                _ => button switch
                {
                    "A" => FaceButton.South, "B" => FaceButton.East,
                    "Y" => FaceButton.North, "X" => FaceButton.West, _ => fallback
                }
            };
        }

        public bool Equals(ControllerGlyphs other) => Family == other.Family && Confirm == other.Confirm
            && Back == other.Back && Chapters == other.Chapters
            && ConfirmIcon == other.ConfirmIcon && BackIcon == other.BackIcon && ChaptersIcon == other.ChaptersIcon;
        public override bool Equals(object obj) => obj is ControllerGlyphs other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Family, Confirm, Back, Chapters, ConfirmIcon, BackIcon, ChaptersIcon);
    }
}
