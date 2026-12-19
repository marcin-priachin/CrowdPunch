using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Camera
{
    // VISION-005/006. The foundry fills the non-character pixels of the gameplay camera pass.
    internal sealed class Emberworks
    {
        internal struct Settings
        {
            internal Vector4 Yard;
            internal bool Atmosphere, Vents, Motion;
            internal float Blend;

            internal static Settings Default => new()
            {
                Yard = Vector4.one, Atmosphere = true, Vents = true, Motion = true, Blend = 1
            };
        }

#if UNITY_EDITOR
        internal static System.Func<Settings?> Preview;
#endif
        private Material material;
        private Mesh stacks;
        private Vector2 lastExtents;

        internal void Apply(HarvestPrintPass pass, HarvestCourt court, Settings settings)
        {
            if (settings.Blend <= 0) return;
            if (material == null)
            {
                var shader = Resources.Load<Shader>("Shaders/Emberworks");
                if (shader == null || !shader.isSupported) return;
                material = CoreUtils.CreateEngineMaterial(shader);
            }

            bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            bool vents = settings.Vents && !reduced;
            if (vents && (stacks == null || lastExtents != court.Extents))
            {
                CoreUtils.Destroy(stacks);
                lastExtents = court.Extents;
                stacks = EmberworksStacks.Build(lastExtents);
            }

            court.Apply(material);
            material.SetVector("_Yard", settings.Yard);
            material.SetVector("_Works", new Vector4(settings.Atmosphere ? 1 : 0, vents ? 1 : 0,
                settings.Motion && !reduced ? Time.timeSinceLevelLoad : 0, settings.Blend));
            pass.Background = material;
            pass.Scenery = vents ? stacks : null;
        }

        internal void Release()
        {
            if (material == null) return;
            CoreUtils.Destroy(stacks);
            CoreUtils.Destroy(material);
            stacks = null;
            material = null;
        }
    }
}
