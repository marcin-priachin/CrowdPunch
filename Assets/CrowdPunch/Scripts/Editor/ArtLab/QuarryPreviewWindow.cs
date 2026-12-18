using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor.ArtLab
{
    // VISION-005/006. Preview the quarry behind the production character pass.
    public sealed class QuarryPreviewWindow : EditorWindow
    {
        internal const string ScenePath = "Assets/CrowdPunch/Scenes/Campaign/Campaign_28.unity";
        internal const string ShaderPath = "Assets/CrowdPunch/Resources/Shaders/JadeFalls.shader";
        private static readonly string[] Looks = { "Original", "Jade Falls" };
        [SerializeField] private bool preview = true;
        [SerializeField] private float blend = 1f;
        [SerializeField] private bool lighting = true, slabs = true, mosaic = true, rock = true;
        [SerializeField] private bool atmosphere = true, falls = true, motion = true;
        private Vector2 scroll;
        private bool ownsPause;
        private int lastSwitch = -1;
        private string error;

        [MenuItem("Crowd Punch/Art Lab/Level 28 Cartoon Preview")]
        public static void Open() => GetWindow<QuarryPreviewWindow>("Jade Falls").Show();

        private static bool InLevel => EditorApplication.isPlaying && SceneManager.GetSceneByPath(ScenePath).isLoaded;

        private void OnEnable()
        {
            minSize = new Vector2(335, 380);
            JadeFalls.Preview = PreviewSettings;
            SceneManager.sceneUnloaded += Unloaded;
            EditorApplication.playModeStateChanged += PlayStateChanged;
        }

        private void OnDisable()
        {
            JadeFalls.Preview = null;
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

        private JadeFalls.Settings? PreviewSettings()
        {
            if (!InLevel) return null;
            if (!EditorApplication.isPaused && lastSwitch != Time.frameCount && Keyboard.current?.f6Key.wasPressedThisFrame == true)
            {
                lastSwitch = Time.frameCount;
                preview = !preview;
                Repaint();
            }
            return new JadeFalls.Settings
            {
                Stone = new Vector4(lighting ? 1 : 0, slabs ? 1 : 0, mosaic ? 1 : 0, rock ? 1 : 0),
                Atmosphere = atmosphere, Banks = falls, Motion = motion, Blend = preview ? blend : 0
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
            EditorGUILayout.LabelField("28   /   CROWD CHANNELS", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                if (GUILayout.Button("Play Campaign 28", GUILayout.Height(28)))
                    error = LevelPlayWindow.Launch(ScenePath, false);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.HelpBox(InLevel
                ? "F6 in Game view switches looks. Freeze action to compare the same frame. Close to restore chapter defaults."
                : "Only active in Campaign 28. Launch uses isolated Editor progress.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            preview = GUILayout.Toolbar(preview ? 1 : 0, Looks) == 1;
            using (new EditorGUI.DisabledScope(!preview))
            {
                blend = EditorGUILayout.Slider("Blend", blend, 0, 1);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Quarry basin", EditorStyles.boldLabel);
                lighting = EditorGUILayout.ToggleLeft("Highland sunlight and cloud shadows", lighting);
                slabs = EditorGUILayout.ToggleLeft("Hand-cut limestone paving", slabs);
                mosaic = EditorGUILayout.ToggleLeft("Mountain mosaic and jade border", mosaic);
                rock = EditorGUILayout.ToggleLeft("Layered rock and carved walls", rock);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Aqueduct and cliffs", EditorStyles.boldLabel);
                atmosphere = EditorGUILayout.ToggleLeft("Sunlit arches and ridge haze", atmosphere);
                bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
                using (new EditorGUI.DisabledScope(reduced))
                {
                    falls = EditorGUILayout.ToggleLeft("Waterfalls and alpine grass", falls);
                    motion = EditorGUILayout.ToggleLeft("Animate light, water and leaves", motion);
                }
                if (reduced) EditorGUILayout.HelpBox("Reduced effects hides waterfalls and keeps the grass still.", MessageType.Info);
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
