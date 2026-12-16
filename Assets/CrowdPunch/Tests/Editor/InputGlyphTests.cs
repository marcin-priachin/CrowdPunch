using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.UI;
using NUnit.Framework;

namespace CrowdPunch.Tests.Editor
{
    public sealed class InputGlyphTests
    {
        [TestCase("Switch", "k_EInputActionOrigin_Switch_A", "East")]
        [TestCase("Switch2", "k_EInputActionOrigin_Switch2_X", "North")]
        [TestCase("PlayStation", "k_EInputActionOrigin_PS5_X", "South")]
        [TestCase("PlayStation", "k_EInputActionOrigin_PS4_Square", "West")]
        [TestCase("SteamDeck", "k_EInputActionOrigin_SteamDeck_Y", "North")]
        public void SteamFaceOriginsChoosePhysicalButtons(string family, string origin, string expected)
        {
            var profile = System.Enum.Parse<GlyphFamily>(family);
            Assert.That(ControllerGlyphs.FaceForOrigin(profile, origin, FaceButton.South).ToString(), Is.EqualTo(expected));
        }

        [TestCase(1, 0, false, "Xbox")]
        [TestCase(1, 1, false, "PlayStation")]
        [TestCase(2, 2, false, "PlayStation")]
        [TestCase(2, 2, true, "Generic")]
        [TestCase(2, 1, false, "Generic")]
        public void EmulatedDevicesUseFamilyOnlyWhenTheMappingIsClear(int unity, int steam, bool mixed, string expected)
        {
            var first = new ControllerGlyphs(GlyphFamily.PlayStation, FaceButton.West);
            var selected = ControllerGlyphs.ResolveEmulated(unity, steam, first, mixed);
            Assert.That(selected.Family.ToString(), Is.EqualTo(expected));
            if (selected.Family == GlyphFamily.PlayStation) Assert.That(selected.Confirm, Is.EqualTo(FaceButton.West));
        }

        [TestCase("Keyboard", "keyboard_enter", "keyboard_escape", "keyboard_y")]
        [TestCase("Generic", "generic_button_circle", "generic_button_circle", "generic_button_circle")]
        [TestCase("Xbox", "xbox_button_a", "xbox_button_b", "xbox_button_y")]
        [TestCase("PlayStation", "playstation_button_cross", "playstation_button_circle", "playstation_button_triangle")]
        [TestCase("Switch", "switch_button_b", "switch_button_a", "switch_button_x")]
        [TestCase("Switch2", "switch_button_b", "switch_button_a", "switch_button_x")]
        [TestCase("SteamController", "steam_button_a", "steam_button_b", "steam_button_y")]
        [TestCase("SteamDeck", "steamdeck_button_a", "steamdeck_button_b", "steamdeck_button_y")]
        [TestCase("SteamFrame", "frame_button_a", "frame_button_b", "frame_button_y")]
        public void AtlasHasKenneyNavigationAndFaceGlyphs(string family, string confirm, string back, string chapters)
        {
            var atlas = InputGlyphAtlas.Shared;
            var type = System.Enum.Parse<GlyphFamily>(family);
            var profile = new ControllerGlyphs(type);
            Assert.That(atlas.Navigation(type, horizontal: false), Is.Not.Null);
            Assert.That(atlas.Navigation(type, horizontal: true), Is.Not.Null);
            Assert.That(atlas.Confirm(profile).name, Is.EqualTo(confirm));
            Assert.That(atlas.Back(profile).name, Is.EqualTo(back));
            Assert.That(atlas.Chapters(profile).name, Is.EqualTo(chapters));
            if (type == GlyphFamily.Generic)
                Assert.That(atlas.FaceMarker.name, Is.EqualTo("generic_button_circle_outline"));
        }
    }
}
