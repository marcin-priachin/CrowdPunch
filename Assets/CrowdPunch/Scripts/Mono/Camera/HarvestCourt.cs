using CrowdPunch.Components;
using Unity.Mathematics;
using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    // Chapters One and Two use convex floors, up to 12 edges for the oval in Campaign 11.
    internal sealed class HarvestCourt
    {
        private readonly Vector4[] planes = new Vector4[12];
        internal int Count { get; private set; }
        internal Vector2 Extents { get; private set; }

        internal void Set(ArenaPerimeter arena)
        {
            Count = 0;
            if (!arena.Geometry.IsCreated) return;
            ref var edges = ref arena.Geometry.Value.Edges;
            if (edges.Length < 3 || edges.Length > planes.Length) return;
            float2 extent = 0;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                float2 normal = new(edge.Tangent.y, -edge.Tangent.x);
                planes[i] = new Vector4(normal.x, normal.y, math.dot(normal, edge.Start), math.dot(edge.Tangent, edge.Start));
                extent = math.max(extent, math.abs(edge.Start));
            }
            Extents = extent;
            Count = edges.Length;
        }

        internal void Apply(Material print)
        {
            print.SetVector("_Court", new Vector4(Extents.x, Extents.y, Count, 0));
            print.SetVectorArray("_CourtEdges", planes);
        }
    }
}
