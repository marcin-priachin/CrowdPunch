using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>Campaign menu routing and pause ownership (LOOP-005/006/007).</summary>
    public sealed class CampaignMenu : MonoBehaviour
    {
        private enum Page { Main, Browser, Pause, Settings, Milestone, Failure, LevelClear, Conflict, Credits, Rankings }
        private enum Launcher { None, LevelSelect, ReplayCampaign, Settings, Credits, Rankings }
        internal const string GraphicsError = "Cannot display the crowd. Update your graphics driver or switch to a GPU that supports compute shaders, then restart.";

        private GauntletSequence sequence;
        private PauseMenu pauseMenu;
        private GameObject root;
        private Image shade;
        private CanvasGroup controls, healthHud;
        private Transform panel;
        private Button first;
        private ArenaBrowser browser;
        private LeaderboardPanel rankings;
        private BoardView? preferredView;
        private int rankingOrigin;
        private Text rankSummary;
        private int rankBoard;
        private double updateRankAt;
        private RingsideMenuLayout ringside;
        private RingsideSettings settings;
        private RingsideCredits credits;
        private SettingsBindings settingsBindings;
        private Page page;
        private (Page page, Launcher action) origin;
        private CampaignScreen observedScreen;
        private bool observedLevelLoadFailed;
        private uint observedLocalSaveRevision;
        private bool observedFailure;
        private InputDevice lastPromptDevice;
        private Gamepad activeGameplayGamepad;
        private InputAction moveAction, lookAction, gyroLookAction, punchAction, dashAction, pauseAction;
        private uint entry;
        private InputAction previousChapter, nextChapter, jump, back;
        private AudioSource menuAudio;
        private AudioSource sampleAudio;
        private GameplaySfxPlayback samples;
        private GameObject lastSelection;
        public bool IsOpen => root != null && root.activeSelf;
        internal bool IsBrowsingLevels => IsOpen && page == Page.Browser;
        internal bool CanPauseAutomatically => isActiveAndEnabled && sequence != null && !IsOpen
            && sequence.Screen == CampaignScreen.Playing && !sequence.TransitionInProgress
            && !sequence.WaitingForEndScreen && !sequence.RunFailed && !sequence.PlayerDefeated;

        internal void Configure(GauntletSequence value, PauseMenu owner)
        {
            sequence = value;
            pauseMenu = owner;
            var playerHealth = GetComponentInChildren<PlayerHealthBar>();
            playerHealth?.StyleRingside();
            healthHud = GetHudGroup(playerHealth);
            var restart = GetComponentInChildren<RestartGameButton>();
            if (restart != null) restart.gameObject.SetActive(false);

            root = PauseMenu.CreateUiObject("Campaign Menu", transform);
            CelComicUi.Stretch((RectTransform)root.transform);
            shade = root.AddComponent<Image>();
            controls = root.AddComponent<CanvasGroup>();
            menuAudio = gameObject.AddComponent<AudioSource>();
            menuAudio.playOnAwake = false;
            menuAudio.ignoreListenerPause = true;
            menuAudio.volume = .28f;
            sampleAudio = gameObject.AddComponent<AudioSource>();
            sampleAudio.playOnAwake = false;
            sampleAudio.ignoreListenerPause = true;

            previousChapter = MenuAction("Previous Chapter", "<Keyboard>/pageUp", "<SteamActionPad>/previousChapter");
            nextChapter = MenuAction("Next Chapter", "<Keyboard>/pageDown", "<SteamActionPad>/nextChapter");
            jump = MenuAction("Jump Chapter", "<Keyboard>/y", "<Gamepad>/buttonNorth", "<SteamActionPad>/focusChapters");
            back = MenuAction("Menu Back", "<Gamepad>/buttonEast", "<Keyboard>/escape", "<SteamActionPad>/menuBack");
            lastPromptDevice = Gamepad.current;
            InputSystem.onActionChange += TrackInputDevice;
            InputSystem.onDeviceChange += TrackDeviceAvailability;

            observedScreen = sequence.Screen;
            Show(Page.Main);
        }

        internal void ConfigureInput(PlayerMovementSettings movement, InputAction punch, InputAction pause)
        {
            moveAction = movement?.FindMoveAction();
            lookAction = movement?.FindLookAction();
            gyroLookAction = lookAction?.actionMap?.FindAction("GyroLook");
            punchAction = punch;
            dashAction = movement?.FindDashAction();
            pauseAction = pause;
            settingsBindings = new SettingsBindings(moveAction, lookAction, punchAction, dashAction, pause);
        }

        internal void Tick(InputAction pause, bool pauseForFocus)
        {
            if (PlatformSession.BlocksInput)
            {
                settings?.CancelBindingCapture();
                // Pause on the overlay's closing update without accepting that update's input.
                if (!PlatformSession.OverlayActive && pauseForFocus && CanPauseAutomatically)
                    OpenPause();
                return;
            }
            if (sequence.TransitionInProgress && !sequence.LoadingMenuPreview)
            {
                // LOOP-007: the pad that confirmed entry owns the run, including through loading.
                Close();
                return;
            }
            if (entry != sequence.LevelEntrySequence)
            {
                entry = sequence.LevelEntrySequence;
                // Completion can arrive on the first update after the level transition.
                observedScreen = CampaignScreen.Playing;
                observedFailure = false;
                Close();
            }
            if (sequence.WaitingForEndScreen)
            {
                Close();
                return;
            }
            bool saveRecovered = observedLocalSaveRevision != sequence.LocalSaveRevision;
            observedLocalSaveRevision = sequence.LocalSaveRevision;
            if (observedScreen != sequence.Screen)
            {
                observedScreen = sequence.Screen;
                if (observedScreen == CampaignScreen.Playing) Close();
                else if (observedScreen == CampaignScreen.MainMenu) Show(Page.Main);
                else if (observedScreen is CampaignScreen.LevelComplete or CampaignScreen.ReplayComplete)
                    Show(Page.LevelClear);
                else Show(Page.Milestone);
            }
            else if (sequence.Screen == CampaignScreen.MainMenu && !sequence.TransitionInProgress
                && (!IsOpen || observedLevelLoadFailed != sequence.LevelLoadFailed || saveRecovered && page == Page.Main))
            {
                Show(Page.Main);
            }
            else if (saveRecovered) RefreshLevelAccess();
            if (!sequence.TransitionInProgress) observedLevelLoadFailed = sequence.LevelLoadFailed;
            if (sequence.RunFailed && !observedFailure)
            {
                observedFailure = true;
                Show(Page.Failure);
            }
            if (pauseForFocus && CanPauseAutomatically)
            {
                OpenPause();
                return;
            }
            if (CanPauseAutomatically)
            {
                // The input actions can stay idle below Unity's dead zone even while the
                // player's lower custom threshold is producing movement or rotation.
                if (Gamepad.all.Count > 0 && activeGameplayGamepad == null)
                {
                    activeGameplayGamepad = StickOwner(moveAction) ?? StickOwner(lookAction);
                }
                // Check after input events settle so a reconnect or replacement can take over.
                if (activeGameplayGamepad is { added: false })
                {
                    activeGameplayGamepad = null;
                    OpenPause();
                    return;
                }
            }
            if (IsOpen)
            {
                root.transform.SetAsLastSibling();
                controls.interactable = !sequence.LoadingMenuPreview;
                browser?.Fit();
                ringside?.Fit();
                rankings?.Tick();
                if (rankSummary != null && Time.unscaledTimeAsDouble >= updateRankAt)
                {
                    updateRankAt = Time.unscaledTimeAsDouble + .25;
                    var service = PlatformSession.Current?.Leaderboards;
                    rankSummary.text = LeaderboardPanel.ResultText(service, rankBoard);
                }
                if (!controls.interactable) return;
                if (browser != null || settings != null || credits != null)
                {
                    var glyphs = ControllerGlyphs.ForDevice(lastPromptDevice);
                    browser?.SetPrompts(glyphs);
                    settings?.Tick(glyphs);
                    credits?.Tick(glyphs, previousChapter.WasPressedThisFrame(), nextChapter.WasPressedThisFrame());
                }
                var selection = EventSystem.current?.currentSelectedGameObject;
                if (selection != lastSelection && selection != null)
                    PlaySound(CelComicUi.Theme?.MoveSound);
                lastSelection = selection;
                if (page == Page.Browser && !sequence.IsDemo)
                {
                    if (previousChapter.WasPressedThisFrame()) browser.StepChapter(-1);
                    else if (nextChapter.WasPressedThisFrame()) browser.StepChapter(1);
                    else if (jump.WasPressedThisFrame()) browser.FocusChapters();
                }
                if (back.WasPressedThisFrame() || page != Page.Settings && pause?.WasPressedThisFrame() == true) GoBack();
            }
            else if (sequence.Screen == CampaignScreen.Playing && pause?.WasPressedThisFrame() == true)
            {
                OpenPause();
            }
        }

        private void Show(Page nextPage, int encounter = 0, Launcher focus = Launcher.None)
        {
            settings?.Dispose();
            settings = null;
            sampleAudio.Stop();
            page = nextPage;
            root.SetActive(true);
            FeedbackTimeController.SetPaused(sequence.CrowdRenderingUnavailable || sequence.Screen != CampaignScreen.MainMenu);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            SetHudVisible(false);
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
                Destroy(panel.gameObject);
            }
            credits = null;
            browser = null;
            if (rankings != null) preferredView = rankings.Preference;
            rankings = null;
            rankSummary = null;
            ringside = null;
            first = null;

            shade.color = page is Page.Browser or Page.Rankings ? RingsideUi.Ink : Color.clear;
            if (page == Page.Rankings)
            {
                var viewport = (RectTransform)PauseMenu.CreateUiObject("Leaderboards", root.transform).transform;
                panel = viewport;
                CelComicUi.Stretch(viewport);
                rankings = new LeaderboardPanel(viewport, sequence, rankingOrigin, GoBack, ConfirmSound, preferredView);
                first = rankings.First;
            }
            else if (page == Page.Browser)
            {
                var viewport = (RectTransform)PauseMenu.CreateUiObject("Level Select", root.transform).transform;
                panel = viewport;
                CelComicUi.Stretch(viewport);
                browser = new ArenaBrowser(viewport, sequence, encounter, GoBack, ConfirmSound,
                    sequence.IsDemo ? null : () => OpenRankings(browser.SelectedIndex));
                browser.SetPrompts(ControllerGlyphs.ForDevice(lastPromptDevice));
                first = browser.First;
            }
            else if (page == Page.Credits)
            {
                var viewport = (RectTransform)PauseMenu.CreateUiObject("Ringside Credits", root.transform).transform;
                panel = viewport;
                CelComicUi.Stretch(viewport);
                credits = new RingsideCredits(viewport, ControllerGlyphs.ForDevice(lastPromptDevice),
                    Resources.Load<CreditsSettings>("CreditsSettings"), () => Show(Page.Main, focus: Launcher.Credits), ConfirmSound);
                first = credits.First;
            }
            else if (page == Page.Settings)
            {
                var viewport = (RectTransform)PauseMenu.CreateUiObject("Ringside Settings", root.transform).transform;
                panel = viewport;
                CelComicUi.Stretch(viewport);
                settings = new RingsideSettings(viewport, settingsBindings, ControllerGlyphs.ForDevice(lastPromptDevice),
                    ReturnFromSettings, PreviewAudio, sequence.EditorPreview || sequence.IsDemo ? null : ClearSaveData);
                first = settings.First;
            }
            else
            {
                var viewport = (RectTransform)PauseMenu.CreateUiObject("Ringside", root.transform).transform;
                panel = viewport;
                CelComicUi.Stretch(viewport);
                ringside = new RingsideMenuLayout(viewport, page == Page.Main, levelClear: page == Page.LevelClear, demo: sequence.IsDemo);
                BuildPage(focus);
            }

            Canvas.ForceUpdateCanvases();
            browser?.Fit();
            ringside?.Fit();
            EventSystem.current?.SetSelectedGameObject(first == null ? null : first.gameObject);
            lastSelection = EventSystem.current?.currentSelectedGameObject;
        }

        private void BuildPage(Launcher focus)
        {
            // Resolve the launcher against the new rail. Button() supplies the first enabled fallback.
            void AddLauncher(Launcher key, string label, UnityAction activate, bool primary = false)
            {
                var button = Button(label, activate, primary: primary);
                if (focus == key && button.interactable) first = button;
            }

            var source = page;
            void LevelSelect(bool primary = false) =>
                AddLauncher(Launcher.LevelSelect, "Level Select", () => OpenBrowser(source), primary);
            void Settings() => AddLauncher(Launcher.Settings, "Settings", () => OpenSettings(source));

            switch (page)
            {
                case Page.Main:
                    if (sequence.CrowdRenderingUnavailable)
                    {
                        Description(GraphicsError, 100);
                        Button("Exit Game", PauseMenu.ExitGame, primary: true);
                        break;
                    }
                    ShowCampaignStatus();
                    if (sequence.IsDemo)
                    {
                        Description("Demo progress resets when you exit.", 42);
                        if (sequence.NextUnfinished == sequence.LevelCount)
                            AddLauncher(Launcher.ReplayCampaign, "Replay Levels",
                                () => OpenBrowser(Page.Main, launcher: Launcher.ReplayCampaign), primary: true);
                        else
                            Button(sequence.Progress.HasCompletedLevels ? "Continue" : "Play Demo",
                                sequence.ContinueCampaign, primary: true);
                        LevelSelect();
                        Button("Wishlist on Steam", PlatformSession.Wishlist);
                        Settings();
                        AddLauncher(Launcher.Credits, "Credits", () => Show(Page.Credits));
                        Button("Exit Game", PauseMenu.ExitGame);
                        break;
                    }
                    if (sequence.DebugCampaign) Description("Debug campaign. Saves are separate and Steam awards are off.", 62);
                    if (sequence.SeparateProfile)
                        Description("Campaign owner unavailable. Using a separate account save. Restart to retry.", 78);
                    if (sequence.Progress.SeparateSaveUnresolved)
                        Description("A separate account save could not be recovered. Restart to retry.", 78);
                    if (sequence.Progress.LocalResetConflict)
                        Description("Local campaign resets differ. The original files are protected.", 68);
                    if (sequence.Progress.ResetConflict && !sequence.Progress.FutureCloudReset)
                        Button("Review Save Conflict", () => Show(Page.Conflict));
                    if (sequence.EditorPreview) Description("EDITOR PREVIEW  /  SAVE ISOLATED", 32);
                    if (sequence.UsesGuestCampaign)
                        Description("Offline guest campaign. Sign in to Steam and restart to open your Steam campaign.", 64);
                    int nextLevel = sequence.NextUnfinished;
                    bool finished = nextLevel >= sequence.LevelCount;
                    bool available = sequence.CanSelect(nextLevel);
                    string startLabel = sequence.Progress.HasCompletedLevels ? "Continue" : "New Campaign";
                    if (finished)
                        AddLauncher(Launcher.ReplayCampaign, "Replay Campaign",
                            () => OpenBrowser(Page.Main, launcher: Launcher.ReplayCampaign), primary: true);
                    else
                        Button(available ? startLabel : "Next Chapter Not Yet Available",
                            sequence.ContinueCampaign, available, primary: true);
                    LevelSelect();
                    AddLauncher(Launcher.Rankings, "Leaderboards", () => OpenRankings(-1));
                    Settings();
                    AddLauncher(Launcher.Credits, "Credits", () => Show(Page.Credits));
                    Button("Exit Game", PauseMenu.ExitGame);
                    break;
                case Page.Conflict:
                    ringside.Heading("SAVE CONFLICT");
                    Description("These campaigns were reset separately. Choose which one replaces both copies, or cancel to keep playing locally.", 105);
                    Description(GameText.Format("Levels cleared on this device  {0}", sequence.Progress.LocalClears), 48);
                    Description(GameText.Format("Levels cleared on Steam  {0}", sequence.Progress.CloudClears), 48);
                    Button("Cancel", () => Show(Page.Main), primary: true);
                    Button("Keep Device Save", () => ResolveConflict(false));
                    Button("Keep Steam Save", () => ResolveConflict(true));
                    break;
                case Page.Pause:
                    ringside.Heading("PAUSED", LevelTag());
                    ShowCampaignStatus();
                    Button("Resume", Resume, primary: true);
                    Button("Retry Level", sequence.RestartCurrentLevel);
                    LevelSelect();
                    Settings();
                    Button("Main Menu", ReturnToMain);
                    Button("Exit Game", PauseMenu.ExitGame);
                    break;
                case Page.LevelClear:
                    ringside.Heading(sequence.PendingResult ? "SAVE PENDING" : "LEVEL CLEAR!", LevelTag(), result: !sequence.PendingResult);
                    ShowCampaignStatus();
                    ShowClearScore(92);
                    if (sequence.PendingResult)
                    {
                        Description(sequence.PendingScoreOnly
                            ? "Level completion is saved. Leaving will discard the pending score."
                            : "Leaving will discard this clear.", 62);
                        Button("Retry Save", sequence.RetryResultSave, primary: true);
                        Button("Leave Unsaved", sequence.LeaveResultUnsaved);
                        break;
                    }
                    Button("Next Level", () =>
                    {
                        sequence.AdvanceFromLevelClear();
                        if (!sequence.TransitionInProgress && sequence.LevelLoadFailed)
                            Show(Page.LevelClear);
                    }, sequence.CanSelect(sequence.CurrentLevelIndex + 1), primary: true);
                    Button("Retry", sequence.RestartCurrentLevel, sequence.CanRetryCurrentLevel);
                    LevelSelect();
                    Button("Main Menu", ReturnToMain);
                    break;
                case Page.Milestone:
                    if (sequence.Screen == CampaignScreen.DemoComplete)
                    {
                        ringside.Heading("DEMO COMPLETE", LevelTag(), result: true);
                        ShowClearScore(65);
                        Button("Wishlist on Steam", PlatformSession.Wishlist, primary: true);
                        AddLauncher(Launcher.ReplayCampaign, "Replay Levels",
                            () => OpenBrowser(Page.Milestone, Launcher.ReplayCampaign));
                        Button("Main Menu", ReturnToMain);
                        break;
                    }
                    bool campaignComplete = sequence.Screen == CampaignScreen.CampaignComplete;
                    int chapter = sequence.Campaign.ChapterFor(sequence.CurrentLevelIndex);
                    ringside.Heading(campaignComplete ? "CAMPAIGN COMPLETE" : GameText.Format("CHAPTER {0:00} COMPLETE", chapter + 1),
                        LevelTag(includeChapter: campaignComplete), result: true);
                    ShowCampaignStatus();
                    ShowClearScore(65);
                    bool nextAvailable = sequence.CanSelect(sequence.CurrentLevelIndex + 1);
                    if (campaignComplete)
                    {
                        Description(GameText.Format("{0} / {1} levels cleared", sequence.NextUnfinished, sequence.LevelCount), 45);
                    }
                    else
                    {
                        if (nextAvailable && sequence.CurrentLevelIndex + 1 == sequence.Campaign.ChapterEnd(chapter))
                            Description(GameText.Format("Chapter {0:00} unlocked.", chapter + 2), 45);
                        Button(nextAvailable ? "Continue" : "Next Chapter Not Yet Available",
                            () => sequence.SelectLevel(sequence.CurrentLevelIndex + 1), nextAvailable, primary: true);
                    }
                    LevelSelect(primary: campaignComplete);
                    Button("Main Menu", ReturnToMain);
                    break;
                case Page.Failure:
                    ringside.Heading("LEVEL FAILED", LevelTag(), result: true);
                    ShowCampaignStatus(sequence.IsDemo ? null : "Previously saved progress is kept.");
                    ShowRank(true);
                    Button("Retry Level", sequence.RestartCurrentLevel, primary: true);
                    LevelSelect();
                    Button("Main Menu", ReturnToMain);
                    break;
            }
        }

        internal void RefreshLevelAccess()
        {
            if (!IsOpen) return;
            if (page == Page.Browser) Show(page, browser.SelectedIndex);
            else if (page == Page.LevelClear || page == Page.Milestone) Show(page);
        }

        private void OpenBrowser(Page source, Launcher launcher = Launcher.LevelSelect)
        {
            origin = (source, launcher);
            int preferred = launcher == Launcher.ReplayCampaign ? 0
                : source == Page.Main ? sequence.NextUnfinished : sequence.CurrentLevelIndex;
            Show(Page.Browser, Mathf.Clamp(preferred, 0, sequence.LevelCount - 1));
        }

        private void OpenRankings(int level)
        {
            rankingOrigin = level;
            Show(Page.Rankings);
        }

        private void GoBack()
        {
            switch (page)
            {
                case Page.Conflict: Show(Page.Main); break;
                case Page.Pause: Resume(); break;
                case Page.Settings: settings.Back(); break;
                case Page.Credits: credits.Back(); break;
                case Page.Rankings:
                    if (rankingOrigin < 0) Show(Page.Main, focus: Launcher.Rankings);
                    else Show(Page.Browser, rankingOrigin);
                    break;
                case Page.Browser: Show(origin.page, focus: origin.action); break;
            }
        }

        private void ResolveConflict(bool useCloud)
        {
            if (sequence.Progress.ResolveResetConflict(useCloud))
                PlatformSession.Current?.Achievements?.Restore(sequence.Campaign, sequence.Progress);
            Show(Page.Main);
        }

        private void OpenSettings(Page source)
        {
            origin = (source, Launcher.Settings);
            Show(Page.Settings);
        }

        private void ReturnFromSettings()
        {
            Show(origin.page, focus: origin.action);
        }

        private bool ClearSaveData()
        {
            if (!sequence.ClearCampaignProgress()) return false;
            ReturnToMain();
            return true;
        }

        private void ReturnToMain()
        {
            sequence.ReturnToMenu();
            observedScreen = sequence.Screen;
            Show(Page.Main);
        }

        private void ShowCampaignStatus(string normal = null)
        {
            string warning = sequence.LevelLoadFailed ? "The level could not be loaded." : sequence.Progress.Status switch
            {
                CampaignSaveStatus.TemporarilyUnavailable => "The campaign save is temporarily unavailable. Saving will retry.",
                CampaignSaveStatus.ClockMismatch => "Campaign reset time is in the future. Check the device clock.",
                CampaignSaveStatus.Unsupported => "This campaign save uses an unsupported version. Saving is paused.",
                CampaignSaveStatus.LocalClearSuperseded => "A newer local campaign reset was recovered. This clear was not saved.",
                CampaignSaveStatus.Unreadable => "Could not read the campaign save.",
                CampaignSaveStatus.RecoveredBackup => "Campaign progress recovered from a backup.",
                CampaignSaveStatus.WriteFailed => "Progress could not be saved on this device.",
                CampaignSaveStatus.ResetSavedInBackup => "Campaign reset saved in the backup.",
                CampaignSaveStatus.ClearSuperseded => "Steam Cloud reset this campaign. This clear was not saved.",
                _ => null
            };
            string text = warning ?? CloudNotice(sequence.Progress) ?? normal;
            if (text == null) return;
            const float height = 52;
            var label = RingsideUi.Label(ringside.Content, text, 26, height, warning == null ? RingsideUi.Sky : RingsideUi.Gold);
            label.name = "Campaign status";
            RingsideUi.LetLabelGrow(label, height);
        }

        internal static string CloudNotice(CampaignProgress progress)
        {
            if (progress.FutureCloudReset) return "Steam reset time is in the future. Check the clock before syncing.";
            if (progress.ResetConflict) return "Steam Cloud conflict. Sync paused until you choose a save.";
            if (!progress.SyncPending) return null;
            return progress.CloudDisabled ? "Steam Cloud disabled. Saving locally." : "Steam Cloud sync pending. Using the local save.";
        }

        private string LevelTag(bool includeChapter = true) =>
            GameText.CampaignLevelTag(sequence.Campaign, sequence.CurrentLevelIndex, includeChapter);

        private void Description(string text, float height) =>
            RingsideUi.LetLabelGrow(RingsideUi.Label(ringside.Content, text, 26, height, RingsideUi.Sky), height);

        private void ShowClearScore(int size)
        {
            if (!sequence.LastClearScore.IsScored) return;
            RingsideUi.ScoreColumns(ringside.Content, sequence.LastClearScore, size);
            if (sequence.LastClearIsBest)
                RingsideUi.LetLabelGrow(RingsideUi.Label(ringside.Content, "NEW BEST", 24, 36, RingsideUi.Gold), 36);
            if (!sequence.PendingResult) ShowRank(false);
        }

        private void ShowRank(bool lost)
        {
            if (sequence.IsDemo) return;
            var session = PlatformSession.Current;
            if (session?.Ranked == null || sequence.EditorPreview || sequence.DebugCampaign || sequence.UsesGuestCampaign) return;
            if (session.Ranked.NewPunch)
                Description(GameText.Get("Biggest Punch") + "   " + session.Ranked.Maximum, 40);
            if (lost && !session.Ranked.NewPunch) return;
            if (session.Ranked.OutsideRange) { Description(GameText.Get("Outside ranked range"), 40); return; }
            rankBoard = lost ? LeaderboardCatalog.Biggest
                : LeaderboardCatalog.Number(sequence.Campaign.Get(sequence.CurrentLevelIndex).id);
            if (rankBoard < 0) return;
            updateRankAt = 0;
            rankSummary = RingsideUi.Label(ringside.Content, "", 25, 38, RingsideUi.ScoreCyan);
            rankSummary.resizeTextForBestFit = true;
            rankSummary.resizeTextMinSize = 15;
            rankSummary.resizeTextMaxSize = 25;
        }

        private Button Button(string text, UnityAction action, bool enabled = true, bool primary = false)
        {
            var button = RingsideUi.Action(ringside.Content, text, () =>
            {
                ConfirmSound();
                action();
            }, enabled, primary, size: 51);
            RingsideUi.FitAction(button, ringside.Content.rect.width
                - ringside.Content.GetComponent<VerticalLayoutGroup>().padding.horizontal, 75);
            if (first == null && enabled) first = button;
            return button;
        }

        private void OpenPause()
        {
            pauseMenu.BlockResumeThisFrame();
            Show(Page.Pause);
        }

        private void Resume()
        {
            if (pauseMenu.CanResume) Close();
        }

        private void Close()
        {
            if (!IsOpen) return;
            settings?.Dispose();
            settings = null;
            sampleAudio.Stop();
            root.SetActive(false);
            FeedbackTimeController.SetPaused(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            EventSystem.current?.SetSelectedGameObject(null);
            SetHudVisible(true);
        }

        private void SetHudVisible(bool visible)
        {
            if (healthHud != null) healthHud.alpha = visible ? 1 : 0;
        }

        private static CanvasGroup GetHudGroup(Component component)
        {
            if (component == null) return null;
            var group = component.GetComponent<CanvasGroup>();
            return group != null ? group : component.gameObject.AddComponent<CanvasGroup>();
        }

        private Gamepad StickOwner(InputAction action)
        {
            if (action == null || !action.enabled) return null;
            Vector2 value = PlayerPreferences.ReadStick(action, action.ReadValue<Vector2>(), out var device);
            return (action == lookAction ? value.x != 0 : value.sqrMagnitude > 0) ? device as Gamepad : null;
        }

        private void TrackInputDevice(object source, InputActionChange change)
        {
            if (PlatformSession.BlocksInput || change != InputActionChange.ActionPerformed || source is not InputAction action) return;
            var control = action.activeControl;
            var device = control?.device;
            if (device is not (Gamepad or Keyboard or Mouse)) return;
            if (action == gyroLookAction && PlayerPreferences.Get(PlayerPreference.GyroSensitivity) == 0) return;
            bool pressed = control is ButtonControl { isPressed: true };
            if (IsOpen && pressed && (action == back || action == pauseAction
                || action.actionMap?.name == "UI" && action.name is "Submit" or "Click"))
                activeGameplayGamepad = device as Gamepad;
            else if (CanPauseAutomatically)
            {
                if (action == gyroLookAction || pressed && (action == punchAction || action == dashAction))
                    activeGameplayGamepad = device as Gamepad;
                else if (action == moveAction || action == lookAction)
                {
                    if (device is Gamepad && StickOwner(action) is Gamepad owner)
                        activeGameplayGamepad = owner;
                    else if (device is Keyboard && pressed
                        || device is Mouse pointer && Mathf.Abs(pointer.delta.ReadValue().x) >= 4f)
                        activeGameplayGamepad = null;
                }
            }

            // Prompt noise suppression must not decide whether a stick is driving gameplay.
            if (device is Mouse mouse && (control == mouse.position || control == mouse.delta))
            {
                if (mouse.delta.ReadValue().sqrMagnitude < 4f) return;
            }
            else if (control is ButtonControl ? !pressed : control.EvaluateMagnitude() < .35f) return;
            lastPromptDevice = device;
        }

        private void TrackDeviceAvailability(InputDevice device, InputDeviceChange change)
        {
            if (change is not (InputDeviceChange.Disconnected or InputDeviceChange.Removed)) return;
            if (device is Gamepad && (device == lastPromptDevice || Gamepad.all.Count == 0))
                settings?.CancelControllerCapture();

            if (device == lastPromptDevice) lastPromptDevice = null;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) settings?.CancelBindingCapture();
        }

        private static InputAction MenuAction(string name, params string[] bindings)
        {
            var action = new InputAction(name, InputActionType.Button);
            foreach (string binding in bindings) action.AddBinding(binding);
            action.Enable();
            return action;
        }

        private void ConfirmSound() => PlaySound(CelComicUi.Theme?.ConfirmSound);

        private void PlaySound(AudioClip clip)
        {
            if (clip != null && menuAudio.isActiveAndEnabled) menuAudio.PlayOneShot(clip, PlayerPreferences.Gain(PlayerPreference.MenuSounds));
        }

        private void PreviewAudio(PlayerPreference preference)
        {
            if (!sampleAudio.isActiveAndEnabled) return;
            sampleAudio.Stop();
            if (preference == PlayerPreference.Music) return;
            if (preference == PlayerPreference.Master || preference == PlayerPreference.MenuSounds)
            {
                sampleAudio.clip = CelComicUi.Theme?.ConfirmSound;
                sampleAudio.volume = menuAudio.volume * PlayerPreferences.Gain(PlayerPreference.MenuSounds);
                if (sampleAudio.clip != null) sampleAudio.Play();
                return;
            }
            if (samples == null)
            {
                var profile = Resources.Load<GameplaySfxProfiles>("GameplaySfxProfiles")?.Default;
                if (profile == null) return;
                samples = new GameplaySfxPlayback(profile);
            }
            samples.Preview(sampleAudio, preference == PlayerPreference.CrowdImpacts);
        }

        private void OnDestroy()
        {
            settings?.Dispose();
            InputSystem.onActionChange -= TrackInputDevice;
            InputSystem.onDeviceChange -= TrackDeviceAvailability;
            previousChapter?.Dispose();
            nextChapter?.Dispose();
            jump?.Dispose();
            back?.Dispose();
            if (menuAudio != null) Destroy(menuAudio);
            if (sampleAudio != null) Destroy(sampleAudio);
            FeedbackTimeController.SetPaused(false);
        }
    }
}
