using System;
using System.Collections.Generic;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Steamworks;
#endif

namespace CrowdPunch.Mono.Platform
{
    internal sealed class SteamSession : IDisposable
    {
        internal static bool MatchesApp(uint expected, uint active) => active == expected;

        internal bool OpenStore(uint appId)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (initialized && SteamUtils.IsOverlayEnabled())
            {
                SteamFriends.ActivateGameOverlayToStore(new AppId_t(appId), EOverlayToStoreFlag.k_EOverlayToStoreFlag_None);
                return true;
            }
#endif
            return false;
        }

        internal string GameLanguage { get; private set; }
        internal bool IsSteamDeck { get; private set; }
        internal ulong AccountId { get; private set; }
        internal string AccountName { get; private set; }
        private readonly List<string> controllerTypes = new();
        internal IReadOnlyList<string> ConnectedControllers => controllerTypes;
        private ControllerGlyphs firstEmulatedLayout;
        private int emulatedSlotCount;
        private bool mixedEmulatedLayouts;

        internal ControllerGlyphs EmulatedGamepadGlyphs(int unityXInputCount) =>
            ControllerGlyphs.ResolveEmulated(unityXInputCount, emulatedSlotCount, firstEmulatedLayout, mixedEmulatedLayouts);

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        private readonly Action<bool> overlayChanged;
        private Callback<GameOverlayActivated_t> overlayCallback;
        private bool initialized;
        private bool inputInitialized;
        private readonly InputHandle_t[] controllers = new InputHandle_t[Constants.STEAM_INPUT_MAX_COUNT];

        internal SteamSession(Action<bool> overlayChanged) => this.overlayChanged = overlayChanged;

        internal bool Initialize(uint appId, bool relaunch, out string error)
        {
            try
            {
                // Never initialize the demo under an inherited full-game Steam context.
                if (appId == PlatformSession.DemoAppId && uint.TryParse(Environment.GetEnvironmentVariable("SteamAppId"), out uint launched)
                    && !MatchesApp(appId, launched))
                {
                    error = $"Steam launch App ID {launched} does not match demo {appId}.";
                    return false;
                }
                if (relaunch && SteamAPI.RestartAppIfNecessary(new AppId_t(appId)))
                {
                    UnityEngine.Application.Quit();
                    error = null;
                    return false;
                }

                if (SteamAPI.InitEx(out error) != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    if (string.IsNullOrEmpty(error)) error = "Steam API initialization failed.";
                    return false;
                }

                initialized = true;
                uint activeApp = SteamUtils.GetAppID().m_AppId;
                if (!MatchesApp(appId, activeApp))
                {
                    error = $"Steam initialized for App ID {activeApp}. Expected {appId}.";
                    Dispose();
                    return false;
                }

                IsSteamDeck = SteamUtils.IsRunningOnSteamHardware() == ESteamHardwareType.k_ESteamHardwareTypeSteamDeck;
                overlayCallback = Callback<GameOverlayActivated_t>.Create(value => overlayChanged(value.m_bActive != 0));
                inputInitialized = SteamInput.Init(true);
                var steamId = SteamUser.GetSteamID();
                if (steamId.IsValid())
                {
                    AccountId = steamId.m_SteamID;
                    AccountName = SteamFriends.GetPersonaName();
                }
                GameLanguage = SteamApps.GetCurrentGameLanguage();
                return true;
            }
            catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
            {
                Dispose();
                error = exception.Message;
                return false;
            }
        }

        internal void PumpCallbacks()
        {
            if (inputInitialized && actions == null) SteamInput.RunFrame();
            if (initialized) SteamAPI.RunCallbacks();
        }

        internal void RefreshControllers()
        {
            if (!inputInitialized) return;
            controllerTypes.Clear();
            int count = SteamInput.GetConnectedControllers(controllers);
            for (int i = 0; i < count; i++)
            {
                var type = SteamInput.GetInputTypeForHandle(controllers[i]);
                controllerTypes.Add(type switch
                {
                    ESteamInputType.k_ESteamInputType_XBox360Controller => "Xbox 360",
                    ESteamInputType.k_ESteamInputType_XBoxOneController => "Xbox",
                    _ => type.ToString().Replace("k_ESteamInputType_", string.Empty)
                });
            }
            RefreshEmulatedGlyphs();
        }

        private void RefreshEmulatedGlyphs()
        {
            emulatedSlotCount = 0;
            mixedEmulatedLayouts = false;
            for (int slot = 0; slot < 4; slot++)
            {
                var handle = SteamInput.GetControllerForGamepadIndex(slot);
                if (handle.m_InputHandle == 0) continue;
                var family = Family(SteamInput.GetInputTypeForHandle(handle), native: false);
                FaceButton Resolve(EXboxOrigin xbox, FaceButton fallback) => ControllerGlyphs.FaceForOrigin(family,
                    SteamInput.GetActionOriginFromXboxOrigin(handle, xbox).ToString(), fallback);
                var glyphs = new ControllerGlyphs(family,
                    Resolve(EXboxOrigin.k_EXboxOrigin_A, FaceButton.South),
                    Resolve(EXboxOrigin.k_EXboxOrigin_B, FaceButton.East),
                    Resolve(EXboxOrigin.k_EXboxOrigin_Y, FaceButton.North));
                if (emulatedSlotCount++ == 0) firstEmulatedLayout = glyphs;
                else if (!firstEmulatedLayout.Equals(glyphs)) mixedEmulatedLayouts = true;
            }
        }

        internal static GlyphFamily Family(ESteamInputType type, bool native) => type switch
        {
            ESteamInputType.k_ESteamInputType_MobileTouch when native => GlyphFamily.MobileTouch,
            ESteamInputType.k_ESteamInputType_XBox360Controller or ESteamInputType.k_ESteamInputType_XBoxOneController => GlyphFamily.Xbox,
            ESteamInputType.k_ESteamInputType_PS3Controller or ESteamInputType.k_ESteamInputType_PS4Controller
                or ESteamInputType.k_ESteamInputType_PS5Controller => GlyphFamily.PlayStation,
            ESteamInputType.k_ESteamInputType_SwitchProController or ESteamInputType.k_ESteamInputType_SwitchJoyConPair
                or ESteamInputType.k_ESteamInputType_SwitchJoyConSingle => GlyphFamily.Switch,
            ESteamInputType.k_ESteamInputType_Switch2ProController => GlyphFamily.Switch2,
            ESteamInputType.k_ESteamInputType_SteamController or ESteamInputType.k_ESteamInputType_SteamController2026 => GlyphFamily.SteamController,
            ESteamInputType.k_ESteamInputType_SteamDeckController => GlyphFamily.SteamDeck,
            ESteamInputType.k_ESteamInputType_SteamFrameControllerPair => GlyphFamily.SteamFrame,
            _ => GlyphFamily.Generic
        };

        private SteamActionSource actions;
        internal int NativePadCount => actions?.ActiveCount ?? 0;
        internal void ConfigureControllers(UI.PauseMenu menu, Configuration.ControllerInputMode mode)
        {
            actions?.Dispose();
            actions = null;
            if (inputInitialized && mode != Configuration.ControllerInputMode.ForceUnity)
                actions = new SteamActionSource(menu, mode);
        }

        public void Dispose()
        {
            actions?.Dispose();
            actions = null;
            overlayCallback?.Dispose();
            overlayCallback = null;
            if (inputInitialized) SteamInput.Shutdown();
            inputInitialized = false;
            controllerTypes.Clear();
            emulatedSlotCount = 0;
            if (initialized) SteamAPI.Shutdown();
            initialized = false;
        }
#else
        internal int NativePadCount => 0;
        internal SteamSession(Action<bool> overlayChanged) { }
        internal bool Initialize(uint appId, bool relaunch, out string error)
        {
            error = "Steam integration is available on Windows.";
            return false;
        }
        internal void RefreshControllers() { }
        internal void PumpCallbacks() { }
        public void Dispose() { }
#endif
    }
}
