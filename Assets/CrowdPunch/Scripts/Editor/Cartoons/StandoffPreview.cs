using System.Linq;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace CrowdPunch.Editor.Cartoons
{
    internal static class StandoffPreview
    {
        private const string ScenePath = "Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity";

        [MenuItem("Crowd Punch/Cartoons/Replay Standoff")]
        internal static void Replay()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || SceneManager.sceneCount != 1)
            {
                EditorUtility.DisplayDialog("Replay Standoff", "Open A Little to the Left.unity by itself first.", "OK");
                return;
            }

            var director = scene.GetRootGameObjects().Select(root => root.GetComponent<PlayableDirector>())
                .FirstOrDefault(d => d != null && d.playableAsset is TimelineAsset);
            if (director == null || !director.isActiveAndEnabled)
            {
                EditorUtility.DisplayDialog("Replay Standoff", "The cartoon needs its active Playable Director.", "OK");
                return;
            }

            if (Application.isPlaying)
            {
                director.time = 0;
                director.Play();
                EditorApplication.isPaused = false;
                return;
            }

            // Opening a Timeline asset by itself does not connect it to the scene actors.
            var window = TimelineEditor.GetOrCreateWindow();
            if (window.locked && TimelineEditor.inspectedDirector != director)
            {
                EditorUtility.DisplayDialog("Replay Standoff", "Unlock the Timeline window and try again.", "OK");
                return;
            }

            Selection.activeGameObject = director.gameObject;
            window.SetTimeline(director);
            window.Focus();
            var controls = window.playbackControls;
            if (director.state == PlayState.Playing)
                controls.Pause();
            controls.GoToFirstFrame();
            controls.Play();

            // The first Timeline refresh can pause a newly created preview graph at zero.
            int updates = 0;
            EditorApplication.delayCall += () => EditorApplication.update += CheckStart;
            void CheckStart()
            {
                if (++updates < 2)
                    return;
                EditorApplication.update -= CheckStart;

                if (window == null || director == null || TimelineEditor.inspectedDirector != director ||
                    EditorApplication.isPlayingOrWillChangePlaymode || director.state == PlayState.Playing ||
                    director.time > 0)
                    return;

                controls.Play();
                if (director.state != PlayState.Playing)
                    EditorUtility.DisplayDialog("Replay Standoff", "Exit Preview in the Animation window and retry.", "OK");
            }
        }
    }
}
