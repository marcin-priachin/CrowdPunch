using CrowdPunch.Components;
using Unity.Mathematics;
using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    // Chapters One through Three use convex floors, up to 12 edges for the oval in Campaign 11.
    internal sealed class HarvestCourt
    {
        private readonly Vector4[] planes = new Vector4[12];
        internal int Count { get; private set; }
        internal Vector2 Extents { get; private set; }
        internal Vector2 Center { get; private set; }
        internal Vector2 HalfSize { get; private set; }

        internal void Set(ArenaPerimeter arena)
        {
            Count = 0;
            if (!arena.Geometry.IsCreated) return;
            ref var edges = ref arena.Geometry.Value.Edges;
            if (edges.Length < 3 || edges.Length > planes.Length) return;
            float2 minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                float2 normal = new(edge.Tangent.y, -edge.Tangent.x);
                planes[i] = new Vector4(normal.x, normal.y, math.dot(normal, edge.Start), math.dot(edge.Tangent, edge.Start));
                minimum = math.min(minimum, edge.Start);
                maximum = math.max(maximum, edge.Start);
            }
            // Preserve origin-relative extents for the village and foundry.
            Extents = math.max(math.abs(minimum), math.abs(maximum));
            Center = (minimum + maximum) * .5f;
            HalfSize = (maximum - minimum) * .5f;
            Count = edges.Length;
        }

        internal void Apply(Material print)
        {
            print.SetVector("_Court", new Vector4(Extents.x, Extents.y, Count, 0));
            print.SetVectorArray("_CourtEdges", planes);
        }
    }
}
