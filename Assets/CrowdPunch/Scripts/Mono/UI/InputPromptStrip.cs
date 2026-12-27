using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>Updates the existing navigation footer without rebuilding its screen or moving selection.</summary>
    internal sealed class InputPromptStrip
    {
        private readonly RectTransform root;
        private readonly RawImage chapterListKey;
        private readonly float maxWidth, iconHeight, minimumHeight;
        private readonly (LocalizedUiLabel label, RawImage first, RawImage second)[] items =
            new (LocalizedUiLabel, RawImage, RawImage)[4];
        private readonly RawImage[][] genericFaces = new RawImage[4][];
        private ControllerGlyphs shown;
        private bool hasShown, shownAdjust, shownCredits;
        private float shownWidth, shownDensity;
        internal float Height { get; private set; }

        internal InputPromptStrip(RectTransform parent, float x, float y, float width, float height, int fontSize, Color color)
        {
            root = (RectTransform)PauseMenu.CreateUiObject("Input prompts", parent).transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.anchoredPosition = new Vector2(x, -y);
            root.sizeDelta = new Vector2(width, height);
            maxWidth = width;
            minimumHeight = Height = height;
            iconHeight = fontSize * 1.65f;
            for (int i = 0; i < items.Length; i++)
            {
                var label = (LocalizedUiLabel)RingsideUi.Label(root, string.Empty, fontSize, height, color);
                label.verticalOverflow = VerticalWrapMode.Overflow;
                var first = CreateGlyph(root);
                items[i] = (label, first, CreateGlyph(root));
            }
            chapterListKey = CreateGlyph(root);
        }

        internal void ShowLevelSelect(ControllerGlyphs profile, float width, float density, bool demo = false) =>
            Show(profile, levelSelect: true, adjust: false, width, density, demo: demo);

        internal bool ShowSettings(ControllerGlyphs profile, bool adjust) =>
            Show(profile, levelSelect: false, adjust, maxWidth, density: 0);

        internal bool ShowCredits(ControllerGlyphs profile) =>
            Show(profile, levelSelect: false, adjust: false, maxWidth, density: 0, credits: true);

        internal void CenterVertically(float availableHeight)
        {
            var position = root.anchoredPosition;
            position.y = (Height - availableHeight) * .5f;
            root.anchoredPosition = position;
        }

        private bool Show(ControllerGlyphs profile, bool levelSelect, bool adjust, float width, float density, bool credits = false, bool demo = false)
        {
            if (hasShown && shown.Equals(profile) && adjust == shownAdjust && credits == shownCredits &&
                Mathf.Approximately(shownWidth, width) && Mathf.Approximately(shownDensity, density)) return false;
            shown = profile;
            shownAdjust = adjust;
            shownCredits = credits;
            shownWidth = width;
            shownDensity = density;
            hasShown = true;
            root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);

            var atlas = InputGlyphAtlas.Shared;
            float x = 0;
            float rowHeight = iconHeight + 4f;
            float initialRowHeight = rowHeight;
            int row = 0;
            chapterListKey.gameObject.SetActive(false);
            // Mobile uses the stick to reach the chapter column, with no chapter shortcut.
            if (demo || (levelSelect && profile.Family == GlyphFamily.MobileTouch))
            {
                Add(0, "Move", atlas?.Navigation(profile.Family, false));
                Add(1, "Confirm", atlas?.Confirm(profile), face: profile.Confirm);
                Add(2, "Back", atlas?.Back(profile), face: profile.Back);
                Hide(3);
            }
            else if (levelSelect && !profile.IsGamepad)
            {
                Add(0, "Confirm", atlas?.Confirm(profile));
                Add(1, "Back", atlas?.Back(profile));
                Add(2, "Move", atlas?.Navigation(profile.Family, false));
                Add(3, "Chapters", atlas?.PageUp, atlas?.PageDown, third: atlas?.Chapters(profile));
            }
            else if (levelSelect)
            {
                Add(0, "Move", atlas?.Navigation(profile.Family, false));
                Add(1, "Chapters", atlas?.Chapters(profile), face: profile.Chapters);
                Add(2, "Confirm", atlas?.Confirm(profile), face: profile.Confirm);
                Add(3, "Back", atlas?.Back(profile), face: profile.Back);
            }
            else
            {
                Add(0, credits ? "Scroll" : adjust ? "Adjust" : "Move", atlas?.Navigation(profile.Family, adjust));
                Add(1, adjust ? "Confirm" : "Select", atlas?.Confirm(profile), face: profile.Confirm);
                Add(2, adjust ? "Cancel" : "Back", atlas?.Back(profile), face: profile.Back);
                Hide(3);
            }

            float rowGap = levelSelect ? 3f : 0f;
            float contentHeight = (row + 1) * rowHeight + row * rowGap;
            Height = Mathf.Max(minimumHeight, contentHeight);
            root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Height);
            float centerOffset = (Height - contentHeight) * .5f;
            foreach (var item in items)
            {
                if (item.label.gameObject.activeSelf)
                    item.label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
                Shift(item.label.rectTransform);
                Shift(item.first.rectTransform);
                Shift(item.second.rectTransform);
            }
            Shift(chapterListKey.rectTransform);
            return true;

            void Add(int index, string caption, Texture2D first, Texture2D second = null, FaceButton? face = null,
                Texture2D third = null)
            {
                var item = items[index];
                item.label.gameObject.SetActive(true);
                item.label.text = GameText.Get(caption);
                float glyphWidth = GlyphSpace(first) + GlyphSpace(second) + GlyphSpace(third);
                float preferredWidth = levelSelect
                    ? Mathf.Ceil(item.label.WidthOf(item.label.text, atRasterDensity: true)) + 8f
                    : Mathf.Ceil(item.label.preferredWidth) + 4f;
                float textWidth = Mathf.Min(width - glyphWidth, preferredWidth);
                float groupWidth = glyphWidth + textWidth;
                float textHeight = item.label.HeightForWidth(textWidth, atRasterDensity: levelSelect);
                rowHeight = Mathf.Max(rowHeight, Mathf.Ceil(textHeight) + 4f);
                if (x > 0 && x + groupWidth > width)
                {
                    row++;
                    x = 0;
                }
                float y = (row + .5f) * initialRowHeight;
                x += PlaceGlyph(item.first, first, x, y);
                x += PlaceGlyph(item.second, second, x, y);
                if (third != null) x += PlaceGlyph(chapterListKey, third, x, y);
                ShowFacePosition(index, profile.Family == GlyphFamily.Generic && profile.ConfirmIcon == null ? face : null, atlas);
                Place(item.label.rectTransform, x, y, textWidth, initialRowHeight);
                x += textWidth + 16f;
            }

            void Shift(RectTransform element)
            {
                if (element.gameObject.activeSelf)
                {
                    var position = element.anchoredPosition;
                    float rowOffset = -position.y / initialRowHeight - .5f;
                    position.y = position.y * rowHeight / initialRowHeight - rowOffset * rowGap - centerOffset;
                    element.anchoredPosition = position;
                }
            }
        }

        private void ShowFacePosition(int index, FaceButton? selected, InputGlyphAtlas atlas)
        {
            var icon = items[index].first;
            bool diamond = selected.HasValue && atlas != null && atlas.FaceMarker != null;
            icon.color = diamond ? Color.clear : Color.white;
            if (diamond && genericFaces[index] == null)
            {
                var buttons = genericFaces[index] = new RawImage[4];
                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i] = CreateGlyph(icon.rectTransform);
                    var rect = buttons[i].rectTransform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                    rect.anchoredPosition = ((FaceButton)i switch
                    {
                        FaceButton.South => Vector2.down,
                        FaceButton.East => Vector2.right,
                        FaceButton.North => Vector2.up,
                        _ => Vector2.left
                    }) * (iconHeight * .33f);
                }
            }
            if (genericFaces[index] == null) return;
            for (int i = 0; i < genericFaces[index].Length; i++)
            {
                var button = genericFaces[index][i];
                button.gameObject.SetActive(diamond);
                if (!diamond) continue;
                bool active = (FaceButton)i == selected;
                button.texture = active ? icon.texture : atlas.FaceMarker;
                button.color = active ? RingsideUi.Gold : RingsideUi.Paper;
                button.rectTransform.sizeDelta = Vector2.one * iconHeight * (active ? .57f : .45f);
            }
        }

        private void Hide(int index)
        {
            var item = items[index];
            item.label.gameObject.SetActive(false);
            item.first.gameObject.SetActive(false);
            item.second.gameObject.SetActive(false);
        }

        private static RawImage CreateGlyph(RectTransform parent)
        {
            var image = PauseMenu.CreateUiObject("Input glyph", parent).AddComponent<RawImage>();
            image.raycastTarget = false;
            return image;
        }

        private float GlyphSpace(Texture2D texture) => texture == null ? 0 : iconHeight * texture.width / texture.height + 5f;

        private float PlaceGlyph(RawImage image, Texture2D texture, float x, float y)
        {
            image.texture = texture;
            image.gameObject.SetActive(texture != null);
            if (texture == null) return 0;
            float width = iconHeight * texture.width / texture.height;
            Place(image.rectTransform, x, y, width, iconHeight);
            return width + 5f;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
