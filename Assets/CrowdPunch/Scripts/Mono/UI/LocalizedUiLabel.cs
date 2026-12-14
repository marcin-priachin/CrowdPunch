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
        private float rasterPixelsPerUnit;

        private float RenderPixelsPerUnit => font != null && font.dynamic
            ? Mathf.Max(pixelsPerUnit, rasterPixelsPerUnit)
            : pixelsPerUnit;

        internal void SetRasterPixelsPerUnit(float density)
        {
            if (Mathf.Approximately(rasterPixelsPerUnit, density)) return;
            rasterPixelsPerUnit = density;
            SetVerticesDirty();
        }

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

        internal float WidthOf(string value) => WidthOf(value, atRasterDensity: false);

        internal float WidthOf(string value, bool atRasterDensity)
        {
            string visual = GameText.Locale?.Identifier.Code == "ar" ? ArabicUiText.Shape(value) : value;
            var settings = GetGenerationSettings(Vector2.zero);
            if (atRasterDensity) settings.scaleFactor = RenderPixelsPerUnit;
            return cachedTextGeneratorForLayout.GetPreferredWidth(visual, settings) / settings.scaleFactor;
        }

        internal float HeightForWidth(float width, string value = null, bool atRasterDensity = false)
        {
            var settings = GetGenerationSettings(new Vector2(Mathf.Max(1f, width), 0f));
            settings.resizeTextForBestFit = false;
            if (atRasterDensity) settings.scaleFactor = RenderPixelsPerUnit;
            string visual = value == null ? VisualForWidth(width)
                : GameText.Locale?.Identifier.Code == "ar" && horizontalOverflow == HorizontalWrapMode.Wrap
                    ? WrapArabic(value, width, ArabicUiText.Shape(value)) : value;
            return cachedTextGeneratorForLayout.GetPreferredHeight(visual, settings) / settings.scaleFactor;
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
            string visualText = VisualForWidth(GetPixelAdjustedRect().width);
            if (rasterPixelsPerUnit > pixelsPerUnit && font != null && font.dynamic)
            {
                PopulateScaledMesh(mesh, visualText);
                return;
            }

            string originalText = m_Text;
            m_Text = visualText;
            try
            {
                base.OnPopulateMesh(mesh);
            }
            finally
            {
                m_Text = originalText;
            }
        }

        private void PopulateScaledMesh(VertexHelper mesh, string visualText)
        {
            var settings = GetGenerationSettings(rectTransform.rect.size);
            settings.scaleFactor = rasterPixelsPerUnit;
            m_DisableFontTextureRebuiltCallback = true;
            try
            {
                cachedTextGenerator.PopulateWithErrors(visualText, settings, gameObject);
                mesh.Clear();
                var vertices = cachedTextGenerator.verts;
                if (vertices.Count == 0) return;

                // Convert the sharper glyphs back to layout units before the frame transform is applied.
                float unitsPerPixel = 1f / settings.scaleFactor;
                Vector2 first = vertices[0].position * unitsPerPixel;
                Vector3 offset = PixelAdjustPoint(first) - first;
                for (int i = 0; i + 3 < vertices.Count; i += 4)
                {
                    int start = mesh.currentVertCount;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        var vertex = vertices[i + corner];
                        vertex.position = vertex.position * unitsPerPixel + offset;
                        mesh.AddVert(vertex);
                    }
                    mesh.AddTriangle(start, start + 1, start + 2);
                    mesh.AddTriangle(start + 2, start + 3, start);
                }
            }
            finally
            {
                m_DisableFontTextureRebuiltCallback = false;
            }
        }
    }
}
