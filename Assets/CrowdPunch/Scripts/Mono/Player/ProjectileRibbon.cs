using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    internal sealed class ProjectileRibbon
    {
        private const int MaxSamples = 64;
        private static readonly AnimationCurve Width = new AnimationCurve(
            new Keyframe(0, 1f), new Keyframe(.32f, .92f), new Keyframe(.72f, .57f), new Keyframe(1f, .14f));
        private static readonly AnimationCurve OrbWidth = new AnimationCurve(
            new Keyframe(0, .66f), new Keyframe(.16f, .76f), new Keyframe(.48f, .58f), new Keyframe(1f, .06f));
        private static readonly int OrbBlendLength = Shader.PropertyToID("_OrbBlendLength");

        private readonly LineRenderer renderer;
        private readonly float lifetime;
        private readonly MaterialPropertyBlock orbProperties;
        private readonly Vector3[] positions = new Vector3[MaxSamples];
        private readonly double[] sampleTimes = new double[MaxSamples];
        private int count;

        public ProjectileRibbon(Transform parent, string name, Material material, float lifetime, bool blendIntoOrb = false)
        {
            this.lifetime = lifetime;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            renderer = go.AddComponent<LineRenderer>();
            renderer.useWorldSpace = true;
            renderer.alignment = LineAlignment.View;
            renderer.sharedMaterial = material;
            renderer.textureMode = LineTextureMode.Stretch;
            renderer.widthCurve = blendIntoOrb ? OrbWidth : Width;
            if (blendIntoOrb)
            {
                orbProperties = new MaterialPropertyBlock();
                renderer.numCornerVertices = 2;
            }
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Clear();
        }

        public void Show(Vector3 position, double time, float diameter, Color color, bool reset)
        {
            if (reset) count = 0;

            // Keep the newest point first so the shader and width curve start at the live core.
            double cutoff = time - lifetime;
            while (count > 0 && sampleTimes[count - 1] < cutoff) count--;
            if (count == 0 || positions[0] != position)
            {
                int retained = Mathf.Min(count, MaxSamples - 1);
                Array.Copy(positions, 0, positions, 1, retained);
                Array.Copy(sampleTimes, 0, sampleTimes, 1, retained);
                positions[0] = position;
                sampleTimes[0] = time;
                count = retained + 1;
            }

            renderer.positionCount = count;
            renderer.SetPositions(positions);
            renderer.widthMultiplier = diameter;
            renderer.startColor = color;
            renderer.endColor = color;
            if (orbProperties != null && count > 1)
            {
                float length = 0f;
                for (int i = 1; i < count; i++) length += Vector3.Distance(positions[i - 1], positions[i]);
                // U is stretched along the whole trail. Keep the blend about one orb radius
                // long as the flight history grows or the shot changes speed on return.
                orbProperties.SetFloat(OrbBlendLength, diameter * .675f / Mathf.Max(.001f, length));
                renderer.SetPropertyBlock(orbProperties);
            }
            renderer.enabled = true;
        }

        public void Clear()
        {
            count = 0;
            renderer.positionCount = 0;
            renderer.enabled = false;
        }
    }
}
