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
    internal sealed class CorkExport : IDisposable
    {
        const string Look = "Reviews/Put a Cork in It!/Standoff.json";
        const string Folder = "Library/Cork";
        static CorkExport active;
        readonly RenderPipelineAsset previous = QualitySettings.renderPipeline;
        readonly Vector3 splits = new(.105f, .239f, .50f);
        RenderPipelineAsset profile;
        Object depthRenderer;
        MarketingComposition art;
        CorkFrame shot;
        Component sunData;
        int[] frames;
        int index;

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 01A")]
        static void Render() => Start(Enumerable.Range(0, 39).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 01A")]
        static void Check() => Start(new[] { 38, 0, 20, 13 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 01B")]
        static void Pullback() => Start(Enumerable.Range(39, 51).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 01B")]
        static void CheckPullback() => Start(new[] { 89, 38, 39, 42, 48, 54, 60, 67, 75 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 02")]
        static void Fire() => Start(Enumerable.Range(90, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 02")]
        static void CheckFire() => Start(new[] { 146, 90, 110, 125, 140, 141, 143, 152, 155, 156, 165, 179, 89 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 03")]
        static void HighFive() => Start(Enumerable.Range(180, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 03")]
        static void CheckHighFive() => Start(new[] { 214, 180, 190, 201, 208, 212, 213, 215, 218, 223, 230, 240, 250, 269, 179 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 04")]
        static void Likeness() => Start(Enumerable.Range(270, 60).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 04")]
        static void CheckLikeness() => Start(new[] { 309, 270, 275, 279, 282, 287, 288, 293, 300, 315, 323, 329, 269 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 05")]
        static void Inhale() => Start(Enumerable.Range(330, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 05")]
        static void CheckInhale() => Start(new[] { 413, 330, 339, 348, 355, 362, 368, 374, 382, 390, 397, 402, 406, 419, 329 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 06")]
        static void Plug() => Start(Enumerable.Range(420, 60).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 06")]
        static void CheckPlug() => Start(new[] { 479, 420, 427, 435, 440, 446, 451, 454, 457, 460, 463, 466, 469, 473, 419 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 07")]
        static void Misfire() => Start(Enumerable.Range(480, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 07")]
        static void CheckMisfire() => Start(new[] { 569, 479, 480, 488, 494, 499, 504, 510, 518, 525, 530, 536, 541, 552, 558, 562 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 08")]
        static void Balloon() => Start(Enumerable.Range(570, 90).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 08")]
        static void CheckBalloon() => Start(new[] { 659, 570, 576, 585, 593, 603, 614, 625, 636, 647 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 09")]
        static void Cross() => Start(Enumerable.Range(660, 60).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 09")]
        static void CheckCross() => Start(new[] { 719, 660, 669, 676, 682, 690, 695, 699, 704 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 10")]
        static void Detonate() => Start(Enumerable.Range(720, 24).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 10")]
        static void CheckDetonation() => Start(new[] { 743, 720, 721, 724, 727, 732, 736, 740 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Render 11")]
        static void Aftermath() => Start(Enumerable.Range(744, 36).ToArray());

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Check 11")]
        static void CheckAftermath() => Start(new[] { 779, 744, 759, 762, 766, 770, 774 });

        [MenuItem("Crowd Punch/Cartoons/Put a Cork in It!/Cancel render")]
        static void Cancel() => active?.Dispose();

        static void Start(int[] frames)
        {
            if (active != null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            active = new CorkExport { frames = frames, index = -3 };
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
            Directory.CreateDirectory(Folder + "/01A");
            Directory.CreateDirectory(Folder + "/01B");
            Directory.CreateDirectory(Folder + "/02");
            Directory.CreateDirectory(Folder + "/03");
            Directory.CreateDirectory(Folder + "/04");
            Directory.CreateDirectory(Folder + "/05");
            Directory.CreateDirectory(Folder + "/06");
            Directory.CreateDirectory(Folder + "/07");
            Directory.CreateDirectory(Folder + "/08");
            Directory.CreateDirectory(Folder + "/09");
            Directory.CreateDirectory(Folder + "/10");
            Directory.CreateDirectory(Folder + "/11");
            art = CartoonLook.Create(File.ReadAllText(Look));
            shot = new CorkFrame();
            profile = Object.Instantiate(GraphicsSettings.currentRenderPipeline);
            profile.hideFlags = HideFlags.HideAndDontSave;
            using var settings = new SerializedObject(profile);
            // The game's soft particles sample the opaque depth buffer. The regular
            // editor renderer copies depth only after transparents have finished.
            if (frames.Any(f => f >= 720 && f < 744))
            {
                var slot = settings.FindProperty("m_RendererDataList").GetArrayElementAtIndex(0);
                depthRenderer = Object.Instantiate(slot.objectReferenceValue);
                depthRenderer.hideFlags = HideFlags.HideAndDontSave;
                using var rendererSettings = new SerializedObject(depthRenderer);
                rendererSettings.FindProperty("m_CopyDepthMode").intValue = 0; // AfterOpaques
                rendererSettings.ApplyModifiedPropertiesWithoutUndo();
                slot.objectReferenceValue = depthRenderer;
                settings.FindProperty("m_RequireDepthTexture").boolValue = true;
            }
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
                var image = shot.Render(art, frame);
                try
                {
                    if (image.width != 1080 || image.height != 1920)
                        throw new InvalidOperationException("Unexpected portrait size.");
                    if (index >= 0)
                    {
                        string shotId = frame < 39 ? "01A" : frame < 90 ? "01B" : frame < 180 ? "02" :
                            frame < 270 ? "03" : frame < 330 ? "04" : frame < 420 ? "05" : frame < 480 ? "06" :
                            frame < 570 ? "07" : frame < 660 ? "08" : frame < 720 ? "09" : frame < 744 ? "10" : "11";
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
                if (depthRenderer) Object.DestroyImmediate(depthRenderer);
            }
        }
    }
}
