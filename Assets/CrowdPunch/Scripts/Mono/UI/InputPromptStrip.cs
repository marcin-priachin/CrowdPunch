using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>Updates the existing navigation footer without rebuilding its screen or moving selection.</summary>
    internal sealed class InputPromptStrip
    {
        private readonly RectTransform root;
        private readonly float maxWidth, iconHeight, minimumHeight;
        private readonly (Text label, RawImage first, RawImage second, RawImage marker)[] items =
            new (Text, RawImage, RawImage, RawImage)[4];
        private ControllerGlyphs shown;
        private bool hasShown, shownAdjust;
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
                var label = RingsideUi.Label(root, string.Empty, fontSize, height, color);
                label.verticalOverflow = VerticalWrapMode.Overflow;
                var first = CreateGlyph(root);
                items[i] = (label, first, CreateGlyph(root), CreateGlyph(first.rectTransform));
            }
        }

        internal bool ShowLevelSelect(ControllerGlyphs profile) => Show(profile, levelSelect: true, adjust: false);
        internal bool ShowSettings(ControllerGlyphs profile, bool adjust) => Show(profile, levelSelect: false, adjust);

        internal void CenterVertically(float availableHeight)
        {
            var position = root.anchoredPosition;
            position.y = (Height - availableHeight) * .5f;
            root.anchoredPosition = position;
        }

        private bool Show(ControllerGlyphs profile, bool levelSelect, bool adjust)
        {
            if (hasShown && shown.Equals(profile) && adjust == shownAdjust) return false;
            shown = profile;
            shownAdjust = adjust;
            hasShown = true;

            var atlas = InputGlyphAtlas.Shared;
            float x = 0;
            float rowHeight = iconHeight + 4f;
            float initialRowHeight = rowHeight;
            int row = 0;
            Add(0, adjust ? "Adjust" : "Move", atlas?.Navigation(profile.Family, adjust));
            if (levelSelect && !profile.IsGamepad)
            {
                Add(1, "Chapter", atlas?.PageUp, atlas?.PageDown);
                Add(2, "Chapter List", atlas?.Chapters(profile));
                Hide(3);
            }
            else if (levelSelect)
            {
                Add(1, "Chapters", atlas?.Chapters(profile), face: profile.Chapters);
                Add(2, "Confirm", atlas?.Confirm(profile), face: profile.Confirm);
                Add(3, "Back", atlas?.Back(profile), face: profile.Back);
            }
            else
            {
                Add(1, adjust ? "Confirm" : "Select", atlas?.Confirm(profile), face: profile.Confirm);
                Add(2, adjust ? "Cancel" : "Back", atlas?.Back(profile), face: profile.Back);
                Hide(3);
            }

            Height = Mathf.Max(minimumHeight, (row + 1) * rowHeight);
            root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Height);
            float centerOffset = (Height - (row + 1) * rowHeight) * .5f;
            foreach (var item in items)
            {
                if (item.label.gameObject.activeSelf)
                    item.label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowHeight);
                Shift(item.label.rectTransform);
                Shift(item.first.rectTransform);
                Shift(item.second.rectTransform);
            }
            return true;

            void Add(int index, string caption, Texture2D first, Texture2D second = null, FaceButton? face = null)
            {
                var item = items[index];
                item.label.gameObject.SetActive(true);
                item.label.text = GameText.Get(caption);
                float glyphWidth = GlyphSpace(first) + GlyphSpace(second);
                float textWidth = Mathf.Min(maxWidth - glyphWidth, Mathf.Ceil(item.label.preferredWidth) + 4);
                float groupWidth = glyphWidth + textWidth;
                rowHeight = Mathf.Max(rowHeight, RingsideUi.TextHeight(item.label, textWidth));
                if (x > 0 && x + groupWidth > maxWidth)
                {
                    row++;
                    x = 0;
                }
                float y = (row + .5f) * initialRowHeight;
                x += PlaceGlyph(item.first, first, x, y);
                x += PlaceGlyph(item.second, second, x, y);
                item.marker.gameObject.SetActive(profile.Family == GlyphFamily.Generic && face.HasValue);
                if (item.marker.gameObject.activeSelf)
                {
                    item.marker.texture = atlas?.FaceMarker;
                    item.marker.color = RingsideUi.Ink;
                    var rect = item.marker.rectTransform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                    rect.sizeDelta = Vector2.one * (iconHeight * .34f);
                    rect.anchoredPosition = (face switch
                    {
                        FaceButton.South => Vector2.down,
                        FaceButton.East => Vector2.right,
                        FaceButton.North => Vector2.up,
                        _ => Vector2.left
                    }) * (iconHeight * .20f);
                }
                Place(item.label.rectTransform, x, y, textWidth, initialRowHeight);
                x += textWidth + 16f;
            }

            void Shift(RectTransform element)
            {
                if (element.gameObject.activeSelf)
                {
                    var position = element.anchoredPosition;
                    position.y = position.y * rowHeight / initialRowHeight - centerOffset;
                    element.anchoredPosition = position;
                }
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
