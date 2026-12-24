using CrowdPunch.Configuration;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static CrowdPunch.Mono.UI.RingsideUi;

namespace CrowdPunch.Mono.UI
{
    // LOOP-007. The focused footer action owns horizontal navigation. Vertical moves read the page.
    internal sealed class RingsideCredits
    {
        private const string Licenses = "Third-Party Licenses";
        private const float Width = 1140;
        private static readonly Color Panel = new Color32(21, 30, 75, 255);
        private readonly RectTransform viewport, frame, roll, notice, pane, footer;
        private readonly Text title, counter, noticeTitle, noticeBody;
        private readonly ScrollRect scroll;
        private readonly InputPromptStrip prompts;
        private readonly Button open, previous, next, back;
        private readonly Button[] actions;
        private readonly System.Action close, confirm;
        private string[] sections;
        private int index;
        private float rollPosition = 1;
        private bool Reading => notice.gameObject.activeSelf;
        internal Button First => Reading ? next : open;

        internal RingsideCredits(RectTransform viewport, ControllerGlyphs profile, CreditsSettings contributors,
            System.Action close, System.Action confirm)
        {
            this.viewport = viewport;
            this.close = close;
            this.confirm = confirm;
            var scrim = PauseMenu.CreateUiObject("Credits scrim", viewport).AddComponent<RingsideBackdrop>();
            scrim.raycastTarget = false;
            CelComicUi.Stretch(scrim.rectTransform);
            frame = Block(viewport, "Credits frame", 0, 0, 1260, 850, Ink);
            frame.anchorMin = frame.anchorMax = new Vector2(.045f, .5f);
            frame.pivot = new Vector2(0, .5f);
            title = Label(frame, "Credits", 76, 82, Paper, heading: true);
            Position(title.rectTransform, 28, 12, 1000, 88);
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 32;
            title.resizeTextMaxSize = 76;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            CelComicUi.AddInkShadow(title, 4);
            counter = Label(frame, "", 32, 60, Gold, localized: false);
            counter.alignment = TextAnchor.MiddleRight;
            Position(counter.rectTransform, 1030, 32, 190, 60);
            Block(frame, "Red rule", 28, 105, 1204, 5, Red);

            pane = Block(frame, "Credits reader", 28, 126, 1204, 570, Panel);
            scroll = pane.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 68;
            scroll.viewport = Block(pane, "Viewport", 8, 8, 1168, 554, Panel);
            scroll.viewport.GetComponent<Image>().raycastTarget = true;
            scroll.viewport.gameObject.AddComponent<RectMask2D>();
            var track = Block(pane, "Scrollbar", 1180, 8, 16, 554, Ink);
            track.GetComponent<Image>().raycastTarget = true;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            bar.navigation = new Navigation { mode = Navigation.Mode.None };
            bar.handleRect = Block(track, "Thumb", 0, 0, 16, 0, Sky);
            CelComicUi.Stretch(bar.handleRect);
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            roll = Place(scroll.viewport, "Contributors", 14, 0, Width, 0);
            BuildRoll(contributors);
            notice = Place(scroll.viewport, "License", 14, 0, Width, 0);
            noticeTitle = Label(notice, "", 40, 0, Gold, localized: false);
            noticeBody = Label(notice, "", 29, 0, Paper, localized: false);
            noticeBody.supportRichText = false;
            noticeBody.lineSpacing = 1.12f;

            footer = Block(frame, "Control deck", 28, 710, 1204, 112, Panel);
            Block(footer, "Footer rule", 0, 0, 1204, 3, Sky);
            prompts = new InputPromptStrip(footer, 16, 0, 481, 60, 23, Paper);
            open = PlacedButton(footer, Licenses, 503, 0, 470, 68, OpenLicenses, 34, primary: true);
            previous = PlacedButton(footer, "Previous", 503, 0, 230, 68, () => Step(-1), 30);
            next = PlacedButton(footer, "Next", 743, 0, 230, 68, () => Step(1), 30);
            back = PlacedButton(footer, "Back", 983, 0, 207, 68, () => { confirm(); Back(); }, 32);
            actions = new[] { open, previous, next, back };
            foreach (var button in actions)
            {
                RingsideSettingsLayout.Hook(button, EventTriggerType.Move, data =>
                {
                    var direction = ((AxisEventData)data).moveDir;
                    if (direction == MoveDirection.Up) ScrollBy(-96);
                    if (direction == MoveDirection.Down) ScrollBy(96);
                });
                RingsideSettingsLayout.Hook(button, EventTriggerType.Scroll, data => scroll.OnScroll((PointerEventData)data));
            }
            SetPage(false);
            Tick(profile, false, false);
        }

        private void BuildRoll(CreditsSettings contributors)
        {
            float y = 10;
            Credit("Game Design and Development", contributors?.GameDesignAndDevelopment);
            Credit("Music", "Tomality  /  Electro Swing Music Pack, Vol. 1 & 2");
            Credit("Player Character", "PixelMeshStudio");
            Credit("Characters and Animation", "Meshtint Studio   /   Explosive LLC");
            Credit("Environments", "Quaternius   /   Kay Lousberg (KayKit)   /   Kenney");
            Credit("Visual Effects", "Jean Moreno (JMO)   /   Vefects\nTravis Game Assets   /   LowlyPoly");
            Credit("Sound Effects", "Kenney   /   rubberduck");
            Credit("Freesound", "j1987   /   unfa   /   Jofae   /   nicholasdaryl   /   modusmogulus");
            Credit("Technology", "More Mountains  /  Feel\nRiley Labrecque  /  Steamworks.NET\nCyberAgent  /  Nova Shader");
            Credit("Typefaces", "Bangers   /   Barlow   /   Noto Sans\nLiberation Sans   /   Lato   /   Orange Kid");
            Credit("Special Thanks", contributors?.SpecialThanks);
            y += 22;
            Legal("Crowd Punch was made with Unity\u00ae. Unity is a trademark or registered trademark of Unity Technologies\n" +
                "Copyright \u00a9 2005-2026 Unity Technologies. All rights reserved.");
            Legal("\u00a92026 Valve Corporation. Steam and the Steam logo are trademarks and/or registered trademarks of Valve Corporation in the U.S. and/or other countries.");
            roll.sizeDelta = new Vector2(Width, y);

            void Credit(string role, string name)
            {
                if (string.IsNullOrWhiteSpace(name)) return;
                var job = (LocalizedUiLabel)Label(roll, role, 32, 0, Gold, heading: true);
                FitWords(job, 360, 24);
                var people = Label(roll, "", 32, 0, Paper, localized: false);
                people.name = role + " names";
                people.supportRichText = false;
                people.text = name.Trim().Replace("\r\n", "\n");
                float height = Mathf.Max(74, Mathf.Max(TextHeight(job, 360), TextHeight(people, 738)) + 22);
                Position(job.rectTransform, 4, y, 360, height);
                Position(people.rectTransform, 392, y, 738, height);
                y += height;
                Block(roll, "Divider", 4, y, Width - 12, 2, new Color32(59, 74, 132, 255));
            }

            void Legal(string text)
            {
                var label = Label(roll, text, 26, 0, Sky, localized: false);
                float height = TextHeight(label, Width - 12) + 10;
                Position(label.rectTransform, 4, y, Width - 12, height);
                y += height + 16;
            }
        }

        internal void Tick(ControllerGlyphs profile, bool pageUp, bool pageDown)
        {
            Vector2 size = viewport.rect.size;
            if (size.x > 0 && size.y > 0)
                frame.localScale = Vector3.one * Mathf.Min(size.x * .91f / 1260, size.y * .85f / 850);
            if (prompts.ShowCredits(profile))
            {
                float height = Mathf.Max(100, prompts.Height + 16);
                foreach (var button in actions)
                    height = Mathf.Max(height, ((RectTransform)button.transform.parent).rect.height + 16);
                Position(footer, 28, 822 - height, 1204, height);
                prompts.CenterVertically(height);
                foreach (var button in actions)
                {
                    var holder = (RectTransform)button.transform.parent;
                    holder.anchoredPosition = new Vector2(holder.anchoredPosition.x, (holder.rect.height - height) / 2);
                }
                pane.sizeDelta = new Vector2(1204, 680 - height);
                scroll.viewport.sizeDelta = new Vector2(1168, 664 - height);
                scroll.verticalScrollbar.GetComponent<RectTransform>().sizeDelta = new Vector2(16, 664 - height);
            }
            if (pageUp || pageDown) ScrollBy((pageUp ? -1 : 1) * scroll.viewport.rect.height * .9f);
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null) First.Select();
        }

        private void ScrollBy(float pixels)
        {
            float range = scroll.content.rect.height - scroll.viewport.rect.height;
            if (range <= 0) return;
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - pixels / range);
        }

        private void OpenLicenses()
        {
            confirm();
            sections ??= ThirdPartyNotices.Read();
            rollPosition = scroll.verticalNormalizedPosition;
            SetPage(true);
            Step(0);
            First.Select();
        }

        private void Step(int delta)
        {
            if (delta != 0) confirm();
            index = (index + delta + sections.Length) % sections.Length;
            counter.text = $"{index + 1:00} / {sections.Length:00}";
            string section = sections[index];
            int end = section.IndexOf('\n');
            noticeTitle.text = section.Substring(0, end);
            noticeBody.text = section.Substring(end + 1).Trim();
            float heading = TextHeight(noticeTitle, Width) + 12;
            float body = TextHeight(noticeBody, Width) + 12;
            Position(noticeTitle.rectTransform, 0, 8, Width, heading);
            Position(noticeBody.rectTransform, 0, heading + 16, Width, body);
            notice.sizeDelta = new Vector2(Width, heading + body + 32);
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1;
        }

        internal void Back()
        {
            if (!Reading) { close(); return; }
            SetPage(false);
            scroll.verticalNormalizedPosition = rollPosition;
            First.Select();
        }

        private void SetPage(bool licenses)
        {
            title.text = GameText.Get(licenses ? Licenses : "Credits");
            counter.enabled = licenses;
            roll.gameObject.SetActive(!licenses);
            notice.gameObject.SetActive(licenses);
            scroll.StopMovement();
            scroll.content = licenses ? notice : roll;
            open.transform.parent.gameObject.SetActive(!licenses);
            previous.transform.parent.gameObject.SetActive(licenses);
            next.transform.parent.gameObject.SetActive(licenses);
            Link(open, null, back);
            Link(previous, null, next);
            Link(next, previous, back);
            Link(back, licenses ? next : open, null);

            static void Link(Button button, Button left, Button right) =>
                button.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = left, selectOnRight = right };
        }
    }
}
