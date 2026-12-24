using CrowdPunch.Configuration;
using System.Linq;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrowdPunch.Tests
{
    public sealed class CreditsTests
    {
        // The regular EventSystem only registers itself in Play Mode.
        [ExecuteAlways]
        private sealed class TestEventSystem : EventSystem { }

        [Test]
        public void Loop007_CreditsAndReaderActionsHaveTranslations()
        {
            var tables = LocalizationEditorSettings.GetStringTableCollection(GameText.TableName).StringTables;
            Assert.That(tables.Count, Is.GreaterThanOrEqualTo(31));
            foreach (var table in tables)
                foreach (string key in new[] { "Credits", "Third-Party Licenses", "Scroll", "Next", "Previous", "Back",
                    "Game Design and Development", "Special Thanks",
                    "Player Character", "Characters and Animation", "Environments", "Visual Effects", "Technology", "Typefaces" })
                    Assert.That(table.GetEntry(key)?.LocalizedValue, Is.Not.Null.And.Not.Empty, table.name + " " + key);
        }

        [TestCase("   ")]
        [TestCase("Alex\nSam\nMorgan\nChris\nJordan\nRobin\nTaylor\nLee")]
        public void Loop007_LeadCreditComesFirstAndThanksOnlyAppearWhenFilled(string thanks)
        {
            var source = Resources.Load<CreditsSettings>("CreditsSettings");
            Assert.That(source, Is.Not.Null);
            var copy = Object.Instantiate(source);
            var root = new GameObject("Credits", typeof(RectTransform), typeof(Canvas));
            try
            {
                using var settings = new UnityEditor.SerializedObject(copy);
                settings.FindProperty("specialThanks").stringValue = thanks;
                settings.ApplyModifiedPropertiesWithoutUndo();
                var viewport = (RectTransform)root.transform;
                viewport.sizeDelta = new Vector2(1280, 800);
                new RingsideCredits(viewport, ControllerGlyphs.ForDevice(null), copy, () => { }, () => { });
                var roll = root.GetComponentInChildren<ScrollRect>().content;
                var rows = roll.GetComponentsInChildren<Text>();
                Assert.That(rows[0].name, Is.EqualTo("Game Design and Development"));
                Assert.That(rows[1].text, Is.EqualTo(source.GameDesignAndDevelopment));
                var names = rows.SingleOrDefault(label => label.name == "Special Thanks names");
                if (string.IsNullOrWhiteSpace(thanks))
                {
                    Assert.That(names, Is.Null);
                    Assert.That(rows.Any(label => label.name == "Special Thanks"), Is.False);
                }
                else
                {
                    Assert.That(names.text, Is.EqualTo(thanks));
                    Assert.That(names.rectTransform.rect.height, Is.GreaterThanOrEqualTo(names.preferredHeight));
                    Assert.That(rows[rows.Length - 3], Is.SameAs(names));
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(copy);
            }
        }

        [Test]
        public void Loop007_ReaderScrollsAndReturnsToCreditsWithFocusAndPosition()
        {
            var root = new GameObject("Credits test", typeof(RectTransform), typeof(Canvas));
            var previousSelection = EventSystem.current?.currentSelectedGameObject;
            try
            {
                if (EventSystem.current == null) root.AddComponent<TestEventSystem>();
                var viewport = (RectTransform)root.transform;
                viewport.sizeDelta = new Vector2(1280, 800);
                bool closed = false;
                var screen = new RingsideCredits(viewport, new ControllerGlyphs(GlyphFamily.Xbox),
                    Resources.Load<CreditsSettings>("CreditsSettings"), () => closed = true, () => { });
                var scroll = root.GetComponentInChildren<ScrollRect>();
                var open = screen.First;
                open.Select();
                Canvas.ForceUpdateCanvases();
                Move(MoveDirection.Down);
                float position = scroll.verticalNormalizedPosition;
                Assert.That(position, Is.LessThan(1));
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(open.gameObject));

                open.onClick.Invoke();
                Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Next"));
                Assert.That(scroll.content.name, Is.EqualTo("License"));
                Move(MoveDirection.Down);
                Assert.That(scroll.verticalNormalizedPosition, Is.LessThan(1));
                var sections = ThirdPartyNotices.Read();
                Assert.That(sections.Length, Is.GreaterThan(1));
                foreach (var section in sections)
                {
                    Assert.That(scroll.content.GetComponentsInChildren<Text>().Last().text,
                        Is.EqualTo(section.Substring(section.IndexOf('\n') + 1).Trim()));
                    screen.First.onClick.Invoke();
                    Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(1f).Within(.001f));
                }
                Move(MoveDirection.Left);
                Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Previous"));
                Move(MoveDirection.Right);
                Move(MoveDirection.Right);
                Assert.That(EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Back"));
                EventSystem.current.currentSelectedGameObject.GetComponent<Button>().onClick.Invoke();
                Assert.That(closed, Is.False);
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(open.gameObject));
                Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(position).Within(.001f));
                screen.Back();
                Assert.That(closed, Is.True);
            }
            finally
            {
                EventSystem.current?.SetSelectedGameObject(previousSelection);
                Object.DestroyImmediate(root);
            }
        }

        private static void Move(MoveDirection direction)
        {
            var events = EventSystem.current;
            ExecuteEvents.Execute(events.currentSelectedGameObject,
                new AxisEventData(events) { moveDir = direction }, ExecuteEvents.moveHandler);
        }
    }
}
