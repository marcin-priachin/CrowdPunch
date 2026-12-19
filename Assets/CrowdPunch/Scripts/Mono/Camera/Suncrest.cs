using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006, FINALE-007. The opaque pass leaves warning and impact effects above the paint.
    internal sealed class Suncrest
    {
        internal const string ScenePath = "Assets/CrowdPunch/Scenes/Campaign/Campaign_81.unity";
        internal const string ShaderResource = "Shaders/Suncrest";
        internal const string WraithResource = "SuncrestWraith";

        internal struct Settings
        {
            internal Vector4 CourtPaint;
            internal bool Sky, Arches, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                CourtPaint = Vector4.one, Sky = true, Arches = true, Motion = true, Blend = 1f
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif

        private static readonly int Tint = Shader.PropertyToID("_CrowdPunchDisableCameraSceneryTint");
        private static readonly int Fill = Shader.PropertyToID("_CrowdPunchCharacterShadowFill");

        private Material paint;
        private Mesh gallery;
        private Scene owner;
        private SkinnedMeshRenderer wraith;
        private Material wraithRim, originalWraith;
        private Light sun;
        private Color oldColor;
        private float oldIntensity, oldFill, oldTint;
        private bool scoped;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, Settings settings)
        {
            if (settings.Blend <= 0f) return;
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.isLoaded) return;
            if (owner != scene) Release();
            if (paint == null)
            {
                var shader = Resources.Load<Shader>(ShaderResource);
                if (shader == null || !shader.isSupported) return;
                paint = CoreUtils.CreateEngineMaterial(shader);
                gallery = SuncrestGallery.Build(scene, paint);
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        if (skin.name == "Wraith") wraith = skin;
                wraithRim = Resources.Load<Material>(WraithResource);
                owner = scene;
            }

            bool light = settings.CourtPaint.x > 0;
            scoped = true;
            oldTint = Shader.GetGlobalFloat(Tint);
            oldFill = Shader.GetGlobalFloat(Fill);
            if (settings.Sky) Shader.SetGlobalFloat(Tint, 1);
            sun = light ? RenderSettings.sun : null;
            if (sun != null)
            {
                oldColor = sun.color;
                oldIntensity = sun.intensity;
                sun.color = Color.Lerp(oldColor, new Color(1f, .946f, .844f), settings.Blend);
                sun.intensity = Mathf.Lerp(oldIntensity, 1.38f, settings.Blend);
                Shader.SetGlobalFloat(Fill, Mathf.Lerp(oldFill, .18f, settings.Blend));
            }
            if (light && wraith != null && wraithRim != null)
            {
                // The authored rim material keeps the local keyword variant in player builds.
                originalWraith = wraith.sharedMaterial;
                wraith.sharedMaterial = wraithRim;
            }
            bool animate = settings.Motion && !PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            court.ApplyBoundary(paint);
            paint.SetVector("_CourtPaint", settings.CourtPaint);
            paint.SetVector("_Suncrest", new Vector4(settings.Sky ? 1 : 0, settings.Blend,
                animate ? Time.timeSinceLevelLoad : 0, settings.Arches ? 1 : 0));
            pass.Background = paint;
            pass.Scenery = settings.Arches ? gallery : null;
        }

        internal void RestoreLighting()
        {
            if (!scoped) return;
            if (wraith != null && wraithRim != null && wraith.sharedMaterial == wraithRim)
                wraith.sharedMaterial = originalWraith;
            originalWraith = null;
            Shader.SetGlobalFloat(Tint, oldTint);
            Shader.SetGlobalFloat(Fill, oldFill);
            if (sun != null)
            {
                sun.color = oldColor;
                sun.intensity = oldIntensity;
            }
            sun = null;
            scoped = false;
        }

        internal void Release()
        {
            RestoreLighting();
            CoreUtils.Destroy(paint);
            CoreUtils.Destroy(gallery);
            paint = null;
            gallery = null;
            wraith = null;
            wraithRim = null;
            owner = default;
        }
    }
}
