using CrowdPunch.Components;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    // Reference coordinates match the Versus Select mockup. The whole panel scales inside the existing canvas.
    internal sealed class VersusSelectLayout
    {
        private const float Width = 1024;
        internal const int RowsPerColumn = 5;
        private const int ColumnStart = 13;
        private const int ColumnStride = 403;
        private const int ColumnWidth = 390;
        private const float PromptLeft = 13;
        private const float SummaryWidth = 224;
        private const float ActionRight = 974;
        private static readonly Color Background = new Color32(17, 18, 55, 255);
        private static readonly Color Panel = new Color32(20, 28, 75, 255);
        private static readonly Color Stripe = new Color32(25, 35, 85, 255);
        private static readonly Color Tab = new Color32(46, 60, 135, 255);
        private static readonly Color Rule = new Color32(66, 83, 156, 255);
        private static readonly Color Blue = new Color32(117, 135, 255, 255);
        private static readonly Color Red = new Color32(243, 80, 74, 255);
        private static readonly Color Gold = new Color32(255, 214, 79, 255);
        private static readonly Color Dark = new Color32(25, 19, 49, 255);
        private static readonly Color Paper = new Color32(255, 244, 222, 255);
        private static readonly Color Pale = new Color32(197, 209, 237, 255);
        private static readonly Color Score = new Color32(199, 236, 255, 255);

        private readonly RectTransform viewport, frame, chapters, ledger, rightHeader, deck, bottomTrim;
        private readonly Canvas canvas;
        private readonly bool demo;
        private readonly Text chapterTitle, clearCount;
        private readonly LocalizedUiLabel selectionTitle, selectionValue;
        private readonly InputPromptStrip prompts;
        private readonly Choice play, back;
        private readonly string[] playCaptions;
        private readonly string scoredTitle;
        private readonly string[] summaryValues;
        private ControllerGlyphs promptProfile = new(GlyphFamily.Keyboard);
        private readonly float chapterStart, chapterRowHeight, levelStart, rowHeight, deckTop;
        private RectTransform replayStrip;
        private float textPixelsPerUnit;

        internal Button Play => play.Button;
        internal Button Back => back.Button;
        internal Button Rankings { get; }
        internal Text Rank { get; }

        internal VersusSelectLayout(RectTransform viewport, int levelCount, int chapterCount, bool replay,
            UnityAction launch, UnityAction goBack, UnityAction rankings = null, bool demo = false)
        {
            this.demo = demo;
            this.viewport = viewport;
            canvas = viewport.GetComponentInParent<Canvas>();
            frame = Place(viewport, "Versus Select", 0, 0, Width, 580 + (replay ? 94 : 0));
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
            frame.anchoredPosition = Vector2.zero;
            Fill(frame, Background);

            Block(frame, "Red trim", 0, 0, Width, 4, Red);
            bottomTrim = Block(frame, "Blue trim", 0, frame.sizeDelta.y - 5, Width, 5, Blue);
            var marquee = Block(frame, "Marquee", 20, 20, 984, 109, new Color32(38, 55, 127, 255));
            marquee.gameObject.AddComponent<RectMask2D>();
            Slash(marquee, 586, 140, new Color32(83, 58, 183, 255));
            Slash(marquee, 550, 159, new Color32(238, 73, 77, 255));
            Slash(marquee, 175, 645, new Color32(168, 30, 56, 255));
            for (int x = 513; x < 790; x += 25)
                Slash(marquee, x, 2, new Color32(255, 255, 255, 44));
            Label(marquee, "CROWD", 20, 12, 63, 24, 23, Paper, true, localized: false);
            Label(marquee, "PUNCH", 83, 12, 82, 24, 23, Gold, true, localized: false);
            if (rankings != null)
            {
                var tab = Action(marquee, "Leaderboards", 265, 6, 285, 43, rankings);
                Rankings = tab.Button;
                tab.Number.resizeTextForBestFit = true;
                tab.Number.resizeTextMinSize = 13;
                tab.Number.resizeTextMaxSize = 22;
                Rank = Label(marquee, "", 558, 6, 205, 43, 18, Paper);
                Rank.resizeTextForBestFit = true;
                Rank.resizeTextMinSize = 12;
                Rank.resizeTextMaxSize = 18;
            }
            const float titleTop = 57;
            var title = Label(marquee, "LEVEL SELECT", 20, titleTop, 730, 65, 57, Paper, true);
            float titleHeight = FitLabel(title, 65);
            CelComicUi.AddInkShadow(title, 4);
            var catalog = Block(marquee, "Campaign size", 776, 19, 188, 74, Background);
            float catalogY = 4;
            CatalogLine(demo ? "DEMO" : "CAMPAIGN", 12, 18, Pale);
            CatalogLine(GameText.Format("{0:00} LEVELS", levelCount), 18, 27, Paper);
            if (!demo) CatalogLine(GameText.Format("{0:00} CHAPTERS", chapterCount), 12, 20, Pale);
            catalog.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, catalogY + 5);
            Block(catalog, "Gold edge", 185, 0, 3, catalog.rect.height, Gold);
            float marqueeHeight = Mathf.Max(titleTop + titleHeight + 10, 35 + catalog.rect.height);
            marquee.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, marqueeHeight);
            Block(marquee, "Gold rule", 0, marqueeHeight - 4, 984, 4, Gold);

            float panelTop = 35 + marqueeHeight;
            chapters = Block(frame, "Chapter jumps", 20, panelTop, 153, 337, Panel);
            chapterStart = 9 + FitLabel(Label(chapters, "CHAPTER", 18, 6, 121, 23, 16, Paper), 23);
            ledger = Block(frame, "Scoreboard", demo ? 104 : 188, panelTop, 816, 337, Panel);
            chapterTitle = Label(ledger, demo ? GameText.Get("DEMO") : GameText.Format("CHAPTER {0:00}", chapterCount), 20, 5, 455, 36, 28, Paper, true);
            clearCount = Label(ledger, GameText.Format("{0} / {1} CLEARED", 10, 10), 481, 8, 315, 30, 15, Pale, right: true);
            float columnTop = Mathf.Max(9 + FitLabel(chapterTitle, 36), 12 + FitLabel(clearCount, 30));
            ColumnHeader(ColumnStart, columnTop, out float columnHeight);
            rightHeader = ColumnHeader(ColumnStart + ColumnStride, columnTop, out _);
            levelStart = columnTop + columnHeight;
            var measure = Label(chapters, string.Empty, 0, 0, 0, 0, 12, Pale);
            chapterRowHeight = StatusHeight(measure, 85, 32);
            measure.fontSize = 14;
            float statusHeight = StatusHeight(measure, ColumnWidth - 98, 48, "CLEARED");
            measure.fontSize = 23;
            measure.text = int.MaxValue.ToString("N0", GameText.FormatProvider);
            rowHeight = Mathf.Max(statusHeight, RingsideUi.TextHeight(measure, ColumnWidth - 98));
            measure.gameObject.SetActive(false);
            Object.Destroy(measure.gameObject);

            float panelHeight = Mathf.Max(337, chapterStart + chapterCount * (chapterRowHeight + 1) + 8,
                levelStart + RowsPerColumn * rowHeight + 24);
            chapters.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelHeight);
            ledger.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, panelHeight);
            Block(chapters, "Red edge", 0, 0, 4, panelHeight, Red);
            Block(ledger, "Blue edge", 0, 0, 4, panelHeight, Blue);
            if (demo) chapters.gameObject.SetActive(false);
            deckTop = panelTop + panelHeight + 15;
            deck = Block(frame, "Control deck", 20, deckTop, 984, 62, new Color32(36, 40, 92, 255));
            Block(deck, "Blue rule", 0, 0, 984, 2, Blue);
            prompts = new InputPromptStrip(deck, PromptLeft, 8, 469, 46, 15, Pale);
            selectionTitle = Label(deck, string.Empty, 498, 8, 224, 17, 13, Pale, right: true);
            selectionValue = Label(deck, string.Empty, 498, 25, 224, 29, 23, Score, right: true);
            back = Action(deck, "Back", 736, 9, 102, 44, goBack);
            play = Action(deck, "Play", 848, 9, 126, 44, launch);
            playCaptions = new[] { GameText.Get("Play"), GameText.Get("Replay"), GameText.Get("Locked"), GameText.Get("Unavailable") };
            scoredTitle = GameText.Format("LEVEL {0:00}", 10) + GameText.Get(" / BEST SCORE");
            summaryValues = new[]
            {
                GameText.Get("READY"), GameText.Get("CLEARED"), GameText.Get("LOCKED"), GameText.Get("UNAVAILABLE"),
                GameText.Format("{0} pts", int.MaxValue.ToString("N0", GameText.FormatProvider))
            };
            FitDeck();

            void CatalogLine(string text, int size, float minimum, Color color)
            {
                var line = Label(catalog, text, 6, catalogY, 170, minimum, size, color, right: true);
                catalogY += FitLabel(line, minimum);
            }
        }

        internal void Fit()
        {
            Vector2 size = viewport.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            // Footer reflow can change the fitted height, which can in turn change the raster density.
            for (int pass = 0; pass < 3; pass++)
            {
                float height = frame.sizeDelta.y;
                float scale = Mathf.Min(size.x * .97f / Width, size.y * .97f / height);
                frame.localScale = Vector3.one * scale;
                if (canvas == null) return;

                float density = canvas.scaleFactor * scale;
                if (Mathf.Approximately(textPixelsPerUnit, density)) return;
                textPixelsPerUnit = density;
                foreach (var label in frame.GetComponentsInChildren<LocalizedUiLabel>(true))
                    label.SetRasterPixelsPerUnit(density);
                FitDeck();
                if (Mathf.Approximately(height, frame.sizeDelta.y)) return;
            }
        }

        internal void SetPrompts(ControllerGlyphs profile)
        {
            if (promptProfile.Equals(profile)) return;
            promptProfile = profile;
            FitDeck();
            Fit();
        }

        internal Choice Chapter(int offset, UnityAction activate)
        {
            var choice = new Choice(chapters, $"Chapter {offset + 1:00}", 10,
                chapterStart + offset * (chapterRowHeight + 1), 133, chapterRowHeight, 22, 12, Tab, activate);
            choice.Number.text = $"{offset + 1:00}";
            return choice;
        }

        internal Choice Level(int slot, UnityAction activate, UnityAction select, UnityAction submit)
        {
            int row = slot % RowsPerColumn;
            int column = slot / RowsPerColumn;
            var choice = new Choice(ledger, $"Level slot {slot + 1}", ColumnStart + column * ColumnStride, levelStart + row * rowHeight,
                ColumnWidth, rowHeight, 32, 23, row % 2 == 0 ? Panel : Stripe, activate, withSlash: true);
            Bind(choice.Button, EventTriggerType.Select, select);
            Bind(choice.Button, EventTriggerType.Submit, submit);
            return choice;
        }

        internal void ShowChapter(int chapter, int cleared, int total)
        {
            chapterTitle.text = demo ? GameText.Get("DEMO") : GameText.Format("CHAPTER {0:00}", chapter + 1);
            clearCount.text = GameText.Format("{0} / {1} CLEARED", cleared, total);
            rightHeader.gameObject.SetActive(total > RowsPerColumn);
        }

        internal void ShowSelection(int levelNumber, string value, string action, bool playable, bool scored)
        {
            selectionTitle.text = GameText.Format("LEVEL {0:00}", levelNumber) + (scored ? GameText.Get(" / BEST SCORE") : string.Empty);
            selectionValue.text = GameText.Get(value);
            play.Number.text = GameText.Get(action);
            play.SetAction(playable, primary: true);
            FitDeck();
            Fit();
        }

        private void FitDeck()
        {
            // Reserve the widest caption so the action stays in the same place as the selection changes.
            float playWidth = 126;
            foreach (string caption in playCaptions)
                playWidth = Mathf.Max(playWidth, play.DeckWidth(caption));
            float backWidth = Mathf.Max(102, back.DeckWidth(back.Number.text));
            float playLeft = ActionRight - playWidth;
            float backLeft = playLeft - 10 - backWidth;
            float summaryLeft = backLeft - 14 - SummaryWidth;
            prompts.ShowLevelSelect(promptProfile, summaryLeft - 16 - PromptLeft, textPixelsPerUnit, demo);

            float titleHeight = Mathf.Max(17, DeckTextHeight(selectionTitle, SummaryWidth));
            float valueHeight = Mathf.Max(29, DeckTextHeight(selectionValue, SummaryWidth));
            // A wrapped best-score heading must not resize the browser when the player moves to another row.
            float maxTitleHeight = Mathf.Max(titleHeight, DeckTextHeight(selectionTitle, SummaryWidth, scoredTitle));
            float maxValueHeight = valueHeight;
            foreach (string value in summaryValues)
                maxValueHeight = Mathf.Max(maxValueHeight, DeckTextHeight(selectionValue, SummaryWidth, value));
            float height = Mathf.Max(62, prompts.Height + 16, maxTitleHeight + maxValueHeight + 16,
                play.DeckTextHeight(playWidth) + 18, back.DeckTextHeight(backWidth) + 18);
            float summaryTop = (height - titleHeight - valueHeight) * .5f;
            selectionTitle.rectTransform.anchoredPosition = new Vector2(summaryLeft, -summaryTop);
            selectionTitle.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, titleHeight);
            selectionValue.rectTransform.anchoredPosition = new Vector2(summaryLeft, -summaryTop - titleHeight);
            selectionValue.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, valueHeight);
            deck.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            prompts.CenterVertically(height);
            play.SetDeckBounds(playLeft, playWidth, height - 18);
            back.SetDeckBounds(backLeft, backWidth, height - 18);
            if (replayStrip != null)
                replayStrip.anchoredPosition = new Vector2(20, -deckTop - 10 - height);
            float frameHeight = deckTop + height + 22 + (replayStrip == null ? 0 : replayStrip.rect.height + 12);
            frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, frameHeight);
            bottomTrim.anchoredPosition = new Vector2(0, -frameHeight + 5);
        }

        private static float DeckTextHeight(LocalizedUiLabel label, float width, string value = null) =>
            Mathf.Ceil(label.HeightForWidth(width, value, atRasterDensity: true)) + 4f;

        internal (Button retry, Button next) ReplayResult(string replayedTag, string nextTag, LevelClearScore result,
            LevelClearScore best, bool newBest, UnityAction retry, UnityAction next, bool canAdvance, string warning = null)
        {
            var strip = replayStrip = Block(frame, "Replay result", 20, 568, 984, 82, RingsideUi.Ink);
            Block(strip, "Red rule", 0, 0, 984, 3, RingsideUi.Red);
            var heading = Label(strip, "REPLAY COMPLETE", 13, 14, 223, 29, 28, RingsideUi.Paper, true);
            RingsideUi.FitWords(heading, 215, 18);
            float headingHeight = heading.HeightToContainInk(223, Mathf.Max(29, RingsideUi.TextHeight(heading, 223)));
            heading.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, headingHeight);
            float originTop = 22 + headingHeight;
            var origin = Label(strip, replayedTag, 13, originTop, 223, 22, 18, RingsideUi.Sky);
            origin.name = "Replayed level";
            float originBottom = originTop + FitLabel(origin, 22);
            float height = Mathf.Max(82, originBottom + 13);
            if (best.IsScored)
            {
                var bestLabel = Label(strip, newBest ? "NEW BEST" : GameText.Format("BEST {0:N0} pts", best.Points),
                    13, originBottom + 2, 223, 26, 16, RingsideUi.Gold);
                height = Mathf.Max(height, originBottom + FitLabel(bestLabel, 26) + 15);
            }
            if (result.IsScored)
            {
                const float statsTop = 14;
                var stats = Place(strip, "Score", 252, statsTop, 417, 45);
                var row = RingsideUi.ScoreColumns(stats, result, 28, minimumCaptionSize: 18);
                CelComicUi.Stretch(row);
                LayoutRebuilder.ForceRebuildLayoutImmediate(row);
                stats.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, LayoutUtility.GetPreferredHeight(row) + 4);
                height = Mathf.Max(height, statsTop + stats.rect.height + 12);
            }
            const float retryLeft = 689;
            const float gap = 11;
            const float available = ActionRight - retryLeft - gap;
            var retrySlot = Place(strip, "Retry action", retryLeft, 19, 0, 44);
            var nextSlot = Place(strip, "Next action", retryLeft, 19, 0, 44);
            var retryButton = RingsideUi.Action(retrySlot, "Retry", retry, true, true, 44, 24);
            var nextButton = RingsideUi.Action(nextSlot, "Next Level", next, canAdvance, false, 44, 24);
            float retryWidth = FitReplayActions(retryButton, nextButton, available);
            float nextWidth = available - retryWidth;
            retrySlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, retryWidth);
            nextSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, nextWidth);
            nextSlot.anchoredPosition = new Vector2(retryLeft + retryWidth + gap, -19);
            float buttonHeight = Mathf.Max(RingsideUi.FitAction(retryButton, retryWidth, 44),
                RingsideUi.FitAction(nextButton, nextWidth, 44));
            retrySlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, buttonHeight);
            nextSlot.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, buttonHeight);
            height = Mathf.Max(height, buttonHeight + 36);
            if (!string.IsNullOrEmpty(nextTag))
            {
                float nextCaptionTop = 23 + buttonHeight;
                var destination = Label(strip, nextTag, retryLeft, nextCaptionTop, ActionRight - retryLeft,
                    20, 17, canAdvance ? RingsideUi.Sky : RingsideUi.Muted, right: true);
                destination.name = "Next level destination";
                height = Mathf.Max(height, nextCaptionTop + FitLabel(destination, 20) + 9);
            }
            if (warning != null)
            {
                var notice = Label(strip, warning, 13, height, 958, 24, 18, RingsideUi.Gold);
                height += FitLabel(notice, 24) + 10;
            }
            strip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            CelComicUi.Stretch((RectTransform)retryButton.transform);
            CelComicUi.Stretch((RectTransform)nextButton.transform);
            FitDeck();
            return (retryButton, canAdvance ? nextButton : null);
        }

        private static float FitReplayActions(Button retry, Button next, float available)
        {
            var left = retry.GetComponentInChildren<LocalizedUiLabel>();
            var right = next.GetComponentInChildren<LocalizedUiLabel>();
            left.resizeTextForBestFit = right.resizeTextForBestFit = false;
            // Same focus insets on both buttons. Leave room for rounding at the final raster density.
            float inset = left.rectTransform.offsetMin.x - left.rectTransform.offsetMax.x + 12;
            float space = available - 2 * inset;
            float total = left.preferredWidth + right.preferredWidth;
            if (total > space)
                left.fontSize = right.fontSize = Mathf.Max(18, Mathf.FloorToInt(left.fontSize * space / total));

            // If a caption still needs two lines, reserve the longest word before sharing spare width.
            bool wrap = left.preferredWidth + right.preferredWidth > space;
            float retryWidth = wrap ? RingsideUi.LongestWord(left) : left.preferredWidth;
            float nextWidth = wrap ? RingsideUi.LongestWord(right) : right.preferredWidth;
            return Mathf.Round(inset + space * retryWidth / Mathf.Max(1f, retryWidth + nextWidth));
        }

        private static Choice Action(Transform parent, string name, float x, float y, float width, float height,
            UnityAction activate)
        {
            var choice = new Choice(parent, name, x, y, width, height, 24, 0, Tab, activate);
            choice.Number.text = GameText.Get(name);
            choice.SetAction(true, primary: false);
            return choice;
        }

        private RectTransform ColumnHeader(float x, float top, out float height)
        {
            var header = Block(ledger, "Column headings", x, top, ColumnWidth, 25, Tab);
            var level = Label(header, "LEVEL", 12, 0, 95, 25, 13, Pale);
            var points = Label(header, "BEST PTS", 230, 0, 146, 25, 13, Pale, right: true);
            height = Mathf.Max(FitLabel(level, 25), FitLabel(points, 25));
            header.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            return header;
        }

        private static void Bind(Button button, EventTriggerType type, UnityAction action)
        {
            var trigger = button.GetComponent<EventTrigger>();
            if (trigger == null) trigger = button.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private static RectTransform Slash(Transform parent, float x, float width, Color color)
        {
            var slash = Block(parent, "Diagonal", 0, 0, width, 620, color);
            // Rotate around the stripe's centre to keep adjacent slants parallel.
            slash.pivot = new Vector2(.5f, .5f);
            slash.anchoredPosition = new Vector2(x, -55);
            slash.localRotation = Quaternion.Euler(0, 0, -31);
            return slash;
        }

        private static RectTransform Place(Transform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)PauseMenu.CreateUiObject(name, parent).transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static RectTransform Block(Transform parent, string name, float x, float y, float width, float height, Color color)
        {
            var rect = Place(parent, name, x, y, width, height);
            Fill(rect, color);
            return rect;
        }

        private static Image Fill(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        private static LocalizedUiLabel Label(Transform parent, string value, float x, float y, float width, float height,
            int size, Color color, bool heading = false, bool right = false, bool localized = true)
        {
            var text = Place(parent, "Text", x, y, width, height).gameObject.AddComponent<LocalizedUiLabel>();
            CelComicUi.StyleText(text, heading, localized);
            text.color = color;
            text.text = GameText.Get(value);
            text.fontSize = size;
            text.alignment = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static float FitLabel(Text text, float minimum)
        {
            float height = Mathf.Max(minimum, RingsideUi.TextHeight(text, text.rectTransform.rect.width));
            text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            return height;
        }

        private static float StatusHeight(Text measure, float width, float minimum, string extra = "OPEN")
        {
            foreach (string status in new[] { "OPEN", "LOCKED", "UNAVAILABLE", extra })
            {
                measure.text = GameText.Get(status);
                minimum = Mathf.Max(minimum, RingsideUi.TextHeight(measure, width));
            }
            return minimum;
        }

        internal sealed class Choice
        {
            private const float ActionTextLeft = 17;
            private const float ActionTextRight = 7;
            internal readonly MenuFocusButton Button;
            internal readonly LocalizedUiLabel Number, Value;
            private readonly Image face;
            private readonly GameObject slash;
            private readonly Color resting;
            private bool selected, bright;

            internal Choice(Transform parent, string name, float x, float y, float width, float height,
                int numberSize, int valueSize, Color resting, UnityAction activate, bool withSlash = false)
            {
                this.resting = resting;
                var rect = Place(parent, name, x, y, width, height);
                var border = Fill(rect, Color.white, true);
                border.canvasRenderer.cullTransparentMesh = false;
                Button = rect.gameObject.AddComponent<MenuFocusButton>();
                Button.targetGraphic = border;
                Button.onClick.AddListener(activate);
                var colors = Button.colors;
                colors.normalColor = colors.disabledColor = Color.clear;
                colors.highlightedColor = Blue;
                colors.selectedColor = colors.pressedColor = Paper;
                colors.fadeDuration = 0;
                Button.colors = colors;
                var fill = Place(rect, "Face", 2, 2, width - 4, height - 4);
                face = Fill(fill, resting);
                if (withSlash)
                {
                    fill.gameObject.AddComponent<RectMask2D>();
                    slash = Slash(fill, 20, 130, new Color32(255, 184, 46, 255)).gameObject;
                    slash.SetActive(false);
                    Block(rect, "Row rule", 2, height - 1, width - 4, 1, Rule);
                }
                float numberInset = withSlash ? 28 : valueSize == 0 ? ActionTextLeft : 14;
                Number = Label(rect, string.Empty, numberInset, 0, valueSize == 0 ? width - numberInset - ActionTextRight : withSlash ? 54 : 26,
                    height, numberSize, Paper, true, localized: valueSize == 0);
                if (valueSize == 0) Number.alignment = TextAnchor.MiddleCenter;
                else
                {
                    float valueX = withSlash ? 86 : 40;
                    Value = Label(rect, string.Empty, valueX, 0, width - valueX - (withSlash ? 12 : 8),
                        height, valueSize, Pale, right: true);
                }
                Button.AddFocusArrow(rect, withSlash ? 17 : 15, withSlash ? 12 : 3, withSlash ? 26 : 14, Paper);
                Button.FocusChanged += Paint;
            }

            internal float DeckWidth(string caption) =>
                Mathf.Ceil(Number.WidthOf(caption, atRasterDensity: true)) + ActionTextLeft + ActionTextRight + 8f;

            internal float DeckTextHeight(float width) =>
                VersusSelectLayout.DeckTextHeight(Number, width - ActionTextLeft - ActionTextRight);

            internal void SetDeckBounds(float x, float width, float height)
            {
                var rect = (RectTransform)Button.transform;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                rect.sizeDelta = new Vector2(width, height);
                CelComicUi.Stretch(face.rectTransform, 2);
                Number.rectTransform.sizeDelta = new Vector2(width - ActionTextLeft - ActionTextRight, height);
            }

            internal void Show(bool selected, string value, bool bright, bool scored = false)
            {
                this.selected = selected;
                this.bright = bright;
                Paint(Button.HasFocus);
                Value.text = GameText.Get(value);
                if (slash == null) return;
                Value.fontSize = scored ? 23 : 14;
            }

            internal void SetAction(bool enabled, bool primary)
            {
                Button.interactable = enabled;
                selected = enabled && primary;
                bright = enabled;
                Paint(Button.HasFocus);
            }

            private void Paint(bool focused)
            {
                // Keep the active chapter and row identifiable when focus moves to another action.
                face.color = focused ? Gold : selected ? Rule : resting;
                Number.color = focused ? Dark : selected ? Gold : bright ? Paper : Pale;
                if (Value != null) Value.color = focused ? Dark : bright ? Score : Pale;
                if (slash != null) slash.SetActive(focused);
                Button.SetFocusArrowColor(focused ? Dark : Paper);
            }
        }
    }
}
