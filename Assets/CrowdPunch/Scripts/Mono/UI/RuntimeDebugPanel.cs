using System;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    internal sealed class RuntimeDebugPanel
    {
        private readonly Transform parent;
        private readonly GauntletSequence sequence;
        private readonly Action levelAccessChanged;
        private GameObject panel;
        private Button unlock, invincibility;

        internal RuntimeDebugPanel(Transform parent, GauntletSequence sequence, Action levelAccessChanged)
        {
            this.parent = parent;
            this.sequence = sequence;
            this.levelAccessChanged = levelAccessChanged;
        }

        private bool Available => sequence.DebugCampaign && sequence.RuntimeSettings != null && sequence.RuntimeSettings.EnableDebugPanel;

        internal void Tick()
        {
            if (!Available)
            {
                if (panel == null) return;
                if (panel.activeSelf) panel.SetActive(false);
                if (sequence.PlayerHealth != null) sequence.PlayerHealth.DebugInvincible = false;
                if (sequence.Progress?.AllLevelsUnlocked == true)
                {
                    sequence.Progress.AllLevelsUnlocked = false;
                    levelAccessChanged();
                }
                return;
            }

            var keyboard = Keyboard.current;
            if (keyboard == null || PlatformSession.BlocksInput) return;
            if (keyboard.f7Key.wasPressedThisFrame)
            {
                if (panel == null) Build();
                else panel.SetActive(!panel.activeSelf);
                if (panel.activeSelf) Refresh();
            }
            if (panel == null || !panel.activeSelf) return;
            if (keyboard.f5Key.wasPressedThisFrame) ToggleUnlock();
            if (keyboard.f6Key.wasPressedThisFrame) ToggleInvincibility();
        }

        private void ToggleUnlock()
        {
            if (!Available || PlatformSession.BlocksInput || sequence.Progress == null) return;
            sequence.Progress.AllLevelsUnlocked = !sequence.Progress.AllLevelsUnlocked;
            levelAccessChanged();
            Refresh();
        }

        private void ToggleInvincibility()
        {
            if (!Available || PlatformSession.BlocksInput || sequence.PlayerHealth == null) return;
            sequence.PlayerHealth.DebugInvincible = !sequence.PlayerHealth.DebugInvincible;
            Refresh();
        }

        private void Build()
        {
            panel = PauseMenu.CreateUiObject("Runtime Debug Panel", parent);
            var rect = (RectTransform)panel.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-16, -16);
            rect.sizeDelta = new Vector2(430, 190);
            var canvas = panel.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = short.MaxValue - 1;
            panel.AddComponent<GraphicRaycaster>();
            panel.AddComponent<Image>().color = RingsideUi.Ink;
            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(14, 14, 10, 10);
            layout.spacing = 6;
            layout.childControlWidth = layout.childControlHeight = true;

            RingsideUi.Label(rect, "Debug controls   [F7] Close", 24, 36, RingsideUi.Gold, heading: true);
            unlock = PauseMenu.CreateButton(rect, "Unlock all levels", ToggleUnlock);
            invincibility = PauseMenu.CreateButton(rect, "Player invincible", ToggleInvincibility);
            // Dedicated keys work with the gameplay cursor locked. Mouse clicks in menus keep their navigation focus.
            unlock.navigation = invincibility.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        private void Refresh()
        {
            SetOption(unlock, "[F5] Unlock all levels", sequence.Progress?.AllLevelsUnlocked);
            SetOption(invincibility, "[F6] Player invincible", sequence.PlayerHealth != null
                ? sequence.PlayerHealth.DebugInvincible : (bool?)null);
        }

        private static void SetOption(Button button, string label, bool? value)
        {
            button.interactable = value.HasValue;
            var text = button.GetComponentInChildren<Text>();
            text.text = label + "   " + (value == true ? "ON" : value == false ? "OFF" : "N/A");
            text.color = value == true ? RingsideUi.Gold : value.HasValue ? RingsideUi.Paper : RingsideUi.Muted;
        }
    }
}
