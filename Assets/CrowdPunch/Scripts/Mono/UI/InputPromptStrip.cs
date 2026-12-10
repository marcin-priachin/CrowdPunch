using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>Updates the existing navigation footer without rebuilding its screen or moving selection.</summary>
    internal sealed class InputPromptStrip
    {
        private readonly RectTransform root;
        private readonly float maxWidth, iconHeight;
        private readonly (Text label, RawImage first, RawImage second, RawImage marker)[] items =
            new (Text, RawImage, RawImage, RawImage)[4];
        private ControllerGlyphs shown;
        private bool hasShown, shownAdjust;

        internal InputPromptStrip(RectTransform parent, float x, float y, float width, float height, int fontSize, Color color)
        {
            root = (RectTransform)PauseMenu.CreateUiObject("Input prompts", parent).transform;
            root.anchorMin = root.anchorMax = root.pivot = new Vector2(0, 1);
            root.anchoredPosition = new Vector2(x, -y);
            root.sizeDelta = new Vector2(width, height);
            maxWidth = width;
            iconHeight = fontSize * 1.65f;
            for (int i = 0; i < items.Length; i++)
            {
                var label = RingsideUi.Label(root, string.Empty, fontSize, height, color);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
                var first = CreateGlyph(root);
                items[i] = (label, first, CreateGlyph(root), CreateGlyph(first.rectTransform));
            }
        }

        internal void ShowLevelSelect(ControllerGlyphs profile) => Show(profile, levelSelect: true, adjust: false);
        internal void ShowSettings(ControllerGlyphs profile, bool adjust) => Show(profile, levelSelect: false, adjust);

        private void Show(ControllerGlyphs profile, bool levelSelect, bool adjust)
        {
            if (hasShown && shown.Equals(profile) && adjust == shownAdjust) return;
            shown = profile;
            shownAdjust = adjust;
            hasShown = true;

            var atlas = InputGlyphAtlas.Shared;
            float x = 0;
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

            root.localScale = Vector3.one * Mathf.Min(1f, maxWidth / Mathf.Max(1f, x - 16f));

            void Add(int index, string caption, Texture2D first, Texture2D second = null, FaceButton? face = null)
            {
                var item = items[index];
                x += PlaceGlyph(item.first, first, x);
                x += PlaceGlyph(item.second, second, x);
                item.marker.gameObject.SetActive(profile.Family == GlyphFamily.Generic && face.HasValue);
                if (item.marker.gameObject.activeSelf)
                {
                    item.marker.texture = atlas?.FaceMarker;
                    var rect = item.marker.rectTransform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
                    rect.sizeDelta = Vector2.one * (iconHeight * .24f);
                    rect.anchoredPosition = (face switch
                    {
                        FaceButton.South => Vector2.down,
                        FaceButton.East => Vector2.right,
                        FaceButton.North => Vector2.up,
                        _ => Vector2.left
                    }) * (iconHeight * .20f);
                }
                item.label.gameObject.SetActive(true);
                item.label.text = GameText.Get(caption);
                float textWidth = Mathf.Ceil(item.label.preferredWidth);
                Place(item.label.rectTransform, x, textWidth, root.rect.height);
                x += textWidth + 16f;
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

        private float PlaceGlyph(RawImage image, Texture2D texture, float x)
        {
            image.texture = texture;
            image.gameObject.SetActive(texture != null);
            if (texture == null) return 0;
            float width = iconHeight * texture.width / texture.height;
            Place(image.rectTransform, x, width, iconHeight);
            return width + 5f;
        }

        private static void Place(RectTransform rect, float x, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, .5f);
            rect.anchoredPosition = new Vector2(x, 0);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
