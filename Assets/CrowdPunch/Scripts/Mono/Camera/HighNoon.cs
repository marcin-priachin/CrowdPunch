using System.Collections.Generic;
using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. Chapter Six shares the opaque source and character stencil.
    internal sealed class HighNoon
    {
        internal struct Settings
        {
            internal Vector4 CourtPaint;
            internal bool Sky, Windworks, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                CourtPaint = Vector4.one, Sky = true, Windworks = true, Motion = true, Blend = 1
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif
        private static readonly int Tint = Shader.PropertyToID("_CrowdPunchDisableCameraSceneryTint");
        private static readonly int Fill = Shader.PropertyToID("_CrowdPunchCharacterShadowFill");

        private Mesh sails;
        private Material paint;
        private Scene owner;
        private string currentPath;
        private bool changedLighting;
        private Light sun;
        private Color oldColor;
        private float oldIntensity, oldFill, oldTint;
        private readonly List<Renderer> stationary = new(7);
        private bool replacedWheel;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, string scenePath, Settings settings)
        {
            if (settings.Blend <= 0) return;
            if (paint == null)
            {
                var shader = Resources.Load<Shader>("Shaders/HighNoon");
                if (shader == null || !shader.isSupported) return;
                paint = CoreUtils.CreateEngineMaterial(shader);
            }
            if (currentPath != scenePath || !owner.isLoaded)
            {
                var scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded) return;
                CoreUtils.Destroy(sails);
                sails = CanyonWindworks.Build(scene, paint, stationary);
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
                sun.color = Color.Lerp(oldColor, new Color(1f, .944f, .86f), settings.Blend);
                sun.intensity = Mathf.Lerp(oldIntensity, 1.37f, settings.Blend);
                Shader.SetGlobalFloat(Fill, Mathf.Lerp(oldFill, .09f, settings.Blend));
            }
            if (settings.Sky) Shader.SetGlobalFloat(Tint, 1);
            // Three scenes have a static rotor baked into the scenery. Hide just its
            // renderers while this camera draws the moving replacement.
            replacedWheel = settings.Windworks && sails != null && stationary.Count > 0;
            if (replacedWheel) HideStationary(true);
            bool animate = settings.Motion && !PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            court.ApplyBoundary(paint);
            paint.SetVector("_CourtPaint", settings.CourtPaint);
            paint.SetVector("_Noon", new Vector4(settings.Sky ? 1 : 0, settings.Blend,
                animate ? Time.timeSinceLevelLoad : 0, settings.Windworks ? 1 : 0));
            pass.Background = paint;
            pass.Scenery = settings.Windworks ? sails : null;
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
            if (replacedWheel) HideStationary(false);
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
            CoreUtils.Destroy(sails);
            CoreUtils.Destroy(paint);
            stationary.Clear();
            sails = null;
            paint = null;
            owner = default;
            currentPath = null;
        }
    }
}
