using System.Linq;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

namespace CrowdPunch.Editor.Cartoons
{
    internal static class CorkPreview
    {
        private static int replay;
        private const string ScenePath = "Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity";

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 01A")]
        internal static void Replay() => PlayRange(0, 39);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 01B")]
        static void Reveal() => PlayRange(39, 90);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 01A + 01B")]
        static void Together() => PlayRange(0, 90);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 02")]
        static void TestFire() => PlayRange(90, 180);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 02")]
        static void Sequence() => PlayRange(0, 180);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 03")]
        static void HighFive() => PlayRange(180, 270);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 03")]
        static void FullSequence() => PlayRange(0, 270);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 04")]
        static void Likeness() => PlayRange(270, 330);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 04")]
        static void ThroughLikeness() => PlayRange(0, 330);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 05")]
        static void Inhale() => PlayRange(330, 420);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 05")]
        static void ThroughInhale() => PlayRange(0, 420);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 06")]
        static void Plug() => PlayRange(420, 480);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 06")]
        static void ThroughPlug() => PlayRange(0, 480);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 07")]
        static void Misfire() => PlayRange(480, 570);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 07")]
        static void ThroughMisfire() => PlayRange(0, 570);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 08")]
        static void Balloon() => PlayRange(570, 660);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 08")]
        static void ThroughBalloon() => PlayRange(0, 660);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 09")]
        static void Cross() => PlayRange(660, 720);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 09")]
        static void ThroughCross() => PlayRange(0, 720);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 10")]
        static void Detonate() => PlayRange(720, 744);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 10")]
        static void ThroughDetonation() => PlayRange(0, 744);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay 11")]
        static void Aftermath() => PlayRange(744, 780);

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Replay through 11")]
        static void ThroughAftermath() => PlayRange(0, 780);

        static void PlayRange(int first, int end)
        {
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded || SceneManager.sceneCount != 1)
            {
                EditorUtility.DisplayDialog("Replay Put a Cork in It!", "Open Put a Cork in It!.unity by itself first.", "OK");
                return;
            }

            var director = scene.GetRootGameObjects().Select(root => root.GetComponent<PlayableDirector>())
                .FirstOrDefault(d => d != null && d.playableAsset is TimelineAsset);
            if (director == null || !director.isActiveAndEnabled)
            {
                EditorUtility.DisplayDialog("Replay Put a Cork in It!", "The cartoon needs its active Playable Director.", "OK");
                return;
            }

            if (Application.isPlaying)
            {
                director.time = first / 60d;
                director.Play();
                EditorApplication.isPaused = false;
                return;
            }

            // Opening a Timeline asset by itself does not connect it to the scene actors.
            var window = TimelineEditor.GetOrCreateWindow();
            if (window.locked && TimelineEditor.inspectedDirector != director)
            {
                EditorUtility.DisplayDialog("Replay Put a Cork in It!", "Unlock the Timeline window and try again.", "OK");
                return;
            }

            Selection.activeGameObject = director.gameObject;
            window.SetTimeline(director);
            window.Focus();
            var controls = window.playbackControls;
            if (director.state == PlayState.Playing)
                controls.Pause();
            controls.SetCurrentFrame(first);
            controls.Play();

            // The first Timeline refresh can discard the initial play request at zero.
            int request = ++replay;
            int updates = 0;
            double lastTick = EditorApplication.timeSinceStartup;
            double lastAdvance = lastTick;
            double lastTime = first / 60d;
            bool waitingForStart = true;
            EditorApplication.update += CheckPlayback;
            void CheckPlayback()
            {
                if (window == null || director == null || request != replay ||
                    EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    EditorApplication.update -= CheckPlayback;
                    return;
                }

                if (director.time > first / 60d) waitingForStart = false;
                if (++updates < 4) return;
                if (waitingForStart && director.time <= first / 60d && director.state != PlayState.Playing &&
                    (TimelineEditor.inspectedDirector == director || !TimelineEditor.inspectedDirector) &&
                    (!Selection.activeGameObject || Selection.activeGameObject == director.gameObject))
                {
                    waitingForStart = false;
                    window.SetTimeline(director);
                    controls.SetCurrentFrame(first);
                    controls.Play();
                }

                if (TimelineEditor.inspectedDirector != director || director.state != PlayState.Playing)
                {
                    EditorApplication.update -= CheckPlayback;
                    return;
                }

                if (director.time + 1e-6 < first / 60d || director.time >= end / 60d)
                    controls.SetCurrentFrame(first);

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
