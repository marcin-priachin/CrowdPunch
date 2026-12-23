using System;
using UnityEngine;

namespace CrowdPunch.Editor.Marketing
{
    internal static class SteamLibrary
    {
        static bool Word(ArtLayer layer, string word) => layer.kind == LayerKind.Text &&
            string.Equals(layer.text?.Trim(), word, StringComparison.OrdinalIgnoreCase);

        static bool IsTitle(ArtLayer layer) => layer.kind != LayerKind.Model &&
            (layer.libraryRole == LibraryRole.Title || layer.libraryRole == LibraryRole.Automatic &&
                (Word(layer, "CROWD") || Word(layer, "PUNCH") || Word(layer, "CROWD PUNCH")));

        public static bool Includes(ArtLayer layer, Output output)
        {
            if (!output.IsLibrary) return true;
            if (layer.libraryRole == LibraryRole.Exclude) return false;
            if (IsTitle(layer)) return output.Key != Format.LibraryHero;
            return output.Key != Format.LibraryLogo && layer.kind != LayerKind.Text;
        }

        public static bool HasTitle(MarketingComposition art, Output output) => art.layers.Exists(l =>
            IsTitle(l) && l.tint.a > 0 && l.At(output).visible &&
            (l.kind == LayerKind.Image ? l.image != null : l.font && !string.IsNullOrWhiteSpace(l.text)));

        // Derive placements without writing back to the source assets. The first edit
        // stores an independent override, and resetting it restores the derived layout.
        public static Placement StartingLayout(ArtLayer layer, Format key, float aspect)
        {
            switch (key)
            {
                case Format.LibraryHeader:
                    return layer.At(Format.Header).Copy(key);
                case Format.LibraryCapsule:
                    var cover = layer.At(Format.Vertical).Copy(key);
                    if (layer.kind == LayerKind.Image && cover.height >= 1 && !layer.redAsAlpha) return cover;
                    if (IsTitle(layer))
                    {
                        cover.height *= .94f;
                        cover.center.y += .02f;
                    }
                    else
                    {
                        cover.height *= .86f;
                        cover.center.x = .5f + (cover.center.x - .5f) * 1.075f;
                        cover.center.y = .71f + (cover.center.y - .68f) * .86f;
                    }
                    return cover;
                case Format.LibraryHero:
                    return Hero(layer);
                case Format.LibraryLogo:
                    return Logo(layer, aspect);
                default:
                    return null;
            }
        }

        static Placement Hero(ArtLayer layer)
        {
            var closeup = layer.overrides.Find(p => p.format == Format.Closeup);
            var p = (closeup ?? layer.At(Format.Banner)).Copy(Format.LibraryHero);
            float aspect = (float)Output.Hero.Width / Output.Hero.Height;
            if (layer.kind == LayerKind.Image && layer.image && !layer.redAsAlpha && p.height >= 1 && p.center == Vector2.one * .5f)
            {
                float width = layer.stretch * layer.image.width / layer.image.height;
                p.height = Mathf.Max(p.height, 1.015f * aspect / width);
            }
            else if (closeup != null)
            {
                // Preserve contact between the punch, impact effects and airborne target.
                float horizontal = (float)Output.Closeup.Width / Output.Closeup.Height / aspect;
                p.center = new Vector2(.55f + (p.center.x - .66f) * horizontal * 1.05f,
                    .51f + (p.center.y - .49f) * 1.05f);
                p.height *= 1.05f;
            }
            return p;
        }

        static Placement Logo(ArtLayer layer, float aspect)
        {
            var p = layer.layout.Copy(Format.LibraryLogo);
            bool first = Word(layer, "CROWD");
            if (first || Word(layer, "PUNCH"))
            {
                float fit = Mathf.Min(1, aspect / 1.55f);
                p.center = new Vector2(first ? .486f : .51f, .5f + (first ? -.21f : .153f) * fit);
                p.height = (first ? .369f : .409f) * fit;
                p.tilt = 5;
            }
            else
            {
                float width = layer.image ? layer.stretch * layer.image.width / layer.image.height : 6f;
                p.center = Vector2.one * .5f;
                p.height = .86f * Mathf.Min(1, aspect / width);
                p.tilt = 0;
            }
            return p;
        }
    }
}
