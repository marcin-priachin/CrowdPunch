using System;
using System.IO;
using System.Linq;
using CrowdPunch.Editor.Marketing;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    internal sealed class SafestPlaceExport : IDisposable
    {
        const string Look = "Reviews/The Safest Place/Standoff.json";
        const string Folder = "Library/SafestPlace";
        static SafestPlaceExport active;
        readonly RenderPipelineAsset previous = QualitySettings.renderPipeline;
        readonly Vector3 splits = new(.105f, .239f, .50f);
        RenderPipelineAsset profile;
        MarketingComposition art;
        SafestPlaceFrame shot;
        Component sunData;
        int[] frames;
        int index;

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 01 (frames 0-89)")]
        static void RenderShot() => Start(Enumerable.Range(0, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 01)")]
        static void CheckPoses() => Start(new[] { 0, 24, 34, 41, 60, 72, 77, 89 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 02 (frames 90-179)")]
        static void RenderMarch() => Start(Enumerable.Range(90, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 02)")]
        static void CheckMarch() => Start(new[] { 90, 101, 114, 121, 130, 144, 162, 179 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 03 (frames 180-329)")]
        static void RenderLineup() => Start(Enumerable.Range(180, 150).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 03)")]
        static void CheckLineup() => Start(new[] { 180, 194, 206, 221, 231, 252, 266, 282, 300, 317, 329 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 04 (frames 330-389)")]
        static void RenderReveal() => Start(Enumerable.Range(330, 60).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 04)")]
        static void CheckReveal() => Start(new[] { 330, 342, 352, 360, 370, 380, 389 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 05 (frames 390-479)")]
        static void RenderCast() => Start(Enumerable.Range(390, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 05)")]
        static void CheckCast() => Start(new[] { 390, 405, 416, 422, 428, 438, 449, 460, 479 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 06A (frames 480-506)")]
        static void RenderDodge() => Start(Enumerable.Range(480, 27).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 06A)")]
        static void CheckDodge() => Start(new[] { 480, 487, 491, 494, 498, 502, 506 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 06B (frames 507-533)")]
        static void RenderLookBack() => Start(Enumerable.Range(507, 27).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 06B)")]
        static void CheckLookBack() => Start(new[] { 507, 510, 514, 519, 523, 527, 533 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 06C (frames 534-569)")]
        static void RenderShrug() => Start(Enumerable.Range(534, 36).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 06C)")]
        static void CheckShrug() => Start(new[] { 534, 539, 544, 548, 553, 559, 563, 566, 569 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 07 (frames 570-641)")]
        static void RenderAtEase() => Start(Enumerable.Range(570, 72).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 07)")]
        static void CheckAtEase() => Start(new[] { 570, 577, 587, 596, 604, 615, 622, 627, 633, 641 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 08 (frames 642-689)")]
        static void RenderChain() => Start(Enumerable.Range(642, 48).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 08)")]
        static void CheckChain() => Start(new[] { 642, 648, 651, 654, 660, 666, 669, 672, 680, 686, 689 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 09 (frames 690-749)")]
        static void RenderCover() => Start(Enumerable.Range(690, 60).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 09)")]
        static void CheckCover() => Start(new[] { 690, 697, 702, 707, 714, 720, 749 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 10A (frames 750-779)")]
        static void RenderCrash() => Start(Enumerable.Range(750, 30).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 10A)")]
        static void CheckCrash() => Start(new[] { 750, 752, 755, 760, 766, 772, 779 });

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Render shot 10B (frames 780-827)")]
        static void RenderScratch() => Start(Enumerable.Range(780, 48).ToArray());

        [MenuItem("Crowd Punch/Cartoons/The Safest Place/Check poses (shot 10B)")]
        static void CheckScratch() => Start(new[] { 780, 787, 795, 800, 805, 810, 816, 823, 827 });

        static void Start(int[] frames)
        {
            if (active != null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            active = new SafestPlaceExport { frames = frames, index = -3 };
            try
            {
                active.Prepare();
                AssemblyReloadEvents.beforeAssemblyReload += active.Dispose;
                EditorApplication.quitting += active.Dispose;
                EditorApplication.update += active.Tick;
            }
            catch
            {
                active.Dispose();
                throw;
            }
        }

        // The marketing assembly has no URP dependency. Match the first film's export
        // profile on a transient copy and the preview scene's own directional light.
        static void High(SerializedObject settings)
        {
            var quality = settings.FindProperty("m_SoftShadowQuality");
            int high = Array.IndexOf(quality.enumNames, "High");
            if (high < 0) throw new InvalidOperationException("High soft shadows unavailable.");
            quality.enumValueIndex = high;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        void Prepare()
        {
            Directory.CreateDirectory(Folder + "/01");
            Directory.CreateDirectory(Folder + "/02");
            Directory.CreateDirectory(Folder + "/03");
            Directory.CreateDirectory(Folder + "/04");
            Directory.CreateDirectory(Folder + "/05");
            Directory.CreateDirectory(Folder + "/06A");
            Directory.CreateDirectory(Folder + "/06B");
            Directory.CreateDirectory(Folder + "/06C");
            Directory.CreateDirectory(Folder + "/07");
            Directory.CreateDirectory(Folder + "/08");
            Directory.CreateDirectory(Folder + "/09");
            Directory.CreateDirectory(Folder + "/10A");
            Directory.CreateDirectory(Folder + "/10B");
            art = CartoonLook.Create(File.ReadAllText(Look));
            shot = new SafestPlaceFrame();
            profile = Object.Instantiate(GraphicsSettings.currentRenderPipeline);
            profile.hideFlags = HideFlags.HideAndDontSave;
            using var settings = new SerializedObject(profile);
            settings.FindProperty("m_MainLightShadowmapResolution").intValue = 8192;
            settings.FindProperty("m_ShadowCascadeCount").intValue = 4;
            settings.FindProperty("m_Cascade4Split").vector3Value = splits;
            settings.FindProperty("m_SoftShadowsSupported").boolValue = true;
            High(settings);
            var sun = shot.Sun;
            sun.shadows = LightShadows.Soft;
            var type = TypeCache.GetTypesDerivedFrom<MonoBehaviour>()
                .Single(t => t.FullName == "UnityEngine.Rendering.Universal.UniversalAdditionalLightData");
            sunData = sun.GetComponent(type);
            if (!sunData) sunData = sun.gameObject.AddComponent(type);
            using var light = new SerializedObject(sunData);
            High(light);
            QualitySettings.renderPipeline = profile;
        }

        void Verify()
        {
            using var pipeline = new SerializedObject(profile);
            using var light = new SerializedObject(sunData);
            if (GraphicsSettings.currentRenderPipeline != profile ||
                pipeline.FindProperty("m_MainLightShadowmapResolution").intValue != 8192 ||
                pipeline.FindProperty("m_ShadowCascadeCount").intValue != 4 ||
                pipeline.FindProperty("m_Cascade4Split").vector3Value != splits ||
                !pipeline.FindProperty("m_SoftShadowsSupported").boolValue ||
                pipeline.FindProperty("m_SoftShadowQuality").intValue != 3 ||
                light.FindProperty("m_SoftShadowQuality").intValue != 3 || shot.Sun.shadows != LightShadows.Soft)
                throw new InvalidOperationException("Filtered shadow profile inactive.");
        }

        void Tick()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) { Dispose(); return; }
                if (index < -1) { index++; return; }
                Verify();
                int frame = index < 0 ? 1 : frames[index];
                var image = shot.Render(art, frame, 1920, false);
                try
                {
                    if (image.width != 1080 || image.height != 1920)
                        throw new InvalidOperationException("Unexpected portrait size.");
                    if (index >= 0)
                    {
                        string shotId = frame < 90 ? "01" : frame < 180 ? "02" : frame < 330 ? "03" :
                            frame < 390 ? "04" : frame < 480 ? "05" : frame < 507 ? "06A" :
                            frame < 534 ? "06B" : frame < 570 ? "06C" : frame < 642 ? "07" :
                            frame < 690 ? "08" : frame < 750 ? "09" : frame < 780 ? "10A" : "10B";
                        File.WriteAllBytes($"{Folder}/{shotId}/{frame:000}.png", image.EncodeToPNG());
                    }
                }
                finally { Object.DestroyImmediate(image); }
                if (++index == frames.Length) Dispose();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            EditorApplication.update -= Tick;
            EditorApplication.quitting -= Dispose;
            AssemblyReloadEvents.beforeAssemblyReload -= Dispose;
            active = null;
            if (profile && QualitySettings.renderPipeline == profile)
                QualitySettings.renderPipeline = previous;
            try { shot?.Dispose(); }
            finally
            {
                if (art) Object.DestroyImmediate(art);
                if (profile) Object.DestroyImmediate(profile);
            }
        }
    }
}
