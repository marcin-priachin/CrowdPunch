using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XInput;

namespace CrowdPunch.Tests.Editor
{
    public sealed class SteamInputTests
    {
        private SteamActionPad pad;
        private Gamepad fallback;
        private InputActionAsset actions;
        private SteamPadRouting routing;
        private ReadOnlyArray<Gamepad> devices;

        [SetUp]
        public void SetUp()
        {
            // The Editor update does not dispatch gameplay actions. Use the same
            // dynamic update as the player without persisting an asset change.
            InputSystem.settings.SetInternalFeatureFlag("RUN_PLAYER_UPDATES_IN_EDIT_MODE", true);
            SteamActionPad.Register();
            pad = InputSystem.AddDevice<SteamActionPad>();
            fallback = InputSystem.AddDevice<XInputController>();
            pad.Glyphs = new ControllerGlyphs(GlyphFamily.Xbox);
            routing = new SteamPadRouting();
            devices = new ReadOnlyArray<Gamepad>(new Gamepad[] { pad, fallback });
            actions = Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions"));
            actions.devices = new InputDevice[] { pad, fallback };
            actions.Enable();
        }

        [TearDown]
        public void TearDown()
        {
            routing?.Dispose();
            actions?.Disable();
            if (actions != null) Object.DestroyImmediate(actions);
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            if (fallback != null && fallback.added) InputSystem.RemoveDevice(fallback);
            InputSystem.settings.SetInternalFeatureFlag("RUN_PLAYER_UPDATES_IN_EDIT_MODE", false);
        }

        [Test]
        public void Player010_RightStickRemapExcludesWindowsBumperUntilFallback()
        {
            var attack = actions["Player/Attack"];
            int presses = 0;
            attack.performed += _ => presses++;
            pad.OwnsInput = true;
            void Route() => routing.Synchronize(devices, false);
            InputSystem.onBeforeUpdate += Route;
            try
            {
                // Both backends see the same hardware before this dynamic update.
                InputSystem.QueueStateEvent(fallback, new GamepadState(GamepadButton.RightShoulder));
                InputSystem.Update();
                Assert.That(fallback.enabled, Is.False);
                Assert.That(PlayerPunch.PressedThisFrame(attack), Is.False);
                Assert.That(presses, Is.Zero);

                InputSystem.QueueStateEvent(fallback, new GamepadState(GamepadButton.RightStick));
                InputSystem.QueueStateEvent(pad, new SteamPadState { punchPressure = 1, buttons = 1 });
                InputSystem.Update();
                Assert.That(PlayerPunch.PressedThisFrame(attack), Is.True);
                Assert.That(attack.activeControl.device, Is.SameAs(pad));
                Assert.That(presses, Is.EqualTo(1));
                InputSystem.QueueStateEvent(pad, default(SteamPadState));
                InputSystem.Update();

                pad.OwnsInput = false;
                InputSystem.QueueStateEvent(fallback, new GamepadState(GamepadButton.RightShoulder));
                InputSystem.Update();
                Assert.That(fallback.enabled, Is.True);
                Assert.That(attack.activeControl.device, Is.SameAs(fallback));
                Assert.That(presses, Is.EqualTo(2));
            }
            finally { InputSystem.onBeforeUpdate -= Route; }
        }

        [Test]
        public void Loop007_NativeOwnershipExcludesPhysicalGameplayAndMenuInputs()
        {
            pad.OwnsInput = true;
            routing.Synchronize(devices, false);
            InputSystem.QueueStateEvent(fallback, new GamepadState(GamepadButton.Start, GamepadButton.South,
                GamepadButton.East, GamepadButton.DpadRight, GamepadButton.LeftShoulder)
            {
                leftStick = Vector2.left, rightStick = Vector2.right, leftTrigger = 1, rightTrigger = 1
            });
            InputSystem.Update();
            foreach (var name in new[] { "Game/Pause", "Player/Dash", "Player/Attack", "UI/Submit", "UI/Cancel" })
                Assert.That(actions[name].WasPressedThisFrame(), Is.False, name);
            foreach (var name in new[] { "Player/Move", "Player/Look", "UI/Navigate" })
                Assert.That(actions[name].ReadValue<Vector2>(), Is.EqualTo(Vector2.zero), name);
            InputSystem.QueueStateEvent(pad, new SteamPadState { navigate = Vector2.left, buttons = 1 << 3 });
            InputSystem.Update();
            Assert.That(actions["UI/Submit"].WasPressedThisFrame(), Is.True);
            Assert.That(actions["UI/Navigate"].ReadValue<Vector2>(), Is.EqualTo(Vector2.left));
        }

        [Test]
        public void Player010_HandoffClearsHeldInputAndRestoresOnDisconnectOrShutdown()
        {
            InputSystem.QueueStateEvent(fallback, new GamepadState(GamepadButton.RightShoulder) { leftStick = Vector2.right });
            InputSystem.Update();
            Assert.That(actions["Player/Attack"].IsPressed(), Is.True);
            pad.OwnsInput = true;
            routing.Synchronize(devices, false);
            Assert.That(actions["Player/Attack"].IsPressed(), Is.False);
            Assert.That(actions["Player/Move"].ReadValue<Vector2>(), Is.EqualTo(Vector2.zero));
            routing.Synchronize(new ReadOnlyArray<Gamepad>(new[] { fallback }), false);
            Assert.That(fallback.enabled, Is.True);
            routing.Synchronize(devices, false);
            Assert.That(fallback.enabled, Is.False);
            routing.Dispose();
            Assert.That(fallback.enabled, Is.True);
        }

        [Test]
        public void Player010_PreserveOtherPadsAndPreviouslyDisabledDevices()
        {
            pad.OwnsInput = true;
            var other = InputSystem.AddDevice<Gamepad>();
            try
            {
                routing.Synchronize(devices, true);
                Assert.That(fallback.enabled, Is.True, "An emulated slot must stay usable");
                InputSystem.DisableDevice(fallback);
                routing.Synchronize(new ReadOnlyArray<Gamepad>(new[] { pad, fallback, other }), false);
                routing.Dispose();
                Assert.That(other.enabled, Is.True);
                Assert.That(fallback.enabled, Is.False, "Only restore devices muted by this session");
            }
            finally
            {
                InputSystem.EnableDevice(fallback);
                InputSystem.RemoveDevice(other);
            }
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        [TestCase(144)]
        public void Player010_SameStickValuesDriveSameMovementAndCamera(int fps)
        {
            var move = actions["Player/Move"];
            var look = actions["Player/Look"];
            Vector2 Read(InputAction a) => PlayerPreferences.ReadStick(a, a.ReadValue<Vector2>(), out _);
            foreach (float amount in new[] { 0, .01f, .1249f, .1251f, .2f, .5f, .92f, 1, -1 })
            {
                Vector2 stick = new(amount, amount * .45f);
                Vector2 turn = new(-amount, amount * .1f);
                pad.OwnsInput = false;
                routing.Synchronize(devices, false);
                InputSystem.QueueStateEvent(fallback, new GamepadState { leftStick = stick, rightStick = turn });
                InputSystem.Update();
                var expectedMove = Read(move);
                if (Mathf.Abs(amount) == 1) Assert.That(expectedMove.magnitude, Is.GreaterThan(.99f));
                var expectedTurn = CameraFollow.RateBasedTurn(Read(look).x, 180, 1f / fps);
                pad.OwnsInput = true;
                routing.Synchronize(devices, false);
                InputSystem.QueueStateEvent(fallback, new GamepadState { leftStick = -Vector2.one, rightStick = Vector2.one });
                InputSystem.QueueStateEvent(pad, new SteamPadState { move = stick, rotate = turn });
                InputSystem.Update();
                Assert.That(Read(move), Is.EqualTo(expectedMove));
                Assert.That(CameraFollow.RateBasedTurn(Read(look).x, 180, 1f / fps), Is.EqualTo(expectedTurn));
                InputSystem.QueueStateEvent(pad, default(SteamPadState));
                InputSystem.Update();
            }
        }

        [Test]
        public void Player002_DashKeepsMovementAtThePressEvenWhenReleasedBeforeUpdate()
        {
            int presses = 0;
            Vector2 atPress = default;
            actions["Player/Dash"].performed += _ =>
            {
                presses++;
                atPress = actions["Player/Move"].ReadValue<Vector2>();
            };
            InputSystem.QueueStateEvent(pad, new SteamPadState { move = Vector2.left });
            InputSystem.QueueStateEvent(pad, new SteamPadState { move = Vector2.left, buttons = 2 });
            InputSystem.QueueStateEvent(pad, default(SteamPadState));
            InputSystem.Update();
            Assert.That(presses, Is.EqualTo(1));
            Assert.That(atPress, Is.EqualTo(Vector2.left));
            Assert.That(actions["Player/Move"].ReadValue<Vector2>(), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Player010_PressureAndShoulderHaveIndependentEdges()
        {
            var attack = actions["Player/Attack"];
            InputSystem.QueueStateEvent(pad, new SteamPadState { punchPressure = .1f });
            InputSystem.Update();
            Assert.That(attack.IsPressed(), Is.False);
            InputSystem.QueueStateEvent(pad, new SteamPadState { punchPressure = 1 });
            InputSystem.Update();
            Assert.That(PlayerPunch.PressedThisFrame(attack), Is.True);
            InputSystem.QueueStateEvent(pad, new SteamPadState { punchPressure = 1, buttons = 1 });
            InputSystem.QueueStateEvent(pad, new SteamPadState { punchPressure = 1 });
            InputSystem.Update();
            Assert.That(PlayerPunch.PressedThisFrame(attack), Is.True);
            InputSystem.Update();
            Assert.That(PlayerPunch.PressedThisFrame(attack), Is.False);
        }

        [Test]
        public void Loop007_NativeMenusAndPauseBypassFallbackRemaps()
        {
            var pause = actions["Game/Pause"];
            for (int i = 0; i < pause.bindings.Count; i++)
                if (pause.bindings[i].path == "<Gamepad>/start") pause.ApplyBindingOverride(i, "<Gamepad>/buttonNorth");
            InputSystem.QueueStateEvent(pad, new SteamPadState { buttons = (1 << 3) | (1 << 5) | (1 << 8) });
            InputSystem.Update();
            Assert.That(actions["UI/Submit"].IsPressed(), Is.True);
            Assert.That(actions["UI/Navigate"].ReadValue<Vector2>(), Is.EqualTo(Vector2.up));
            Assert.That(pause.IsPressed(), Is.False);
            InputSystem.QueueStateEvent(pad, new SteamPadState { buttons = 1 << 4, navigateRight = Vector2.left });
            InputSystem.Update();
            Assert.That(actions["UI/Cancel"].IsPressed(), Is.True);
            Assert.That(actions["UI/Navigate"].ReadValue<Vector2>(), Is.EqualTo(Vector2.left));
            InputSystem.QueueStateEvent(pad, new SteamPadState { buttons = 4 });
            InputSystem.Update();
            Assert.That(pause.IsPressed(), Is.True);
            InputSystem.QueueStateEvent(pad, default(SteamPadState));
            InputSystem.Update();
            InputSystem.QueueStateEvent(fallback, new GamepadState(GamepadButton.North));
            InputSystem.Update();
            Assert.That(pause.IsPressed(), Is.True);
            Assert.That(pause.activeControl.device, Is.SameAs(fallback));
        }

        [TestCase(.001f)]
        [TestCase(-12.75f)]
        public void Player010_GyroDoesNotCompeteWithStickOrChangeButtonEdges(float delta)
        {
            var gyro = actions["Player/GyroLook"];
            var look = actions["Player/Look"];
            var attack = actions["Player/Attack"];
            int presses = 0;
            attack.performed += _ => presses++;
            var state = new SteamPadState { rotate = new Vector2(.53f, -.21f), buttons = 1 };
            InputSystem.QueueStateEvent(pad, state);
            InputSystem.Update();
            var stick = look.ReadValue<Vector2>();
            Assert.That(stick.x, Is.Positive);
            Assert.That(gyro.ReadValue<float>(), Is.Zero);
            var withGyro = state;
            withGyro.gyroLook = delta;
            Assert.That(withGyro.SameAs(state), Is.False);
            InputSystem.QueueStateEvent(pad, withGyro);
            InputSystem.Update();
            Assert.That(gyro.ReadValue<float>(), Is.EqualTo(delta));
            Assert.That(look.ReadValue<Vector2>(), Is.EqualTo(stick));
            Assert.That(presses, Is.EqualTo(1));
            InputSystem.QueueStateEvent(pad, state);
            InputSystem.Update();
            Assert.That(gyro.ReadValue<float>(), Is.Zero);
            InputSystem.QueueStateEvent(pad, withGyro);
            InputSystem.Update();
            InputSystem.RemoveDevice(pad);
            Assert.That(gyro.ReadValue<float>(), Is.Zero);
        }

        [Test]
        public void Player010_GyroLeavesMouseDeltaAndFallbackAlone()
        {
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                actions.devices = new InputDevice[] { mouse, pad, fallback };
                var look = actions["Player/Look"];
                var gyro = actions["Player/GyroLook"];
                Vector2 motion = new(3.25f, -8f);
                InputSystem.QueueStateEvent(mouse, new MouseState { delta = motion });
                InputSystem.QueueStateEvent(pad, new SteamPadState { gyroLook = -40f });
                InputSystem.Update();
                Assert.That(look.ReadValue<Vector2>(), Is.EqualTo(motion));
                Assert.That(look.activeControl.device, Is.SameAs(mouse));
                Assert.That(gyro.ReadValue<float>(), Is.EqualTo(-40f));
                InputSystem.QueueStateEvent(pad, default(SteamPadState));
                InputSystem.QueueStateEvent(fallback, new GamepadState { rightStick = Vector2.left });
                InputSystem.Update();
                Assert.That(gyro.ReadValue<float>(), Is.Zero);
                Assert.That(look.ReadValue<Vector2>(), Is.EqualTo(Vector2.left));
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        [Test]
        public void Loop007_GyroGainHasIndependentDefaultAndOffSetting()
        {
            Assert.That(PlayerPreferences.Default(PlayerPreference.GyroSensitivity), Is.EqualTo(100));
            Assert.That(PlayerPreferences.Validate(PlayerPreference.GyroSensitivity, 0), Is.Zero);
            Assert.That(PlayerPreferences.Validate(PlayerPreference.GyroSensitivity, 250), Is.EqualTo(250));
            Assert.That(PlayerPreferences.Validate(PlayerPreference.GyroSensitivity, 251), Is.EqualTo(100));
        }

        [Test]
        public void Player004_PunchDefersCombinedTurnOnceAndKeepsGyroGainIndependent()
        {
            var go = new GameObject("Gyro camera");
            go.SetActive(false);
            var movement = ScriptableObject.CreateInstance<PlayerMovementSettings>();
            var camera = go.AddComponent<CameraFollow>();
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            void Set(string field, object value) => typeof(CameraFollow).GetField(field, flags).SetValue(camera, value);
            void NextFrame() => Set("lookFrame", Time.frameCount - 1);
            // Isolate this test from saved sensitivity without writing any PlayerPrefs.
            var prefs = (int?[])typeof(PlayerPreferences).GetField("Values", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            var saved = (int?[])prefs.Clone();
            try
            {
                prefs[(int)PlayerPreference.GyroSensitivity] = 50;
                prefs[(int)PlayerPreference.ControllerSensitivity] = 125;
                prefs[(int)PlayerPreference.ReverseController] = 0;
                var look = actions["Player/Look"];
                Set("movementSettings", movement);
                Set("lookAction", look);
                Set("gyroLookAction", actions["Player/GyroLook"]);
                Set("horizontalLookSensitivity", .15f);
                InputSystem.QueueStateEvent(pad, new SteamPadState { rotate = Vector2.right, gyroLook = -20f, buttons = 1 });
                InputSystem.Update();
                float stick = CameraFollow.RateBasedTurn(1f, movement.JoystickRotationSpeed, Time.unscaledDeltaTime) * 1.25f;
                Assert.That(camera.GameplayForward(true), Is.EqualTo(Vector3.forward));
                Assert.That(camera.GameplayForward(false), Is.EqualTo(Vector3.forward));
                InputSystem.QueueStateEvent(pad, default(SteamPadState));
                InputSystem.Update();
                NextFrame();
                Vector3 expected = Quaternion.Euler(0, stick - 1.5f, 0) * Vector3.forward;
                Assert.That(Vector3.Distance(camera.GameplayForward(false), expected), Is.LessThan(.000001f));
                NextFrame();
                Assert.That(camera.GameplayForward(false), Is.EqualTo(Vector3.forward));
            }
            finally
            {
                saved.CopyTo(prefs, 0);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(movement);
            }
        }

        [Test]
        public void Player010_BeforeUpdateDeliversSameFrameAndDisconnectReleasesMovement()
        {
            void Pump()
            {
                if (InputState.currentUpdateType == InputUpdateType.Dynamic)
                    InputSystem.QueueStateEvent(pad, new SteamPadState { move = Vector2.up, buttons = 1 });
            }

            InputSystem.onBeforeUpdate += Pump;
            try { InputSystem.Update(); }
            finally { InputSystem.onBeforeUpdate -= Pump; }
            Assert.That(actions["Player/Move"].ReadValue<Vector2>(), Is.EqualTo(Vector2.up));
            Assert.That(actions["Player/Attack"].WasPressedThisFrame(), Is.True);
            InputSystem.RemoveDevice(pad);
            Assert.That(actions["Player/Move"].ReadValue<Vector2>(), Is.EqualTo(Vector2.zero));
            Assert.That(actions["Player/Attack"].IsPressed(), Is.False);
            InputSystem.QueueStateEvent(fallback, new GamepadState { leftStick = Vector2.right });
            InputSystem.Update();
            Assert.That(actions["Player/Move"].ReadValue<Vector2>(), Is.EqualTo(Vector2.right));
        }

        [Test]
        public void Loop007_RumbleUsesExistingMotorValuesAndStops()
        {
            Vector2 speeds = default;
            pad.Vibrate = (low, high) => speeds = new Vector2(low, high);
            ((Gamepad)pad).SetMotorSpeeds(.8f, .31f);
            Assert.That(speeds, Is.EqualTo(new Vector2(.8f, .31f)));
            pad.PauseHaptics();
            Assert.That(speeds, Is.EqualTo(Vector2.zero));
            pad.ResumeHaptics();
            Assert.That(speeds, Is.EqualTo(new Vector2(.8f, .31f)));
            pad.ResetHaptics();
            Assert.That(speeds, Is.EqualTo(Vector2.zero));
        }

#if UNITY_EDITOR_WIN
        [TestCase(2, "Player/Attack")]
        [TestCase(3, "Player/Dash")]
        public void Player010_GyroOnPressureHandleCannotCreateButtonEdges(int axis, string actionName)
        {
            var bindings = new SteamActionBindings();
            var handles = (Steamworks.InputAnalogActionHandle_t[])typeof(SteamActionBindings)
                .GetField("axes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(bindings);
            var change = new Steamworks.SteamInputActionEvent_t
            {
                eEventType = Steamworks.ESteamInputActionEventType.ESteamInputActionEventType_AnalogAction
            };
            change.m_val.analogAction.actionHandle = handles[axis] = new Steamworks.InputAnalogActionHandle_t(3);
            var state = new SteamPadState();
            void Queue(Steamworks.EInputSourceMode mode, float x)
            {
                change.m_val.analogAction.analogActionData = new Steamworks.InputAnalogActionData_t
                    { bActive = 1, eMode = mode, x = x };
                bindings.Apply(ref state, false, change);
                InputSystem.QueueStateEvent(pad, state);
            }

            var action = actions[actionName];
            int presses = 0;
            action.performed += _ => presses++;
            // Replay the Steam Link failure. A neutral final poll must not hide a
            // false press from an earlier event in the same dynamic update.
            foreach (float x in new[] { .001f, 1f, 0f, -10f, 12.75f, 0f })
                Queue(Steamworks.EInputSourceMode.k_EInputSourceMode_AbsoluteMouse, x);
            InputSystem.Update();
            Assert.That(presses, Is.Zero);
            Assert.That(action.WasPressedThisFrame(), Is.False);

            Queue(Steamworks.EInputSourceMode.k_EInputSourceMode_Trigger, 1f);
            Queue(Steamworks.EInputSourceMode.k_EInputSourceMode_Trigger, 0f);
            InputSystem.Update();
            Assert.That(presses, Is.EqualTo(1));
            Assert.That(action.WasPressedThisFrame(), Is.True);
            Assert.That(action.IsPressed(), Is.False);
        }

        [TestCase(2)]
        [TestCase(3)]
        public void Player010_PressurePreservesTriggerPrecisionAndClearsInvalidSamples(int axis)
        {
            var state = new SteamPadState { buttons = 3, gyroLook = -2.25f };
            var sample = new Steamworks.InputAnalogActionData_t
                { bActive = 1, eMode = Steamworks.EInputSourceMode.k_EInputSourceMode_Trigger };
            float Pressure() => axis == 2 ? state.punchPressure : state.dashPressure;
            foreach (float x in new[] { -1f, 0f, .00001f, .49999f, .5f, .50001f, .99873f, 1f, 1.1f })
            {
                sample.x = x;
                Assert.That(SteamActionBindings.SetAxis(ref state, axis, sample), Is.True);
                Assert.That(Pressure(), Is.EqualTo(Mathf.Clamp01(x)));
            }
            void Reject(Steamworks.InputAnalogActionData_t bad)
            {
                SteamActionBindings.SetAxis(ref state, axis, sample);
                Assert.That(SteamActionBindings.SetAxis(ref state, axis, bad), Is.False);
                Assert.That(Pressure(), Is.Zero);
                Assert.That(state.buttons, Is.EqualTo(3u));
                Assert.That(state.gyroLook, Is.EqualTo(-2.25f));
            }
            var invalid = sample;
            invalid.bActive = 0;
            Reject(invalid);
            invalid = sample;
            invalid.x = float.PositiveInfinity;
            Reject(invalid);
            invalid.x = float.NaN;
            Reject(invalid);
            invalid = sample;
            invalid.eMode = Steamworks.EInputSourceMode.k_EInputSourceMode_AbsoluteMouse;
            Reject(invalid);
            invalid.eMode = Steamworks.EInputSourceMode.k_EInputSourceMode_JoystickMove;
            Reject(invalid);
        }

        [Test]
        public void Player010_GyroIgnoresInactiveVerticalInvalidAndRateInputs()
        {
            var data = new Steamworks.InputAnalogActionData_t
            {
                eMode = Steamworks.EInputSourceMode.k_EInputSourceMode_AbsoluteMouse, x = -.015f, y = 90f
            };
            Assert.That(SteamActionBindings.HorizontalDelta(data), Is.Zero);
            data.bActive = 1;
            Assert.That(SteamActionBindings.HorizontalDelta(data), Is.EqualTo(-.015f));
            data.x = 0;
            Assert.That(SteamActionBindings.HorizontalDelta(data), Is.Zero);
            data.x = float.NaN;
            Assert.That(SteamActionBindings.HorizontalDelta(data), Is.Zero);
            data.eMode = Steamworks.EInputSourceMode.k_EInputSourceMode_JoystickMove;
            data.x = .9f;
            Assert.That(SteamActionBindings.HorizontalDelta(data), Is.Zero);
        }

        [Test]
        public void Player010_BundledLayoutsCoverNativeActionsWithoutEmulation()
        {
            string root = Path.Combine(Application.streamingAssetsPath, "SteamInput");
            string manifest = File.ReadAllText(Path.Combine(root, "steam_input_manifest.vdf"));
            StringAssert.Contains($"\"{SteamActionBindings.GyroAction}\" {{ \"title\" \"#GyroLook\" \"input_mode\" \"absolute_mouse\" }}", manifest);
            StringAssert.DoesNotContain("\"os_mouse\"", manifest);
            foreach (var file in Directory.GetFiles(root, "*.vdf"))
            {
                if (Path.GetFileName(file) == "steam_input_manifest.vdf") continue;
                StringAssert.Contains(Path.GetFileName(file), manifest);
                string layout = File.ReadAllText(file);
                StringAssert.DoesNotContain("xinput_button", layout);
                bool mobile = Path.GetFileName(file) == "mobile_touch.vdf";
                if (!mobile) StringAssert.DoesNotContain(SteamActionBindings.GyroAction, layout);
                // Steam's exported button bindings include comma-separated options.
                foreach (string button in SteamActionBindings.Buttons)
                {
                    if (mobile && button is ("FocusChapters" or "PreviousChapter" or "NextChapter"))
                    {
                        StringAssert.DoesNotContain("game_action Menus " + button + ",", layout);
                        continue;
                    }
                    StringAssert.Contains(" " + button + (mobile ? "," : "\""), layout);
                }
                foreach (string axis in SteamActionBindings.Axes)
                    StringAssert.Contains("\"" + axis + "\"", layout);
            }
        }

        [Test]
        public void Player010_MobileTouchUsesExportedPositionsAndGameplayGyro()
        {
            string root = Path.Combine(Application.streamingAssetsPath, "SteamInput");
            string manifest = File.ReadAllText(Path.Combine(root, "steam_input_manifest.vdf"));
            StringAssert.Contains("\"controller_mobile_touch\" { \"0\" { \"path\" \"mobile_touch.vdf\" } }", manifest);
            string layout = File.ReadAllText(Path.Combine(root, "mobile_touch.vdf"));
            StringAssert.IsMatch(@"""controller_type""\s+""controller_mobile_touch""", layout);
            // Two length-delimited touch layouts, identical except for their set IDs (1 and 2).
            StringAssert.IsMatch(@"""touch_layout""\s+""0a(?<size>[0-9a-f]{4})1001(?<controls>[0-9a-f]+)0a\k<size>1002\k<controls>", layout);
            StringAssert.DoesNotContain("autosave://", layout);
            foreach (var (set, left, right, start) in new[]
                     { ("Gameplay", "Dash", "Punch", "Pause"), ("Menus", "Back", "Confirm", "Resume") })
            {
                foreach (var (control, action) in new[] { ("left_bumper", left), ("right_bumper", right), ("button_escape", start) })
                {
                    string binding = $"game_action {set} {action},";
                    Assert.That(Regex.Matches(layout, Regex.Escape(binding)).Count, Is.EqualTo(1), binding);
                    StringAssert.IsMatch($@"""{control}""[^}}]*""{binding}", layout);
                }
            }
            StringAssert.DoesNotMatch(@"""name""\s+""Menus""\s+""group_source_bindings""\s*\{[^}]*""gyro active""", layout);
            // The export retains an inactive gyro group too. Verify which one is enabled.
            var gyro = Regex.Match(layout, @"""id""\s+""(\d+)""\s+""mode""\s+""absolute_mouse""");
            Assert.That(gyro.Success, Is.True);
            StringAssert.IsMatch(@"""Gameplay""\s+""GyroLook""", layout);
            StringAssert.IsMatch(@"""name""\s+""Gameplay""\s+""group_source_bindings""\s*\{[^}]*"""
                + gyro.Groups[1].Value + @"""\s+""gyro active""", layout);
        }
#endif
    }
}
