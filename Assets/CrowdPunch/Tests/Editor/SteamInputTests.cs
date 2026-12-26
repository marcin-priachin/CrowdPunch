using System.IO;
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
        [Test]
        public void Player010_BundledLayoutsCoverNativeActionsWithoutEmulation()
        {
            string root = Path.Combine(Application.streamingAssetsPath, "SteamInput");
            string manifest = File.ReadAllText(Path.Combine(root, "steam_input_manifest.vdf"));
            foreach (var file in Directory.GetFiles(root, "*.vdf"))
            {
                if (Path.GetFileName(file) == "steam_input_manifest.vdf") continue;
                StringAssert.Contains(Path.GetFileName(file), manifest);
                string layout = File.ReadAllText(file);
                StringAssert.DoesNotContain("xinput_button", layout);
                foreach (string button in SteamActionBindings.Buttons)
                    StringAssert.Contains(" " + button + "\"", layout);
                foreach (string axis in SteamActionBindings.Axes)
                    StringAssert.Contains("\"" + axis + "\"", layout);
            }
        }
#endif
    }
}
