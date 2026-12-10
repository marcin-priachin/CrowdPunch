using System.Collections.Generic;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEditor.Localization;

namespace CrowdPunch.Tests.Editor
{
    public sealed class SteamIntegrationTests
    {
        [TestCase("polish", "pl")]
        [TestCase("english", "en")]
        [TestCase("unrecognized", "en")]
        [TestCase(null, "en")]
        public void SteamLanguageChoosesSupportedLocale(string language, string expected)
        {
            Assert.That(SteamLocaleSelector.LocaleCode(language), Is.EqualTo(expected));
        }

        [TestCase(false, false, false, true, false, 0f)]
        [TestCase(false, false, false, false, false, 1f)]
        [TestCase(true, false, false, false, false, 0f)]
        [TestCase(false, true, false, false, false, 0f)]
        [TestCase(false, true, true, true, false, 1f)]
        [TestCase(false, false, false, true, true, 0f)]
        [TestCase(false, false, false, false, true, .25f)]
        public void OverlayPauseComposesWithExistingTimeControl(bool paused, bool transitioning, bool warmup,
            bool overlay, bool levelClear, float expected)
        {
            float scale = FeedbackTimeController.ResolvePlaybackScale(1f, paused, transitioning, warmup,
                overlay, levelClear, clearSlowMotion: levelClear, .25f, 10d, 0d, 0d, 1f);
            Assert.That(scale, Is.EqualTo(expected));
        }

        [Test]
        public void MockDeliversBothOverlayEdgesThroughCallbackPump()
        {
            var events = new List<bool>();
            var mock = new MockSteamSession("polish", secondUser: true, fail: false, events.Add);
            mock.EnqueueOverlay(true);
            mock.EnqueueOverlay(false);
            Assert.That(events, Is.Empty);
            mock.PumpCallbacks();
            mock.PumpCallbacks();
            Assert.That(events, Is.EqualTo(new[] { true, false }));
            Assert.That(mock.AccountId, Is.EqualTo(2UL));
            Assert.That(mock.ConnectedControllers, Is.EqualTo(new[] { "Xbox (simulated)" }));
            mock.ToggleController();
            Assert.That(mock.ConnectedControllers, Is.Empty);
        }

        [Test]
        public void EveryEnglishUiEntryHasAPolishTranslation()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName);
            Assert.That(collection, Is.Not.Null);
            Assert.That(collection.StringTables.Count, Is.EqualTo(2));
            Assert.That(collection.SharedData.Entries.Count, Is.GreaterThan(100));
            foreach (var table in collection.StringTables)
            foreach (var entry in collection.SharedData.Entries)
                Assert.That(table.GetEntry(entry.Id)?.LocalizedValue, Is.Not.Null.And.Not.Empty,
                    $"{table.LocaleIdentifier}: {entry.Key}");
        }
    }
}
