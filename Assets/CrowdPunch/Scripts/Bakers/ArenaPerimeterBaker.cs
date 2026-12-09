using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace CrowdPunch.Bakers
{
    public sealed class ArenaPerimeterBaker : Baker<MeshCollider>
    {
        public override void Bake(MeshCollider floor)
        {
            string name = GetName(floor);
            bool round = name == "Continuous Round Floor";
            if (!round && name != "Continuous Convex Floor") return;

            GetComponent<Transform>();
            DependsOn(floor.sharedMesh);
            var outline = round ? ArenaPerimeterGeometry.RoundCourtOutline(floor) : ArenaPerimeterGeometry.FloorOutline(floor);
            var geometry = CreateGeometry(outline);
            AddBlobAsset(ref geometry, out _);
            AddComponent(GetEntity(TransformUsageFlags.None), new ArenaPerimeter { Geometry = geometry });
        }

        internal static BlobAssetReference<ArenaPerimeterGeometryData> CreateGeometry(Vector2[] outline)
        {
            using var builder = new BlobBuilder(Allocator.Temp);
            ref var geometry = ref builder.ConstructRoot<ArenaPerimeterGeometryData>();
            var edges = builder.Allocate(ref geometry.Edges, outline.Length);
            for (int i = 0; i < outline.Length; i++)
            {
                float2 start = outline[i];
                float2 delta = (float2)outline[(i + 1) % outline.Length] - start;
                float length = math.length(delta);
                edges[i] = new ArenaPerimeterEdge { Start = start, Tangent = delta / length, Length = length };
            }
            geometry.InteriorPoint = FindInteriorPoint(outline, out geometry.InteriorRadius);
            return builder.CreateBlobAssetReference<ArenaPerimeterGeometryData>(Allocator.Persistent);
        }

        private static float2 FindInteriorPoint(Vector2[] outline, out float radius)
        {
            float2 minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
            foreach (float2 point in outline)
            {
                minimum = math.min(minimum, point);
                maximum = math.max(maximum, point);
            }
            float2 best = (minimum + maximum) * .5f;
            float bestClearance = 0f;
            for (int x = 0; x < 12; x++)
            for (int y = 0; y < 12; y++)
            {
                float2 point = math.lerp(minimum, maximum, new float2(x + .5f, y + .5f) / 12f);
                bool inside = false;
                float clearance = float.PositiveInfinity;
                for (int i = 0; i < outline.Length; i++)
                {
                    float2 a = outline[i], b = outline[(i + 1) % outline.Length];
                    if ((a.y > point.y) != (b.y > point.y) && point.x < a.x + (b.x - a.x) * (point.y - a.y) / (b.y - a.y))
                        inside = !inside;
                    float2 delta = b - a;
                    float fraction = math.saturate(math.dot(point - a, delta) / math.lengthsq(delta));
                    clearance = math.min(clearance, math.distancesq(point, a + fraction * delta));
                }
                if (!inside || clearance <= bestClearance) continue;
                bestClearance = clearance;
                best = point;
            }
            radius = math.sqrt(bestClearance);
            return best;
        }
    }
}
