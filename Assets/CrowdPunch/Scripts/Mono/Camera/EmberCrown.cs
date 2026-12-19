using System.Collections.Generic;
using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. Chapter Eight shares the opaque source and character stencil.
    internal sealed class EmberCrown
    {
        internal struct Settings
        {
            internal Vector4 CourtPaint;
            internal bool Sky, Standards, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                CourtPaint = Vector4.one, Sky = true, Standards = true, Motion = true, Blend = 1
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif
        private static readonly int Tint = Shader.PropertyToID("_CrowdPunchDisableCameraSceneryTint");
        private static readonly int Fill = Shader.PropertyToID("_CrowdPunchCharacterShadowFill");

        private Mesh regalia;
        private Material paint;
        private Scene owner;
        private string currentPath;
        private bool changedLighting;
        private Light sun;
        private Color oldColor;
        private float oldIntensity, oldFill, oldTint;
        private readonly List<Renderer> stationary = new(70);
        private bool replaced;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, string scenePath, Settings settings)
        {
            if (settings.Blend <= 0) return;
            if (paint == null)
            {
                var shader = Resources.Load<Shader>("Shaders/EmberCrown");
                if (shader == null || !shader.isSupported) return;
                paint = CoreUtils.CreateEngineMaterial(shader);
            }
            if (currentPath != scenePath || !owner.isLoaded)
            {
                var scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded) return;
                CoreUtils.Destroy(regalia);
                regalia = CitadelStandards.Build(scene, paint, stationary);
                ApplyRockFootprints(paint, scene.name);
                currentPath = scenePath;
                owner = scene;
            }

            // Scope the key and scenery tint to the gameplay camera. Keep the existing cel bands and outlines.
            changedLighting = true;
            oldTint = Shader.GetGlobalFloat(Tint);
            oldFill = Shader.GetGlobalFloat(Fill);
            sun = settings.CourtPaint.x > 0 ? RenderSettings.sun : null;
            if (sun != null)
            {
                oldColor = sun.color;
                oldIntensity = sun.intensity;
                sun.color = Color.Lerp(oldColor, new Color(1f, .891f, .782f), settings.Blend);
                sun.intensity = Mathf.Lerp(oldIntensity, 1.32f, settings.Blend);
                Shader.SetGlobalFloat(Fill, Mathf.Lerp(oldFill, .145f, settings.Blend));
            }
            if (settings.Sky) Shader.SetGlobalFloat(Tint, 1);
            // Hide only the rigid fields and seals while this camera draws their moving replacements.
            replaced = settings.Standards && regalia != null && stationary.Count > 0;
            if (replaced) HideStationary(true);
            bool animate = settings.Motion && !PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            court.ApplyBoundary(paint);
            paint.SetVector("_CourtPaint", settings.CourtPaint);
            paint.SetVector("_Ember", new Vector4(settings.Sky ? 1 : 0, settings.Blend,
                animate ? Time.timeSinceLevelLoad : 0, settings.Standards ? 1 : 0));
            pass.Background = paint;
            pass.Scenery = settings.Standards ? regalia : null;
        }

        // The cover meshes are baked into the encounter. Keep the basalt treatment
        // inside their footprints, away from objectives and heated paving. ArtLabTests
        // checks the sizes, positions and rotations against every saved subscene.
        internal static void ApplyRockFootprints(Material material, string sceneName)
        {
            var rocks = new Vector4[12];
            int count = 0;
            void Rock(float x, float z, float width, float depth) =>
                rocks[count++] = new Vector4(x, z, width * .5f, depth * .5f);

            switch (sceneName)
            {
                case "Campaign_71": Rock(12, 16, 5, 5); break;
                case "Campaign_72":
                    Rock(-8, 11, 4, 3); Rock(9, -8, 4, 4);
                    Rock(11, 15.5f, 5, 3); Rock(-10, -15.5f, 4, 3);
                    break;
                case "Campaign_73": Rock(-11, 10, 4, 12); Rock(11, -8, 4, 12); break;
                case "Campaign_74":
                    Rock(-5, 268, 4, 6); Rock(5, 278, 4, 6);
                    Rock(-8.28f, -10.86f, 2, 2); Rock(8.28f, 28.95f, 2, 3);
                    Rock(-8.28f, 76.1f, 2, 2); Rock(8.28f, 84.38f, 2, 2);
                    Rock(8.28f, 123.25f, 2, 3); Rock(-8.28f, 130.38f, 2, 3);
                    Rock(-8.28f, 170.4f, 2, 4); Rock(8.28f, 176.38f, 2, 4);
                    Rock(8.28f, 217.55f, 2, 5); Rock(-8.28f, 222.38f, 2, 5);
                    break;
                case "Campaign_75":
                    Rock(-7, 23, 4, 7); Rock(7, 12, 4, 7);
                    Rock(-7, 1, 4, 7); Rock(7, -10, 4, 7);
                    break;
                case "Campaign_76":
                    Rock(-6, -6, 4, 3); Rock(6, 5, 4, 3);
                    Rock(0, 16, 8, 2); Rock(-5.5f, 10, 3, 4);
                    break;
                case "Campaign_77": Rock(-6, 18, 4, 18); Rock(6, -7, 4, 18); break;
                case "Campaign_78":
                    Rock(-18, 15, 8, 6); Rock(-23, 7, 5, 8); Rock(-18, -1, 8, 6);
                    Rock(18, -15, 8, 6); Rock(23, -7, 5, 8); Rock(18, 1, 8, 6);
                    break;
                case "Campaign_79": Rock(0, 29, 6, 4); break;
            }
            float yaw = sceneName == "Campaign_73" ? 22 * Mathf.Deg2Rad : 0;
            material.SetVector("_RockTurn", new Vector4(Mathf.Cos(yaw), Mathf.Sin(yaw), 0, 0));
            material.SetVectorArray("_Rocks", rocks);
            material.SetInt("_RockCount", count);
        }

        internal void RestoreLighting()
        {
            if (!changedLighting) return;
            if (sun != null)
            {
                sun.color = oldColor;
                sun.intensity = oldIntensity;
                sun = null;
            }
            if (replaced) HideStationary(false);
            Shader.SetGlobalFloat(Tint, oldTint);
            Shader.SetGlobalFloat(Fill, oldFill);
            changedLighting = false;
        }

        private void HideStationary(bool hidden)
        {
            foreach (var part in stationary)
                if (part != null) part.forceRenderingOff = hidden;
        }

        internal void Release()
        {
            RestoreLighting();
            if (paint == null) return;
            CoreUtils.Destroy(regalia);
            CoreUtils.Destroy(paint);
            stationary.Clear();
            regalia = null;
            paint = null;
            owner = default;
            currentPath = null;
        }
    }
}
