using System;
using CrowdPunch.Mono.Platform;
using UnityEngine;

namespace CrowdPunch.Mono.UI
{
    internal sealed class InputGlyphAtlas : ScriptableObject
    {
        [Serializable]
        private struct ControllerSet
        {
            public GlyphFamily family;
            public Texture2D move, adjust, south, east, north, west;
        }

        [SerializeField] private ControllerSet[] controllers;
        [SerializeField] private Texture2D arrows, horizontalArrows, enter, escape, pageUp, pageDown, keyboardY, faceMarker;

        private static InputGlyphAtlas atlas;
        internal static InputGlyphAtlas Shared => atlas != null ? atlas : atlas = Resources.Load<InputGlyphAtlas>("InputGlyphAtlas");

        internal Texture2D Navigation(GlyphFamily family, bool horizontal) => family == GlyphFamily.Keyboard
            ? horizontal ? horizontalArrows : arrows
            : horizontal ? Find(family).adjust : Find(family).move;

        internal Texture2D Confirm(ControllerGlyphs profile) => profile.IsGamepad ? profile.ConfirmIcon ?? Face(profile.Family, profile.Confirm) : enter;
        internal Texture2D Back(ControllerGlyphs profile) => profile.IsGamepad ? profile.BackIcon ?? Face(profile.Family, profile.Back) : escape;
        internal Texture2D Chapters(ControllerGlyphs profile) => profile.IsGamepad ? profile.ChaptersIcon ?? Face(profile.Family, profile.Chapters) : keyboardY;
        internal Texture2D PageUp => pageUp;
        internal Texture2D PageDown => pageDown;
        internal Texture2D FaceMarker => faceMarker;

        private Texture2D Face(GlyphFamily family, FaceButton face)
        {
            ControllerSet set = Find(family);
            return face switch
            {
                FaceButton.South => set.south,
                FaceButton.East => set.east,
                FaceButton.North => set.north,
                _ => set.west
            };
        }

        private ControllerSet Find(GlyphFamily family)
        {
            foreach (var set in controllers)
                if (set.family == family) return set;
            return default;
        }
    }
}
