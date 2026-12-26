using System;
using System.Collections.Generic;
using System.Linq;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static CrowdPunch.Mono.UI.RingsideUi;

namespace CrowdPunch.Mono.UI
{
    internal sealed class RingsideSettingsLayout
    {
        private const int RowHeight = 76;
        private const int RowTextSize = 33;
        private const float RowWidth = 902;
        private const float RowPadding = 18;
        private const float CaptionInset = 36;
        private const float ArrowWidth = 44;
        private const float ArrowGap = 8;
        private static readonly Color Panel = new Color32(21, 30, 75, 255);
        private readonly RectTransform viewport, frame, content, footer, rail, pane, clip, track;
        private readonly CanvasGroup page;
        private readonly RingsideBackdrop scrim;
        private readonly RectTransform footerRule;
        private HdrCalibrationPanel hdrPanel;
        private readonly ScrollRect scroll;
        private readonly float paneTop;
        private readonly Text status;
        private readonly InputPromptStrip prompts;
        private readonly Button[] tabs;
        private readonly List<Button> rows = new List<Button>();
        private readonly List<Button> actions = new List<Button>();
        private RectTransform modal, modalBox;
        private RectTransform calibration;
        private Button modalBack, modalAccept;
        private Button scrollbarFocus;
        private Text modalText;
        private int selectedTab;

        internal Button First => hdrPanel == null ? tabs[selectedTab] : rows[0];
        internal int RowCount => rows.Count;
        internal bool HasModal => modal != null;

        internal RingsideSettingsLayout(RectTransform viewport, string[] labels, Action<int, bool> select)
        {
            this.viewport = viewport;
            scrim = PauseMenu.CreateUiObject("Ringside settings scrim", viewport).AddComponent<RingsideBackdrop>();
            scrim.raycastTarget = false;
            CelComicUi.Stretch(scrim.rectTransform);
            frame = Place(viewport, "Settings frame", 0, 0, 1260, 850);
            frame.anchorMin = frame.anchorMax = new Vector2(.045f, .5f);
            frame.pivot = new Vector2(0, .5f);
            frame.anchoredPosition = Vector2.zero;
            Block(frame, "Ink panel", 0, 0, 1260, 850, RingsideUi.Ink);
            page = frame.gameObject.AddComponent<CanvasGroup>();
            var heading = Label(frame, "SETTINGS", 28, 14, 1204, 82, 80, true);
            float headingHeight = Mathf.Max(82, RingsideUi.TextHeight(heading, 1204));
            Position(heading.rectTransform, 28, 14, 1204, headingHeight);
            paneTop = 39 + headingHeight;
            CelComicUi.AddInkShadow(heading, 4);
            Block(frame, "Red rule", 28, paneTop - 20, 1204, 5, RingsideUi.Red);
            rail = Block(frame, "Tab rail", 28, paneTop, 263, 558, Panel);
            tabs = new Button[labels.Length];
            float tabTop = paneTop + 9;
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = PlacedButton(frame, labels[i], 36, tabTop, 247, 62, () => select(index, false), 28);
                float height = ((RectTransform)tabs[i].transform.parent).rect.height;
                Block((RectTransform)tabs[i].transform, "Active tab", 3, 5, 5, height - 10, RingsideUi.Gold);
                tabTop += height + 8;
                Hook(tabs[i], EventTriggerType.Move, data =>
                {
                    if (index != selectedTab && data is AxisEventData axis && axis.moveDir == MoveDirection.Right)
                        select(index, true);
                });
            }

            pane = Block(frame, "Settings rows", 310, paneTop, 922, 558, Panel);
            clip = Block(pane, "Scroll viewport", 10, 8, RowWidth, 542, Panel);
            clip.GetComponent<Image>().raycastTarget = true;
            clip.gameObject.AddComponent<RectMask2D>();
            scroll = pane.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = clip;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 56;
            track = Block(pane, "Scrollbar", 914, 8, 6, 542, RingsideUi.Ink);
            track.GetComponent<Image>().raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            bar.handleRect = Block(track, "Thumb", 0, 0, 6, 0, RingsideUi.Sky);
            CelComicUi.Stretch(bar.handleRect);
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            Hook(bar, EventTriggerType.PointerDown, _ =>
            {
                scrollbarFocus?.Select();
                scrollbarFocus = null;
            });
            Hook(bar, EventTriggerType.Scroll, data => scroll.OnScroll((PointerEventData)data));
            content = Place(clip, "Options", 0, 0, 902, 0);
            var stack = content.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 6;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = content;

            status = Label(frame, "", 314, 687, 910, 44, 25);
            status.color = RingsideUi.Gold;
            footer = Block(frame, "Control deck", 28, 740, 1204, 82, Panel);
            footerRule = Block(footer, "Footer rule", 0, 0, 1204, 3, RingsideUi.Sky);
            prompts = new InputPromptStrip(footer, 16, 8, 505, 64, 22, RingsideUi.Paper);
            Fit();
        }

        internal void Fit()
        {
            Vector2 size = viewport.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            hdrPanel?.Fit(size);
            frame.localScale = Vector3.one * Mathf.Min(size.x * .91f / 1260f, size.y * .85f / 850f);
            if (modalBox != null) modalBox.localScale = frame.localScale;
        }

        internal void BeginTab(int tab)
        {
            if (calibration != null)
            {
                Remove(calibration);
                calibration = null;
                pane.SetParent(frame, false);
                footer.SetParent(frame, false);
                footerRule.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 1204);
                Remove(hdrPanel.Frame);
                hdrPanel = null;
                frame.gameObject.SetActive(true);
                scrim.enabled = true;
            }
            selectedTab = tab;
            scrollbarFocus = null;
            for (int i = 0; i < tabs.Length; i++) tabs[i].transform.Find("Active tab").gameObject.SetActive(i == tab);
            foreach (Transform child in content) Remove(child);
            foreach (var action in actions) Remove(action.transform.parent);
            actions.Clear();
            rows.Clear();
            status.text = "";
        }

        internal Button AddRow(string label, string value, UnityAction click, out Text valueLabel,
            IEnumerable<string> options = null, bool arrows = false, bool slider = false, bool nested = false)
        {
            var button = RingsideUi.Action(content, "", click, true, false, RowHeight, RowTextSize);
            button.name = label;
            var rect = (RectTransform)button.transform;
            float inset = nested ? CaptionInset + 42 : CaptionInset;
            var caption = Label(rect, label, inset, 0, 450 - inset, RowHeight, RowTextSize);
            valueLabel = Label(rect, value, 480, 0, 395, RowHeight, RowTextSize);
            valueLabel.alignment = TextAnchor.MiddleRight;
            valueLabel.color = RingsideUi.Sky;
            var measuredValue = (LocalizedUiLabel)valueLabel;
            // Reserve room for every option so changing the value never moves the controls.
            var candidates = options?.Where(option => option != null).Select(GameText.Get).Append(valueLabel.text).ToArray()
                ?? new[] { valueLabel.text };
            float wanted = candidates.Max(measuredValue.WidthOf) + 10;
            float controlsWidth = arrows ? ArrowWidth + ArrowGap : 0;
            float valueRight = RowWidth - RowPadding - controlsWidth;
            float splitWidth = valueRight - controlsWidth - 16 - inset;
            float captionWanted = ((LocalizedUiLabel)caption).WidthOf(caption.text) + 10;
            float minimumValueWidth = arrows ? 288 : 320;
            bool stacked = !slider && wanted > 460 && Mathf.Max(180, captionWanted) + wanted > splitWidth;
            float maximumValueWidth = stacked ? valueRight - controlsWidth - RowPadding : splitWidth - 180;
            float valueWidth = slider ? 112 : Mathf.Clamp(wanted, minimumValueWidth, maximumValueWidth);
            float valueLeft = valueRight - valueWidth;
            float captionWidth = stacked ? RowWidth - RowPadding - inset
                : slider ? 450 - inset : valueLeft - controlsWidth - 16 - inset;
            float captionHeight = RingsideUi.TextHeight(caption, captionWidth);
            float valueHeight = candidates.Max(candidate => measuredValue.HeightForWidth(valueWidth, candidate)) + 22;
            float height;
            if (stacked)
            {
                valueHeight = Mathf.Max(56, valueHeight);
                height = captionHeight + valueHeight + 12;
                Position(caption.rectTransform, inset, 8, captionWidth, captionHeight);
                Position(valueLabel.rectTransform, valueLeft, captionHeight + 8, valueWidth, valueHeight);
            }
            else
            {
                height = Mathf.Max(RowHeight, captionHeight + 18, valueHeight);
                Position(caption.rectTransform, inset, 0, captionWidth, height);
                Position(valueLabel.rectTransform, valueLeft, 0, valueWidth, height);
            }
            if (nested)
            {
                Block(rect, "Parent stem", CaptionInset + 4, 0, 3, height * .5f, RingsideUi.Sky);
                Block(rect, "Parent branch", CaptionInset + 4, height * .5f - 2, 24, 3, RingsideUi.Sky);
            }
            button.GetComponent<LayoutElement>().preferredHeight = height;
            RegisterRow(button);
            return button;
        }

        internal void AddDestructiveRow(string label, UnityAction click)
        {
            var button = RingsideUi.Action(content, label, click, enabled: true, primary: false,
                RowHeight, RowTextSize, danger: true);
            RingsideUi.FitAction(button, RowWidth, RowHeight);
            RegisterRow(button);
        }

        private void RegisterRow(MenuFocusButton button)
        {
            rows.Add(button);
            Hook(button, EventTriggerType.Deselect, data =>
            {
                // uGUI clears the old selection before sending the scrollbar its pointer press.
                if (data is PointerEventData pointer && pointer.pointerCurrentRaycast.gameObject is { } hit
                    && hit.transform.IsChildOf(track))
                    scrollbarFocus = button;
            });
            Hook(button, EventTriggerType.Select, _ =>
            {
                if (button != scrollbarFocus) RevealRow(button);
            });
            Hook(button, EventTriggerType.Move, data =>
            {
                if (data.selectedObject == button.gameObject) RevealRow(button);
            });
            button.BeforeSubmit += () => RevealRow(button);
            Hook(button, EventTriggerType.Scroll, data => scroll.OnScroll((PointerEventData)data));
        }

        internal void RevealRow(Button button)
        {
            scroll.StopMovement();
            RingsideUi.RevealInScrollView(scroll, (RectTransform)button.transform);
        }

        internal void UpdateHeadroom(int paper, int peak) => hdrPanel?.UpdateWarning(paper, peak);

        internal RectTransform AddCalibrationStrip(string scene, string ui, string peak, int windowsWhite, int displayPeak)
        {
            hdrPanel = new HdrCalibrationPanel(viewport, windowsWhite, displayPeak);
            pane.SetParent(hdrPanel.Frame, false);
            footer.SetParent(hdrPanel.Frame, false);
            footerRule.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 922);
            frame.gameObject.SetActive(false);
            scrim.enabled = false;
            // Keep the patches in view when a translated slider label wraps or the list scrolls.
            calibration = Place(pane, "HDR references", 10, 8, RowWidth, 144);
            float width = RowWidth / 3;
            var labels = new[] { scene, ui, peak };
            float height = 40;
            for (int i = 0; i < labels.Length; i++)
            {
                var caption = Label(calibration, labels[i], i * width + 6, 0, width - 12, 40, 23);
                caption.alignment = TextAnchor.MiddleCenter;
                height = Mathf.Max(height, RingsideUi.TextHeight(caption, width - 12) + 6);
            }
            foreach (RectTransform child in calibration)
                child.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            calibration.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height + 104);
            return Block(calibration, "White and black levels", 0, height, RowWidth, 96, Color.black);
        }

        internal void AddNote(string text)
        {
            var holder = Place(content, "Setting note", 0, 0, RowWidth, 66);
            var note = Label(holder, text, 12, 0, RowWidth - 24, 66, 29);
            note.color = RingsideUi.Muted;
            float height = Mathf.Max(66, RingsideUi.TextHeight(note, RowWidth - 24) + 14);
            holder.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            Position(note.rectTransform, 12, 0, RowWidth - 24, height);
        }

        internal Slider AddSlider(Button row, int min, int max, int value, UnityAction<float> change)
        {
            var root = Place((RectTransform)row.transform, "Slider", 465,
                (row.GetComponent<LayoutElement>().preferredHeight - 52) / 2, 295, 52);
            var slider = root.gameObject.AddComponent<Slider>();
            var hit = Block(root, "Slider track area", 0, 0, 295, 52, Color.clear);
            hit.GetComponent<Image>().raycastTarget = true;
            Block(root, "Track", 10, 22, 275, 8, RingsideUi.Ink);
            var fillArea = Place(root, "Fill area", 10, 22, 275, 8);
            slider.fillRect = Block(fillArea, "Fill", 0, 0, 275, 8, RingsideUi.Gold);
            CelComicUi.Stretch(slider.fillRect);
            var handleArea = Place(root, "Handle travel", 10, 0, 275, 52);
            var handle = Block(handleArea, "Handle", 0, 0, 20, 0, RingsideUi.Paper);
            handle.pivot = new Vector2(.5f, .5f);
            handle.sizeDelta = new Vector2(20, -24);
            slider.handleRect = handle;
            slider.navigation = new Navigation { mode = Navigation.Mode.None };
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(change);
            Hook(slider, EventTriggerType.PointerDown, _ => row.Select());
            Hook(slider, EventTriggerType.Scroll, data => scroll.OnScroll((PointerEventData)data));
            return slider;
        }

        internal void AddArrows(Button row, Action<int> step)
        {
            var rect = (RectTransform)row.transform;
            var value = rect.GetComponentsInChildren<Text>().First(label => label.alignment == TextAnchor.MiddleRight);
            float top = -value.rectTransform.anchoredPosition.y + (value.rectTransform.rect.height - 48) / 2;
            float valueLeft = value.rectTransform.anchoredPosition.x;
            var left = PlacedButton(rect, "<", valueLeft - ArrowGap - ArrowWidth, top, ArrowWidth, 48,
                () => { row.Select(); step(-1); }, 24, showFocusArrow: false);
            var right = PlacedButton(rect, ">", RowWidth - RowPadding - ArrowWidth, top, ArrowWidth, 48,
                () => { row.Select(); step(1); }, 24, showFocusArrow: false);
            left.navigation = right.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        internal Button FirstFooter => actions[0];

        internal Button AddFooter(string text, int x, int width, UnityAction click, bool primary = false)
        {
            var button = PlacedButton(footer, text, x, 12, width, 58, click, 24, primary);
            actions.Add(button);
            return button;
        }

        internal void Link(Button focus = null)
        {
            for (int i = 0; i + 1 < actions.Count; i++)
            {
                var button = actions[i];
                var holder = (RectTransform)button.transform.parent;
                var next = (RectTransform)actions[i + 1].transform.parent;
                var label = button.GetComponentInChildren<Text>();
                float textInsets = 4 + label.rectTransform.offsetMin.x - label.rectTransform.offsetMax.x;
                float available = next.anchoredPosition.x - holder.anchoredPosition.x - 12;
                float width = Mathf.Clamp(Mathf.Ceil(label.preferredWidth) + textInsets + 4, holder.rect.width, available);
                holder.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                holder.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, RingsideUi.FitAction(button, width, 58));
            }
            Button lastTab = hdrPanel == null ? tabs[selectedTab] : null;
            for (int i = 0; i < tabs.Length; i++)
                Navigate(tabs[i], i > 0 ? tabs[i - 1] : null, i + 1 < tabs.Length ? tabs[i + 1] : actions[0], null,
                    i == selectedTab ? (rows.Count > 0 ? rows[0] : actions[0]) : null);
            for (int i = 0; i < rows.Count; i++)
                Navigate(rows[i], i > 0 ? rows[i - 1] : lastTab, i + 1 < rows.Count ? rows[i + 1] : actions[0], lastTab, null);
            for (int i = 0; i < actions.Count; i++)
                Navigate(actions[i], rows.Count > 0 ? rows[rows.Count - 1] : lastTab, null,
                    i > 0 ? actions[i - 1] : lastTab, i + 1 < actions.Count ? actions[i + 1] : null);
            FitDeck();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1;
            (focus ?? First).Select();
        }

        internal Button RowAt(int index) => index < rows.Count ? rows[index] : null;
        internal int RowIndex(Button row) => rows.IndexOf(row);
        internal void Status(string text)
        {
            status.text = GameText.Get(text);
            FitDeck();
        }

        internal void Prompts(ControllerGlyphs profile, bool adjust)
        {
            if (prompts.ShowSettings(profile, adjust)) FitDeck();
        }

        private void FitDeck()
        {
            float actionsHeight = actions.Count == 0 ? 0
                : actions.Max(action => ((RectTransform)action.transform.parent).rect.height) + 24;
            float footerHeight = Mathf.Max(82, actionsHeight, prompts.Height + 16);
            float footerTop = 822 - footerHeight;
            float statusHeight = Mathf.Max(44, RingsideUi.TextHeight(status, 910));
            float statusTop = footerTop - 9 - statusHeight;
            float paneHeight = statusTop - 8 - paneTop;
            Position(footer, 28, footerTop, 1204, footerHeight);
            prompts.CenterVertically(footerHeight);
            foreach (var action in actions)
            {
                var holder = (RectTransform)action.transform.parent;
                holder.anchoredPosition = new Vector2(holder.anchoredPosition.x, (holder.rect.height - footerHeight) * .5f);
            }
            float inset = calibration == null ? 0 : calibration.rect.height;
            if (hdrPanel != null)
            {
                paneHeight = inset + 16 + 12 + rows.Sum(row => row.GetComponent<LayoutElement>().preferredHeight);
                hdrPanel.Layout(pane, paneHeight, footer, footerHeight);
                hdrPanel.Fit(viewport.rect.size);
            }
            else
            {
                Position(status.rectTransform, 314, statusTop, 910, statusHeight);
                Position(pane, 310, paneTop, 922, paneHeight);
                Position(rail, 28, paneTop, 263, paneHeight);
            }
            Position(clip, 10, 8 + inset, RowWidth, paneHeight - 16 - inset);
            Position(track, 914, 8 + inset, 6, paneHeight - 16 - inset);
        }

        internal void ShowModal(string text, string accept, UnityAction confirm, UnityAction cancel, bool destructive = false,
            string instruction = null)
        {
            // The overlay sits outside the disabled page CanvasGroup.
            modal = Block(viewport, "Confirmation overlay", 0, 0, 0, 0, new Color32(12, 17, 49, 220));
            CelComicUi.Stretch(modal);
            modal.GetComponent<Image>().raycastTarget = true;
            var box = modalBox = Block(modal, "Confirmation", 0, 0, 810, 265, Panel);
            box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f, .5f);
            box.anchoredPosition = Vector2.zero;
            box.localScale = frame.localScale;
            Block(box, "Red trim", 0, 0, 810, 5, RingsideUi.Red);
            modalText = Label(box, text, 25, 25, 760, 122, 36, true);
            modalText.alignment = TextAnchor.MiddleCenter;
            float textHeight = Mathf.Max(122, RingsideUi.TextHeight(modalText, 760) + 10);
            Position(modalText.rectTransform, 25, 25, 760, textHeight);
            if (instruction != null)
            {
                var caption = Label(box, instruction, 25, 25, 760, 42, 28);
                caption.name = "Modal instruction";
                caption.alignment = TextAnchor.MiddleCenter;
                float titleHeight = Mathf.Max(44, RingsideUi.TextHeight(modalText, 760));
                float captionHeight = Mathf.Max(38, RingsideUi.TextHeight(caption, 760));
                textHeight = Mathf.Max(122, titleHeight + captionHeight + 10);
                float titleTop = 25 + (textHeight - titleHeight - captionHeight) * .5f;
                Position(modalText.rectTransform, 25, titleTop, 760, titleHeight);
                Position(caption.rectTransform, 25, titleTop + titleHeight, 760, captionHeight);
            }
            float buttonsTop = textHeight + 52;
            modalBack = PlacedButton(box, accept == null || destructive ? "Cancel" : "Revert", accept == null ? 282 : 149,
                buttonsTop, 246, 62, cancel, 29);
            var backHolder = (RectTransform)modalBack.transform.parent;
            float buttonsHeight = backHolder.rect.height;
            if (accept != null)
            {
                Button acceptButton = modalAccept = PlacedButton(box, accept, 415, buttonsTop, 246, 62, confirm, 29,
                    primary: !destructive, danger: destructive);
                var acceptHolder = (RectTransform)acceptButton.transform.parent;
                buttonsHeight = Mathf.Max(buttonsHeight, acceptHolder.rect.height);
                backHolder.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, buttonsHeight);
                acceptHolder.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, buttonsHeight);
                Navigate(modalBack, null, null, null, acceptButton);
                Navigate(acceptButton, null, null, modalBack, null);
            }
            box.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, buttonsTop + buttonsHeight + 29);
            modalBack.Select();
            page.interactable = false;
        }

        internal void ModalText(string text) { if (modalText != null) modalText.text = GameText.Get(text); }

        internal void EnableConfirmation(bool enabled)
        {
            if (modalAccept == null || modalAccept.interactable == enabled) return;
            if (!enabled && EventSystem.current?.currentSelectedGameObject == modalAccept.gameObject)
                modalBack.Select();
            modalAccept.interactable = enabled;
        }

        internal bool IsCancelTarget(Vector2 point)
        {
            if (modalBack == null) return false;
            var canvas = viewport.GetComponentInParent<Canvas>();
            UnityEngine.Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)modalBack.transform, point, camera);
        }

        internal void CloseModal()
        {
            if (modal != null) Remove(modal);
            modal = null;
            modalBox = null;
            modalBack = modalAccept = null;
            page.interactable = true;
        }

        internal static void Hook(Selectable control, EventTriggerType type, UnityAction<BaseEventData> action)
        {
            var trigger = control.GetComponent<EventTrigger>() ?? control.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(action);
            trigger.triggers.Add(entry);
        }

        private static void Navigate(Selectable control, Selectable up, Selectable down, Selectable left, Selectable right) =>
            control.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = up, selectOnDown = down,
                selectOnLeft = left, selectOnRight = right };

        private static Text Label(RectTransform parent, string text, float x, float y, float width, float height, int size, bool heading = false)
        {
            var label = RingsideUi.Label(parent, text, size, height, RingsideUi.Paper, heading);
            Position(label.rectTransform, x, y, width, height);
            return label;
        }

        private static void Remove(Transform item)
        {
            item.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(item.gameObject);
        }
    }
}
