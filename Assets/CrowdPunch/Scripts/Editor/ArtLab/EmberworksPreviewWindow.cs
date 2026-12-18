using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor.ArtLab
{
    // VISION-005/006. Preview the yard behind the production character pass.
    public sealed class EmberworksPreviewWindow : EditorWindow
    {
        internal const string ScenePath = "Assets/CrowdPunch/Scenes/Campaign/Campaign_18.unity";
        internal const string ShaderPath = "Assets/CrowdPunch/Resources/Shaders/Emberworks.shader";
        private static readonly string[] Looks = { "Original", "Emberworks" };
        [SerializeField] private bool preview = true;
        [SerializeField] private float blend = 1f;
        [SerializeField] private bool lighting = true, plates = true, stamp = true, steel = true;
        [SerializeField] private bool atmosphere = true, vents = true, motion = true;
        private Vector2 scroll;
        private bool ownsPause;
        private int lastSwitch = -1;
        private string error;

        [MenuItem("Crowd Punch/Art Lab/Level 18 Cartoon Preview")]
        public static void Open() => GetWindow<EmberworksPreviewWindow>("Emberworks").Show();

        private static bool InLevel => EditorApplication.isPlaying && SceneManager.GetSceneByPath(ScenePath).isLoaded;

        private void OnEnable()
        {
            minSize = new Vector2(335, 380);
            Emberworks.Preview = PreviewSettings;
            SceneManager.sceneUnloaded += Unloaded;
            EditorApplication.playModeStateChanged += PlayStateChanged;
        }

        private void OnDisable()
        {
            Emberworks.Preview = null;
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

        private Emberworks.Settings? PreviewSettings()
        {
            if (!InLevel) return null;
            if (!EditorApplication.isPaused && lastSwitch != Time.frameCount && Keyboard.current?.f6Key.wasPressedThisFrame == true)
            {
                lastSwitch = Time.frameCount;
                preview = !preview;
                Repaint();
            }
            return new Emberworks.Settings
            {
                Yard = new Vector4(lighting ? 1 : 0, plates ? 1 : 0, stamp ? 1 : 0, steel ? 1 : 0),
                Atmosphere = atmosphere, Vents = vents, Motion = motion, Blend = preview ? blend : 0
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
            EditorGUILayout.LabelField("18   /   GREAT FOUNDRY YARD", EditorStyles.boldLabel);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling))
                if (GUILayout.Button("Play Campaign 18", GUILayout.Height(28)))
                    error = LevelPlayWindow.Launch(ScenePath, false);
            if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
            EditorGUILayout.HelpBox(InLevel
                ? "F6 in Game view switches looks. Freeze action to compare the same frame. Close to restore chapter defaults."
                : "Only active in Campaign 18. Launch uses isolated Editor progress.", MessageType.Info);

            EditorGUI.BeginChangeCheck();
            preview = GUILayout.Toolbar(preview ? 1 : 0, Looks) == 1;
            using (new EditorGUI.DisabledScope(!preview))
            {
                blend = EditorGUILayout.Slider("Blend", blend, 0, 1);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Casting yard", EditorStyles.boldLabel);
                lighting = EditorGUILayout.ToggleLeft("Warm light and drifting shadows", lighting);
                plates = EditorGUILayout.ToggleLeft("Riveted floor plates", plates);
                stamp = EditorGUILayout.ToggleLeft("Foundry stamp and painted border", stamp);
                steel = EditorGUILayout.ToggleLeft("Steel cover and perimeter walls", steel);
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Factory", EditorStyles.boldLabel);
                atmosphere = EditorGUILayout.ToggleLeft("Furnace light and haze", atmosphere);
                bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
                using (new EditorGUI.DisabledScope(reduced))
                {
                    vents = EditorGUILayout.ToggleLeft("Copper vents and steam", vents);
                    motion = EditorGUILayout.ToggleLeft("Animate the yard", motion);
                }
                if (reduced) EditorGUILayout.HelpBox("Reduced effects disables vents and animation.", MessageType.Info);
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
