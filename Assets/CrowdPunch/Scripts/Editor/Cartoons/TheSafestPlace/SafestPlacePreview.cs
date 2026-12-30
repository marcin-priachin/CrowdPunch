using System.Linq;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace CrowdPunch.Editor.Cartoons
{
    internal static class SafestPlacePreview
    {
        private static int replay;
        private const string ScenePath = "Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity";

        [MenuItem("Crowd Punch/Cartoons/Replay The Safest Place")]
        internal static void Replay()
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || SceneManager.sceneCount != 1)
            {
                EditorUtility.DisplayDialog("Replay The Safest Place", "Open The Safest Place.unity by itself first.", "OK");
                return;
            }

            var director = scene.GetRootGameObjects().Select(root => root.GetComponent<PlayableDirector>())
                .FirstOrDefault(d => d != null && d.playableAsset is TimelineAsset);
            if (director == null || !director.isActiveAndEnabled)
            {
                EditorUtility.DisplayDialog("Replay The Safest Place", "The cartoon needs its active Playable Director.", "OK");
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
                EditorUtility.DisplayDialog("Replay The Safest Place", "Unlock the Timeline window and try again.", "OK");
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

            // The first Timeline refresh can discard the initial play request at zero.
            int request = ++replay;
            int updates = 0;
            double lastTick = EditorApplication.timeSinceStartup;
            double lastAdvance = lastTick;
            double lastTime = 0;
            bool retried = false;
            EditorApplication.update += CheckPlayback;
            void CheckPlayback()
            {
                if (window == null || director == null || request != replay ||
                    EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorApplication.update -= CheckPlayback;
                    return;
                }

                if (++updates < 4) return;
                if (!retried && director.time == 0 && director.state != PlayState.Playing &&
                    (TimelineEditor.inspectedDirector == director || !TimelineEditor.inspectedDirector) &&
                    (!Selection.activeGameObject || Selection.activeGameObject == director.gameObject))
                {
                    retried = true;
                    window.SetTimeline(director);
                    controls.Play();
                }

                if (TimelineEditor.inspectedDirector != director || director.state != PlayState.Playing)
                {
                    EditorApplication.update -= CheckPlayback;
                    return;
                }

                // Some unfocused Editors still dispatch updates but suspend the Timeline clock.
                // Advance only a stalled preview, relinquishing control when Unity ticks again.
                double now = EditorApplication.timeSinceStartup;
                if (director.time != lastTime)
                    lastAdvance = now;
                else if (now - lastAdvance > 0.2 && director.playableGraph.IsValid() &&
                         !UnityEditorInternal.InternalEditorUtility.isApplicationActive)
                {
                    director.playableGraph.Evaluate(Mathf.Min(0.1f, (float)(now - lastTick)));
                    window.Repaint();
                    SceneView.RepaintAll();
                }
                lastTime = director.time;
                lastTick = now;
            }
        }
    }
}
