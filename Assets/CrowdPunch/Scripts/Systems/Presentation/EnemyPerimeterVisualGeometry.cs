using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Presentation
{
    internal static class EnemyPerimeterVisualGeometry
    {
        internal static float2 InsideOffset(ref ArenaPerimeterGeometryData arena, float2 minimum, float2 maximum)
        {
            float2 center = (minimum + maximum) * .5f;
            float2 half = (maximum - minimum) * .5f + .015f;
            if (math.distance(center, arena.InteriorPoint) + math.length(half) < arena.InteriorRadius) return float2.zero;
            ref var edges = ref arena.Edges;
            if (Fits(ref edges, center, half)) return float2.zero;

            float bestDistance = float.PositiveInfinity;
            float2 best = default;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                float2 normal = Outward(edge);
                float distance = math.dot(center - edge.Start, normal) + math.dot(half, math.abs(normal));
                if (distance <= 0 || distance >= bestDistance) continue;
                float2 offset = -(distance + .001f) * normal;
                if (!Fits(ref edges, center + offset, half)) continue;
                bestDistance = distance;
                best = offset;
            }
            if (bestDistance < float.PositiveInfinity) return best;

            // Near a joint the silhouette can need clearance from more than one wall.
            // Every accepted endpoint fits completely, including in concave courts.
            float2 safe = arena.InteriorPoint;
            if (!Fits(ref edges, safe, half)) return float2.zero;
            float2 blocked = center;
            for (int i = 0; i < 12; i++)
            {
                float2 middle = (safe + blocked) * .5f;
                if (Fits(ref edges, middle, half)) safe = middle;
                else blocked = middle;
            }
            return safe - center;
        }

        internal static bool Fits(ref BlobArray<ArenaPerimeterEdge> edges, float2 center, float2 half)
        {
            bool inside = false;
            float2 minimum = center - half, maximum = center + half;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                float2 a = edge.Start, b = edges[(i + 1) % edges.Length].Start;
                float2 normal = Outward(edge);
                float distance = math.dot(center - a, normal);
                // The rectangle must not intersect any finite wall segment.
                if (math.all(math.min(a, b) <= maximum) && math.all(math.max(a, b) >= minimum)
                    && math.abs(distance) <= math.dot(half, math.abs(normal))) return false;
                if ((a.y > center.y) != (b.y > center.y) && (distance > 0) == (b.y > a.y)) inside = !inside;
            }
            return inside;
        }

        private static float2 Outward(ArenaPerimeterEdge edge) => new float2(edge.Tangent.y, -edge.Tangent.x);
    }
}
