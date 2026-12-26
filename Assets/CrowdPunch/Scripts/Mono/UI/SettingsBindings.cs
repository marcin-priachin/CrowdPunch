using System;
using System.Collections.Generic;
using System.Text.Json;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.LowLevel;

namespace CrowdPunch.Mono.UI
{
    using CrowdPunch.Configuration;

    internal sealed class SettingsBindings
    {
        internal static readonly string[] ActionLabels = { "Move", "Rotate Camera", "Punch", "Dash", "Pause" };
        private readonly InputAction[] actions;
        private InputActionRebindingExtensions.RebindingOperation capture;
        internal int SecondsRemaining => capture == null ? 0 :
            Mathf.Max(0, Mathf.CeilToInt((float)(capture.startTime + capture.timeout - InputState.currentTime)));

        internal SettingsBindings(InputAction move, InputAction look, InputAction punch, InputAction dash, InputAction pause,
            Func<string, string> load = null)
        {
            actions = new[] { move, look, punch, dash, pause };
            load ??= PlayerPreferences.LoadBindings;
            for (int i = 0; i < actions.Length; i++)
            {
                if (actions[i] == null) continue;
                try
                {
                    string json = load(ActionLabels[i]);
                    if (!string.IsNullOrEmpty(json)) Restore(i, json);
                }
                catch (Exception exception)
                {
                    actions[i].RemoveAllBindingOverrides();
                    Debug.LogWarning($"Using default {ActionLabels[i]} bindings: {exception.Message}");
                }
            }

            // Check the final mapping so a valid swap survives loading in either order.
            bool changed;
            do
            {
                changed = false;
                for (int i = 0; i < actions.Length; i++)
                {
                    if (actions[i] == null) continue;
                    for (int slot = 0; slot < actions[i].bindings.Count; slot++)
                    {
                        string path = actions[i].bindings[slot].overridePath;
                        if (path == null || FindConflict(i, slot, path) == null) continue;
                        actions[i].RemoveBindingOverride(slot);
                        changed = true;
                    }
                }
            } while (changed);
        }

        // PI-09. The Input System JSON loader searches the whole map, even for one action.
        // Restore only the rebinding UI's path overrides, by GUID within the requested action.
        private void Restore(int index, string json)
        {
            var action = actions[index];
            using var document = JsonDocument.Parse(json);
            var bindings = document.RootElement.GetProperty("bindings");
            action.RemoveAllBindingOverrides();
            foreach (var entry in bindings.EnumerateArray())
            {
                if (!Guid.TryParse(entry.GetProperty("id").GetString(), out var id)) continue;
                string path = entry.GetProperty("path").GetString();
                if (string.IsNullOrEmpty(path) || path.IndexOfAny(new[] { '*', '{', '}' }) >= 0) continue;
                bool controller = path.StartsWith("<Gamepad>/", StringComparison.Ordinal);
                bool mouse = path.StartsWith("<Mouse>/", StringComparison.Ordinal);
                if (!controller && !mouse && !path.StartsWith("<Keyboard>/", StringComparison.Ordinal)) continue;
                if (path.IndexOf('<', 1) >= 0 || path is "<Keyboard>/escape" or "<Keyboard>/anyKey" or "<Gamepad>/buttonEast") continue;
                if (index == 4 && path is "<Gamepad>/buttonSouth" or "<Keyboard>/enter" or "<Keyboard>/numpadEnter" or "<Mouse>/leftButton")
                    continue;
                foreach (int slot in Slots(index, controller))
                {
                    var binding = action.bindings[slot];
                    if (binding.id != id || IsFixed(index, slot) || mouse && binding.isPartOfComposite) continue;
                    string layout = InputControlPath.TryGetControlLayout(path);
                    string expected = !binding.isPartOfComposite && action.expectedControlType == "Vector2" ? "Vector2" : "Button";
                    if (!string.IsNullOrEmpty(layout) && (layout == expected || InputSystem.IsFirstLayoutBasedOnSecond(layout, expected)))
                        action.ApplyBindingOverride(slot, path);
                    break;
                }
            }
        }

        internal IEnumerable<int> Slots(int actionIndex, bool controller)
        {
            var action = actions[actionIndex];
            if (action == null) yield break;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite) continue;
                string path = binding.path ?? "";
                bool keyboard = path.StartsWith("<Keyboard>/", StringComparison.Ordinal) || path.StartsWith("<Mouse>/", StringComparison.Ordinal)
                    || string.IsNullOrEmpty(path) && binding.groups == "Keyboard&Mouse";
                bool gamepad = path.StartsWith("<Gamepad>/", StringComparison.Ordinal)
                    || string.IsNullOrEmpty(path) && binding.groups == "Gamepad";
                if (controller ? gamepad : keyboard) yield return i;
            }
        }

        internal string Label(int actionIndex, int slot, int ordinal)
        {
            var binding = actions[actionIndex].bindings[slot];
            if (!binding.isPartOfComposite) return ordinal == 0 ? "Primary" : GameText.Format("Alternate {0}", ordinal);
            string name = binding.name;
            bool alternate = slot > 0 && actions[actionIndex].bindings[slot - 1].name == name;
            string label = GameText.Get(char.ToUpperInvariant(name[0]) + name.Substring(1));
            return alternate ? GameText.Format("{0} (alternate)", label) : label;
        }

        internal string Display(int actionIndex, int slot)
        {
            if (IsFixed(actionIndex, slot)) return GameText.Get("Mouse movement");
            return string.IsNullOrEmpty(actions[actionIndex].bindings[slot].effectivePath) ? GameText.Get("Unassigned")
                : actions[actionIndex].GetBindingDisplayString(slot, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }

        internal bool IsFixed(int actionIndex, int slot) => actions[actionIndex].bindings[slot].path == "<Mouse>/delta";

        internal string Begin(int actionIndex, int slot, bool controller, Func<Vector2, bool> cancelTarget, Action<string> finished)
        {
            var action = actions[actionIndex];
            var binding = action.bindings[slot];
            bool vector = !binding.isPartOfComposite && action.expectedControlType == "Vector2";
            bool allowMouse = !controller && !binding.isPartOfComposite && !vector;
            bool wasEnabled = action.enabled;
            action.Disable();
            string status = "Binding canceled";
            Mouse eventMouse = null;
            Vector2 eventMousePosition = default;
            void ReadMousePosition(InputEventPtr inputEvent, InputDevice device)
            {
                if (device is not Mouse mouse) return;
                eventMouse = mouse;
                eventMousePosition = mouse.position.ReadValueFromEvent(inputEvent, out Vector2 position)
                    ? position : mouse.position.ReadValue();
            }
            void Finish(InputActionRebindingExtensions.RebindingOperation operation, string message)
            {
                if (allowMouse) InputSystem.onEvent -= ReadMousePosition;
                capture = null;
                operation.Dispose();
                if (wasEnabled) action.Enable();
                finished(message);
            }

            capture = action.PerformInteractiveRebinding(slot)
                .WithExpectedControlType(vector ? "Vector2" : "Button")
                .WithControlsHavingToMatchPath(controller ? "<Gamepad>" : "<Keyboard>")
                .WithControlsExcluding("<Keyboard>/escape")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .WithControlsExcluding("<Gamepad>/buttonEast")
                .WithControlsExcluding("<SteamActionPad>")
                .WithControlsExcluding("<Mouse>/press")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithMatchingEventsBeingSuppressed(false)
                .OnPotentialMatch(operation =>
                {
                    if (operation.selectedControl is ButtonControl button && button.device is Mouse mouse
                        && button == mouse.leftButton && cancelTarget(mouse == eventMouse ? eventMousePosition : mouse.position.ReadValue()))
                        operation.RemoveCandidate(button);
                })
                .OnMatchWaitForAnother(.08f)
                .WithTimeout(25f)
                .OnGeneratePath(control => (control.device is Gamepad ? "<Gamepad>" : control.device is Mouse ? "<Mouse>" : "<Keyboard>")
                    + control.path.Substring(control.device.path.Length))
                .OnApplyBinding((_, path) =>
                {
                    if (PlatformSession.BlocksInput) return;
                    var conflict = FindConflict(actionIndex, slot, path);
                    if (conflict != null) { status = GameText.Format("Already assigned to {0}", GameText.Get(conflict)); return; }
                    action.ApplyBindingOverride(slot, path);
                    Save(actionIndex);
                    status = "Binding updated";
                })
                // Input System reports an elapsed capture through the same callback as Cancel.
                .OnCancel(operation => Finish(operation, InputState.currentTime - operation.startTime > operation.timeout
                    ? "Binding timed out. Try again."
                    : "Binding canceled"))
                .OnComplete(operation => Finish(operation, status));

            if (allowMouse)
            {
                capture.WithControlsHavingToMatchPath("<Mouse>");
                // A pointer move and click may arrive in the same event, before device state is updated.
                InputSystem.onEvent += ReadMousePosition;
            }
            if (controller && !vector)
                capture.WithControlsExcluding("<Gamepad>/leftStick/*").WithControlsExcluding("<Gamepad>/rightStick/*");
            if (actionIndex == 4)
                capture.WithControlsExcluding("<Gamepad>/buttonSouth").WithControlsExcluding("<Keyboard>/enter")
                    .WithControlsExcluding("<Keyboard>/numpadEnter").WithControlsExcluding("<Mouse>/leftButton");
            capture.Start();
            if (controller) return vector ? "Move a stick or press the D-pad" : "Press a controller button";
            return allowMouse ? "Press the new key or mouse button" : "Press a keyboard key";
        }

        private string FindConflict(int action, int slot, string path)
        {
            for (int i = 0; i < actions.Length; i++)
            {
                if (actions[i] == null) continue;
                for (int j = 0; j < actions[i].bindings.Count; j++)
                {
                    if (i == action && j == slot) continue;
                    if (string.Equals(actions[i].bindings[j].effectivePath, path, StringComparison.OrdinalIgnoreCase))
                        return ActionLabels[i];
                }
            }
            return null;
        }

        internal void Cancel() => capture?.Cancel();

        internal void Reset()
        {
            for (int i = 0; i < actions.Length; i++)
            {
                if (actions[i] == null) continue;
                actions[i].RemoveAllBindingOverrides();
                Save(i);
            }
        }

        private void Save(int actionIndex)
        {
            PlayerPreferences.SaveBindings(ActionLabels[actionIndex], actions[actionIndex].SaveBindingOverridesAsJson());
            PlayerPreferences.Save();
        }
    }
}
