using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. Chapter Seven shares the opaque source and character stencil.
    internal sealed class PolarLight
    {
        internal struct Settings
        {
            internal Vector4 CourtPaint;
            internal bool Sky, Prisms, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                CourtPaint = Vector4.one, Sky = true, Prisms = true, Motion = true, Blend = 1
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif
        private static readonly int Tint = Shader.PropertyToID("_CrowdPunchDisableCameraSceneryTint");
        private static readonly int Fill = Shader.PropertyToID("_CrowdPunchCharacterShadowFill");

        private Mesh crystals;
        private Material paint;
        private Scene owner;
        private string currentPath;
        private bool changedLighting;
        private Light sun;
        private Color oldColor;
        private float oldIntensity, oldFill, oldTint;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, string scenePath, Settings settings)
        {
            if (settings.Blend <= 0) return;
            if (paint == null)
            {
                var shader = Resources.Load<Shader>("Shaders/PolarLight");
                if (shader == null || !shader.isSupported) return;
                paint = CoreUtils.CreateEngineMaterial(shader);
            }
            if (currentPath != scenePath || !owner.isLoaded)
            {
                var scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded) return;
                CoreUtils.Destroy(crystals);
                crystals = VaultPrisms.Build(scene, paint);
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
                sun.color = Color.Lerp(oldColor, new Color(1f, .914f, .865f), settings.Blend);
                sun.intensity = Mathf.Lerp(oldIntensity, 1.26f, settings.Blend);
                Shader.SetGlobalFloat(Fill, Mathf.Lerp(oldFill, .12f, settings.Blend));
            }
            if (settings.Sky) Shader.SetGlobalFloat(Tint, 1);
            bool animate = settings.Motion && !PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            court.ApplyBoundary(paint);
            paint.SetVector("_VaultHalf", new Vector4(court.HalfSize.x, court.HalfSize.y, 0, 0));
            paint.SetVector("_CourtPaint", settings.CourtPaint);
            paint.SetVector("_Polar", new Vector4(settings.Sky ? 1 : 0, settings.Blend,
                animate ? Time.timeSinceLevelLoad : 0, settings.Prisms ? 1 : 0));
            pass.Background = paint;
            pass.Scenery = settings.Prisms ? crystals : null;
        }

        // The rock meshes live in baked subscenes. Keep the snow mask tightly scoped to
        // their XZ bounds so flames, cargo and objective meshes retain their own materials.
        // ArtLabTests compares these footprints with the saved renderers in every subscene.
        internal static void ApplyRockFootprints(Material material, string sceneName)
        {
            var rocks = new Vector4[9];
            int count = 0;
            void Rock(float x, float z, float width, float depth) =>
                rocks[count++] = new Vector4(x, z, width * .5f, depth * .5f);

            switch (sceneName)
            {
                case "Campaign_62":
                    Rock(-6, 215, 3, 7);
                    Rock(-7.82f, -9.51f, 2, 2); Rock(7.82f, 30.2f, 2, 3);
                    Rock(-7.82f, 75.3f, 2, 2); Rock(7.82f, 83.22f, 2, 2);
                    Rock(7.82f, 120.4f, 2, 3); Rock(-7.82f, 127.22f, 2, 3);
                    Rock(-7.82f, 165.5f, 2, 4); Rock(7.82f, 171.22f, 2, 4);
                    break;
                case "Campaign_63": Rock(-10, -2, 3, 10); Rock(10, 3, 3, 10); break;
                case "Campaign_64": Rock(-6, -4, 4, 3); Rock(6, 4, 4, 3); break;
                case "Campaign_65": Rock(-10, 6, 5, 10); Rock(10, 6, 5, 10); break;
                case "Campaign_66": Rock(0, -9, 3, 5); Rock(8, -15.5f, 5, 3); break;
                case "Campaign_67": Rock(-12, 10, 5, 8); Rock(12, -9, 5, 8); break;
                case "Campaign_68":
                    Rock(-17, 17, 7, 9); Rock(17, 17, 9, 7);
                    Rock(-17, -17, 9, 7); Rock(17, -17, 7, 9);
                    break;
                case "Campaign_69": Rock(10, -5, 4, 4); Rock(-10, 5, 4, 4); break;
            }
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
            Shader.SetGlobalFloat(Tint, oldTint);
            Shader.SetGlobalFloat(Fill, oldFill);
            changedLighting = false;
        }

        internal void Release()
        {
            RestoreLighting();
            if (paint == null) return;
            CoreUtils.Destroy(crystals);
            CoreUtils.Destroy(paint);
            crystals = null;
            paint = null;
            owner = default;
            currentPath = null;
        }
    }
}
