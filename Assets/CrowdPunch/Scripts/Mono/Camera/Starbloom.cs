using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. Paint the court before transparents, leaving the character stencil intact.
    internal sealed class Starbloom
    {
        internal struct Settings
        {
            internal Vector4 Stone;
            internal bool Sky, Instruments, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                Stone = Vector4.one, Sky = true, Instruments = true, Motion = true, Blend = 1
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif
        private static readonly int Fog = Shader.PropertyToID("_CrowdPunchSceneryHazeSettings");
        private static readonly int Tint = Shader.PropertyToID("_CrowdPunchDisableCameraSceneryTint");
        private Material paint;
        private Mesh mobiles;
        private Scene owner;
        private string currentPath;
        private Vector4 previousFog;
        private float previousTint;
        private bool changedFog;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, string scenePath, Settings settings)
        {
            if (settings.Blend <= 0) return;
            if (paint == null)
            {
                var shader = Resources.Load<Shader>("Shaders/Starbloom");
                if (shader == null || !shader.isSupported) return;
                paint = CoreUtils.CreateEngineMaterial(shader);
            }
            if (currentPath != scenePath || !owner.isLoaded)
            {
                var scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded) return;
                CoreUtils.Destroy(mobiles);
                mobiles = ObservatoryOrreries.Build(scene, paint);
                currentPath = scenePath;
                owner = scene;
            }

            if (settings.Sky)
            {
                // Reveal the upper gallery before opaques draw. Other cameras keep the scene's haze.
                previousFog = Shader.GetGlobalVector(Fog);
                previousTint = Shader.GetGlobalFloat(Tint);
                var fog = previousFog;
                fog.z = Mathf.Lerp(fog.z, 2.4f, settings.Blend);
                fog.w = Mathf.Lerp(fog.w, 85f, settings.Blend);
                Shader.SetGlobalVector(Fog, fog);
                Shader.SetGlobalFloat(Tint, 1);
                changedFog = true;
            }
            bool animate = settings.Motion && !PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            court.ApplyBoundary(paint);
            paint.SetVector("_Stone", settings.Stone);
            paint.SetVector("_Garden", new Vector4(settings.Sky ? 1 : 0, settings.Blend,
                animate ? Time.timeSinceLevelLoad : 0, 0));
            pass.Background = paint;
            pass.Scenery = settings.Instruments ? mobiles : null;
        }

        internal void RestoreFog()
        {
            if (!changedFog) return;
            Shader.SetGlobalVector(Fog, previousFog);
            Shader.SetGlobalFloat(Tint, previousTint);
            changedFog = false;
        }

        internal void Release()
        {
            RestoreFog();
            if (paint == null) return;
            CoreUtils.Destroy(mobiles);
            CoreUtils.Destroy(paint);
            paint = null;
            mobiles = null;
            owner = default;
            currentPath = null;
        }
    }
}
