#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using CrowdPunch.Configuration;
using Steamworks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CrowdPunch.Mono.Platform
{
    // One pump before Unity processes events. Never call InputSystem.Update from gameplay:
    // that would clear same-frame button edges and mouse deltas.
    internal sealed class SteamActionSource : IDisposable
    {
        private static readonly SteamInputActionEventCallbackPointer Callback = Capture;
        private static SteamActionSource receiver;
        private readonly UI.PauseMenu menu;
        private readonly SteamActionBindings bindings = new();
        private readonly List<SteamInputActionEvent_t> changes = new(64);
        private readonly InputHandle_t[] handles = new InputHandle_t[Constants.STEAM_INPUT_MAX_COUNT];
        private readonly List<Controller> controllers = new();
        private readonly SteamPadRouting routing = new();
        private bool ready;
        internal int ActiveCount { get; private set; }
        private double retryAt;

        internal SteamActionSource(UI.PauseMenu menu, ControllerInputMode mode)
        {
            this.menu = menu;
            if (mode == ControllerInputMode.ForceSteam)
            {
                string path = Path.Combine(Application.streamingAssetsPath, "SteamInput", "steam_input_manifest.vdf");
                if (!File.Exists(path) || !SteamInput.SetInputActionManifestFilePath(Path.GetFullPath(path)))
                    Debug.LogWarning("Steam Input could not load the local manifest. Unity input remains available.");
            }
            InputSystem.onBeforeUpdate += BeforeUpdate;
        }

        [AOT.MonoPInvokeCallback(typeof(SteamInputActionEventCallbackPointer))]
        private static void Capture(IntPtr pointer)
        {
            if (receiver != null && pointer != IntPtr.Zero)
                receiver.changes.Add(Marshal.PtrToStructure<SteamInputActionEvent_t>(pointer));
        }

        private void BeforeUpdate()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            changes.Clear();
            SteamInput.RunFrame();
            if (!ready)
            {
                double now = Time.realtimeSinceStartupAsDouble;
                if (now < retryAt) return;
                retryAt = now + 1;
                if (!bindings.Resolve()) return;
                SteamActionPad.Register();
                receiver = this;
                SteamInput.EnableActionEventCallbacks(Callback);
                ready = true;
            }

            bool inMenu = menu != null && menu.IsMenuOpen;
            bool blocked = !Application.isFocused || PlatformSession.BlocksInput || menu == null;
            int count = SteamInput.GetConnectedControllers(handles);
            ActiveCount = 0;
            bool hasEmulatedXbox = false;
            foreach (var controller in controllers) controller.Seen = false;
            for (int i = 0; i < count; i++)
            {
                var handle = handles[i];
                // An emulated slot already reaches the Unity actions.
                if (SteamInput.GetGamepadIndexForController(handle) >= 0)
                {
                    hasEmulatedXbox = true;
                    continue;
                }
                Controller current = null;
                foreach (var controller in controllers)
                    if (controller.Handle == handle) { current = controller; break; }
                if (current == null)
                {
                    current = new Controller(handle);
                    controllers.Add(current);
                }
                current.Seen = true;
                current.Sample(bindings, changes, inMenu, blocked);
                if (current.Active) ActiveCount++;
            }
            for (int i = controllers.Count - 1; i >= 0; i--)
            {
                if (controllers[i].Seen) continue;
                controllers[i].Remove();
                controllers.RemoveAt(i);
            }
            routing.Synchronize(Gamepad.all, hasEmulatedXbox);
        }

        public void Dispose()
        {
            InputSystem.onBeforeUpdate -= BeforeUpdate;
            if (receiver == this)
            {
                receiver = null;
                SteamInput.EnableActionEventCallbacks(null);
            }
            foreach (var controller in controllers) controller.Remove();
            controllers.Clear();
            routing.Dispose();
        }

        private sealed class Controller
        {
            internal readonly InputHandle_t Handle;
            internal bool Seen;
            internal bool Active => pad != null && !reset;
            private SteamActionPad pad;
            private SteamPadState sent, raw;
            private InputActionSetHandle_t selected;
            private bool reset = true;
            private uint held;
            private bool punchHeld, dashHeld;
            private EInputActionOrigin confirm, back, chapters;
            private GlyphFamily family;
            private readonly Dictionary<EInputActionOrigin, Texture2D> icons = new();

            internal Controller(InputHandle_t handle) => Handle = handle;

            internal void Sample(SteamActionBindings bindings, List<SteamInputActionEvent_t> changes, bool menu, bool blocked)
            {
                var set = bindings.Set(menu);
                bool switching = selected != set;
                if (switching || SteamInput.GetCurrentActionSet(Handle) != set)
                {
                    selected = set;
                    SteamInput.ActivateActionSet(Handle, set);
                    reset = true;
                }
                if (blocked || !bindings.Poll(Handle, menu, out var latest))
                {
                    if (pad != null)
                    {
                        // A focus change or the first frame of an action-set change
                        // isn't a handoff to Windows. Keep held buttons suppressed.
                        if (!blocked && !switching) pad.OwnsInput = false;
                        Send(default);
                        if (!reset) pad.ResetHaptics();
                    }
                    reset = true;
                    return;
                }

                if (pad == null)
                {
                    pad = InputSystem.AddDevice<SteamActionPad>();
                    family = SteamSession.Family(SteamInput.GetInputTypeForHandle(Handle), native: true);
                    pad.Glyphs = new ControllerGlyphs(family);
                    pad.OpenBindings = () => SteamInput.ShowBindingPanel(Handle);
                    pad.HasGyroBinding = () => bindings.HasGyroBinding(Handle);
                    pad.Vibrate = (low, high) => SteamInput.TriggerVibration(Handle,
                        (ushort)Mathf.RoundToInt(low * ushort.MaxValue), (ushort)Mathf.RoundToInt(high * ushort.MaxValue));
                }
                pad.OwnsInput = true;
                if (menu) UpdateGlyphs(bindings);

                bool sampleGyro = !menu && !reset;
                if (reset)
                {
                    // Switching sets, overlay dismissal and reconnects must not turn a
                    // held Submit/Start or trigger into an unintended press.
                    held = latest.buttons;
                    float threshold = InputSystem.settings.defaultButtonPressPoint;
                    punchHeld = latest.punchPressure >= threshold;
                    dashHeld = latest.dashPressure >= threshold;
                    reset = false;
                }
                else
                {
                    // PLAYER-002/010: keep ordered edges even when the final sample is
                    // neutral. Dash reads movement from the event that caused the press.
                    var state = raw;
                    foreach (var change in changes)
                    {
                        if (change.controllerHandle != Handle) continue;
                        bindings.Apply(ref state, menu, change);
                        Send(state);
                    }
                }
                // Steam reports one mouse-style delta per RunFrame. Keep it out of
                // raw so replaying ordered button edges never repeats a previous turn.
                raw = latest;
                if (sampleGyro) latest.gyroLook = bindings.ReadGyro(Handle);
                Send(latest);
            }

            private void Send(SteamPadState state)
            {
                held &= state.buttons;
                state.buttons &= ~held;
                float release = InputSystem.settings.defaultButtonPressPoint * InputSystem.settings.buttonReleaseThreshold;
                punchHeld &= state.punchPressure > release;
                dashHeld &= state.dashPressure > release;
                if (punchHeld) state.punchPressure = 0;
                if (dashHeld) state.dashPressure = 0;
                if (sent.SameAs(state)) return;
                InputSystem.QueueStateEvent(pad, state);
                sent = state;
            }

            private void UpdateGlyphs(SteamActionBindings bindings)
            {
                var a = bindings.Origin(Handle, 3);
                var b = bindings.Origin(Handle, 4);
                var y = bindings.Origin(Handle, 5);
                if (a == confirm && b == back && y == chapters) return;
                confirm = a;
                back = b;
                chapters = y;
                pad.Glyphs = new ControllerGlyphs(family,
                    ControllerGlyphs.FaceForOrigin(family, a.ToString(), FaceButton.South),
                    ControllerGlyphs.FaceForOrigin(family, b.ToString(), FaceButton.East),
                    ControllerGlyphs.FaceForOrigin(family, y.ToString(), FaceButton.North), Icon(a), Icon(b), Icon(y));
            }

            // A remap can select a paddle, shoulder or stick click outside the face-button atlas.
            private Texture2D Icon(EInputActionOrigin origin)
            {
                if (origin == EInputActionOrigin.k_EInputActionOrigin_None) return null;
                if (icons.TryGetValue(origin, out var cached)) return cached;
                var path = SteamInput.GetGlyphPNGForActionOrigin(origin, ESteamInputGlyphSize.k_ESteamInputGlyphSize_Medium, 0);
                if (!File.Exists(path)) return null;
                try
                {
                    byte[] image = File.ReadAllBytes(path);
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (texture.LoadImage(image, true)) return icons[origin] = texture;
                    UnityEngine.Object.Destroy(texture);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // The client can replace its glyph files during a configuration change.
                }
                return null;
            }

            internal void Remove()
            {
                if (pad == null) return;
                pad.ResetHaptics();
                foreach (var icon in icons.Values) UnityEngine.Object.Destroy(icon);
                icons.Clear();
                pad.OwnsInput = false;
                pad.OpenBindings = null;
                pad.HasGyroBinding = null;
                pad.Vibrate = null;
                if (pad.added) InputSystem.RemoveDevice(pad);
                pad = null;
            }
        }
    }
}
#endif
