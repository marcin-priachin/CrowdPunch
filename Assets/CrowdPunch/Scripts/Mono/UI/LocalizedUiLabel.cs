using System;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    internal sealed class LocalizedUiLabel : Text
    {
        private string logicalText;
        private string visualText;
        private string wrappedText;
        private float wrappedWidth;
        private int wrappedSize;

        private string VisualText
        {
            get
            {
                if (logicalText != m_Text)
                {
                    logicalText = m_Text;
                    visualText = GameText.Locale?.Identifier.Code == "ar" ? ArabicUiText.Shape(m_Text) : m_Text;
                    wrappedText = null;
                }

                return visualText ?? m_Text;
            }
        }

        public override float preferredWidth => VisualText == m_Text ? base.preferredWidth
            : cachedTextGeneratorForLayout.GetPreferredWidth(VisualText, GetGenerationSettings(Vector2.zero)) / pixelsPerUnit;

        public override float preferredHeight => HeightForWidth(GetPixelAdjustedRect().width);

        internal float WidthOf(string value)
        {
            string visual = GameText.Locale?.Identifier.Code == "ar" ? ArabicUiText.Shape(value) : value;
            return cachedTextGeneratorForLayout.GetPreferredWidth(visual, GetGenerationSettings(Vector2.zero)) / pixelsPerUnit;
        }

        internal float HeightForWidth(float width, string value = null)
        {
            var settings = GetGenerationSettings(new Vector2(Mathf.Max(1f, width), 0f));
            settings.resizeTextForBestFit = false;
            string visual = value == null ? VisualForWidth(width)
                : GameText.Locale?.Identifier.Code == "ar" && horizontalOverflow == HorizontalWrapMode.Wrap
                    ? WrapArabic(value, width, ArabicUiText.Shape(value)) : value;
            return cachedTextGeneratorForLayout.GetPreferredHeight(visual, settings) / pixelsPerUnit;
        }

        internal float HeightToContainInk(float width, float height)
        {
            var settings = GetGenerationSettings(new Vector2(width, height));
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;
            var generator = cachedTextGeneratorForLayout;
            if (!generator.Populate(VisualForWidth(width), settings)) return height;

            var vertices = generator.verts;
            float top = height * (1f - settings.pivot.y);
            float bottom = -height * settings.pivot.y;
            float scale = 1f / pixelsPerUnit;
            float overhang = 0f;
            for (int i = 0; i + 3 < vertices.Count; i += 4)
            {
                var upper = vertices[i].position;
                var lower = vertices[i + 2].position;
                if (Mathf.Approximately(upper.x, lower.x) || Mathf.Approximately(upper.y, lower.y)) continue;
                overhang = Mathf.Max(overhang, upper.y * scale - top);
                overhang = Mathf.Max(overhang, bottom - lower.y * scale);
            }

            // These labels are vertically centered, so half of each added unit goes to each edge.
            return Mathf.Ceil(height + 2f * overhang);
        }

        private string VisualForWidth(float width)
        {
            string visual = VisualText;
            if (visual == m_Text || horizontalOverflow != HorizontalWrapMode.Wrap || width <= 0f)
                return visual;

            if (wrappedText == null || !Mathf.Approximately(wrappedWidth, width) || wrappedSize != fontSize)
            {
                wrappedText = WrapArabic(m_Text, width, visual);
                wrappedWidth = width;
                wrappedSize = fontSize;
            }
            return wrappedText;
        }

        private string WrapArabic(string logical, float width, string visual)
        {
            var settings = GetGenerationSettings(Vector2.zero);
            if (cachedTextGeneratorForLayout.GetPreferredWidth(visual, settings) / pixelsPerUnit <= width)
                return visual;

            // Fit logical lines first so the legacy generator does not wrap reordered Arabic backwards.
            var output = new StringBuilder(logical.Length);
            string[] paragraphs = logical.Split('\n');
            for (int i = 0; i < paragraphs.Length; i++)
            {
                if (i > 0) output.Append('\n');
                string line = string.Empty;
                foreach (string word in paragraphs[i].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                {
                    string candidate = line.Length == 0 ? word : line + " " + word;
                    string shaped = ArabicUiText.Shape(candidate);
                    if (line.Length > 0 && cachedTextGeneratorForLayout.GetPreferredWidth(shaped, settings) / pixelsPerUnit > width)
                    {
                        output.Append(ArabicUiText.Shape(line)).Append('\n');
                        line = word;
                    }
                    else line = candidate;
                }
                output.Append(ArabicUiText.Shape(line));
            }
            return output.ToString();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            string originalText = m_Text;
            m_Text = VisualForWidth(GetPixelAdjustedRect().width);
            try
            {
                base.OnPopulateMesh(mesh);
            }
            finally
            {
                m_Text = originalText;
            }
        }
    }
}
