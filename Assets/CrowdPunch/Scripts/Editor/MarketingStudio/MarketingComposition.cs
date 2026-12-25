using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CrowdPunch.Editor.Marketing
{
    // Serialized keys. Append new formats so existing art direction stays attached.
    public enum Format
    {
        Header, Small, Main, Vertical, Page, BroadcastLeft, BroadcastRight,
        Banner, Square, Story, Social, EndCard, Closeup,
        LibraryCapsule, LibraryHeader, LibraryHero, LibraryLogo,
        Shortcut512, Shortcut256, AppIcon, YouTubeBanner
    }

    public readonly struct Output
    {
        public readonly Format Key;
        public readonly string Name, Guide;
        public readonly int Width, Height;
        public string Label => $"{Name}    {Width} x {Height}";

        private Output(Format key, string name, int width, int height, string guide)
        {
            Key = key;
            Name = name;
            Width = width;
            Height = height;
            Guide = guide;
        }

        const string Capsule = "Use key art and a legible logo. Leave out reviews, scores and awards.";
        public static readonly Output Closeup = new(Format.Closeup, "Close-up", 1443, 1116,
            "Use this crop for character art. Export separately with Export current.");
        public static readonly Output Hero = new(Format.LibraryHero, "Library Hero", 3840, 1240,
            "Keep faces inside the centred 860 x 380 guide. The logo preview is never exported with the artwork.");
        public static readonly Output Logo = new(Format.LibraryLogo, "Library Logo", 1280, 720,
            "Only title layers render on this transparent canvas. Adjust the aspect ratio under Camera, lights & backdrop.");
        public static readonly Output[] Library =
        {
            new(Format.LibraryCapsule, "Library Capsule", 600, 900, "Show key art and the game title only. Check the title at half size."),
            new(Format.LibraryHeader, "Library Header", 920, 430, "Match the Library Capsule and keep the title legible."),
            Hero, Logo
        };
        public static readonly Output[] Standard =
        {
            new(Format.Header, "Steam Header", 920, 430, "Lead with the brand. Check the wordmark against the key art."),
            new(Format.Small, "Steam Small", 462, 174, "Let the logo fill the capsule. Check readability in the thumbnail."),
            new(Format.Main, "Steam Main", 1232, 706, Capsule),
            new(Format.Vertical, "Steam Vertical", 748, 896, Capsule),
            new(Format.Page, "Steam Page Background", 1438, 810, "Keep contrast low and the centre quiet. Steam adds a blue tint and fades the edges."),
            new(Format.BroadcastLeft, "Broadcast Left", 199, 433, "Video on the right. Pair with Broadcast Right."),
            new(Format.BroadcastRight, "Broadcast Right", 199, 433, "Video on the left. Pair with Broadcast Left."),
            new(Format.Banner, "Wide Banner", 1500, 500, "Check the edges for cropping."),
            new(Format.Square, "Social Square", 1080, 1080, "Keep the main subject readable at phone size."),
            new(Format.Story, "Social Story", 1080, 1920, "Leave room at the top and bottom for app controls."),
            new(Format.Social, "Social Landscape", 1200, 630, "Keep the title clear at thumbnail size."),
            new(Format.EndCard, "Trailer End Card", 1920, 1080, "Keep the title and call to action inside the guides.")
        };
        public static readonly Output[] Icons =
        {
            new(Format.Shortcut512, "Steam Shortcut", 512, 512, "Master icon. Keep the silhouette clear at 16 px. The smaller formats follow this layout until overridden."),
            new(Format.Shortcut256, "Steam Shortcut", 256, 256, "Exports a PNG and an ICO with 256, 128, 64, 32 and 16 px images."),
            new(Format.AppIcon, "Steam App Icon", 184, 184, "Opaque JPG. To use this version, clear Steam's shortcut conversion checkbox and upload the JPG separately.")
        };
        public static readonly Output YouTubeBanner = new(Format.YouTubeBanner, "YouTube Banner", 2048, 1152,
            "Keep the title and logo centered for mobile cropping.");
        public static readonly Output[] All = Standard.Append(YouTubeBanner).Concat(Library).Concat(Icons).ToArray();

        public bool IsLibrary => Key is Format.LibraryCapsule or Format.LibraryHeader or Format.LibraryHero or Format.LibraryLogo;
        public bool IsIcon => Key is Format.Shortcut512 or Format.Shortcut256 or Format.AppIcon;
        public bool FixedSize => IsLibrary || IsIcon || Key == Format.YouTubeBanner;
        public string Encoding => Key == Format.AppIcon ? "JPG" : Key == Format.Shortcut256 ? "PNG + ICO" : "PNG";

        public Output Resolve(MarketingComposition art)
        {
            if (Key != Format.LibraryLogo) return this;
            float ratio = Mathf.Clamp(art.logoAspect, .25f, 8f);
            return new Output(Key, Name, Mathf.Min(Logo.Width, Mathf.RoundToInt(Logo.Height * ratio)),
                Mathf.Min(Logo.Height, Mathf.RoundToInt(Logo.Width / ratio)), Guide);
        }
    }

    public enum LayerKind { Model, Image, Text }
    public enum LibraryRole { Automatic, Title, Exclude }

    [Serializable]
    public sealed class Placement
    {
        public Format format;
        public bool visible = true;
        public Vector2 center = new(.5f, .5f);
        public float height = .5f;
        public float tilt;
        public Vector3 rotation;
        public Placement Copy(Format key) => new()
        {
            format = key, visible = visible, center = center, height = height, tilt = tilt, rotation = rotation
        };
    }

    [Serializable]
    public sealed class Framing
    {
        public Format format;
        public Vector2 pan, angle;
        public float zoom = 1, fieldOfView;
        public Color wash = Color.clear;
        public Framing Copy(Format key) => new()
        {
            format = key, pan = pan, angle = angle, zoom = zoom, fieldOfView = fieldOfView, wash = wash
        };
    }

    [Serializable]
    public sealed class BonePose
    {
        public string path;
        public Vector3 offset;
    }

    [Serializable]
    public sealed class ArtLayer
    {
        public string label;
        public LayerKind kind;
        public LibraryRole libraryRole;
        public GameObject model;
        public AnimationClip clip;
        public float time;
        public float smoothNormals;
        public bool correctPose, subdivide, fighterFinish;
        public float volume = .55f, relax = .55f, eyeLight = .8f, foldRepair;
        public Vector2 gaze;
        public List<BonePose> bones = new();
        public Texture2D image;
        public float defocus;
        public bool redAsAlpha;
        public Font font;
        public string text = "CROWD PUNCH";
        public float spacing, stretch = 1;
        public Color tint = Color.white, bottom = Color.white;
        public Color ink = new(.07f, .03f, .15f);
        public float outline, shadow;
        public Placement layout = new();
        public List<Placement> overrides = new();
        public Placement At(Format key, float aspect = 1280f / 720)
        {
            var local = overrides.Find(p => p.format == key);
            if (local != null) return local;
            if (key == Format.YouTubeBanner) return At(Format.EndCard).Copy(key);
            if (key == Format.Shortcut512) return At(Format.Square).Copy(key);
            if (key is Format.Shortcut256 or Format.AppIcon) return At(Format.Shortcut512).Copy(key);
            return SteamLibrary.StartingLayout(this, key, aspect) ?? layout;
        }

        public Placement At(Output output) => At(output.Key, (float)output.Width / output.Height);

        public Placement Editable(Output output)
        {
            var p = At(output);
            if (p != layout && !overrides.Contains(p)) overrides.Add(p);
            return p;
        }
    }

    public sealed class MarketingComposition : ScriptableObject
    {
        public const string Folder = "Assets/CrowdPunch/Scripts/Editor/MarketingStudio";
        public const string Typeface = "Assets/CrowdPunch/UI/Bangers/Bangers-Regular.ttf";
        public bool preset;
        public float logoAspect = 1280f / 720;
        public Vector2 heroOffset;
        public Color core = new(1, .53f, .13f), edge = new(.58f, .04f, .2f);
        public Vector2 focus = new(.6f, .55f);
        public float rays = .25f, dots = .18f;
        public Vector2 lightAngle = new(35, -35);
        public Color keyColor = Color.white, rimColor = new(1, .75f, .32f);
        public float power = 1, fill = .42f, rim = .6f;
        public bool crispLighting;
        public bool portraitLighting, supersample, matteCartoon;
        public Vector2 fillAngle = new(12, 48), rimAngle = new(22, 130);
        public Color fillColor = new(.95f, .97f, 1);
        public float softness = .12f, highlights = .6f;
        public float shadowStrength = .65f, textureDetail = .65f;
        public Framing cameraFrame = new();
        public List<Framing> frames = new();
        public List<ArtLayer> layers = new();
        public Framing Frame(Format key) => frames.Find(p => p.format == key) ?? key switch
        {
            Format.Shortcut512 => Frame(Format.Square),
            Format.Shortcut256 or Format.AppIcon => Frame(Format.Shortcut512),
            _ => cameraFrame
        };
    }
}
