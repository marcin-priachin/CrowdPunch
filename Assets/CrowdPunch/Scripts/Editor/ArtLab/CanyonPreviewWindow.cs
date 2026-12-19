using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor.ArtLab
{
    // VISION-005/006. The existing camera pass owns character shading and the stencil.
    public sealed class CanyonPreviewWindow : EditorWindow
    {
        internal const string ScenePath = "Assets/CrowdPunch/Scenes/Campaign/Campaign_58.unity";
        internal const string ShaderPath = "Assets/CrowdPunch/Resources/Shaders/HighNoon.shader";
        private static readonly string[] Looks = { "Original", "High Noon" };

        [SerializeField] private bool preview = true;
        [SerializeField] private float blend = 1;
        [SerializeField] private bool light = true, paving = true, border = true, stone = true;
        [SerializeField] private bool sky = true, windworks = true, motion = true;

        private Vector2 scroll;
        private bool ownsPause;
        private int lastSwitch = -1;
        private string error;

        [MenuItem("Crowd Punch/Art Lab/Level 58 Cartoon Preview")]
        public static void Open() => GetWindow<CanyonPreviewWindow>("High Noon").Show();

        private static bool InLevel => EditorApplication.isPlaying && SceneManager.GetSceneByPath(ScenePath).isLoaded;

        private void OnEnable()
        {
            minSize = new Vector2(335, 480);
            HighNoon.Preview += PreviewSettings;
            SceneManager.sceneUnloaded += Unloaded;
            EditorApplication.playModeStateChanged += PlayStateChanged;
        }

        private void OnDisable()
        {
            HighNoon.Preview -= PreviewSettings;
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

        private HighNoon.Settings? PreviewSettings()
        {
            if (!InLevel) return null;
            if (!EditorApplication.isPaused && lastSwitch != Time.frameCount && Keyboard.current?.f6Key.wasPressedThisFrame == true)
            {
                lastSwitch = Time.frameCount;
                preview = !preview;
                Repaint();
            }
            return new HighNoon.Settings
            {
                CourtPaint = new Vector4(light ? 1 : 0, paving ? 1 : 0, border ? 1 : 0, stone ? 1 : 0),
                Sky = sky, Windworks = windworks, Motion = motion, Blend = preview ? blend : 0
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
            EditorGUILayout.LabelField("58   /   MOVING BATTERIES", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                if (GUILayout.Button("Play Campaign 58", GUILayout.Height(28)))
                    error = LevelPlayWindow.Launch(ScenePath, false);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.HelpBox(InLevel
                ? "F6 in Game view switches looks. Freeze action to compare the same frame. Close to restore chapter defaults."
                : "Overrides only affect Campaign 58. Launch uses isolated Editor progress.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            preview = GUILayout.Toolbar(preview ? 1 : 0, Looks) == 1;
            using (new EditorGUI.DisabledScope(!preview))
            {
                blend = EditorGUILayout.Slider("Blend", blend, 0, 1);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Canyon court", EditorStyles.boldLabel);
                light = EditorGUILayout.ToggleLeft("Desert sunlight and moving shade", light);
                paving = EditorGUILayout.ToggleLeft("Hand-cut limestone paving", paving);
                border = EditorGUILayout.ToggleLeft("Woven indigo border", border);
                stone = EditorGUILayout.ToggleLeft("Striped sandstone walls and cover", stone);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Sunscarred Canyon Outpost", EditorStyles.boldLabel);
                sky = EditorGUILayout.ToggleLeft("Painted mesas, sky and drifting dust", sky);
                windworks = EditorGUILayout.ToggleLeft("Windwheels and canvas awnings", windworks);
                bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
                using (new EditorGUI.DisabledScope(reduced))
                    motion = EditorGUILayout.ToggleLeft("Animate wind, dust and shadows", motion);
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
