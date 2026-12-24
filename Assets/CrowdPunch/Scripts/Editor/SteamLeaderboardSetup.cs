#if UNITY_EDITOR_WIN
using System;
using System.IO;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Platform;
using Steamworks;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Editor
{
    // Own a temporary Steam session only in Edit Mode. The game never provisions boards.
    internal sealed class SteamLeaderboardSetup
    {
        internal const string CreateMenu = "Crowd Punch/Steamworks/Create Leaderboards";
        internal const string VerifyMenu = "Crowd Punch/Steamworks/Verify Leaderboards";
        private const string CancelMenu = "Crowd Punch/Steamworks/Cancel Leaderboard Setup";
        private const uint ExpectedApp = 5756220;
        private const string Prefix = "[Steam leaderboard setup] ";
        private static SteamLeaderboardSetup active;
        private readonly LeaderboardProvisioning batch;
        private readonly string report;
        private CallResult<LeaderboardFindResult_t> result;
        private CSteamID account;
        private bool initialized, waiting;
        private string callbackFailure;
        private double deadline, next;
        private int retries;
        private int progress = -1;

        [MenuItem(CreateMenu)]
        private static void Create() => Start(true);

        [MenuItem(VerifyMenu)]
        private static void Verify() => Start(false);

        [MenuItem(CreateMenu, true)]
        [MenuItem(VerifyMenu, true)]
        private static bool Available() => active == null && !EditorApplication.isPlayingOrWillChangePlaymode
            && !EditorApplication.isCompiling && !EditorApplication.isUpdating && !BuildPipeline.isBuildingPlayer;

        [MenuItem(CancelMenu, true)]
        private static bool CanCancel() => active != null;

        [MenuItem(CancelMenu)]
        private static void Cancel() => active?.Stop("Interrupted. Verify the boards before resuming.");

        private SteamLeaderboardSetup(bool create)
        {
            batch = new LeaderboardProvisioning(create);
            report = $"Library/SteamLeaderboard-{(create ? "create" : "verify")}-{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}.csv";
        }

        private static void Start(bool create)
        {
            if (!Available()) { Debug.LogWarning(Prefix + "Wait for idle Edit Mode."); return; }
            active = new SteamLeaderboardSetup(create);
            try { active.Begin(create); }
            catch (Exception ex) { active?.Stop(ex.Message); }
        }

        private void Begin(bool create)
        {
            if (!uint.TryParse(File.ReadAllText("steam_appid.txt").Trim(), out uint target)
                || target != ExpectedApp || target != PlatformSession.SteamAppId)
                throw new InvalidOperationException("The project must target Steam app 5756220.");
            LeaderboardProvisioning.ValidateChecklist(File.ReadAllLines("Steam/5756220-leaderboards.csv"));
            CampaignBuildRegistration.ValidateCampaign(AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath));
            if (SteamAPI.GetHSteamPipe().m_HSteamPipe != 0)
                throw new InvalidOperationException("A Steam session is already active in this editor.");
            if (SteamAPI.InitEx(out string error) != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                throw new InvalidOperationException("Steam initialization failed. " + error);
            initialized = true;
            account = SteamUser.GetSteamID();
            CheckSession();
            result = CallResult<LeaderboardFindResult_t>.Create(Received);
            progress = Progress.Start(create ? "Create Steam leaderboards" : "Verify Steam leaderboards");
            EditorApplication.update += Tick;
            EditorApplication.quitting += Cancel;
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            File.WriteAllLines(report, batch.Report());
            Debug.Log(Prefix + $"Started for app {ExpectedApp}. Report: {report}");
        }

        private void CheckSession()
        {
            if (SteamUtils.GetAppID().m_AppId != ExpectedApp)
                throw new InvalidOperationException("Steam returned a different App ID. Stopping.");
            if (!account.IsValid() || SteamUser.GetSteamID() != account || !SteamUser.BLoggedOn())
                throw new InvalidOperationException("Steam must stay online with the same signed-in account.");
        }

        private static void PlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Cancel();
        }

        private void Tick()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                {
                    Cancel();
                    return;
                }
                SteamAPI.RunCallbacks();
                if (active != this) return;
                if (callbackFailure != null) { Stop(callbackFailure); return; }
                if (batch.Done) { Stop(null); return; }
                double now = EditorApplication.timeSinceStartup;
                if (waiting)
                {
                    if (now >= deadline) { result.Cancel(); Retry("Timeout"); }
                    return;
                }
                if (now < next) return;
                CheckSession();
                Progress.Report(progress, (float)batch.Completed / LeaderboardCatalog.Count,
                    (batch.Creating ? "Creating " : "Checking ") + batch.Current);
                var call = batch.Creating
                    ? SteamUserStats.FindOrCreateLeaderboard(batch.Current,
                        ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending,
                        ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric)
                    : SteamUserStats.FindLeaderboard(batch.Current);
                if (call == SteamAPICall_t.Invalid) { Retry("Invalid API call"); return; }
                result.Set(call);
                waiting = true;
                deadline = now + 20;
            }
            catch (Exception ex) { Stop(ex.Message); }
        }

        private void Received(LeaderboardFindResult_t reply, bool ioFailure)
        {
            if (active != this || !waiting) return;
            try
            {
                CheckSession();
                if (ioFailure) { Retry("Steam I/O failure"); return; }
                waiting = false;
                retries = 0;
                var handle = reply.m_hSteamLeaderboard;
                if (reply.m_bLeaderboardFound == 0) batch.Absent();
                else batch.Found(handle.m_SteamLeaderboard, SteamUserStats.GetLeaderboardName(handle),
                    SteamUserStats.GetLeaderboardSortMethod(handle) == ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending,
                    SteamUserStats.GetLeaderboardDisplayType(handle) == ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric);
                if (!batch.Creating) File.WriteAllLines(report, batch.Report());
                next = EditorApplication.timeSinceStartup + .12;
            }
            catch (Exception ex) { callbackFailure = ex.Message; }
        }

        private void Retry(string reason)
        {
            waiting = false;
            if (++retries > 2)
            {
                batch.Fail(reason);
                File.WriteAllLines(report, batch.Report());
                retries = 0;
            }
            next = EditorApplication.timeSinceStartup + (retries == 2 ? 5 : 1);
        }

        private void Stop(string reason)
        {
            if (active != this) return;
            active = null;
            EditorApplication.update -= Tick;
            EditorApplication.quitting -= Cancel;
            AssemblyReloadEvents.beforeAssemblyReload -= Cancel;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
            if (progress >= 0) Progress.Remove(progress);
            result?.Dispose();
            // Shutdown must run outside RunCallbacks.
            if (initialized) SteamAPI.Shutdown();
            string summary = Prefix + batch.Summary + ". " + report;
            if (reason != null) Debug.LogWarning(summary + " - " + reason);
            else if (batch.Created + batch.Existing != LeaderboardCatalog.Count) Debug.LogWarning(summary);
            else Debug.Log(summary);
        }
    }
}
#endif
