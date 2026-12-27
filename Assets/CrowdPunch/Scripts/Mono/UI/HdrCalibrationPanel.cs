using UnityEngine;
using UnityEngine.UI;
using static CrowdPunch.Mono.UI.RingsideUi;

namespace CrowdPunch.Mono.UI
{
    // Leave the actual camera output visible beside the panel, including while paused.
    internal sealed class HdrCalibrationPanel
    {
        internal const string WindowsWhite = "Windows SDR white  {0} nits";
        internal const string DisplayPeak = "Display peak  {0} nits";
        internal const string SceneHint = "Adjust HDR brightness until you can see the arena clearly.";
        internal const string PeakHint = "Start at the display peak. Check the + for highlight detail.";
        internal const string Warning = "Little room for highlights. Lower HDR brightness for more contrast.";
        internal readonly RectTransform Frame;
        private readonly Text warning;
        private readonly float paneTop;

        internal HdrCalibrationPanel(RectTransform viewport, int windowsWhite, int displayPeak)
        {
            Frame = Block(viewport, "HDR calibration panel", 0, 0, 962, 900, Ink);
            Frame.anchorMin = Frame.anchorMax = new Vector2(.02f, .5f);
            Frame.pivot = new Vector2(0, .5f);
            float y = 12;
            y += Line("HDR Calibration", 24, y, 914, 54, Paper, true).rectTransform.rect.height + 8;
            Block(Frame, "Red rule", 20, y, 922, 5, Red);
            y += 14;
            var white = Line(Reading(WindowsWhite, windowsWhite), 26, y, 446, 28, Sky);
            var peak = Line(Reading(DisplayPeak, displayPeak), 490, y, 446, 28, Sky);
            peak.alignment = TextAnchor.MiddleRight;
            y += Mathf.Max(white.rectTransform.rect.height, peak.rectTransform.rect.height) + 10;
            y += Line(SceneHint, 26, y, 910, 26, Paper).rectTransform.rect.height + 4;
            y += Line(PeakHint, 26, y, 910, 26, Paper).rectTransform.rect.height + 12;
            paneTop = y;
            warning = Line(Warning, 26, 0, 910, 25, Gold);
        }

        private Text Line(string text, float x, float y, float width, int size, Color color, bool heading = false)
        {
            var label = Label(Frame, text, size, size * 2, color, heading);
            Position(label.rectTransform, x, y, width, TextHeight(label, width));
            return label;
        }

        // A missing measurement must not be presented as the renderer's fallback value.
        internal static string Reading(string key, int nits) =>
            GameText.Format(key, nits > 0 ? nits.ToString(GameText.FormatProvider) : "?");

        internal static bool LowHeadroom(int paper, int peak) => paper * 5 >= peak * 4;

        internal void UpdateWarning(int paper, int peak) =>
            warning.enabled = LowHeadroom(paper, peak);

        internal void Layout(RectTransform pane, float paneHeight, RectTransform footer, float footerHeight)
        {
            Position(pane, 20, paneTop, 922, paneHeight);
            float top = paneTop + paneHeight + 8;
            // Reserve warning space so the slider under the pointer never moves as it appears.
            warning.rectTransform.anchoredPosition = new Vector2(26, -top);
            top += warning.rectTransform.rect.height + 8;
            Position(footer, 20, top, 922, footerHeight);
            Frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, top + footerHeight + 16);
        }

        internal void Fit(Vector2 size) =>
            Frame.localScale = Vector3.one * Mathf.Min(size.x * .46f / Frame.rect.width, size.y * .94f / Frame.rect.height);
    }
}
