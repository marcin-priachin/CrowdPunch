using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor.ArtLab
{
    // VISION-005/006. The existing camera pass owns character shading and the stencil.
    public sealed class VaultPreviewWindow : EditorWindow
    {
        internal const string ScenePath = "Assets/CrowdPunch/Scenes/Campaign/Campaign_68.unity";
        internal const string ShaderPath = "Assets/CrowdPunch/Resources/Shaders/PolarLight.shader";
        private static readonly string[] Looks = { "Original", "Polar Light" };

        [SerializeField] private bool preview = true;
        [SerializeField] private float blend = 1;
        [SerializeField] private bool light = true, paving = true, border = true, stone = true;
        [SerializeField] private bool sky = true, prisms = true, motion = true;

        private Vector2 scroll;
        private bool ownsPause;
        private int lastSwitch = -1;
        private string error;

        [MenuItem("Crowd Punch/Art Lab/Level 68 Cartoon Preview")]
        public static void Open() => GetWindow<VaultPreviewWindow>("Polar Light").Show();

        private static bool InLevel => EditorApplication.isPlaying && SceneManager.GetSceneByPath(ScenePath).isLoaded;

        private void OnEnable()
        {
            minSize = new Vector2(335, 465);
            PolarLight.Preview += PreviewSettings;
            SceneManager.sceneUnloaded += Unloaded;
            EditorApplication.playModeStateChanged += PlayStateChanged;
        }

        private void OnDisable()
        {
            PolarLight.Preview -= PreviewSettings;
            SceneManager.sceneUnloaded -= Unloaded;
            EditorApplication.playModeStateChanged -= PlayStateChanged;
            Release();
        }

        private void Unloaded(Scene scene)
        {
            if (scene.path == ScenePath) Release();
        }

        private void PlayStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingPlayMode) Release();
        }

        private void Release()
        {
            if (ownsPause && EditorApplication.isPaused) EditorApplication.isPaused = false;
            ownsPause = false;
            lastSwitch = -1;
        }

        private PolarLight.Settings? PreviewSettings()
        {
            if (!InLevel) return null;
            if (!EditorApplication.isPaused && lastSwitch != Time.frameCount && Keyboard.current?.f6Key.wasPressedThisFrame == true)
            {
                lastSwitch = Time.frameCount;
                preview = !preview;
                Repaint();
            }
            return new PolarLight.Settings
            {
                CourtPaint = new Vector4(light ? 1 : 0, paving ? 1 : 0, border ? 1 : 0, stone ? 1 : 0),
                Sky = sky, Prisms = prisms, Motion = motion, Blend = preview ? blend : 0
            };
        }

        private void OnInspectorUpdate()
        {
            if (!EditorApplication.isPaused) ownsPause = false;
            Repaint();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("68   /   SHIFTING FRONT", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                if (GUILayout.Button("Play Campaign 68", GUILayout.Height(28)))
                    error = LevelPlayWindow.Launch(ScenePath, false);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.HelpBox(InLevel
                ? "F6 in Game view switches looks. Freeze action to compare the same frame. Close to restore chapter defaults."
                : "Overrides only affect Campaign 68. Launch uses isolated Editor progress.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            preview = GUILayout.Toolbar(preview ? 1 : 0, Looks) == 1;
            using (new EditorGUI.DisabledScope(!preview))
            {
                blend = EditorGUILayout.Slider("Blend", blend, 0, 1);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Glacial court", EditorStyles.boldLabel);
                light = EditorGUILayout.ToggleLeft("Dawn light and aurora reflections", light);
                paving = EditorGUILayout.ToggleLeft("Bevelled ice slabs", paving);
                border = EditorGUILayout.ToggleLeft("Brass and frost inlay", border);
                stone = EditorGUILayout.ToggleLeft("Snow caps and blue crystal walls", stone);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Frostbound Vault", EditorStyles.boldLabel);
                sky = EditorGUILayout.ToggleLeft("Aurora, glacier haze and vault lights", sky);
                prisms = EditorGUILayout.ToggleLeft("Floating gallery prisms", prisms);
                bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
                using (new EditorGUI.DisabledScope(reduced))
                    motion = EditorGUILayout.ToggleLeft("Animate aurora, mist and prisms", motion);
                if (reduced) EditorGUILayout.HelpBox("Reduced Effects pauses the extra motion.", MessageType.Info);
            }
            if (EditorGUI.EndChangeCheck())
            {
                EditorApplication.QueuePlayerLoopUpdate();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!InLevel))
                if (GUILayout.Button(EditorApplication.isPaused ? "Resume action" : "Freeze action"))
                {
                    ownsPause = !EditorApplication.isPaused;
                    EditorApplication.isPaused = ownsPause;
                }
            EditorGUILayout.EndScrollView();
        }
    }
}
