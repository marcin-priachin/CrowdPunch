using System;
using CrowdPunch.Systems.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    internal sealed class ProjectileHaloPresentation : IDisposable
    {
        private readonly CombatSpriteMesh batch;
        private readonly Material material;
        private readonly MeshRenderer renderer;
        private Vector3 viewRight, viewUp;
        private bool hasView;

        public ProjectileHaloPresentation(Transform parent, Shader shader)
        {
            batch = new CombatSpriteMesh("Projectile head halos");
            material = new Material(shader) { name = "Projectile head glow" };
            material.SetFloat("_Halo", 1f);
            var go = new GameObject("Projectile head halos");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = batch.Mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.sortingOrder = -1;
            renderer.enabled = false;
        }

        public void Begin(Transform view)
        {
            batch.Clear();
            hasView = view != null;
            if (!hasView) return;
            viewRight = view.right;
            viewUp = view.up;
        }

        public void Add(Vector3 position, float radius, Color color)
        {
            if (hasView) batch.Billboard(position, viewRight, viewUp, radius, color);
        }

        public void End()
        {
            if (renderer != null) renderer.enabled = batch.Upload();
        }

        public void Dispose()
        {
            batch.Dispose();
            if (Application.isPlaying) UnityEngine.Object.Destroy(material);
            else UnityEngine.Object.DestroyImmediate(material);
        }
    }
}
