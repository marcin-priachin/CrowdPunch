using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor.ArtLab
{
    // VISION-005/006. The existing camera pass owns character shading and the stencil.
    public sealed class CitadelPreviewWindow : EditorWindow
    {
        internal const string ScenePath = "Assets/CrowdPunch/Scenes/Campaign/Campaign_78.unity";
        internal const string ShaderPath = "Assets/CrowdPunch/Resources/Shaders/EmberCrown.shader";
        private static readonly string[] Looks = { "Original", "Ember Crown" };

        [SerializeField] private bool preview = true;
        [SerializeField] private float blend = 1;
        [SerializeField] private bool light = true, paving = true, border = true, stone = true;
        [SerializeField] private bool sky = true, standards = true, motion = true;

        private Vector2 scroll;
        private bool ownsPause;
        private int lastSwitch = -1;
        private string error;

        [MenuItem("Crowd Punch/Art Lab/Level 78 Cartoon Preview")]
        public static void Open() => GetWindow<CitadelPreviewWindow>("Ember Crown").Show();

        private static bool InLevel => EditorApplication.isPlaying && SceneManager.GetSceneByPath(ScenePath).isLoaded;

        private void OnEnable()
        {
            minSize = new Vector2(335, 465);
            EmberCrown.Preview += PreviewSettings;
            SceneManager.sceneUnloaded += Unloaded;
            EditorApplication.playModeStateChanged += PlayStateChanged;
        }

        private void OnDisable()
        {
            EmberCrown.Preview -= PreviewSettings;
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

        private EmberCrown.Settings? PreviewSettings()
        {
            if (!InLevel) return null;
            if (!EditorApplication.isPaused && lastSwitch != Time.frameCount && Keyboard.current?.f6Key.wasPressedThisFrame == true)
            {
                lastSwitch = Time.frameCount;
                preview = !preview;
                Repaint();
            }
            return new EmberCrown.Settings
            {
                CourtPaint = new Vector4(light ? 1 : 0, paving ? 1 : 0, border ? 1 : 0, stone ? 1 : 0),
                Sky = sky, Standards = standards, Motion = motion, Blend = preview ? blend : 0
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
            EditorGUILayout.LabelField("78   /   CLAIM THE GROUND", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                if (GUILayout.Button("Play Campaign 78", GUILayout.Height(28)))
                    error = LevelPlayWindow.Launch(ScenePath, false);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.HelpBox(InLevel
                ? "F6 in Game view switches looks. Freeze action to compare the same frame. Close to restore chapter defaults."
                : "Overrides only affect Campaign 78. Launch uses isolated Editor progress.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            preview = GUILayout.Toolbar(preview ? 1 : 0, Looks) == 1;
            using (new EditorGUI.DisabledScope(!preview))
            {
                blend = EditorGUILayout.Slider("Blend", blend, 0, 1);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Muster ground", EditorStyles.boldLabel);
                light = EditorGUILayout.ToggleLeft("Sunset light and drifting shadows", light);
                paving = EditorGUILayout.ToggleLeft("Staggered ash-stone paving", paving);
                border = EditorGUILayout.ToggleLeft("Crimson and brass border", border);
                stone = EditorGUILayout.ToggleLeft("Basalt cover and gilded walls", stone);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Ashen Crown Citadel", EditorStyles.boldLabel);
                sky = EditorGUILayout.ToggleLeft("Volcanic sky, ash haze and gatehouses", sky);
                standards = EditorGUILayout.ToggleLeft("Royal banners and signal fires", standards);
                bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
                using (new EditorGUI.DisabledScope(reduced))
                    motion = EditorGUILayout.ToggleLeft("Animate wind, smoke and fire", motion);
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
