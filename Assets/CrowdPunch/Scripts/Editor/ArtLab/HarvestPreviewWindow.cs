using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor.ArtLab
{
    // VISION-005/006. Only the gameplay camera in Campaign 08 sees the experiment.
    public sealed class HarvestPreviewWindow : EditorWindow
    {
        internal const string ScenePath = "Assets/CrowdPunch/Scenes/Campaign/Campaign_08.unity";
        internal const string ShaderPath = "Assets/CrowdPunch/Resources/Shaders/HarvestPrint.shader";

        private enum Look { Original, HarvestPrint, PunchPop }
        private enum Outline { None, ShadowSide, LocalColor, SunlitEdge, ClassicInk }
        private static readonly string[] LookNames = { "Original", "Harvest Print", "Punch Pop" };
        [SerializeField] private Look look = Look.HarvestPrint;
        [SerializeField] private Outline harvestOutline = Outline.LocalColor, popOutline = Outline.ShadowSide;
        [SerializeField] private bool light = true, paving = true, air = true, fair = true, wind = true;
        [SerializeField] private bool stride = true, relight = true;
        [SerializeField] private float poseWeight = 1, lineWeight = .5f;
        [SerializeField] private bool cartoonEffects = true;
        [SerializeField] private float effectsWeight = 1;
        [SerializeField] private bool overridePunchFlash;
        [SerializeField] private float punchFlashSize = 1f;
        [SerializeField] private float punchFlashPadding;
        [SerializeField] private bool playerCanObscurePunchFlash;
        private readonly HarvestEffects effects = new();
        [SerializeField] private HarvestMoment freeze;
        private readonly HarvestPose pose = new();
        private Camera posedCamera;
        private Vector2 scroll;

        private Outline CurrentOutline
        {
            get => look == Look.PunchPop ? popOutline : harvestOutline;
            set
            {
                if (look == Look.PunchPop) popOutline = value;
                else harvestOutline = value;
            }
        }
        [SerializeField] private float amount = 1f;
        private Material print;
        private readonly HarvestBunting bunting = new();
        private HarvestPrintPass pass;
        private bool ownsPause;
        private int lastSwitchFrame = -1;
        private string error;

        [MenuItem("Crowd Punch/Art Lab/Level 8 Cartoon Preview")]
        public static void Open() => GetWindow<HarvestPreviewWindow>("Harvest Fairgrounds").Show();

        private static bool InLevel => EditorApplication.isPlaying && SceneManager.GetSceneByPath(ScenePath).isLoaded;

        private void OnEnable()
        {
            HarvestPrint.PreviewActive = () => InLevel;
            minSize = new Vector2(360, 480);
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
            RenderPipelineManager.endCameraRendering += AfterCamera;
            SceneManager.sceneUnloaded += Unloaded;
            EditorApplication.playModeStateChanged += PlayStateChanged;
        }

        private void OnDisable()
        {
            HarvestPrint.PreviewActive = null;
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            RenderPipelineManager.endCameraRendering -= AfterCamera;
            SceneManager.sceneUnloaded -= Unloaded;
            EditorApplication.playModeStateChanged -= PlayStateChanged;
            Release();
        }

        private void PlayStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) Release();
        }

        private void Unloaded(Scene scene)
        {
            if (scene.path == ScenePath) Release();
        }

        private void Release()
        {
            effects.Release();
            freeze = HarvestMoment.Off;
            pose.Release();
            posedCamera = null;
            if (ownsPause && EditorApplication.isPaused) EditorApplication.isPaused = false;
            ownsPause = false;
            lastSwitchFrame = -1;
            if (print != null) DestroyImmediate(print);
            bunting.Release();
            pass = null;
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game || !InLevel ||
                camera != Camera.main || !camera.TryGetComponent(out UniversalAdditionalCameraData data)) return;

            // Switching focus to an Editor window normally pauses the campaign.
            var keyboard = Keyboard.current;
            if (!EditorApplication.isPaused && lastSwitchFrame != Time.frameCount && keyboard != null)
            {
                if (keyboard.f6Key.wasPressedThisFrame)
                {
                    lastSwitchFrame = Time.frameCount;
                    look = (Look)(((int)look + 1) % LookNames.Length);
                }
                else if (keyboard.f4Key.wasPressedThisFrame && look != Look.Original)
                {
                    lastSwitchFrame = Time.frameCount;
                    CurrentOutline = (Outline)(((int)CurrentOutline + 1) % 5);
                }
                else if (keyboard.f3Key.wasPressedThisFrame && look != Look.Original)
                {
                    lastSwitchFrame = Time.frameCount;
                    cartoonEffects = !cartoonEffects;
                }
            }
            effects.Bind();
            pose.Bind();
            bool pop = look == Look.PunchPop;
            pose.SetStride(pop && stride ? amount : 0);
            if (look == Look.Original || amount <= 0)
            {
                posedCamera = camera;
                effects.Apply(camera, 0, HarvestMoment.Off, null, null, null, null);
                return;
            }

            if (print == null)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
                if (shader == null || !shader.isSupported)
                {
                    error = "Harvest Print shader unavailable. See the Unity Console.";
                    return;
                }
                print = CoreUtils.CreateEngineMaterial(shader);
                pass = new HarvestPrintPass(print);
            }

            if (!PlayerBridgeRegistry.TryGetBridge(out var bridge) || bridge.Court.Count == 0) return;
            bridge.Court.Apply(print);
            pass.Scenery = fair ? bunting.ForCourt(bridge.Court.Extents) : null;
            print.SetVector("_Layers", new Vector4(light ? 1 : 0, (int)CurrentOutline, paving ? 1 : 0, air ? 1 : 0));
            print.SetVector("_Fair", new Vector4(fair ? 1 : 0, wind ? Time.timeSinceLevelLoad : 0, amount, pop ? 1 : 0));
            print.SetVector("_Drawing", new Vector4(lineWeight, pop && relight ? 1 : 0, 0, 0));
            pass.SetNormals(pop && relight);
            data.scriptableRenderer.EnqueuePass(pass);
            posedCamera = camera;
            Vector3? posedFist = pop ? pose.Apply(poseWeight * amount) : null;
            float exaggeration = cartoonEffects ? amount * effectsWeight : 0f;
            if (effects.Apply(camera, exaggeration, freeze, posedFist,
                    overridePunchFlash ? punchFlashPadding : null,
                    overridePunchFlash ? playerCanObscurePunchFlash : null,
                    overridePunchFlash ? punchFlashSize : null) && !EditorApplication.isPaused)
            {
                freeze = HarvestMoment.Off;
                ownsPause = true;
                EditorApplication.isPaused = true;
            }
        }

        private void AfterCamera(ScriptableRenderContext context, Camera camera)
        {
            if (posedCamera != camera) return;
            effects.Restore();
            pose.Restore();
            posedCamera = null;
        }

        private void OnInspectorUpdate()
        {
            if (!EditorApplication.isPaused) ownsPause = false;
            if (!InLevel && (print != null || ownsPause)) Release();
            Repaint();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("08   /   HARVEST FAIRGROUNDS", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
            {
                if (GUILayout.Button("Play Campaign 08", GUILayout.Height(28)))
                    error = LevelPlayWindow.Launch(ScenePath, false);
            }
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.HelpBox(InLevel ? "Game view: F6 cycles looks, F4 cycles outlines, F3 toggles cartoon VFX. Close to use the game settings." :
                "Only active in Campaign 08. Launch uses isolated Editor progress.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            look = (Look)GUILayout.Toolbar((int)look, LookNames);
            using (new EditorGUI.DisabledScope(look == Look.Original))
            {
                amount = EditorGUILayout.Slider("Blend", amount, 0, 1);
                CurrentOutline = (Outline)EditorGUILayout.EnumPopup("Outline", CurrentOutline);
                using (new EditorGUI.DisabledScope(CurrentOutline == Outline.None))
                    lineWeight = EditorGUILayout.Slider("Edge strength", lineWeight, 0, 1.5f);
                if (look == Look.PunchPop)
                {
                    EditorGUILayout.Space();
                    EditorGUILayout.LabelField("Punch Pop", EditorStyles.boldLabel);
                    relight = EditorGUILayout.ToggleLeft("Sculpted cel lighting", relight);
                    poseWeight = EditorGUILayout.Slider("Player exaggeration", poseWeight, 0, 1.3f);
                    stride = EditorGUILayout.ToggleLeft("Stepped goblin strides", stride);
                }
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Shared settings", EditorStyles.boldLabel);
                light = EditorGUILayout.ToggleLeft("Sunlight and color grade", light);
                paving = EditorGUILayout.ToggleLeft("Painted paving and harvest motif", paving);
                air = EditorGUILayout.ToggleLeft("Village haze", air);
                fair = EditorGUILayout.ToggleLeft("Fairground pennants", fair);
                wind = EditorGUILayout.ToggleLeft("Wind in flags and cloud shadows", wind);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Action", EditorStyles.boldLabel);
                cartoonEffects = EditorGUILayout.ToggleLeft("Cartoon VFX (F3)", cartoonEffects);
                using (new EditorGUI.DisabledScope(!cartoonEffects || effects.Reduced))
                {
                    effectsWeight = EditorGUILayout.Slider("VFX exaggeration", effectsWeight, 0, 1);
                    using (new EditorGUI.DisabledScope(effectsWeight <= 0 || amount <= 0))
                        freeze = (HarvestMoment)EditorGUILayout.EnumPopup(new GUIContent("Freeze on",
                            "Pause once at the next visible effect. Toggle Cartoon VFX to compare the same frame."), freeze);
                }
                if (effects.Reduced)
                    EditorGUILayout.HelpBox("Reduced effects or reduced flashes disables VFX exaggeration.", MessageType.Info);
                DrawPunchFlashSettings();
            }
            if (EditorGUI.EndChangeCheck())
            {
                EditorApplication.QueuePlayerLoopUpdate();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!InLevel))
            {
                if (GUILayout.Button(EditorApplication.isPaused ? "Resume action" : "Freeze action"))
                {
                    ownsPause = !EditorApplication.isPaused;
                    EditorApplication.isPaused = ownsPause;
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawPunchFlashSettings()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Punch flash", EditorStyles.boldLabel);
            var settings = effects.Settings;
            if (settings == null) settings = Resources.Load<CombatFeedbackSettings>("CombatFeedbackSettings");
            bool usePreview = EditorGUILayout.ToggleLeft("Override in preview", overridePunchFlash);
            if (usePreview && !overridePunchFlash && settings != null)
            {
                punchFlashSize = settings.PunchFlashSize;
                punchFlashPadding = settings.PunchFlashPadding;
                playerCanObscurePunchFlash = settings.PlayerCanObscurePunchFlash;
            }
            overridePunchFlash = usePreview;
            using (new EditorGUI.DisabledScope(!overridePunchFlash))
            {
                float size = EditorGUILayout.Slider(new GUIContent("Size",
                    "Scales the whole flash around the fist before adding padding. 1 uses the authored size."),
                    overridePunchFlash ? punchFlashSize : settings != null ? settings.PunchFlashSize : 1f,
                    CombatFeedbackSettings.MinPunchFlashSize, CombatFeedbackSettings.MaxPunchFlashSize);
                float padding = EditorGUILayout.Slider(new GUIContent("Padding (m)",
                    "Adds or removes space around the fist. Zero uses the authored flash size."),
                    overridePunchFlash ? punchFlashPadding : settings != null ? settings.PunchFlashPadding : 0f, -.5f, .5f);
                bool occlusion = EditorGUILayout.ToggleLeft(new GUIContent("Player can obscure flash",
                    "Uses the fist's depth so the flash can be hidden behind the player and other scene geometry."),
                    overridePunchFlash ? playerCanObscurePunchFlash : settings != null && settings.PlayerCanObscurePunchFlash);
                if (overridePunchFlash)
                {
                    punchFlashSize = size;
                    punchFlashPadding = padding;
                    playerCanObscurePunchFlash = occlusion;
                }
            }
            using (new EditorGUI.DisabledScope(settings == null))
                if (GUILayout.Button("Select Combat Feedback Settings")) Selection.activeObject = settings;
        }
    }
}
