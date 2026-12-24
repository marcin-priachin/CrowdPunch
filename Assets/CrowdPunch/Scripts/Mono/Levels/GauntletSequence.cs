using System.Collections;
using System.Collections.Generic;
using System.IO;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Scenes;
using UnityEngine;
using UnityEngine.SceneManagement;
using Hash128 = Unity.Entities.Hash128;

namespace CrowdPunch.Mono.Levels
{
    public enum CampaignScreen { Playing, MainMenu, ReplayComplete, ChapterComplete, CampaignComplete, LevelComplete, DemoComplete }

    /// <summary>Owns additive encounter loading, completion and campaign transitions (LOOP-002/006).</summary>
    [DefaultExecutionOrder(-200)]
    public sealed class GauntletSequence : MonoBehaviour
    {
        private const float FadeOutSeconds = .15f;
        private const float FadeInSeconds = .2f;
        private const double LoadingLabelDelay = 1d;
        private const double SceneOperationTimeout = 20d;
        private const double SubSceneReadinessTimeout = 20d;
        private const double EncounterResetTimeout = 5d;
        private const double PhysicsWarmupTimeout = 5d;
        private const double EntryReadinessTimeout = SubSceneReadinessTimeout + EncounterResetTimeout + PhysicsWarmupTimeout;
        private const int CampaignSceneReplacementsBeforeCleanup = 3;

        internal enum SceneOperation { Unload, Load, Cleanup, Discard }

#if UNITY_EDITOR
        public const string EditorStartLevelKey = "CrowdPunch.LevelLauncher.StartLevel";
        public const string EditorLegacyKey = "CrowdPunch.LevelLauncher.Legacy";
        // Fault injection for exercising late completions in the Editor.
        internal double SceneOperationTimeoutForTest { get; set; } = SceneOperationTimeout;
        internal System.Func<SceneOperation, AsyncOperation, bool> SceneOperationReadyForTest { get; set; }
#endif
        [SerializeField] private CampaignCatalog campaign;
        [SerializeField] private GameRuntimeSettings gameSettings;
        [SerializeField] private string[] levelSceneNames;
        [SerializeField] private string[] levelDisplayNames;
        [SerializeField] private bool loadFirstLevelOnStart = true;

        private int currentLevelIndex = -1;
        private Scene currentLevelScene;
        private int campaignSceneReplacementsSinceCleanup;
        private uint observedCompletionSequence;
        private uint observedFailureSequence;
        private double? endScreenAt;
        private double nextLocalSaveRetry;
        private double nextCloudRetry;
        private int cloudAttempts;
        private bool clearCommitted;
        private GauntletCompletionKind clearKind;
        private bool transitionInProgress;
        private bool sceneOperationTimedOut;
        private bool legacyMode;
        private bool replay;
        private bool clearSaved;
        private bool clearSuperseded;
        private bool protectedPointFailed;
        private int editorStartIndex = -1;
        private PlayerHealth playerHealth;
        private LevelTransitionOverlay transitionOverlay;

        public CampaignCatalog Campaign => campaign;
        internal bool IsDemo => campaign != null && campaign.IsDemo;
        public bool HasCampaign => campaign != null && !legacyMode;
        public bool EditorPreview { get; private set; }
        internal bool CrowdRenderingUnavailable { get; private set; }
        internal bool DebugCampaign { get; private set; }
        internal bool SeparateProfile { get; private set; }
        internal bool PendingResult => ShowingClear && Progress.HasPendingClear(campaign.Get(currentLevelIndex).id);
        internal bool PendingScoreOnly => PendingResult && (clearCommitted || replay);
        internal bool UsesGuestCampaign { get; private set; }
        public CampaignProgress Progress { get; private set; }
        public CampaignScreen Screen { get; private set; } = CampaignScreen.MainMenu;
        public bool LevelLoadFailed { get; private set; }
        public bool IsReplay => replay;
        public int NextUnfinished => CrowdRenderingUnavailable ? -1 : Progress.NextUnfinished(campaign);
        public bool CanSelect(int index) => HasCampaign && !CrowdRenderingUnavailable && campaign.Get(index)?.Available == true
            && (EditorPreview || Progress.IsUnlocked(campaign, index));

        public int LevelCount => HasCampaign ? campaign.Count : levelSceneNames?.Length ?? 0;
        public int CurrentLevelIndex => currentLevelIndex;
        public bool TransitionInProgress => transitionInProgress;
        public bool LoadingMenuPreview { get; private set; }
        internal int LoadingLevelIndex { get; private set; } = -1;
        internal bool IsRevealingLevel { get; private set; }
        public bool RunComplete { get; private set; }
        public bool RunFailed { get; private set; }
        public uint LevelEntrySequence { get; private set; }
        internal uint AcceptedClearSequence { get; private set; }
        internal uint LocalSaveRevision { get; private set; }
        public LevelClearScore LastClearScore { get; private set; }
        public bool LastClearIsBest { get; private set; }
        internal GameRuntimeSettings RuntimeSettings => gameSettings;
        internal PlayerHealth PlayerHealth => playerHealth;
        internal bool WaitingForEndScreen => endScreenAt.HasValue;
        internal bool ShowingClear => !transitionInProgress && Screen is (CampaignScreen.LevelComplete
            or CampaignScreen.ChapterComplete or CampaignScreen.CampaignComplete or CampaignScreen.DemoComplete or CampaignScreen.ReplayComplete);
        internal bool ShowingFailure => RunFailed && !transitionInProgress && Screen == CampaignScreen.Playing;
        internal bool FailedByBreach => ShowingFailure && protectedPointFailed;
        internal bool CanRetryCurrentLevel => currentLevelIndex >= 0
            && ((!IsDemo && !clearSuperseded) || CanSelect(currentLevelIndex));
        internal Vector3? FailureFocus => protectedPointFailed ? GauntletFailureRegistry.Focus : null;
        internal bool PlayerDefeated => playerHealth != null && playerHealth.IsDefeated;

        private void Awake()
        {
            playerHealth = Object.FindFirstObjectByType<PlayerHealth>(FindObjectsInactive.Include);
#if UNITY_EDITOR
            legacyMode = !PlatformSession.IsDemo && UnityEditor.SessionState.GetBool(EditorLegacyKey, false);
            UnityEditor.SessionState.EraseBool(EditorLegacyKey);
            string requested = UnityEditor.SessionState.GetString(EditorStartLevelKey, string.Empty);
            UnityEditor.SessionState.EraseString(EditorStartLevelKey);
            if (!PlatformSession.IsDemo && !string.IsNullOrEmpty(requested))
            {
                EditorPreview = true;
                if (HasCampaign)
                {
                    for (int i = 0; i < campaign.Count; i++)
                        if (campaign.Get(i).scenePath == requested) editorStartIndex = i;
                }
                else editorStartIndex = levelSceneNames == null ? -1 : System.Array.IndexOf(levelSceneNames, requested);
            }
#endif
            if (PlatformSession.IsDemo)
            {
                // Fail closed on a malformed build. Never reach legacy loading or profile resolution.
                enabled = false;
#if UNITY_EDITOR
                var scenes = PlatformSession.DemoScenesForTest;
#else
                var scenes = new string[SceneManager.sceneCountInBuildSettings - 1];
                for (int i = 0; i < scenes.Length; i++)
                    scenes[i] = SceneUtility.GetScenePathByBuildIndex(i + 1);
#endif
                campaign = DemoCampaign.FromScenes(campaign, scenes);
                enabled = true;
            }
            if (HasCampaign)
            {
                // HW-03: use the same capability gate as Entities Graphics, before the
                // menu preview, profile reconciliation or any encounter can start.
                CrowdRenderingUnavailable = !Application.isBatchMode && !Unity.Rendering.EntitiesGraphicsSystem.EntitiesGraphicsEnabled;
                if (CrowdRenderingUnavailable)
                {
                    Debug.LogError($"Crowd rendering unavailable. GPU: {SystemInfo.graphicsDeviceName}, " +
                        $"API: {SystemInfo.graphicsDeviceType}, compute: {SystemInfo.supportsComputeShaders}, " +
                        $"pipeline: {UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline}.");
                    enabled = false;
                    return;
                }
                if (IsDemo)
                {
                    Progress = CampaignProgress.ForDemo();
                    return;
                }
                var session = PlatformSession.Current;
                DebugCampaign = gameSettings != null && gameSettings.EnableDebugPanel;
                var cloud = EditorPreview || DebugCampaign ? null : session?.CampaignCloud;
                string path = CampaignSavePath.Resolve(EditorPreview);
                string recovery = null;
                if (DebugCampaign)
                    path = Path.Combine(Path.GetDirectoryName(path), "campaign-debug.json");
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
                else
                {
                    ulong steamAccount = session?.SteamAccountId ?? 0;
                    path = CampaignSavePath.ForPlayer(path, steamAccount, out bool guest, out bool uncertain, out recovery);
                    UsesGuestCampaign = guest;
                    SeparateProfile = uncertain;
                    if (steamAccount == 0) cloud = null;
                }
#endif
                Progress = new CampaignProgress(path, cloud, recovery);
                if (!EditorPreview && !DebugCampaign && !Progress.NeedsLocalRetry)
                    session?.Achievements?.Restore(campaign, Progress);
                ScheduleCloudRetry();
            }
        }

        private void Start()
        {
            // Bootstrap can instantiate the GameObject player after this sequence's early Awake.
            playerHealth = Object.FindFirstObjectByType<PlayerHealth>(FindObjectsInactive.Include);
            observedCompletionSequence = GauntletCompletionRegistry.Sequence;
            observedFailureSequence = GauntletFailureRegistry.Sequence;
            if (editorStartIndex >= 0)
            {
                StartCoroutine(LoadLevel(editorStartIndex));
                return;
            }
            if (!HasCampaign && loadFirstLevelOnStart && levelSceneNames is { Length: > 0 })
            {
                StartCoroutine(LoadLevel(0));
            }
            else if (HasCampaign)
            {
                FeedbackTimeController.SetMenuPreview(true);
            }
        }

        private void OnDestroy()
        {
            PlatformSession.Current?.Ranked?.Cancel();
            PlatformSession.Current?.Achievements?.End();
            if (IsDemo && Application.isPlaying) Destroy(campaign);
            transitionOverlay?.Dispose();
            if (WaitingForEndScreen) FeedbackTimeController.EndLevelClear();
            if (!transitionInProgress) return;
            LevelEntryRegistry.Clear();
            FeedbackTimeController.SetTransition(false);
        }

        private void Update()
        {
            if (PlatformSession.OverlayActive)
            {
                if (endScreenAt.HasValue) endScreenAt += Time.unscaledDeltaTime;
                return;
            }
            RetryLocalSave();
            RetryCloud();
            if (currentLevelIndex < 0 || transitionInProgress || (HasCampaign && Screen != CampaignScreen.Playing)) return;
            if (endScreenAt is double deadline)
            {
                if (Time.unscaledTimeAsDouble >= deadline)
                {
                    endScreenAt = null;
                    // Already-launched bodies can finish a scoring shot during the victory delay.
                    var settled = GauntletCompletionRegistry.Score;
                    if (HasCampaign && !clearSuperseded && settled.UsesObjectiveScoring
                        && settled.Points >= LastClearScore.Points)
                        RecordClear(settled);
                    ShowCompletion();
                }
                return;
            }

            bool encounterVictory = PlayerBridgeRegistry.TryGetBridge(out var bridge) && bridge.EncounterVictory;
            if (encounterVictory) RunFailed = false;
            if (!encounterVictory && PlayerDefeated)
                RunFailed = true;
            if (observedFailureSequence != GauntletFailureRegistry.Sequence)
            {
                observedFailureSequence = GauntletFailureRegistry.Sequence;
                protectedPointFailed = true;
                RunFailed = true;
                RunComplete = false;
            }
            if (RunFailed)
            {
                PlatformSession.Current?.Ranked?.Finish(GameRestartRegistry.Sequence, false);
                PlatformSession.Current?.Achievements?.End();
                return;
            }
            uint completionSequence = GauntletCompletionRegistry.Sequence;
            if (completionSequence == observedCompletionSequence)
            {
                return;
            }

            observedCompletionSequence = completionSequence;
            AcceptedClearSequence++;
            if (!GauntletCompletionRegistry.Score.UsesObjectiveScoring)
                PlatformSession.Current?.Ranked?.FreezeWave();
            LastClearIsBest = false;
            if (HasCampaign)
            {
                RecordClear(GauntletCompletionRegistry.Score);
            }

            float delay = gameSettings == null ? 0f : GauntletCompletionRegistry.Kind switch
            {
                GauntletCompletionKind.Objective => gameSettings.ObjectiveEndScreenDelaySeconds,
                GauntletCompletionKind.Boss => gameSettings.BossEndScreenDelaySeconds,
                _ => gameSettings.GauntletEndScreenDelaySeconds
            };
            if (delay > 0f)
            {
                endScreenAt = Time.unscaledTimeAsDouble + delay;
                // Lock in the win while the arena continues at normal speed until the clear shot.
                FeedbackTimeController.BeginLevelClear(1f, delay);
                return;
            }
            ShowCompletion();
        }

        private void RecordClear(LevelClearScore score)
        {
            LastClearScore = score;
            if (EditorPreview) return;
            clearKind = GauntletCompletionRegistry.Kind;
            string levelId = campaign.Get(currentLevelIndex).id;
            clearSaved = Progress.Complete(levelId, score, out bool newBest, out clearSuperseded);
            LastClearIsBest = clearSaved && (newBest || LastClearIsBest);
            if (clearSaved) CommitAwards();
            if (Progress.NeedsLocalRetry) ScheduleLocalRetry();
            ScheduleCloudRetry();
        }

        private void CommitAwards()
        {
            if (clearCommitted) return;
            clearCommitted = true;
            if (IsDemo || DebugCampaign || EditorPreview) return;
            var session = PlatformSession.Current;
            session?.Achievements?.CommitClear(clearKind, LastClearScore, NextUnfinished == LevelCount);
            session?.FlushEarnedAchievements();
        }

        private void ScheduleCloudRetry()
        {
            cloudAttempts = 0;
            nextCloudRetry = Time.unscaledTimeAsDouble + 15;
        }

        private void RetryCloud()
        {
            if (transitionInProgress || Screen != CampaignScreen.MainMenu || Progress?.SyncPending != true
                || Progress.NeedsLocalRetry || Progress.ResetConflict || Time.unscaledTimeAsDouble < nextCloudRetry) return;
            nextCloudRetry = Time.unscaledTimeAsDouble + 30;
            if (!Progress.CloudOnline || Progress.CloudDisabled)
            {
                cloudAttempts = 0;
                return;
            }
            if (cloudAttempts >= 3) return;
            cloudAttempts++;
            var status = Progress.Status;
            int previousNext = NextUnfinished;
            Progress.RetryCloud();
            if (!Progress.SyncPending || Progress.ResetConflict || Progress.Status != status || NextUnfinished != previousNext)
            {
                LocalSaveRevision++;
                if (!DebugCampaign && !EditorPreview) PlatformSession.Current?.Achievements?.Restore(campaign, Progress);
            }
        }

        internal void RetryResultSave()
        {
            if (!PendingResult) return;
            nextLocalSaveRetry = 0;
            RetryLocalSave();
        }

        internal void LeaveResultUnsaved()
        {
            if (!PendingResult) return;
            Progress.LeaveUnsaved(campaign.Get(currentLevelIndex).id);
            PlatformSession.Current?.Ranked?.Cancel();
            PlatformSession.Current?.Achievements?.End();
            ReturnToMenu();
        }

        private void ScheduleLocalRetry()
        {
            // Permanent errors need player action. Avoid repeatedly blocking the results UI.
            nextLocalSaveRetry = Progress.Status == CampaignSaveStatus.TemporarilyUnavailable
                ? Time.unscaledTimeAsDouble + 1d : double.PositiveInfinity;
        }

        private void RetryLocalSave()
        {
            double now = Time.unscaledTimeAsDouble;
            if (EditorPreview || transitionInProgress || Screen == CampaignScreen.Playing || Progress?.NeedsLocalRetry != true
                || now < nextLocalSaveRetry) return;

            string levelId = ShowingClear ? campaign.Get(currentLevelIndex)?.id : null;
            bool retryingResult = levelId != null && Progress.HasPendingClear(levelId);
            var previousBest = retryingResult ? Progress.GetBestClear(levelId) : default;
            var previousStatus = Progress.Status;
            bool saved = Progress.RetryPendingClears(out bool superseded);
            if (Progress.NeedsLocalRetry) ScheduleLocalRetry();
            if (!saved && Progress.NeedsLocalRetry && previousStatus == Progress.Status) return;

            LocalSaveRevision++;
            if (saved && retryingResult) CommitAwards();
            if (superseded || saved && retryingResult) PlatformSession.Current?.Achievements?.End();
            if (!DebugCampaign && (saved || superseded && !Progress.NeedsLocalRetry))
                PlatformSession.Current?.Achievements?.Restore(campaign, Progress);
            if (!retryingResult || Progress.HasPendingClear(levelId)) return;
            clearSaved = saved;
            clearSuperseded = superseded;
            FinishRankedClear();
            Screen = saved ? CompletedScreen() : CampaignScreen.LevelComplete;
            if (saved && LastClearScore.IsBetterThan(previousBest))
                LastClearIsBest = !Progress.GetBestClear(levelId).IsBetterThan(LastClearScore);
        }

        private void FinishRankedClear()
        {
            var ranked = PlatformSession.Current?.Ranked;
            if (clearSuperseded) ranked?.Cancel();
            else if (clearSaved) ranked?.Finish(GameRestartRegistry.Sequence, true, LastClearScore);
        }

        private void ShowCompletion()
        {
            if (HasCampaign)
            {
                FinishRankedClear();
                if (clearSaved || !Progress.HasPendingClears) PlatformSession.Current?.Achievements?.End();
                // Keep unsaved clears on the ordinary result so they do not imply a saved milestone.
                Screen = !EditorPreview && !clearSaved ? CampaignScreen.LevelComplete : CompletedScreen();
                float slowSeconds = gameSettings != null ? gameSettings.LevelClearSlowSeconds : 1.25f;
                FeedbackTimeController.BeginLevelClear(gameSettings != null ? gameSettings.LevelClearTimeScale : .25f, slowSeconds);
                return;
            }
            FeedbackTimeController.EndLevelClear();
            if (levelSceneNames != null && currentLevelIndex + 1 < levelSceneNames.Length)
            {
                StartCoroutine(LoadLevel(currentLevelIndex + 1));
            }
            else if (currentLevelIndex >= 0)
            {
                RunComplete = true;
            }
        }

        private CampaignScreen CompletedScreen()
        {
            if (IsDemo && currentLevelIndex == campaign.Count - 1) return CampaignScreen.DemoComplete;
            if (replay) return CampaignScreen.ReplayComplete;
            if (currentLevelIndex == campaign.Count - 1)
                return NextUnfinished == LevelCount ? CampaignScreen.CampaignComplete : CampaignScreen.LevelComplete;
            return currentLevelIndex + 1 == campaign.ChapterEnd(campaign.ChapterFor(currentLevelIndex))
                ? CampaignScreen.ChapterComplete : CampaignScreen.LevelComplete;
        }

        public void RestartCurrentLevel()
        {
            if (!transitionInProgress && CanRetryCurrentLevel)
            {
                StartCoroutine(LoadLevel(currentLevelIndex, retry: true));
            }
        }

        public void AdvanceFromLevelClear()
        {
            int nextLevel = currentLevelIndex + 1;
            if (Screen == CampaignScreen.ReplayComplete)
                SelectLevel(nextLevel);
            else if (Screen == CampaignScreen.LevelComplete && !transitionInProgress && CanSelect(nextLevel))
                StartCoroutine(LoadLevel(nextLevel));
        }

        public string GetLevelName(int levelIndex)
        {
            if (HasCampaign) return campaign.Get(levelIndex)?.title ?? string.Empty;
            if (levelIndex >= 0 && levelIndex < LevelCount && levelDisplayNames != null
                && levelIndex < levelDisplayNames.Length && !string.IsNullOrWhiteSpace(levelDisplayNames[levelIndex]))
                return levelDisplayNames[levelIndex];
            return levelIndex >= 0 && levelIndex < LevelCount
                ? levelSceneNames[levelIndex]
                : string.Empty;
        }

        /// <summary>Loads the selected authored gauntlet. Selecting the active gauntlet restarts it.</summary>
        public void SelectLevel(int levelIndex)
        {
            if (transitionInProgress || levelIndex < 0 || levelIndex >= LevelCount)
            {
                return;
            }
            if (HasCampaign && !CanSelect(levelIndex)) return;
            StartCoroutine(LoadLevel(levelIndex));
        }

        public void ContinueCampaign()
        {
            if (HasCampaign && CanSelect(NextUnfinished)) SelectLevel(NextUnfinished);
        }

        internal bool ClearCampaignProgress() =>
            HasCampaign && !CrowdRenderingUnavailable && !transitionInProgress && !EditorPreview && Progress.Reset();

        public void ReturnToMenu()
        {
            if (!HasCampaign || CrowdRenderingUnavailable || transitionInProgress) return;
            endScreenAt = null;
            FeedbackTimeController.EndLevelClear();
            Screen = CampaignScreen.MainMenu;
            ScheduleCloudRetry();
            if (!FeedbackTimeController.IsMenuPreview)
                StartCoroutine(UnloadToMenu());
        }

        private IEnumerator UnloadToMenu()
        {
            BeginTransition(-1);
            transitionOverlay.Show(alreadyBlack: false);
            yield return transitionOverlay.Fade(0f, 1f, FadeOutSeconds);
            yield return null;

            double blackoutStart = Time.realtimeSinceStartupAsDouble;
            yield return UnloadCurrentLevel(SceneOperation.Unload, "main menu", blackoutStart);
            currentLevelIndex = -1;
            FeedbackTimeController.SetMenuPreview(true);
            if (!sceneOperationTimedOut)
                yield return ReleaseUnusedAssets("main menu", blackoutStart);
            transitionOverlay.ShowLoading(false);
            if (!sceneOperationTimedOut)
                yield return transitionOverlay.Fade(1f, 0f, FadeInSeconds);
            FinishTransition();
        }

        private IEnumerator ReleaseUnusedAssets(string destination, double blackoutStart)
        {
            yield return WaitForSceneOperation(Resources.UnloadUnusedAssets(), SceneOperation.Cleanup,
                destination, blackoutStart);
            campaignSceneReplacementsSinceCleanup = 0;
        }

        private void BeginTransition(int levelIndex)
        {
            LevelLoadFailed = false;
            endScreenAt = null;
            replay = false;
            clearCommitted = clearSaved = clearSuperseded = false;
            transitionInProgress = true;
            sceneOperationTimedOut = false;
            PlatformSession.Current?.Ranked?.Cancel();
            PlatformSession.Current?.Achievements?.End();
            LoadingMenuPreview = levelIndex < 0;
            LoadingLevelIndex = levelIndex;
            Screen = LoadingMenuPreview ? CampaignScreen.MainMenu : CampaignScreen.Playing;
            RunComplete = false;
            RunFailed = false;
            protectedPointFailed = false;
            FeedbackTimeController.SetTransition(true);
            FeedbackTimeController.SetMenuPreview(false);
            FeedbackTimeController.SetPaused(false);
            LevelEntryRegistry.Clear();
            transitionOverlay ??= new LevelTransitionOverlay(gameObject.scene);
        }

        private IEnumerator LoadLevel(int levelIndex, bool retry = false)
        {
            if (CrowdRenderingUnavailable || (IsDemo && !CanSelect(levelIndex))) yield break;
            string sceneName = HasCampaign ? campaign.Get(levelIndex).scenePath : levelSceneNames[levelIndex];
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                LevelLoadFailed = true;
                Debug.LogError($"Gauntlet scene name at index {levelIndex} is empty.", this);
                yield break;
            }

            bool available = Application.CanStreamedLevelBeLoaded(sceneName);
#if UNITY_EDITOR
            string editorPath = HasCampaign ? sceneName : $"Assets/CrowdPunch/Scenes/Gauntlets/{sceneName}.unity";
            available |= File.Exists(editorPath);
#endif
            if (!available)
            {
                LevelLoadFailed = true;
                Debug.LogError($"Could not load level '{sceneName}'.", this);
                yield break;
            }

            BeginTransition(levelIndex);
            bool hasOutgoingLevel = currentLevelScene.IsValid() && currentLevelScene.isLoaded;
            transitionOverlay.Show(alreadyBlack: !hasOutgoingLevel);
            if (hasOutgoingLevel)
                yield return transitionOverlay.Fade(0f, 1f, FadeOutSeconds);
            yield return null; // Render an opaque frame before any scene can unload or appear.

            double blackoutStart = Time.realtimeSinceStartupAsDouble;
            // LOOP-005/006: an explicit retry can keep its streamed scene and baked lightmaps.
            // Still run readiness, player placement, the complete ECS reset and physics warm-up.
            bool reuseScene = retry && HasCampaign && hasOutgoingLevel && levelIndex == currentLevelIndex
                && currentLevelScene.path == sceneName && FindLevelMarker(currentLevelScene) != null;
            bool changingChapter = HasCampaign && hasOutgoingLevel
                && campaign.SourceChapterFor(currentLevelIndex) != campaign.SourceChapterFor(levelIndex);
            bool replacedCampaignScene = false;
            if (!reuseScene)
            {
                if (hasOutgoingLevel)
                {
                    yield return UnloadCurrentLevel(SceneOperation.Unload, sceneName, blackoutStart);
                    if (sceneOperationTimedOut)
                    {
                        yield return DiscardLevelAndReturn(sceneName, blackoutStart);
                        yield break;
                    }
                    if (HasCampaign)
                    {
                        campaignSceneReplacementsSinceCleanup++;
                        replacedCampaignScene = true;
                    }
                }

                AsyncOperation load;
#if UNITY_EDITOR
                load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(editorPath,
                    new LoadSceneParameters(LoadSceneMode.Additive));
#else
                load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
#endif
                if (load == null)
                {
                    yield return FailLevelEntry(sceneName, "Unity could not start loading the arena.");
                    yield break;
                }
                yield return WaitForSceneOperation(load, SceneOperation.Load, sceneName, blackoutStart);
#if UNITY_EDITOR
                currentLevelScene = SceneManager.GetSceneByPath(editorPath);
#else
                currentLevelScene = HasCampaign ? SceneManager.GetSceneByPath(sceneName)
                    : SceneManager.GetSceneByName(Path.GetFileNameWithoutExtension(sceneName));
#endif
                if (sceneOperationTimedOut)
                {
                    yield return DiscardLevelAndReturn(sceneName, blackoutStart);
                    yield break;
                }
            }
            currentLevelIndex = levelIndex;

            GauntletLevel level = FindLevelMarker(currentLevelScene);
            if (level == null)
            {
                yield return FailLevelEntry(sceneName, "The scene is missing or has no level marker.");
                yield break;
            }

            // CP-LS-02 (LOOP-005/006/007): keep the incoming scene's scenery referenced
            // and reclaim old assets under black. Menu loops may never cross a chapter boundary.
            if (replacedCampaignScene && (changingChapter
                || campaignSceneReplacementsSinceCleanup >= CampaignSceneReplacementsBeforeCleanup))
            {
                yield return ReleaseUnusedAssets(sceneName, blackoutStart);
                if (sceneOperationTimedOut)
                {
                    yield return DiscardLevelAndReturn(sceneName, blackoutStart);
                    yield break;
                }
            }

            double readinessStart = Time.realtimeSinceStartupAsDouble;
            double readinessDeadline = readinessStart + EntryReadinessTimeout;
            double? resetSeconds = null, physicsSeconds = null;
            string lastAcknowledged = "none";
            LevelEntryRegistry.RequiredSubScenes = GetRequiredSubScenes(currentLevelScene);
            yield return WaitBehindBlackout(() => LevelEntryRegistry.SceneReady, blackoutStart,
                readinessStart + SubSceneReadinessTimeout);
            double streamingSeconds = Time.realtimeSinceStartupAsDouble - readinessStart;
            if (!LevelEntryRegistry.SceneReady)
            {
                yield return FailLevelEntry(sceneName, "The encounter data did not finish loading.", ReadinessTiming());
                yield break;
            }
            lastAcknowledged = "SubScenes";

            if (!PlacePlayer(level.PlayerEntryPoint, LevelEntryRegistry.ArenaCenter))
            {
                yield return FailLevelEntry(sceneName, "The player could not be placed.", ReadinessTiming());
                yield break;
            }

            // Streaming, reset and physics each get a bounded wait, even on a slow first load.
            double resetStart = Time.realtimeSinceStartupAsDouble;
            GameRestartRegistry.RequestRestart();
            uint restart = GameRestartRegistry.Sequence;
            yield return WaitBehindBlackout(() => GameRestartRegistry.CompletedSequence == restart, blackoutStart,
                System.Math.Min(resetStart + EncounterResetTimeout, readinessDeadline));
            resetSeconds = Time.realtimeSinceStartupAsDouble - resetStart;
            if (GameRestartRegistry.CompletedSequence != restart)
            {
                yield return FailLevelEntry(sceneName, "The encounter reset did not finish.", ReadinessTiming());
                yield break;
            }
            lastAcknowledged = "encounter reset";

            double physicsStart = Time.realtimeSinceStartupAsDouble;
            LevelEntryRegistry.WaitingForPhysics = true;
            FeedbackTimeController.SetTransitionPhysicsWarmup(true);
            yield return WaitBehindBlackout(() => !LevelEntryRegistry.WaitingForPhysics, blackoutStart,
                System.Math.Min(physicsStart + PhysicsWarmupTimeout, readinessDeadline));
            physicsSeconds = Time.realtimeSinceStartupAsDouble - physicsStart;
            if (LevelEntryRegistry.WaitingForPhysics)
            {
                yield return FailLevelEntry(sceneName, "The collision world did not finish initializing.", ReadinessTiming());
                yield break;
            }
            lastAcknowledged = "physics warm-up";
            if (Time.realtimeSinceStartupAsDouble - readinessStart >= SubSceneReadinessTimeout)
                Debug.Log($"Finished slow level entry for '{sceneName}'. {ReadinessTiming()}", this);

            FeedbackTimeController.SetTransitionPhysicsWarmup(false);
            transitionOverlay.ShowLoading(false);
            while (PlatformSession.OverlayActive) yield return null;
            // Keep the normal warm-up and reveal behavior for the now-ready scene.
            FeedbackTimeController.SetTransitionPhysicsWarmup(true);
            IsRevealingLevel = true;
            yield return transitionOverlay.Fade(1f, 0f, FadeInSeconds);
            if (PlatformSession.OverlayActive) FeedbackTimeController.SetTransitionPhysicsWarmup(false);
            while (PlatformSession.OverlayActive) yield return null;
            // LOOP-006: capture progress on entry so the first clear stays a first clear.
            replay = HasCampaign && Progress.IsComplete(campaign.Get(levelIndex).id);
            LevelEntrySequence++;
            if (HasCampaign && !IsDemo && !EditorPreview && !DebugCampaign)
            {
                PlatformSession.Current?.Achievements?.Begin(campaign.Get(levelIndex).id, playerHealth);
                if (!UsesGuestCampaign)
                    PlatformSession.Current?.Ranked?.Begin(campaign.Get(levelIndex).id, restart, playerHealth);
            }
            observedCompletionSequence = GauntletCompletionRegistry.Sequence;
            observedFailureSequence = GauntletFailureRegistry.Sequence;
            FinishTransition();

            string ReadinessTiming() =>
                $"SubScenes {streamingSeconds:F2}s, reset {FormatStageTime(resetSeconds)}, " +
                $"physics warm-up {FormatStageTime(physicsSeconds)}. Last acknowledgement: {lastAcknowledged}.";
        }

        private static string FormatStageTime(double? seconds) =>
            seconds is double elapsed ? $"{elapsed:F2}s" : "not started";

        private IEnumerator UnloadCurrentLevel(SceneOperation stage, string sceneName, double blackoutStart)
        {
            if (currentLevelScene.IsValid() && currentLevelScene.isLoaded)
            {
                PrepareForLevelUnload();
                AsyncOperation unload = SceneManager.UnloadSceneAsync(currentLevelScene);
                yield return WaitForSceneOperation(unload, stage, sceneName, blackoutStart, currentLevelScene);
            }
            currentLevelScene = default;
        }

        private IEnumerator WaitForSceneOperation(AsyncOperation operation, SceneOperation stage,
            string sceneName, double blackoutStart, Scene unloading = default)
        {
            double started = Time.realtimeSinceStartupAsDouble;
#if UNITY_EDITOR
            double timeout = SceneOperationTimeoutForTest;
#else
            double timeout = SceneOperationTimeout;
#endif
            bool Ready()
            {
#if UNITY_EDITOR
                if (operation != null && SceneOperationReadyForTest != null
                    && !SceneOperationReadyForTest(stage, operation)) return false;
#endif
                return (operation == null || operation.isDone) && (!unloading.IsValid() || !unloading.isLoaded);
            }

            yield return WaitBehindBlackout(Ready, blackoutStart, started + timeout);
            if (Ready()) yield break;

            sceneOperationTimedOut = true;
            string stageName = stage switch
            {
                SceneOperation.Unload => "unloading the previous arena",
                SceneOperation.Load => "loading the arena",
                SceneOperation.Cleanup => "releasing unused assets",
                _ => "unloading the incomplete arena"
            };
            string reason = $"Unity took too long while {stageName}.";
            ReportLevelEntryFailure(sceneName, reason, $"Operation elapsed: {Time.realtimeSinceStartupAsDouble - started:F2}s.");
            transitionOverlay.ShowRecovery();

            // Unity still owns the operation. Keep entry serialized and allow Exit while it drains.
            while (!Ready())
            {
                transitionOverlay.RefreshRecoveryInput();
                yield return null;
            }
        }

        private IEnumerator WaitBehindBlackout(System.Func<bool> ready, double started, double deadline)
        {
            while (!ready() && Time.realtimeSinceStartupAsDouble < deadline)
            {
                transitionOverlay.ShowLoading(Time.realtimeSinceStartupAsDouble - started >= LoadingLabelDelay);
                transitionOverlay.RefreshRecoveryInput();
                yield return null;
            }
        }

        private IEnumerator FailLevelEntry(string sceneName, string reason, string timing = null)
        {
            ReportLevelEntryFailure(sceneName, reason, timing);
            yield return DiscardLevelAndReturn(sceneName, Time.realtimeSinceStartupAsDouble);
        }

        private void ReportLevelEntryFailure(string sceneName, string reason, string timing)
        {
            LevelLoadFailed = true;
            Debug.LogError($"Could not enter level '{sceneName}'. {reason} {timing}", this);
        }

        private IEnumerator DiscardLevelAndReturn(string sceneName, double blackoutStart)
        {
            FeedbackTimeController.SetTransitionPhysicsWarmup(false);
            LevelEntryRegistry.Clear();
            yield return UnloadCurrentLevel(SceneOperation.Discard, sceneName, blackoutStart);
            if (HasCampaign)
            {
                currentLevelIndex = -1;
                Screen = CampaignScreen.MainMenu;
                FeedbackTimeController.SetMenuPreview(true);
            }
            else
            {
                RunFailed = true;
                FeedbackTimeController.SetPaused(true);
            }
            FinishTransition();
        }

        private static void PrepareForLevelUnload()
        {
            if (PlayerBridgeRegistry.TryGetBridge(out var bridge))
            {
                bridge.ClearMovement();
                bridge.ClearPunch();
            }

            // Hybrid movement can run before the first fixed physics tick after unloading.
            World.DefaultGameObjectInjectionWorld?.GetExistingSystemManaged<GamePrePhysicsGroup>()
                ?.RequestPhysicsRebuild();
        }

        private void FinishTransition()
        {
            LevelEntryRegistry.Clear();
            transitionOverlay.Hide();
            FeedbackTimeController.SetTransition(false);
            LoadingMenuPreview = false;
            LoadingLevelIndex = -1;
            IsRevealingLevel = false;
            transitionInProgress = false;
        }

        private static Hash128[] GetRequiredSubScenes(Scene scene)
        {
            var required = new List<Hash128>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (var subScene in root.GetComponentsInChildren<SubScene>())
                    if (subScene.isActiveAndEnabled && subScene.AutoLoadScene)
                        required.Add(subScene.SceneGUID);
            }
            return required.ToArray();
        }

        private static GauntletLevel FindLevelMarker(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                GauntletLevel marker = root.GetComponentInChildren<GauntletLevel>(true);
                if (marker != null)
                {
                    return marker;
                }
            }

            return null;
        }

        private static bool PlacePlayer(Transform entryPoint, Vector3? arenaCenter)
        {
            PlayerEcsBridge bridge = Object.FindFirstObjectByType<PlayerEcsBridge>(FindObjectsInactive.Include);
            if (bridge == null || !bridge.TryGetComponent(out PlayerController controller)
                || controller.MovementSettings == null)
                return false;

            if (!bridge.gameObject.activeSelf)
            {
                bridge.gameObject.SetActive(true);
            }

            Vector3 forward = EntryForward(entryPoint, arenaCenter);
            controller.SetLevelEntryPoint(entryPoint.position, Quaternion.LookRotation(forward));
            bridge.GetComponent<PlayerHealth>()?.ResetHealth();
            bridge.GetComponent<PlayerPunch>()?.ResetPunchState();
            bridge.GetComponent<PlayerHitAnimation>()?.CancelReaction();
            bridge.GetComponentInChildren<PlayerMovementAnimation>()?.ResetLocomotion();
            bridge.GetComponentInChildren<PlayerTurnAnimation>()?.ResetTurnTracking();
            bridge.GetComponentInChildren<PlayerPunchAnimation>()?.EvaluateEntryPose();

            UnityEngine.Camera.main?.GetComponent<CameraFollow>()?.SnapToLevelEntry(forward);
            return true;
        }

        private static Vector3 EntryForward(Transform entryPoint, Vector3? arenaCenter)
        {
            Vector3 inward = Vector3.ProjectOnPlane(arenaCenter.GetValueOrDefault(entryPoint.position)
                - entryPoint.position, Vector3.up);
            if (inward.sqrMagnitude > .0001f) return inward.normalized;
            Vector3 authored = Vector3.ProjectOnPlane(entryPoint.forward, Vector3.up);
            return authored.sqrMagnitude > .0001f ? authored.normalized : Vector3.forward;
        }
    }
}
