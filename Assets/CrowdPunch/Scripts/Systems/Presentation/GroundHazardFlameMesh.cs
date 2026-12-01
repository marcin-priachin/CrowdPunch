using System;
using System.Collections.Generic;
using CrowdPunch.Utilities;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Systems.Presentation
{
    // GROUND-007: every active tongue is a closed mesh anchored inside its hazard sample.
    internal sealed class GroundHazardFlameMesh : IDisposable
    {
        private const int Sides = 10;
        private const int Rings = 6;
        private const int TongueVertices = Sides * Rings + 2;
        private const int TongueIndices = Sides * Rings * 6;
        private const int MaximumFlames = 512;
        private static readonly int GroundFlameProperty = Shader.PropertyToID("_GroundFlame");
        private static readonly Vector2[] Ring = CreateRing();
        private static readonly Vector2[] Profile =
        {
            new(.00f, .52f), new(.13f, .79f), new(.30f, .92f),
            new(.49f, .79f), new(.68f, .51f), new(.85f, .25f)
        };

        private readonly Mesh mesh = new() { name = "Ground hazard rounded flames", indexFormat = IndexFormat.UInt32 };
        private readonly List<Vector3> vertices = new(4096);
        private readonly List<Vector4> flows = new(4096);
        private readonly List<int> indices = new(8192);
        private readonly MaterialPropertyBlock properties = new();

        internal GroundHazardFlameMesh()
        {
            mesh.MarkDynamic();
            properties.SetFloat(GroundFlameProperty, 1f);
        }
        internal Mesh Mesh => mesh;

        internal void Clear()
        {
            vertices.Clear();
            flows.Clear();
            mesh.Clear();
        }

        internal void Append(in GroundHazardParticleSample flame)
        {
            if (vertices.Count >= MaximumFlames * TongueVertices * 2 || flame.Radius <= 0f || flame.Height <= 0f) return;
            Vector3 position = flame.Position;
            var side = new Vector3(Mathf.Cos(flame.Heading), 0f, Mathf.Sin(flame.Heading));
            Vector3 depth = Vector3.Cross(side, Vector3.up);
            AppendTongue(position, side, depth, flame.Radius, flame.Height, flame.Bend, flame.Opacity);
            AppendTongue(position - side * (flame.Radius * .49f), -side, -depth,
                flame.Radius * .57f, flame.Height * .65f, .25f - flame.Bend * .5f, flame.Opacity * .72f);
        }

        private void AppendTongue(Vector3 position, Vector3 side, Vector3 depth, float radius, float height, float bend, float heat)
        {
            foreach (Vector2 section in Profile)
            {
                float fraction = section.x;
                float width = radius * section.y;
                Vector3 center = position + Vector3.up * (height * fraction) + side * (radius * bend * fraction * fraction);
                foreach (Vector2 radial in Ring)
                {
                    vertices.Add(center + side * (width * radial.x) + depth * (width * .84f * radial.y));
                    flows.Add(new Vector4(.5f + .33f * radial.x, fraction, 0f, heat * (.6f + .4f * radial.y)));
                }
            }
            vertices.Add(position);
            flows.Add(new Vector4(.5f, 0f, 0f, heat));
            vertices.Add(position + Vector3.up * height + side * (radius * bend));
            flows.Add(new Vector4(.5f, 1f, 0f, heat * .6f));
        }

        internal bool Upload()
        {
            if (vertices.Count == 0) return false;
            int indexCount = vertices.Count / TongueVertices * TongueIndices;
            for (int first = indices.Count / TongueIndices * TongueVertices; first < vertices.Count; first += TongueVertices)
            {
                int baseCenter = first + Sides * Rings;
                int tip = baseCenter + 1;
                int topRing = baseCenter - Sides;
                for (int side = 0; side < Sides; side++)
                {
                    int next = (side + 1) % Sides;
                    AddTriangle(baseCenter, first + side, first + next);
                    for (int ring = 0; ring < Rings - 1; ring++)
                    {
                        int low = first + ring * Sides;
                        int high = low + Sides;
                        AddTriangle(low + side, high + side, high + next);
                        AddTriangle(low + side, high + next, low + next);
                    }
                    AddTriangle(topRing + side, tip, topRing + next);
                }
            }
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, flows);
            mesh.SetIndices(indices, 0, indexCount, MeshTopology.Triangles, 0);
            mesh.RecalculateNormals();
            return true;
        }

        internal void Draw(Material material)
        {
            if (material == null || !Upload()) return;
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0, null, 0, properties, ShadowCastingMode.Off, false);
        }

        private void AddTriangle(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        private static Vector2[] CreateRing()
        {
            var ring = new Vector2[Sides];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = 2f * Mathf.PI * i / Sides;
                ring[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return ring;
        }

        public void Dispose()
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(mesh);
            else UnityEngine.Object.DestroyImmediate(mesh);
        }
    }
}
