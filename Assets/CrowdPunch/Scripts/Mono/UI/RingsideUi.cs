using CrowdPunch.Components;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    internal static class RingsideUi
    {
        internal static readonly Color Ink = new Color32(17, 18, 55, 255);
        internal static readonly Color Paper = new Color32(255, 244, 222, 255);
        internal static readonly Color Gold = new Color32(255, 214, 79, 255);
        internal static readonly Color Red = new Color32(238, 73, 77, 255);
        internal static readonly Color ScoreCyan = new Color32(0, 230, 240, 255);
        internal static readonly Color Sky = new Color32(199, 236, 255, 255);
        internal static readonly Color Muted = new Color32(197, 209, 237, 255);

        internal static void OutlineHud(Text text)
        {
            var outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = Ink;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        internal static Image Image(Transform parent, string name, Color color)
        {
            var image = PauseMenu.CreateUiObject(name, parent).AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static Button PlacedButton(RectTransform parent, string text, float x, float y, float width, float height,
            UnityAction click, int size, bool primary = false, bool showFocusArrow = true, bool danger = false)
        {
            var holder = Place(parent, text, x, y, width, height);
            var button = RingsideUi.Action(holder, text, click, true, primary, height, size, danger: danger,
                showFocusArrow: showFocusArrow);
            holder.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, RingsideUi.FitAction(button, width, height));
            CelComicUi.Stretch((RectTransform)button.transform);
            return button;
        }

        internal static RectTransform Block(RectTransform parent, string name, float x, float y, float width, float height, Color color)
        {
            var rect = RingsideUi.Image(parent, name, color).rectTransform;
            Position(rect, x, y, width, height);
            return rect;
        }

        internal static RectTransform Place(RectTransform parent, string name, float x, float y, float width, float height)
        {
            var rect = (RectTransform)PauseMenu.CreateUiObject(name, parent).transform;
            Position(rect, x, y, width, height);
            return rect;
        }

        internal static void Position(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal static void Rule(Transform parent, Color color, float height)
        {
            var image = Image(parent, "Rule", color);
            image.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        internal static Text Label(Transform parent, string value, int size, float height, Color color,
            bool heading = false, bool localized = true)
        {
            var text = PauseMenu.CreateLabel(parent, value, size, height);
            CelComicUi.StyleText(text, heading, localized);
            text.color = color;
            text.alignment = TextAnchor.MiddleLeft;
            return text;
        }

        internal static float TextHeight(Text label, float width) =>
            Mathf.Ceil(((LocalizedUiLabel)label).HeightForWidth(width)) + 4f;

        internal static float LongestWord(LocalizedUiLabel label)
        {
            float width = 0;
            foreach (string word in label.text.Split(' ', '\n'))
                width = Mathf.Max(width, label.WidthOf(word));
            return Mathf.Ceil(width);
        }

        internal static void FitWords(LocalizedUiLabel label, float width, int minimumSize)
        {
            float word = LongestWord(label);
            if (word > width)
                label.fontSize = Mathf.Max(minimumSize, Mathf.FloorToInt(label.fontSize * width / word));
        }

        internal static void LetLabelGrow(Text label, float minimumHeight)
        {
            var layout = label.GetComponent<LayoutElement>();
            layout.minHeight = minimumHeight;
            layout.preferredHeight = -1;
            label.verticalOverflow = VerticalWrapMode.Overflow;
        }

        internal static float FitAction(Button button, float width, float minimumHeight)
        {
            var label = button.GetComponentInChildren<LocalizedUiLabel>();
            label.resizeTextForBestFit = false;
            float labelWidth = width - 4 - label.rectTransform.offsetMin.x + label.rectTransform.offsetMax.x;
            FitWords(label, labelWidth - 6, Mathf.CeilToInt(label.fontSize * .8f));
            float labelHeight = Mathf.Max(minimumHeight - 4, TextHeight(label, labelWidth) + 6);
            float height = label.HeightToContainInk(labelWidth, labelHeight) + 4;
            button.GetComponent<LayoutElement>().preferredHeight = height;
            return height;
        }

        internal static void RevealInScrollView(ScrollRect scroll, RectTransform item)
        {
            var content = scroll.content;
            float hidden = content.rect.height - scroll.viewport.rect.height;
            if (hidden <= 0f) return;

            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(content, item);
            float top = content.rect.yMax - bounds.max.y;
            float bottom = content.rect.yMax - bounds.min.y;
            float shownTop = (1 - scroll.verticalNormalizedPosition) * hidden;
            float shownBottom = shownTop + scroll.viewport.rect.height;
            if (top >= shownTop && bottom <= shownBottom) return;

            scroll.StopMovement();
            float desired = top < shownTop ? top : bottom - scroll.viewport.rect.height;
            scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(desired / hidden);
        }

        internal static MenuFocusButton Action(Transform parent, string label, UnityAction activate,
            bool enabled, bool primary, float height = 75, int size = 42, bool danger = false,
            bool showFocusArrow = true)
        {
            var border = Image(parent, label, Color.white);
            border.raycastTarget = true;
            border.canvasRenderer.cullTransparentMesh = false;
            border.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            var button = border.gameObject.AddComponent<MenuFocusButton>();
            button.targetGraphic = border;
            button.onClick.AddListener(activate);
            var colors = button.colors;
            colors.normalColor = colors.disabledColor = Color.clear;
            colors.highlightedColor = new Color32(117, 135, 255, 255);
            colors.selectedColor = colors.pressedColor = Paper;
            colors.fadeDuration = .08f;
            button.colors = colors;
            button.interactable = enabled;

            Color faceColor = danger ? new Color32(168, 45, 67, 255) : new Color32(32, 41, 91, 238);
            var face = Image(border.transform, "Face", enabled ? faceColor : new Color32(26, 31, 62, 235));
            CelComicUi.Stretch(face.rectTransform, 2);
            RectTransform trim = null;
            if (enabled && primary)
            {
                trim = (RectTransform)PauseMenu.CreateUiObject("Diagonal trim", face.transform).transform;
                CelComicUi.Stretch(trim);
                trim.gameObject.SetActive(false);
                trim.gameObject.AddComponent<RectMask2D>();
                var slash = Image(trim, "Gold diagonal", new Color32(255, 184, 46, 255)).rectTransform;
                slash.anchorMin = slash.anchorMax = new Vector2(0, .5f);
                slash.anchoredPosition = new Vector2(height * .52f, 0);
                slash.sizeDelta = new Vector2(height * 2.35f, height * 4);
                slash.localRotation = Quaternion.Euler(0, 0, -28);
            }
            var edge = Image(face.transform, "Lower edge", new Color32(101, 115, 199, 142)).rectTransform;
            edge.anchorMax = Vector2.right;
            edge.offsetMin = Vector2.zero;
            edge.offsetMax = new Vector2(0, 1);

            var text = Label(face.transform, label, size, height,
                !enabled ? Muted : primary ? Gold : Paper, heading: true);
            CelComicUi.Stretch(text.rectTransform);
            float inset = size * .45f;
            text.rectTransform.offsetMin = new Vector2(showFocusArrow ? inset * 2 : inset, 0);
            text.rectTransform.offsetMax = new Vector2(-inset, 0);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.RoundToInt(size * .65f);
            text.resizeTextMaxSize = size;

            if (showFocusArrow)
            {
                button.AddFocusArrow(face.transform, Mathf.RoundToInt(size * .65f),
                    inset * .55f, inset * 1.75f, Paper);
                // Settings rows draw their own labels over an empty action. Keep their dark backing.
                if (enabled && !danger && !string.IsNullOrEmpty(label))
                {
                    button.FocusChanged += focused =>
                    {
                        face.color = focused ? Gold : faceColor;
                        text.color = focused ? Ink : primary ? Gold : Paper;
                        button.SetFocusArrowColor(focused ? Ink : Paper);
                        if (trim != null) trim.gameObject.SetActive(focused);
                    };
                }
            }
            return button;
        }

        internal static RectTransform ScoreColumns(Transform parent, LevelClearScore score, int size, int minimumCaptionSize = 0)
        {
            int captionSize = Mathf.Max(minimumCaptionSize, Mathf.RoundToInt(size * .34f));
            var row = PauseMenu.CreateUiObject("Clear statistics", parent);
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = size * .16f;
            layout.childControlHeight = layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            row.AddComponent<LayoutElement>().minHeight = size * 1.47f;
            AddStat(score.Points.ToString("N0", GameText.FormatProvider), "POINTS", 1.5f);
            AddStat(score.Defeats.ToString("N0", GameText.FormatProvider), "DEFEATED", 1);
            AddStat(score.Punches.ToString("N0", GameText.FormatProvider), "PUNCHES", 1);
            return (RectTransform)row.transform;

            void AddStat(string value, string label, float weight)
            {
                var column = PauseMenu.CreateUiObject(label, row.transform);
                column.AddComponent<LayoutElement>().flexibleWidth = weight;
                var stack = column.AddComponent<VerticalLayoutGroup>();
                stack.childControlHeight = stack.childControlWidth = true;
                stack.childForceExpandHeight = false;
                var number = Label(column.transform, value, size, size * .93f, Sky, heading: true);
                LetLabelGrow(number, size * .93f);
                LetLabelGrow(Label(column.transform, label, captionSize, captionSize * 1.35f, Muted), captionSize * 1.35f);
                Rule(column.transform, new Color32(118, 135, 255, 175), 2);
            }
        }
    }
}
