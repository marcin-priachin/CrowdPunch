using System.Collections.Generic;
using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    // One world-space mesh per court. Vertex data carries the animation parameters.
    internal sealed class PerimeterMesh
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector4> motion = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new();

        internal int Count => vertices.Count;

        internal void Vertex(Vector3 position, Color color, Vector4 data = default)
        {
            vertices.Add(position);
            motion.Add(data);
            colors.Add(color);
        }

        internal void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        // Join the last two cross sections. Rows run from base to tip.
        internal void JoinRings(int sides)
        {
            int start = Count - 2 * sides;
            for (int i = 0; i < sides; i++)
            {
                int a = start + i, b = start + (i + 1) % sides;
                Quad(a, a + sides, b + sides, b);
            }
        }

        // Turning the profile back toward the axis makes a lip and a real inner wall.
        internal void Lathe(Vector3 origin, Color pigment, int sides, params Vector2[] profile)
        {
            for (int row = 0; row < profile.Length; row++)
            {
                Vector2 section = profile[row];
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2 * Mathf.PI * i / sides;
                    Vertex(origin + new Vector3(section.x * Mathf.Cos(angle), section.y,
                        section.x * Mathf.Sin(angle)), pigment);
                }
                if (row > 0) JoinRings(sides);
            }
        }

        internal Mesh Finish(string name, Vector3 animationPadding)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, motion);
            mesh.SetTriangles(triangles, 0);
            Bounds bounds = mesh.bounds;
            bounds.Expand(animationPadding * 2);
            mesh.bounds = bounds;
            return mesh;
        }
    }
}
