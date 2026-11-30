using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    // Batch the floor warnings and the active beams in one depth-tested mesh.
    internal sealed class MushroomLanePresentation : IDisposable
    {
        private static readonly Color WarningColor = new Color(.74f, .33f, 1f, .24f);
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Material material;
        private readonly List<Vector3> vertices = new List<Vector3>(256);
        private readonly List<Vector2> uv = new List<Vector2>(256);
        private readonly List<Color> colors = new List<Color>(256);
        private readonly List<int> indices = new List<int>(384);

        internal MushroomLanePresentation(Transform parent)
        {
            var go = new GameObject("Mushroom Shooter beams and warnings");
            go.transform.SetParent(parent, false);
            mesh = new Mesh { name = "Mushroom beams and warnings", indexFormat = IndexFormat.UInt32 };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            var shader = Resources.Load<Shader>("Shaders/ProjectileMushroomBeam");
            if (shader != null) renderer.sharedMaterial = material = new Material(shader);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        internal void AddBeam(in ProjectileVisualSample beam, Color ownership, bool reducedEffects)
        {
            Vector3 start = beam.Position, direction = beam.Velocity;
            Vector3 end = start + direction * beam.LaneLength;
            Vector3 horizontal = Vector3.Cross(Vector3.up, direction) * beam.Radius;
            Vector3 vertical = Vector3.up * beam.Radius;
            ownership.a = reducedEffects ? .38f : 1f;
            Strip(start, end, horizontal, ownership, 0f, 1f);
            Strip(start, end, vertical, ownership, 0f, 1f);
        }

        internal void Begin()
        {
            vertices.Clear();
            uv.Clear();
            colors.Clear();
            indices.Clear();
        }

        internal void Add(in ProjectileVisualSample warning)
        {
            Vector3 start = warning.Position, direction = warning.Velocity;
            Vector3 end = start + direction * warning.LaneLength;
            Vector3 half = Vector3.Cross(Vector3.up, direction) * warning.Radius;
            // The negative coordinate selects the flat, translucent floor warning.
            Strip(start, end, half, WarningColor, -1f, -1f);
        }

        internal void End()
        {
            if (renderer == null) return;
            renderer.enabled = vertices.Count > 0 && material != null;
            if (!renderer.enabled) return;
            mesh.Clear(false);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        private void Strip(Vector3 start, Vector3 end, Vector3 half, Color color, float left, float right)
        {
            int first = vertices.Count;
            Vertex(start - half, color, left); Vertex(end - half, color, left);
            Vertex(end + half, color, right); Vertex(start + half, color, right);
            indices.Add(first); indices.Add(first + 1); indices.Add(first + 2);
            indices.Add(first); indices.Add(first + 2); indices.Add(first + 3);
        }

        private void Vertex(Vector3 point, Color color, float across)
        {
            vertices.Add(point);
            colors.Add(color);
            uv.Add(new Vector2(across, 0f));
        }

        public void Dispose()
        {
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(mesh);
                UnityEngine.Object.Destroy(material);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                UnityEngine.Object.DestroyImmediate(material);
            }
        }
    }
}
