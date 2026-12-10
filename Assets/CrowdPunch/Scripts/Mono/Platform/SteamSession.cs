using System;
using System.Collections.Generic;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Steamworks;
#endif

namespace CrowdPunch.Mono.Platform
{
    internal sealed class SteamSession : IDisposable
    {
        internal string GameLanguage { get; private set; }
        internal ulong AccountId { get; private set; }
        internal string AccountName { get; private set; }
        private readonly List<string> controllerTypes = new();
        internal IReadOnlyList<string> ConnectedControllers => controllerTypes;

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
                if (activeApp != appId)
                {
                    error = $"Steam initialized for App ID {activeApp}. Expected {appId}.";
                    Dispose();
                    return false;
                }

                overlayCallback = Callback<GameOverlayActivated_t>.Create(value => overlayChanged(value.m_bActive != 0));
                inputInitialized = SteamInput.Init(false);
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
        }

        public void Dispose()
        {
            overlayCallback?.Dispose();
            overlayCallback = null;
            if (inputInitialized) SteamInput.Shutdown();
            inputInitialized = false;
            controllerTypes.Clear();
            if (initialized) SteamAPI.Shutdown();
            initialized = false;
        }
#else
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
