using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Mathematics;
using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    // The observatory also needs finite segments for the inset walls in 37 and a round boss court.
    internal sealed class HarvestCourt
    {
        private readonly Vector4[] planes = new Vector4[12];
        // Shell Island has four recessed bays, for a total of twenty wall segments.
        private readonly Vector4[] segments = new Vector4[20];
        internal float RoundRadius { get; private set; }
        internal int Count { get; private set; }
        internal Vector2 Extents { get; private set; }
        internal Vector2 Center { get; private set; }
        internal Vector2 HalfSize { get; private set; }

        internal void Set(ArenaPerimeter arena)
        {
            Count = 0;
            RoundRadius = 0;
            if (!arena.Geometry.IsCreated) return;
            ref var edges = ref arena.Geometry.Value.Edges;
            if (edges.Length == ArenaPerimeterGeometry.RoundCourtSegments)
            {
                Center = (edges[0].Start + edges[edges.Length / 2].Start) * .5f;
                RoundRadius = ArenaPerimeterGeometry.RoundCourtRadius;
                return;
            }
            if (edges.Length < 3 || edges.Length > segments.Length) return;
            float2 minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                segments[i] = new Vector4(edge.Start.x, edge.Start.y, edge.Tangent.x * edge.Length, edge.Tangent.y * edge.Length);
                minimum = math.min(minimum, edge.Start);
                maximum = math.max(maximum, edge.Start);
                if (i >= planes.Length) continue;
                float2 normal = new(edge.Tangent.y, -edge.Tangent.x);
                planes[i] = new Vector4(normal.x, normal.y, math.dot(normal, edge.Start), math.dot(edge.Tangent, edge.Start));
            }
            // Preserve origin-relative extents for the village and foundry.
            Extents = math.max(math.abs(minimum), math.abs(maximum));
            Center = (minimum + maximum) * .5f;
            HalfSize = (maximum - minimum) * .5f;
            Count = edges.Length;
        }

        internal void ApplyBoundary(Material print)
        {
            print.SetVector("_Court", new Vector4(Center.x, Center.y, Count, RoundRadius));
            print.SetVectorArray("_Segments", segments);
        }

        internal void Apply(Material print)
        {
            print.SetVector("_Court", new Vector4(Extents.x, Extents.y, math.min(Count, planes.Length), 0));
            print.SetVectorArray("_CourtEdges", planes);
        }
    }
}
