using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CrowdPunch.Authoring
{
    internal static class ArenaPerimeterGeometry
    {
        internal const float RoundCourtRadius = 19f;
        internal const int RoundCourtSegments = 64;

        internal static Vector2[] RoundCourtOutline(MeshCollider floor)
        {
            // The disk extends beneath the boss route. The tangent walls enclose a smaller court.
            float step = 2f * Mathf.PI / RoundCourtSegments;
            float cornerRadius = RoundCourtRadius / Mathf.Cos(step * .5f);
            var outline = new Vector2[RoundCourtSegments];
            for (int i = 0; i < outline.Length; i++)
            {
                float angle = (i + .5f) * step;
                Vector3 corner = floor.transform.TransformPoint(new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * cornerRadius);
                outline[i] = new Vector2(corner.x, corner.z);
            }
            return outline;
        }

        internal static Vector2[] FloorOutline(MeshCollider floor)
        {
            var vertices = floor.sharedMesh.vertices.Select(floor.transform.TransformPoint).ToArray();
            float top = vertices.Max(v => v.y);
            var points = vertices.Select(v => new Vector2Int(Mathf.RoundToInt(v.x * 10000), Mathf.RoundToInt(v.z * 10000))).ToArray();
            var positions = new Dictionary<Vector2Int, Vector2>();
            var counts = new Dictionary<(Vector2Int, Vector2Int), int>();
            var indices = floor.sharedMesh.triangles;
            void Count(int a, int b)
            {
                var first = points[a]; var second = points[b];
                if (first == second) return;
                positions[first] = new Vector2(vertices[a].x, vertices[a].z);
                positions[second] = new Vector2(vertices[b].x, vertices[b].z);
                var edge = first.x < second.x || first.x == second.x && first.y < second.y
                    ? (first, second) : (second, first);
                counts.TryGetValue(edge, out int count);
                counts[edge] = count + 1;
            }
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                if (top - vertices[a].y > .001f || top - vertices[b].y > .001f || top - vertices[c].y > .001f) continue;
                Count(a, b); Count(b, c); Count(c, a);
            }

            var neighbors = new Dictionary<Vector2Int, List<Vector2Int>>();
            void Link(Vector2Int a, Vector2Int b)
            {
                if (!neighbors.TryGetValue(a, out var links)) neighbors[a] = links = new List<Vector2Int>(2);
                links.Add(b);
            }
            foreach (var edge in counts.Where(pair => pair.Value == 1).Select(pair => pair.Key))
            {
                Link(edge.Item1, edge.Item2);
                Link(edge.Item2, edge.Item1);
            }
            if (neighbors.Count < 3 || neighbors.Values.Any(links => links.Count != 2))
                throw new InvalidOperationException("The arena floor must have a closed top outline.");
            var start = neighbors.Keys.OrderBy(p => p.y).ThenBy(p => p.x).First();
            var previous = start;
            var current = neighbors[start][0];
            var outline = new List<Vector2> { positions[start] };
            while (current != start && outline.Count < neighbors.Count)
            {
                outline.Add(positions[current]);
                var next = neighbors[current][0] == previous ? neighbors[current][1] : neighbors[current][0];
                previous = current;
                current = next;
            }
            if (current != start || outline.Count != neighbors.Count)
                throw new InvalidOperationException("The arena floor must have one enclosed boundary.");
            float area = 0;
            for (int i = 0; i < outline.Count; i++) area += Cross(outline[i], outline[(i + 1) % outline.Count]);
            if (area < 0) outline.Reverse(1, outline.Count - 1);
            return outline.ToArray();
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
