using System;
using System.Collections.Generic;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XInput;

namespace CrowdPunch.Mono.Platform
{
    [DefaultExecutionOrder(-500)]
    internal sealed class PlatformSession : MonoBehaviour
    {
        internal const uint FullAppId = 5756220;
        internal const uint DemoAppId = 5964740;
        internal static uint SteamAppId => IsDemo ? DemoAppId : FullAppId;
#if UNITY_EDITOR
        // Editor tests may supply an isolated scene table before BeforeSceneLoad.
        internal static string[] DemoScenesForTest { get; set; }
        internal static bool IsDemo => DemoScenesForTest != null;
#elif CROWDPUNCH_DEMO
        internal static bool IsDemo => true;
#else
        internal static bool IsDemo => false;
#endif

        internal static string StoreUrl => $"https://store.steampowered.com/app/{FullAppId}/";
        internal static void Wishlist()
        {
            if (Current?.steam?.OpenStore(FullAppId) != true) Application.OpenURL(StoreUrl);
        }
        internal static PlatformSession Current { get; private set; }
        internal static bool OverlayActive => Current != null && Current.overlayActive;
        internal static bool BlocksInput => Current != null && (Current.overlayActive || Current.overlayClosedFrame == Time.frameCount);

        private SteamSession steam;

        internal void ConfigureControllers(UI.PauseMenu menu, GameRuntimeSettings settings)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            steam?.ConfigureControllers(menu, settings != null ? settings.ControllerInput : ControllerInputMode.Automatic);
#endif
        }
        private SteamAchievementStore achievementStore;
        internal CampaignAchievements Achievements { get; private set; }
        internal CampaignLeaderboards Leaderboards { get; private set; }
        internal RankedAttempt Ranked { get; private set; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private MockSteamSession mock;
        private bool showPanel;
#endif
        private double nextControllerScan;
        private bool overlayActive;
        private int overlayClosedFrame = -1;
        private InputSystemUIInputModule suspendedModule;
        private GameObject suspendedSelection;
        private CursorLockMode previousCursorLock;
        private bool previousCursorVisible;

        internal string GameLanguage { get; private set; }
        internal ulong AccountId { get; private set; }
        internal ulong SteamAccountId { get; private set; }
        internal ICampaignCloud CampaignCloud { get; private set; }
        internal string AccountName { get; private set; }
        internal string Status { get; private set; } = "Local";
        internal IReadOnlyList<string> ConnectedSteamControllers
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (mock != null) return mock.ConnectedControllers;
#endif
                return steam?.ConnectedControllers ?? Array.Empty<string>();
            }
        }

        internal ControllerGlyphs EmulatedGamepadGlyphs()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (mock?.ConnectedControllers.Count > 0) return new ControllerGlyphs(mock.SimulatedFamily);
#endif
            int xinputCount = 0;
            foreach (var pad in Gamepad.all)
                if (pad is XInputController) xinputCount++;
            return steam?.EmulatedGamepadGlyphs(xinputCount) ?? new ControllerGlyphs(GlyphFamily.Xbox);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Current = null;
            PlayerDisplayPreferences.ConfirmingDisplay = false;
#if UNITY_EDITOR
            const string testKey = "CrowdPunch.Tests.DemoScenes";
            var paths = UnityEditor.SessionState.GetString(testKey, "");
            UnityEditor.SessionState.EraseString(testKey);
            DemoScenesForTest = paths.Length == 0 ? null : paths.Split('|');
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (Current != null) return;
            var root = new GameObject("Platform Session");
            DontDestroyOnLoad(root);
            Current = root.AddComponent<PlatformSession>();
            Current.Initialize();
            // BeforeSceneLoad callbacks have no guaranteed order. Resolve the display after hardware detection.
            PlayerDisplayPreferences.ApplySaved(Current.steam?.IsSteamDeck == true);
            if (!Application.isEditor)
                Current.StartCoroutine(PlayerDisplayPreferences.CheckStartupHdr());
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal void InitializeMock(MockSteamSession session)
        {
            mock = session;
            Status = mock.Ready ? "Mock Steam" : "Mock Steam initialization failed";
            if (!mock.Ready) return;
            GameLanguage = mock.Language;
            AccountId = mock.AccountId;
            AccountName = mock.AccountName;
            if (IsDemo) return;
            Achievements = new CampaignAchievements(null);
            Leaderboards = new CampaignLeaderboards(new MockLeaderboardTransport(), new LeaderboardOutbox(AccountId, null));
            Ranked = new RankedAttempt(Leaderboards);
        }
#endif

        private void Initialize()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            string requested = Argument("-platform");
            bool useMock = Application.isEditor ? IsDemo || requested != "steam" : requested == "mock";
            if (useMock)
            {
                string language = Argument("-platform-language");
#if UNITY_EDITOR
                language ??= MockSteamSession.EditorLanguage;
#endif
                InitializeMock(new MockSteamSession(language ?? "english", Argument("-platform-mock-user") == "2",
                    Argument("-platform-mock-init") == "fail", SetOverlayActive));
                return;
            }
#endif
            if (Application.isBatchMode) return;
            steam = new SteamSession(SetOverlayActive);
            if (!steam.Initialize(SteamAppId, !Application.isEditor && !Debug.isDebugBuild, out string error))
            {
                Status = error;
                if (!string.IsNullOrEmpty(error)) Debug.LogWarning($"[Steam] {error}");
                return;
            }

            Status = "Steam";
            GameLanguage = steam.GameLanguage;
            AccountId = SteamAccountId = steam.AccountId;
            AccountName = steam.AccountName;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            if (!IsDemo && AccountId != 0)
            {
                CampaignCloud = new SteamCampaignCloud(AccountId);
                achievementStore = new SteamAchievementStore(AccountId);
                Achievements = new CampaignAchievements(achievementStore.Unlock);
                if (!Debug.isDebugBuild)
                {
                    Leaderboards = new CampaignLeaderboards(new SteamLeaderboardStore(AccountId),
                        new LeaderboardOutbox(AccountId, Application.persistentDataPath));
                    var args = Environment.GetCommandLineArgs();
                    if (Array.IndexOf(args, "-leaderboards-read-only") >= 0)
                        Leaderboards.PauseUploads();
                    else
                    {
                        const string pause = "-leaderboards-pause=";
                        foreach (string arg in args)
                            if (arg.StartsWith(pause, StringComparison.Ordinal))
                                Leaderboards.PauseUploads(arg.Substring(pause.Length));
                        Ranked = new RankedAttempt(Leaderboards);
                    }
                }
            }
#endif
        }

        internal void FlushEarnedAchievements() => achievementStore?.FlushEarned();

        private void Update()
        {
            if (Debug.isDebugBuild && !Application.isEditor && !BlocksInput && Keyboard.current?.f10Key.wasPressedThisFrame == true)
                PlayerDisplayPreferences.ToggleDevelopmentHdr();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var keyboard = Keyboard.current;
            if (keyboard?.f9Key.wasPressedThisFrame == true) showPanel = !showPanel;
            if (keyboard?.f8Key.wasPressedThisFrame == true && mock?.Ready == true)
                mock.EnqueueOverlay(!overlayActive);
            mock?.PumpCallbacks();
#endif
            steam?.PumpCallbacks();
            achievementStore?.Pump(Time.unscaledTimeAsDouble);
            Leaderboards?.Pump(Time.unscaledTimeAsDouble);
            if (steam != null && Time.unscaledTimeAsDouble >= nextControllerScan)
            {
                nextControllerScan = Time.unscaledTimeAsDouble + .5d;
                steam.RefreshControllers();
            }
            if (BlocksInput) SuspendMenuInput();
            else RestoreMenuInput();
        }

        private void SetOverlayActive(bool active)
        {
            if (overlayActive == active) return;
            overlayActive = active;
            if (active)
            {
                previousCursorLock = Cursor.lockState;
                previousCursorVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                overlayClosedFrame = Time.frameCount;
                RestoreCursor();
            }
        }

        private void RestoreCursor()
        {
            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;
        }

        private void SuspendMenuInput()
        {
            var eventSystem = EventSystem.current;
            var module = eventSystem == null ? null : eventSystem.GetComponent<InputSystemUIInputModule>();
            if (module == suspendedModule) return;
            RestoreMenuInput();
            if (module == null || !module.enabled) return;
            suspendedModule = module;
            suspendedSelection = eventSystem.currentSelectedGameObject;
            module.enabled = false;
        }

        private void RestoreMenuInput()
        {
            if (suspendedModule != null)
            {
                suspendedModule.enabled = true;
                var eventSystem = suspendedModule.GetComponent<EventSystem>();
                if (eventSystem.currentSelectedGameObject == null && suspendedSelection != null && suspendedSelection.activeInHierarchy)
                    eventSystem.SetSelectedGameObject(suspendedSelection);
            }
            suspendedModule = null;
            suspendedSelection = null;
        }

        private void OnDestroy()
        {
            if (Current != this) return;
            if (overlayActive) RestoreCursor();
            RestoreMenuInput();
            achievementStore?.Dispose();
            Leaderboards?.Dispose();
            steam?.Dispose();
            Current = null;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void OnGUI()
        {
            if (!showPanel) return;
            GUILayout.BeginArea(new Rect(12, 12, 390, 260), GUI.skin.box);
            GUILayout.Label($"{Status}  /  App {SteamAppId}");
            GUILayout.Label(AccountId == 0 ? "Account unavailable" : $"{AccountName} ({AccountId})");
            GUILayout.Label($"Game language: {GameLanguage ?? "unknown"}");
            GUILayout.Label($"Unity gamepad: {Gamepad.current?.displayName ?? "none"}");
            var devices = ConnectedSteamControllers;
            GUILayout.Label(devices.Count == 0 ? "Steam Input: no managed controllers"
                : $"Steam Input: {string.Join(", ", devices)}");
            GUILayout.Label($"Native Steam action devices: {steam?.NativePadCount ?? 0}");
            GUILayout.Label(overlayActive ? "Overlay open" : "Overlay closed");
            if (mock?.Ready == true)
            {
                if (GUILayout.Button(overlayActive ? "Close mock overlay (F8)" : "Open mock overlay (F8)"))
                    mock.EnqueueOverlay(!overlayActive);
                if (GUILayout.Button("Toggle mock controller connection")) mock.ToggleController();
                if (GUILayout.Button("Cycle mock controller glyphs")) mock.CycleGlyphs();
            }
            GUILayout.EndArea();
        }

        private static string Argument(string name)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments, name);
            return index >= 0 && index < arguments.Length - 1 ? arguments[index + 1] : null;
        }
#endif
    }
}
