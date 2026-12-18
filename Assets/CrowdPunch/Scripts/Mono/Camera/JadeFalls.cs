using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. Reuse the character stencil and the opaque camera source.
    internal sealed class JadeFalls
    {
        internal struct Settings
        {
            internal Vector4 Stone;
            internal bool Atmosphere, Banks, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                Stone = Vector4.one, Atmosphere = true, Banks = true, Motion = true, Blend = 1
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif
        private Material material;
        private Mesh banks;
        private Scene owner;
        private string currentPath;
        private Vector2 lastCenter, lastSize;
        private bool hasWater;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, string scenePath, Settings settings)
        {
            if (settings.Blend <= 0) return;
            if (material == null)
            {
                var shader = Resources.Load<Shader>("Shaders/JadeFalls");
                if (shader == null || !shader.isSupported) return;
                material = CoreUtils.CreateEngineMaterial(shader);
            }

            bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            bool water = !reduced;
            if (banks == null || currentPath != scenePath || !owner.isLoaded || lastCenter != court.Center ||
                lastSize != court.HalfSize || hasWater != water)
            {
                var scene = SceneManager.GetSceneByPath(scenePath);
                if (!scene.isLoaded) return;
                var layout = QuarryBanks.Read(scene, court.Center, court.HalfSize);
                if (layout == null) return;
                owner = scene;
                currentPath = scenePath;
                lastCenter = court.Center;
                lastSize = court.HalfSize;
                hasWater = water;
                CoreUtils.Destroy(banks);
                banks = QuarrySpillways.Build(layout, water);
                layout.Apply(material);
            }

            court.Apply(material);
            material.SetVector("_Stone", settings.Stone);
            material.SetVector("_Gorge", new Vector4(settings.Atmosphere ? 1 : 0, settings.Blend,
                settings.Motion && !reduced ? Time.timeSinceLevelLoad : 0, 0));
            pass.Background = material;
            pass.Scenery = settings.Banks ? banks : null;
        }

        internal void Release()
        {
            if (material == null) return;
            CoreUtils.Destroy(banks);
            CoreUtils.Destroy(material);
            banks = null;
            material = null;
            owner = default;
            currentPath = null;
        }
    }
}
