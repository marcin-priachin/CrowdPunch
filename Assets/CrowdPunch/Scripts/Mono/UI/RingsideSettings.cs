using System;
using System.Linq;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using DisplayMode = CrowdPunch.Configuration.PlayerDisplayPreferences.Mode;

namespace CrowdPunch.Mono.UI
{
    internal sealed class RingsideSettings
    {
        private const int SaveDataTab = 4;
        private const string ClearSaveLabel = "Clear Save Data";
        private const string ClearSaveDescription = "This clears saved level completion, best scores and chapter unlocks.";
        private static readonly string[] PreferenceTabs = { "Controls", "Audio", "Accessibility", "Display" };
        private static readonly string[] DisplayModes = { "Windowed", "Borderless Fullscreen" };
        private static readonly string[] ToggleValues = { "Off", "On" };
        private static int[] FrameRates => PlayerPreferences.FrameRates;
        private static int[] RenderScales => PlayerPreferences.RenderScales;
        private static readonly PlayerPreference[] Audio = { PlayerPreference.Master, PlayerPreference.Music,
            PlayerPreference.Effects, PlayerPreference.CrowdImpacts, PlayerPreference.MenuSounds };
        private readonly RingsideSettingsLayout view;
        private readonly SettingsBindings bindings;
        private readonly Action close;
        private readonly Action<PlayerPreference> preview;
        private PlayerPreference? pendingPreview;
        private double nextPreview;
        private readonly Func<bool> clearSaveData;
        private int tab, bindingAction = -1, bindingOrigin;
        private bool controller, capturing, navigationWasEnabled;
        private SteamActionPad bindingPad;

        private static SteamActionPad ActiveSteamPad()
        {
            if (Gamepad.current != null) return Gamepad.current as SteamActionPad;
            foreach (var pad in Gamepad.all)
                if (pad is SteamActionPad native) return native;
            return null;
        }
        private int captureSeconds;
        private string captureTitle;
        private ControllerGlyphs promptProfile;
        private int capturedFrame = -1;
        private Button editing;
        private Action<bool> finishEdit;
        private Navigation editNavigation;
        private Action dismissModal;
        private DisplayMode? displayDraft;
        private DisplayMode observedMode, previousMode;
        private DisplayInfo observedDisplay;
        private double confirmUntil, nextDisplayCheck;
        private int modeChangedFrame;
        private bool resetDisplayMode;

        internal Button First => view.First;

        internal RingsideSettings(RectTransform viewport, SettingsBindings bindings, ControllerGlyphs glyphs,
            Action close, Action<PlayerPreference> preview, Func<bool> clearSaveData)
        {
            this.bindings = bindings;
            this.close = close;
            this.preview = preview;
            this.clearSaveData = clearSaveData;
            promptProfile = glyphs;
            controller = glyphs.IsGamepad;
            var tabs = clearSaveData == null ? PreferenceTabs : PreferenceTabs.Append("Save Data").ToArray();
            view = new RingsideSettingsLayout(viewport, tabs, SelectTab);
            Build();
        }

        internal void Tick(ControllerGlyphs glyphs)
        {
            promptProfile = glyphs;
            if (tab == 0 && controller && !capturing && editing == null && !view.HasModal && bindingPad != ActiveSteamPad())
            {
                bindingAction = -1;
                Build(0);
            }
            if (pendingPreview.HasValue && Time.unscaledTimeAsDouble >= nextPreview)
                PlayPreview(pendingPreview.Value);
            if (capturedFrame >= 0 && capturedFrame < Time.frameCount)
            {
                if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = navigationWasEnabled;
                capturedFrame = -1;
            }
            view.Fit();
            if (capturing && captureSeconds != bindings.SecondsRemaining)
                view.ModalText(CaptureCountdown());
            if (editing != null && EventSystem.current?.currentSelectedGameObject != editing.gameObject) FinishEdit(true);
            if (glyphs.IsGamepad && !view.HasModal && EventSystem.current?.currentSelectedGameObject == null) view.First.Select();
            if (confirmUntil > 0)
            {
                double remaining = confirmUntil - Time.unscaledTimeAsDouble;
                if (remaining <= 0) FinishDisplay(false);
                else
                {
                    ObserveConfirmation(DisplayMode.Current);
                    view.EnableConfirmation(CanKeepDisplay());
                    view.ModalText(ConfirmationText(observedMode, Mathf.CeilToInt((float)remaining)));
                }
            }
            else if (tab == 3 && editing == null && !view.HasModal) RefreshDisplay();
            UpdatePrompts();
        }

        internal void CancelBindingCapture()
        {
            if (capturing) bindings.Cancel();
        }

        internal void CancelControllerCapture()
        {
            if (controller) CancelBindingCapture();
        }

        internal void Back()
        {
            if (capturedFrame == Time.frameCount) return;
            if (dismissModal != null) dismissModal();
            else if (editing != null)
            {
                var row = editing;
                FinishEdit(false);
                UpdatePrompts();
                if (EventSystem.current?.currentSelectedGameObject == row.gameObject) view.RevealRow(row);
            }
            else if (bindingAction >= 0) CloseBindings();
            else close();
        }

        internal void Dispose()
        {
            if (capturing) bindings.Cancel();
            if (capturedFrame >= 0 && EventSystem.current != null)
                EventSystem.current.sendNavigationEvents = navigationWasEnabled;
            if (confirmUntil > 0) RevertDisplay();
            FinishEdit(true);
            PlayerPreferences.Save();
        }

        private void SelectTab(int index, bool focusRows)
        {
            FinishEdit(true);
            pendingPreview = null;
            tab = index;
            bindingAction = -1;
            Build(focusRows ? 0 : -1);
        }

        private void Build(int focusRow = -1)
        {
            view.BeginTab(tab);
            switch (tab)
            {
                case 0: BuildControls(); break;
                case 1: BuildAudio(); break;
                case 2: BuildAccessibility(); break;
                case 3: BuildDisplay(); break;
                case SaveDataTab:
                    view.AddNote(ClearSaveDescription);
                    view.AddDestructiveRow(ClearSaveLabel, ConfirmClearSaveData);
                    break;
            }
            if (bindingAction < 0 && tab < SaveDataTab)
            {
                view.AddFooter("Reset " + PreferenceTabs[tab], 527, 219, tab == 0 ? ConfirmResetControls : ResetTab);
                if (tab == 3 && HasPendingDisplay()) view.AddFooter("Apply", 761, 207, ApplyDisplay, true);
            }
            view.AddFooter("Back", 1001, 184, Back);
            view.Link(focusRow >= 0 ? view.RowAt(focusRow) : null);
            UpdatePrompts();
        }

        private void ConfirmClearSaveData()
        {
            string message = GameText.Get(ClearSaveDescription) + "\n" + GameText.Get("Steam rankings are kept.")
                + "\n" + GameText.Get("You will return to the main menu.");
            ConfirmDestructiveAction(message, ClearSaveLabel, view.RowAt(0), () =>
            {
                if (!clearSaveData()) view.Status("Campaign save could not be cleared.");
            });
        }

        private void ConfirmResetControls() =>
            ConfirmDestructiveAction("Reset Controls", "Reset Controls", view.FirstFooter, ResetTab,
                "Restore default bindings and settings for keyboard, mouse and controller?");

        private void ConfirmDestructiveAction(string message, string accept, Button origin, Action confirm,
            string instruction = null)
        {
            void CloseConfirmation()
            {
                dismissModal = null;
                view.CloseModal();
                origin.Select();
            }

            dismissModal = CloseConfirmation;
            view.ShowModal(message, accept, () =>
            {
                CloseConfirmation();
                confirm();
            }, CloseConfirmation, destructive: true, instruction: instruction);
        }

        private void BuildControls()
        {
            if (bindingAction >= 0)
            {
                view.AddNote(GameText.Get(SettingsBindings.ActionLabels[bindingAction]) + " / "
                    + GameText.Get(controller ? "Controller" : "Keyboard & Mouse"));
                int ordinal = 0;
                foreach (int slot in bindings.Slots(bindingAction, controller))
                {
                    if (bindings.IsFixed(bindingAction, slot))
                    {
                        view.AddNote("Mouse movement rotates the camera. You can also bind rotation keys below.");
                        continue;
                    }
                    var row = view.AddRow(bindings.Label(bindingAction, slot, ordinal++), bindings.Display(bindingAction, slot),
                        () => Capture(slot), out _);
                    row.gameObject.name = "Binding " + slot;
                }
                return;
            }

            view.AddRow("Input Device", controller ? "Controller" : "Keyboard & Mouse", () =>
            {
                controller = !controller;
                Build(0);
            }, out _, new[] { "Keyboard & Mouse", "Controller" });
            bindingPad = controller ? ActiveSteamPad() : null;
            if (bindingPad != null)
            {
                view.AddRow("Controller", "Steam Input  >", () =>
                {
                    if (bindingPad?.OpenBindings?.Invoke() != true)
                        view.Status("Steam Input unavailable");
                }, out _);
                if (bindingPad.HasGyroBinding?.Invoke() == true)
                    Range("Gyro Sensitivity", PlayerPreference.GyroSensitivity, 0, 250);
            }
            else if (bindings != null)
            {
                for (int i = 0; i < SettingsBindings.ActionLabels.Length; i++)
                {
                    int action = i;
                    string current = string.Join(" / ", bindings.Slots(action, controller).Take(action == 0 && !controller ? 8 : 1)
                        .Where((_, slot) => action != 0 || controller || slot % 2 == 0).Select(slot => bindings.Display(action, slot)));
                    if (current.Length == 0) continue;
                    view.AddRow(SettingsBindings.ActionLabels[action], current + "  >", () =>
                    {
                        bindingOrigin = view.RowIndex(EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>());
                        bindingAction = action;
                        Build(0);
                    }, out _);
                }
            }
            Range("Camera Sensitivity", controller ? PlayerPreference.ControllerSensitivity : PlayerPreference.MouseSensitivity, 25, 250);
            Toggle("Reverse Camera Rotation", controller ? PlayerPreference.ReverseController : PlayerPreference.ReverseMouse);
            if (controller) Range("Stick Dead Zone", PlayerPreference.StickDeadZone, 0, PlayerPreferences.MaxDeadZone);
        }

        private void CloseBindings()
        {
            bindingAction = -1;
            Build(bindingOrigin);
        }

        private void Capture(int slot)
        {
            int row = view.RowIndex(EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>());
            captureTitle = GameText.Get(SettingsBindings.ActionLabels[bindingAction]).ToUpperInvariant();
            dismissModal = bindings.Cancel;
            capturing = true;
            navigationWasEnabled = EventSystem.current.sendNavigationEvents;
            EventSystem.current.sendNavigationEvents = false;
            string prompt = bindings.Begin(bindingAction, slot, controller, view.IsCancelTarget, message =>
            {
                capturing = false;
                capturedFrame = Time.frameCount;
                dismissModal = null;
                view.CloseModal();
                Build(row);
                view.Status(message);
            });
            view.ShowModal(CaptureCountdown(), null, null, bindings.Cancel, instruction: prompt);
        }

        private string CaptureCountdown()
        {
            captureSeconds = bindings.SecondsRemaining;
            return $"{captureTitle}   0:{captureSeconds:00}";
        }

        private void BuildAudio()
        {
            string[] names = { "Master", "Music", "Sound Effects", "Crowd Impacts", "Menu Sounds" };
            for (int i = 0; i < Audio.Length; i++) Range(names[i], Audio[i], 0, 100, true);
            ShowMutedAudioParent();
        }

        private void ShowMutedAudioParent()
        {
            if (PlayerPreferences.Get(PlayerPreference.Master) == 0)
                view.Status($"{GameText.Get("Master")} 0%  -  {GameText.Get("Audio")} ({GameText.Get("Off")})");
            else if (PlayerPreferences.Get(PlayerPreference.Effects) == 0)
                view.Status($"{GameText.Get("Sound Effects")} 0%  -  {GameText.Get("Crowd Impacts")} ({GameText.Get("Off")})");
            else
                view.Status("");
        }

        private void BuildAccessibility()
        {
            Toggle("Reduced Camera Motion", PlayerPreference.CameraMotion, invertedDisplay: true);
            Toggle("Reduced Flashes", PlayerPreference.ReducedFlashes);
            Toggle("Haptics", PlayerPreference.Haptics);
        }

        private void RefreshDisplay()
        {
            if (Time.unscaledTimeAsDouble < nextDisplayCheck && observedMode.Matches(DisplayMode.Current)) return;
            nextDisplayCheck = Time.unscaledTimeAsDouble + .25;
            var display = Screen.mainWindowDisplayInfo;
            if (observedMode.Matches(DisplayMode.Current) && display.Equals(observedDisplay)) return;
            var selected = EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>();
            Build(view.RowIndex(selected));
        }

        private void BuildDisplay()
        {
            observedDisplay = Screen.mainWindowDisplayInfo;
            observedMode = DisplayMode.Current;
            var desktop = PlayerDisplayPreferences.DesktopSize(observedDisplay);
            displayDraft = ReconcileDisplay(displayDraft, observedMode, desktop);
            var pendingMode = displayDraft ?? observedMode;
            int mode = pendingMode.Window == FullScreenMode.Windowed ? 0 :
                pendingMode.Window == FullScreenMode.FullScreenWindow ? 1 : -1;
            Choice("Window Mode", DisplayModes, mode, index =>
            {
                if (index == mode) return;
                var resolution = index == 0 ? new Vector2Int(pendingMode.Width, pendingMode.Height)
                    : desktop;
                displayDraft = new DisplayMode(index == 0 ? FullScreenMode.Windowed : FullScreenMode.FullScreenWindow,
                    resolution.x, resolution.y);
                resetDisplayMode = false;
                Build(0);
            }, unsetLabel: "Custom");

            if (mode >= 0)
            {
                var options = PlayerDisplayPreferences.Resolutions(observedDisplay, observedMode, pendingMode);
                int selected = Array.IndexOf(options, new Vector2Int(pendingMode.Width, pendingMode.Height));
                if (options.Length > 0)
                    Choice("Resolution", options.Select(size => $"{size.x} x {size.y}").ToArray(), selected, index =>
                    {
                        if (index == selected) return;
                        displayDraft = new DisplayMode(pendingMode.Window, options[index].x, options[index].y);
                        resetDisplayMode = false;
                        Build(1);
                    }, unsetLabel: "Custom");
            }

            Choice("VSync", new[] { "Off", "On" }, PlayerPreferences.Get(PlayerPreference.VSync), value =>
            {
                Save(PlayerPreference.VSync, value);
                PlayerDisplayPreferences.ApplyTiming();
            });
            Choice("Frame Rate Limit", FrameRates.Select(rate => rate < 0 ? "Uncapped" : rate + " FPS").ToArray(),
                Mathf.Max(0, Array.IndexOf(FrameRates, PlayerPreferences.Get(PlayerPreference.FrameLimit))), value =>
                {
                    Save(PlayerPreference.FrameLimit, FrameRates[value]);
                    PlayerDisplayPreferences.ApplyTiming();
                });
            view.AddNote("VSync takes priority over the frame rate limit.");
            BuildGraphics();
        }

        private void BuildGraphics()
        {
            int scale = PlayerPreferences.Get(PlayerPreference.RenderScale);
            int aa = Mathf.Clamp(PlayerPreferences.Get(PlayerPreference.AntiAliasing), 0, 2);
            int effects = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects) ? 1 : 0;
            int preset = (scale, aa, effects) switch
            {
                (100, 2, 0) => 0,
                (85, 1, 0) => 1,
                _ => -1
            };
            int presetRow = view.RowCount;
            Choice("Graphics Preset", new[] { "Standard", "Performance" }, preset, index =>
            {
                if (index == preset) return;
                bool performance = index == 1;
                PlayerPreferences.Set(PlayerPreference.RenderScale, performance ? 85 : 100);
                PlayerPreferences.Set(PlayerPreference.AntiAliasing, performance ? 1 : 2);
                PlayerPreferences.Set(PlayerPreference.ReducedEffects, 0);
                ApplyGraphics(presetRow);
            }, unsetLabel: "Custom");

            GraphicsChoice("Render Scale", new[] { "100%", "85%", "70%" }, Mathf.Max(0, Array.IndexOf(RenderScales, scale)),
                PlayerPreference.RenderScale, index => RenderScales[index]);
            GraphicsChoice("Anti-Aliasing", new[] { "Off", "FXAA", "SMAA" }, aa, PlayerPreference.AntiAliasing);
            GraphicsChoice("Effects Quality", new[] { "Full", "Reduced" }, effects, PlayerPreference.ReducedEffects);
        }

        private void GraphicsChoice(string label, string[] options, int current, PlayerPreference preference, Func<int, int> value = null)
        {
            int row = view.RowCount;
            Choice(label, options, current, next =>
            {
                if (next == current) return;
                PlayerPreferences.Set(preference, value == null ? next : value(next));
                ApplyGraphics(row);
            });
        }

        private void ApplyGraphics(int focusRow)
        {
            PlayerPreferences.Save();
            GameplayGraphics.Refresh();
            Build(focusRow);
        }

        internal static DisplayMode? ReconcileDisplay(DisplayMode? draft, DisplayMode actual, Vector2Int desktop)
        {
            if (!draft.HasValue) return null;
            if (draft.Value.Window == FullScreenMode.Windowed && !draft.Value.Fits(desktop)) return null;
            var choice = draft.Value.ForDesktop(desktop);
            return choice.Matches(actual) ? null : choice;
        }

        private bool HasPendingDisplay() => displayDraft.HasValue;

        private static string ConfirmationText(DisplayMode mode, int seconds)
        {
            string label = mode.Window switch
            {
                FullScreenMode.Windowed => DisplayModes[0],
                FullScreenMode.FullScreenWindow => DisplayModes[1],
                _ => "Custom"
            };
            return GameText.Format("KEEP CHANGES?\nReverting in {0} seconds", seconds)
                + $"\n{GameText.Get(label)}  {mode.Width} x {mode.Height}";
        }

        private void ApplyDisplay()
        {
            previousMode = DisplayMode.Current;
            displayDraft = ReconcileDisplay(displayDraft, previousMode, PlayerDisplayPreferences.DesktopSize(Screen.mainWindowDisplayInfo));
            if (!displayDraft.HasValue) { Build(0); return; }
            observedMode = previousMode;
            modeChangedFrame = Time.frameCount;
            displayDraft.Value.Apply();
            confirmUntil = Time.unscaledTimeAsDouble + 15;
            dismissModal = () => FinishDisplay(false);
            view.ShowModal(ConfirmationText(displayDraft.Value, 15), "Keep", () => FinishDisplay(true), () => FinishDisplay(false));
            view.EnableConfirmation(false);
        }

        private void ObserveConfirmation(DisplayMode actual)
        {
            if (observedMode.Matches(actual)) return;
            observedMode = actual;
            modeChangedFrame = Time.frameCount;
        }

        private void RevertDisplay() =>
            previousMode.ForDesktop(PlayerDisplayPreferences.DesktopSize(Screen.mainWindowDisplayInfo)).Apply();

        private bool CanKeepDisplay() => Time.frameCount > modeChangedFrame + 1
            && !observedMode.Matches(previousMode)
            && observedMode.CanKeep(PlayerDisplayPreferences.DesktopSize(Screen.mainWindowDisplayInfo));

        private void FinishDisplay(bool keep)
        {
            if (keep && confirmUntil > 0)
            {
                // SetResolution is deferred. Never save a transient or no-longer-visible mode.
                ObserveConfirmation(DisplayMode.Current);
                if (Time.unscaledTimeAsDouble >= confirmUntil) keep = false;
                else if (!CanKeepDisplay()) return;
            }
            confirmUntil = 0;
            dismissModal = null;
            view.CloseModal();
            if (keep && resetDisplayMode)
            {
                Save(PlayerPreference.WindowMode, -1);
                Save(PlayerPreference.Width, 0);
                Save(PlayerPreference.Height, 0);
                Save(PlayerPreference.CustomBorderless, 0);
            }
            else if (keep) observedMode.Save(PlayerDisplayPreferences.DesktopSize(Screen.mainWindowDisplayInfo));
            else RevertDisplay();
            resetDisplayMode = false;
            displayDraft = null;
            Build(0);
        }

        private void ResetTab()
        {
            FinishEdit(true);
            switch (tab)
            {
                case 0:
                    Reset(PlayerPreference.MouseSensitivity, PlayerPreference.ControllerSensitivity, PlayerPreference.ReverseMouse,
                        PlayerPreference.ReverseController, PlayerPreference.StickDeadZone, PlayerPreference.GyroSensitivity);
                    bindings?.Reset();
                    break;
                case 1: Reset(Audio); break;
                case 2:
                    Reset(PlayerPreference.CameraMotion, PlayerPreference.ReducedFlashes, PlayerPreference.Haptics);
                    break;
                case 3:
                    Reset(PlayerPreference.VSync, PlayerPreference.FrameLimit, PlayerPreference.RenderScale,
                        PlayerPreference.AntiAliasing, PlayerPreference.ReducedEffects);
                    PlayerDisplayPreferences.ApplyTiming();
                    GameplayGraphics.Refresh();
                    displayDraft = PlayerDisplayPreferences.Native(PlayerDisplayPreferences.DesktopSize(Screen.mainWindowDisplayInfo));
                    resetDisplayMode = true;
                    break;
            }
            Build();
            if (tab == 3 && HasPendingDisplay()) ApplyDisplay();
            else if (tab == 3) FinishDisplay(true);
            else view.Status(GameText.IsLocalized ? "Reset to defaults" : PreferenceTabs[tab] + " reset to defaults");
        }

        private void Toggle(string name, PlayerPreference option, bool invertedDisplay = false)
        {
            string DisplayValue() => GameText.Get(PlayerPreferences.Enabled(option) != invertedDisplay ? "On" : "Off");
            Text value = null;
            view.AddRow(name, DisplayValue(), () =>
            {
                Save(option, PlayerPreferences.Enabled(option) ? 0 : 1);
                value.text = DisplayValue();
            }, out value, ToggleValues);
        }

        private void PlayPreview(PlayerPreference option)
        {
            pendingPreview = null;
            nextPreview = Time.unscaledTimeAsDouble + .25;
            preview(option);
        }

        private void Range(string name, PlayerPreference option, int min, int max, bool audio = false)
        {
            Text label = null;
            Slider slider = null;
            int original = 0;
            void Change(int value)
            {
                int previous = PlayerPreferences.Get(option);
                PlayerPreferences.Set(option, value);
                label.text = value + "%";
                slider.SetValueWithoutNotify(value);
                if (audio && previous != value)
                {
                    if ((option is PlayerPreference.Master or PlayerPreference.Effects) && (previous == 0 || value == 0))
                        ShowMutedAudioParent();
                    // Coalesce drag/held-pad repeats, but always audition the last value.
                    if (value == 0 || Time.unscaledTimeAsDouble >= nextPreview) PlayPreview(option);
                    else pendingPreview = option;
                }
            }
            Button row = null;
            row = view.AddRow(name, PlayerPreferences.Get(option) + "%", () =>
            {
                if (editing == row) { FinishEdit(true); return; }
                original = PlayerPreferences.Get(option);
                Edit(row, accept =>
                {
                    if (!accept) Change(original);
                    PlayerPreferences.Save();
                });
            }, out label, new[] { min + "%", max + "%" }, slider: true, nested: option == PlayerPreference.CrowdImpacts);
            slider = view.AddSlider(row, min, max, PlayerPreferences.Get(option), value => Change((int)value));
            RingsideSettingsLayout.Hook(slider, EventTriggerType.PointerUp, _ => PlayerPreferences.Save());
            EditArrows(row, step => Change(Mathf.Clamp(PlayerPreferences.Get(option) + step * (option == PlayerPreference.StickDeadZone ? 1 : 5), min, max)));
        }

        private void Choice(string name, string[] options, int initial, Action<int> commit, string unsetLabel = null)
        {
            int current = initial;
            Text value = null;
            Button row = null;
            row = view.AddRow(name, Format(), () =>
            {
                if (editing == row) { FinishEdit(true); return; }
                int original = current;
                Edit(row, accept =>
                {
                    if (accept && current >= 0) commit(current);
                    else current = original;
                    value.text = Format();
                });
            }, out value, options.Append(unsetLabel), arrows: true);
            view.AddArrows(row, step =>
            {
                if (editing == row)
                {
                    current = Step(step);
                    FinishEdit(true);
                    return;
                }
                if (editing != null) FinishEdit(true);
                current = Step(step);
                value.text = Format();
                commit(current);
            });
            EditArrows(row, step =>
            {
                current = Step(step);
                value.text = Format();
            });
            int Step(int direction) => current < 0 ? (direction < 0 ? options.Length - 1 : 0)
                : (current + direction + options.Length) % options.Length;
            string Format() => GameText.Get(current < 0 ? unsetLabel : options[current]);
        }

        private void EditArrows(Button row, Action<int> change) => RingsideSettingsLayout.Hook(row, EventTriggerType.Move, data =>
        {
            if (editing != row || data is not AxisEventData axis) return;
            if (axis.moveDir is MoveDirection.Left or MoveDirection.Right) change(axis.moveDir == MoveDirection.Left ? -1 : 1);
        });

        private void Edit(Button row, Action<bool> finish)
        {
            FinishEdit(true);
            editing = row;
            editNavigation = row.navigation;
            row.navigation = new Navigation { mode = Navigation.Mode.None };
            finishEdit = finish;
            view.Status("Adjust the value, then confirm or cancel.");
            // The adjustment prompt can resize the viewport, especially in translated menus.
            UpdatePrompts();
            view.RevealRow(row);
        }

        private void FinishEdit(bool accept)
        {
            if (editing == null) return;
            editing.navigation = editNavigation;
            editing = null;
            view.Status("");
            finishEdit(accept);
        }

        private void UpdatePrompts() => view.Prompts(promptProfile, editing != null);

        private static void Save(PlayerPreference option, int value)
        {
            PlayerPreferences.Set(option, value);
            PlayerPreferences.Save();
        }

        private static void Reset(params PlayerPreference[] options)
        {
            foreach (var option in options) PlayerPreferences.Set(option, PlayerPreferences.Default(option));
            PlayerPreferences.Save();
        }
    }
}
