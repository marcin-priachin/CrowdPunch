using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Tests.Editor
{
    public sealed class SteamIntegrationTests
    {
        [Test]
        public void SettingsRowReservesSpaceForAnUnselectedLongChoice()
        {
            var root = new GameObject("Settings layout test", typeof(RectTransform));
            const string shortChoice = "Short";
            const string longChoice = "This is a longer choice that needs more room than the default setting";
            try
            {
                var layout = new RingsideSettingsLayout((RectTransform)root.transform, new[] { "Display" }, (_, _) => { });
                var row = layout.AddRow("Window Mode", shortChoice, () => { }, out var value,
                    new[] { shortChoice, longChoice }, arrows: true);
                layout.AddArrows(row, _ => { });
                var label = (LocalizedUiLabel)value;
                var rect = label.rectTransform;
                var left = row.transform.Find("<").GetComponent<RectTransform>();
                var right = row.transform.Find(">").GetComponent<RectTransform>();
                Assert.That(rect.rect.height, Is.GreaterThanOrEqualTo(label.HeightForWidth(rect.rect.width, longChoice)));
                Assert.That(rect.anchoredPosition.x, Is.GreaterThan(left.anchoredPosition.x + left.rect.width));
                Assert.That(rect.anchoredPosition.x + rect.rect.width, Is.LessThan(right.anchoredPosition.x));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [TestCase("arabic", "ar")]
        [TestCase("bulgarian", "bg")]
        [TestCase("schinese", "zh-CN")]
        [TestCase("tchinese", "zh-TW")]
        [TestCase("czech", "cs")]
        [TestCase("danish", "da")]
        [TestCase("dutch", "nl")]
        [TestCase("finnish", "fi")]
        [TestCase("french", "fr")]
        [TestCase("german", "de")]
        [TestCase("greek", "el")]
        [TestCase("hungarian", "hu")]
        [TestCase("indonesian", "id")]
        [TestCase("italian", "it")]
        [TestCase("japanese", "ja")]
        [TestCase("koreana", "ko")]
        [TestCase("malay", "ms")]
        [TestCase("norwegian", "nb")]
        [TestCase("polish", "pl")]
        [TestCase("portuguese", "pt-PT")]
        [TestCase("brazilian", "pt-BR")]
        [TestCase("romanian", "ro")]
        [TestCase("russian", "ru")]
        [TestCase("spanish", "es-ES")]
        [TestCase("latam", "es-419")]
        [TestCase("swedish", "sv")]
        [TestCase("thai", "th")]
        [TestCase("turkish", "tr")]
        [TestCase("ukrainian", "uk")]
        [TestCase("vietnamese", "vi")]
        [TestCase("english", "en")]
        [TestCase("unrecognized", "en")]
        [TestCase(null, "en")]
        public void SteamLanguageChoosesSupportedLocale(string language, string expected)
        {
            Assert.That(SteamLocaleSelector.LocaleCode(language), Is.EqualTo(expected));
            Assert.That(LocalizationEditorSettings.GetLocale(expected), Is.Not.Null);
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
        public void EveryUiLocaleHasAllTranslationsAndFormatArguments()
        {
            var collection = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName);
            Assert.That(collection, Is.Not.Null);
            Assert.That(collection.StringTables.Count, Is.EqualTo(31));
            Assert.That(collection.SharedData.Entries.Count, Is.GreaterThan(100));

            var arguments = new Regex(@"\{\d+(?::[^}]+)?\}");
            foreach (var table in collection.StringTables)
            foreach (var entry in collection.SharedData.Entries)
            {
                string context = $"{table.LocaleIdentifier}: {entry.Key}";
                string translation = table.GetEntry(entry.Id)?.LocalizedValue;
                Assert.That(translation, Is.Not.Null.And.Not.Empty, context);
                Assert.That(arguments.Matches(translation).Select(match => match.Value),
                    Is.EquivalentTo(arguments.Matches(entry.Key).Select(match => match.Value)), context);
            }
        }

#if UNITY_EDITOR_WIN
        [Test]
        public void ArabicLabelJoinsLettersAndKeepsMixedDirectionNumbersReadable()
        {
            string shaped = ArabicUiText.Shape("\u0627\u0644\u0645\u0631\u062D\u0644\u0629 2026");

            Assert.That(shaped, Does.StartWith("2026"));
            Assert.That(shaped.Any(character => character is >= '\uFE70' and <= '\uFEFF'), Is.True);
        }
#endif
    }
}
