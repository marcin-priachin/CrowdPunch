using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Platform;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CrowdPunch.Mono.UI
{
    /// <summary>Owns pause input and the short, gamepad-navigable run menu.</summary>
    // Resolve the menu after level state (-200), before player input (-100).
    [DefaultExecutionOrder(-150)]
    public sealed class PauseMenu : MonoBehaviour
    {
        private const string PauseActionName = "Game/Pause";

        private InputActionAsset inputActions;
        private InputAction pauseAction;
        private GauntletSequence gauntletSequence;
        private GameObject menuRoot;
        private Button firstButton;
        private Text menuTitle;
        private bool showingCompletion;
        private ScrollRect legacyScroll;
        private Vector2 legacyViewport;

        private bool isPaused;
        private bool hasApplicationFocus;
        private bool focusLostWhilePlaying;
        private int focusGainedFrame = -1;
        private int pauseOpenedFrame = -1;
        private CampaignMenu campaignMenu;
        private RuntimeDebugPanel debugPanel;

        internal bool IsMenuOpen => campaignMenu != null ? campaignMenu.IsOpen : isPaused;
        internal bool CanResume => hasApplicationFocus && focusGainedFrame != Time.frameCount
            && pauseOpenedFrame != Time.frameCount && !PlatformSession.BlocksInput;
        internal void BlockResumeThisFrame() => pauseOpenedFrame = Time.frameCount;
        private bool CanPauseAutomatically => campaignMenu != null ? campaignMenu.CanPauseAutomatically
            : !isPaused && (gauntletSequence == null || (gauntletSequence.CurrentLevelIndex >= 0
                && !gauntletSequence.TransitionInProgress && !gauntletSequence.WaitingForEndScreen
                && !gauntletSequence.RunFailed && !gauntletSequence.RunComplete && !gauntletSequence.PlayerDefeated));

        public void Configure(InputActionAsset actions, PlayerMovementSettings movement = null, InputAction punch = null)
        {
            if (inputActions == actions && pauseAction != null)
            {
                return;
            }

            pauseAction?.Disable();
            inputActions = actions;
            InputActionMap gameActions = inputActions == null ? null : inputActions.FindActionMap("Game");
            pauseAction = gameActions?.FindAction("Pause");
            if (pauseAction == null)
            {
                string reason = inputActions == null
                    ? "the InputActionAsset reference is missing"
                    : $"the loaded '{inputActions.name}' asset does not contain that action";
                Debug.LogError($"{nameof(PauseMenu)} requires '{PauseActionName}'; {reason}.", this);
                return;
            }

            if (isActiveAndEnabled)
            {
                pauseAction.Enable();
            }

            if (actions.FindAction("UI/Navigate") != null)
            {
                EnsureEventSystem().actionsAsset = actions;
            }

            campaignMenu?.ConfigureInput(movement, punch, pauseAction);
        }

        private void Awake()
        {
            hasApplicationFocus = Application.isFocused;
            gauntletSequence = FindFirstObjectByType<GauntletSequence>();
            PlatformSession.Current?.ConfigureControllers(this, gauntletSequence?.RuntimeSettings);
            EnsureEventSystem();
            if (gauntletSequence != null)
            {
                gameObject.AddComponent<LevelScoreFeedback>().Configure(gauntletSequence, this);
                debugPanel = new RuntimeDebugPanel(transform, gauntletSequence, () => campaignMenu?.RefreshLevelAccess());
            }
            if (gauntletSequence != null && gauntletSequence.HasCampaign)
            {
                campaignMenu = gameObject.AddComponent<CampaignMenu>();
                campaignMenu.Configure(gauntletSequence, this);
                return;
            }
            BuildMenu();
        }

        private void OnEnable()
        {
            pauseAction?.Enable();
            ApplyCursorState(campaignMenu != null || isPaused);
        }

        private void OnDisable()
        {
            pauseAction?.Disable();
            focusLostWhilePlaying = false;
            if (isPaused)
            {
                SetPaused(false);
            }
        }

        private void OnDestroy()
        {
            if (isPaused)
            {
                CrowdPunch.Mono.Player.FeedbackTimeController.SetPaused(false);
            }
        }

        private void Update()
        {
            debugPanel?.Tick();
            bool inputBlocked = PlatformSession.BlocksInput;
            bool canPause = CanPauseAutomatically;
            bool pauseForFocus = canPause && (focusLostWhilePlaying || !hasApplicationFocus);
            if (!canPause || !PlatformSession.OverlayActive) focusLostWhilePlaying = false;
            if (campaignMenu != null) { campaignMenu.Tick(pauseAction, pauseForFocus); return; }
            if (pauseForFocus && !PlatformSession.OverlayActive)
            {
                SetPaused(true);
                return;
            }
            if (inputBlocked) return;
            if (gauntletSequence != null && (gauntletSequence.TransitionInProgress || gauntletSequence.WaitingForEndScreen))
            {
                if (isPaused) SetPaused(false);
                return;
            }
            bool failed = gauntletSequence != null && gauntletSequence.RunFailed;
            bool complete = gauntletSequence != null && (gauntletSequence.RunComplete || failed);
            if (complete && (!showingCompletion || !isPaused))
            {
                showingCompletion = true;
                menuTitle.text = GameText.Get(!failed ? "RUN COMPLETE"
                    : gauntletSequence.LevelLoadFailed ? "LEVEL COULD NOT LOAD"
                    : gauntletSequence.PlayerDefeated ? "LEVEL FAILED" : "PROTECTED ZONE BREACHED");
                firstButton.GetComponentInChildren<Text>().text = GameText.Get(failed ? "Retry Level" : "Play Again");
                SetPaused(true);
            }
            else if (!complete && showingCompletion)
            {
                showingCompletion = false;
                menuTitle.text = GameText.Get("PAUSED");
                firstButton.GetComponentInChildren<Text>().text = GameText.Get("Resume");
            }

            if (!complete && (!isPaused || CanResume) && pauseAction != null && pauseAction.WasPressedThisFrame())
            {
                SetPaused(!isPaused);
            }
            if (isPaused) FitLegacyMenu();
        }

        private void SetPaused(bool paused)
        {
            ApplyCursorState(paused);
            if (isPaused == paused)
            {
                return;
            }

            isPaused = paused;
            if (paused)
            {
                BlockResumeThisFrame();
                CrowdPunch.Mono.Player.FeedbackTimeController.SetPaused(true);
                menuRoot.SetActive(true);
                FitLegacyMenu();
                Canvas.ForceUpdateCanvases();
                EventSystem.current?.SetSelectedGameObject(firstButton.gameObject);
            }
            else
            {
                CrowdPunch.Mono.Player.FeedbackTimeController.SetPaused(false);
                menuRoot.SetActive(false);
                EventSystem.current?.SetSelectedGameObject(null);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasApplicationFocus == hasFocus) return;
            hasApplicationFocus = hasFocus;
            if (!hasFocus)
            {
                // Remember even a brief loss between updates, including while the overlay owns input.
                focusLostWhilePlaying |= CanPauseAutomatically;
                return;
            }
            focusGainedFrame = Time.frameCount;
            if (!PlatformSession.BlocksInput) ApplyCursorState(IsMenuOpen);
        }

        private static void ApplyCursorState(bool paused)
        {
            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        private void SelectLevel(int levelIndex)
        {
            SetPaused(false);
            gauntletSequence?.SelectLevel(levelIndex);
        }

        private void BuildMenu()
        {
            menuRoot = CreateUiObject("Pause Menu", transform);
            RectTransform rootRect = menuRoot.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            Image shade = menuRoot.AddComponent<Image>();
            shade.color = CelComicUi.Shade;

            GameObject panel = CreateUiObject("Menu Panel", menuRoot.transform);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(760f, 620f);
            panel.AddComponent<RectMask2D>();
            panel.AddComponent<Image>().color = Color.clear;
            legacyScroll = panel.AddComponent<ScrollRect>();
            legacyScroll.viewport = panelRect;
            legacyScroll.horizontal = false;
            legacyScroll.movementType = ScrollRect.MovementType.Clamped;
            legacyScroll.scrollSensitivity = 55;
            var content = (RectTransform)CreateUiObject("Pause menu contents", panelRect).transform;
            content.anchorMin = Vector2.up;
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = Vector2.zero;
            legacyScroll.content = content;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.padding = new RectOffset(30, 30, 30, 30);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;

            menuTitle = CreateLabel(content, "PAUSED", 42, 64f);
            CelComicUi.StyleText(menuTitle, heading: true);
            CelComicUi.AddInkShadow(menuTitle);
            RingsideUi.LetLabelGrow(menuTitle, 64f);
            firstButton = CreateButton(content, "Resume", () =>
            {
                if (gauntletSequence != null && gauntletSequence.RunComplete) SelectLevel(0);
                else if (gauntletSequence != null && gauntletSequence.RunFailed) SelectLevel(gauntletSequence.CurrentLevelIndex);
                else if (CanResume) SetPaused(false);
            }, primary: true);
            RingsideUi.LetLabelGrow(CreateLabel(content, "SELECT LEVEL", 22, 48f), 48f);

            GameObject levelGrid = CreateUiObject("Levels", content);
            GridLayoutGroup grid = levelGrid.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(343f, 50f);
            grid.spacing = new Vector2(14f, 10f);
            LayoutElement gridSize = levelGrid.AddComponent<LayoutElement>();
            int rows = Mathf.CeilToInt((gauntletSequence?.LevelCount ?? 0) / 2f);
            float cellHeight = grid.cellSize.y;
            if (gauntletSequence != null)
            {
                for (int i = 0; i < gauntletSequence.LevelCount; i++)
                {
                    int levelIndex = i;
                    string sceneName = gauntletSequence.GetLevelName(i);
                    var button = CreateButton(levelGrid.transform, FormatLevelName(sceneName), () => SelectLevel(levelIndex));
                    cellHeight = Mathf.Max(cellHeight, RingsideUi.TextHeight(button.GetComponentInChildren<Text>(), 323) + 10);
                }
            }

            grid.cellSize = new Vector2(grid.cellSize.x, cellHeight);
            gridSize.preferredHeight = Mathf.Max(0f, rows * (cellHeight + grid.spacing.y) - grid.spacing.y);
            CreateButton(content, "Exit Game", ExitGame);
            foreach (var button in content.GetComponentsInChildren<Button>())
            {
                if (button.transform.parent == content)
                {
                    var caption = button.GetComponentInChildren<Text>();
                    button.GetComponent<LayoutElement>().preferredHeight = Mathf.Max(58, RingsideUi.TextHeight(caption, 690) + 10);
                }
                RingsideSettingsLayout.Hook(button, EventTriggerType.Select,
                    _ => RingsideUi.RevealInScrollView(legacyScroll, (RectTransform)button.transform));
            }
            menuRoot.SetActive(false);
        }

        private void FitLegacyMenu()
        {
            Vector2 size = ((RectTransform)menuRoot.transform).rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (size == legacyViewport && legacyScroll.content.rect.height >= legacyScroll.viewport.rect.height) return;
            legacyViewport = size;
            var rect = (RectTransform)legacyScroll.transform;
            float scale = Mathf.Min(1, size.x * .94f / rect.rect.width);
            rect.localScale = Vector3.one * scale;
            float height = Mathf.Min(size.y * .90f / scale, Mathf.Max(1f, LayoutUtility.GetPreferredHeight(legacyScroll.content)));
            if (!Mathf.Approximately(rect.rect.height, height))
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }

        internal static GameObject CreateUiObject(string objectName, Transform parent)
        {
            GameObject result = new GameObject(objectName, typeof(RectTransform));
            result.layer = parent.gameObject.layer;
            result.transform.SetParent(parent, false);
            return result;
        }

        internal static Text CreateLabel(Transform parent, string value, int fontSize, float height)
        {
            GameObject labelObject = CreateUiObject(value, parent);
            LayoutElement element = labelObject.AddComponent<LayoutElement>();
            element.preferredHeight = height;
            Text label = labelObject.AddComponent<LocalizedUiLabel>();
            label.text = GameText.Get(value);
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            CelComicUi.StyleText(label);
            return label;
        }

        internal static Button CreateButton(Transform parent, string label, UnityEngine.Events.UnityAction action,
            bool primary = false)
        {
            GameObject buttonObject = CreateUiObject(label, parent);
            LayoutElement element = buttonObject.AddComponent<LayoutElement>();
            element.preferredHeight = 58f;
            Image image = buttonObject.AddComponent<Image>();
            var button = buttonObject.AddComponent<MenuFocusButton>();
            button.targetGraphic = image;
            button.onClick.AddListener(action);

            GameObject textObject = CreateUiObject("Label", buttonObject.transform);
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = Vector2.zero;
            textRect.offsetMax = Vector2.zero;
            Text text = textObject.AddComponent<LocalizedUiLabel>();
            text.text = GameText.Get(label);
            text.fontSize = 26;
            text.alignment = TextAnchor.MiddleCenter;
            CelComicUi.StyleButton(button, primary);
            button.AddFocusArrow(button.transform, 18, 8, 24, primary ? RingsideUi.Ink : RingsideUi.Paper);
            return button;
        }

        private static string FormatLevelName(string sceneName)
        {
            return string.IsNullOrWhiteSpace(sceneName) ? "Unnamed Level" : sceneName.Replace('_', ' ');
        }

        internal static InputSystemUIInputModule EnsureEventSystem()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                GameObject eventSystemObject = new GameObject("EventSystem");
                eventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            InputSystemUIInputModule inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
            if (inputModule == null)
            {
                inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            }

            inputModule.deselectOnBackgroundClick = false;
            return inputModule;
        }

        internal static void ExitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
