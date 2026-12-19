using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. Chapter Five shares the opaque source and character stencil.
    internal sealed class Ghostlight
    {
        internal struct Settings
        {
            internal Vector4 Stone;
            internal bool Sky, Lanterns, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                Stone = Vector4.one, Sky = true, Lanterns = true, Motion = true, Blend = 1
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif
        private static readonly int Fog = Shader.PropertyToID("_CrowdPunchSceneryHazeSettings");
        private static readonly int Tint = Shader.PropertyToID("_CrowdPunchDisableCameraSceneryTint");
        private static readonly int Fill = Shader.PropertyToID("_CrowdPunchCharacterShadowFill");

        private Mesh lights;
        private Material paint;
        private Scene owner;
        private string currentPath;
        private bool changedLighting;
        private Light sun;
        private Color oldColor;
        private float oldIntensity, oldFill, oldTint;
        private Vector4 oldFog;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, string scenePath, Settings settings)
        {
            if (settings.Blend <= 0) return;
            if (paint == null)
            {
                var shader = Resources.Load<Shader>("Shaders/Ghostlight");
                if (shader == null || !shader.isSupported) return;
                paint = CoreUtils.CreateEngineMaterial(shader);
            }
            if (currentPath != scenePath || !owner.isLoaded)
            {
                var scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded) return;
                CoreUtils.Destroy(lights);
                lights = MemorialLights.Build(scene, paint);
                currentPath = scenePath;
                owner = scene;
            }

            // Scope the key and fog to the gameplay camera. Keep the existing cel bands and outlines.
            changedLighting = true;
            oldFog = Shader.GetGlobalVector(Fog);
            oldTint = Shader.GetGlobalFloat(Tint);
            oldFill = Shader.GetGlobalFloat(Fill);
            sun = settings.Stone.x > 0 ? RenderSettings.sun : null;
            if (sun != null)
            {
                oldColor = sun.color;
                oldIntensity = sun.intensity;
                sun.color = Color.Lerp(oldColor, new Color(.93f, .84f, 1f), settings.Blend);
                sun.intensity = Mathf.Lerp(oldIntensity, 1.12f, settings.Blend);
                Shader.SetGlobalFloat(Fill, Mathf.Lerp(oldFill, .14f, settings.Blend));
            }
            if (settings.Sky)
            {
                // Fade the old bank out as the world-space mist takes over.
                var fog = oldFog;
                fog.z = Mathf.Lerp(fog.z, 2.85f, settings.Blend);
                fog.w = Mathf.Lerp(fog.w, 108, settings.Blend);
                Shader.SetGlobalVector(Fog, fog);
                Shader.SetGlobalFloat(Tint, 1);
            }
            bool animate = settings.Motion && !PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            court.ApplyBoundary(paint);
            paint.SetVector("_Stone", settings.Stone);
            paint.SetVector("_Night", new Vector4(settings.Sky ? 1 : 0, settings.Blend,
                animate ? Time.timeSinceLevelLoad : 0, settings.Lanterns ? 1 : 0));
            pass.Background = paint;
            pass.Scenery = settings.Lanterns ? lights : null;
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
            Shader.SetGlobalVector(Fog, oldFog);
            Shader.SetGlobalFloat(Tint, oldTint);
            Shader.SetGlobalFloat(Fill, oldFill);
            changedLighting = false;
        }

        internal void Release()
        {
            RestoreLighting();
            if (paint == null) return;
            CoreUtils.Destroy(lights);
            CoreUtils.Destroy(paint);
            lights = null;
            paint = null;
            owner = default;
            currentPath = null;
        }
    }
}
