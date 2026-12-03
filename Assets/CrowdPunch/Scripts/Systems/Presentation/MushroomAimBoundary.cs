using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Presentation
{
    internal static class MushroomAimBoundary
    {
        internal static float3 EndPoint(float3 start, float3 direction, in ArenaBounds arena, float groundHeight,
            in CollisionWorld world, ComponentLookup<Enemy> enemies)
        {
            if (world.NumBodies > 0)
            {
                var floor = new ArenaFloorCollector { Enemies = enemies, FirstStaticBody = world.NumDynamicBodies, MaxFraction = 1f };
                float3 ground = new float3(start.x, groundHeight, start.z);
                if (world.CastRay(new RaycastInput
                    {
                        Start = ground + math.up() * .05f, End = ground - math.up() * .05f, Filter = MushroomShotGeometry.Filter
                    }, ref floor))
                {
                    // Cast back toward the shooter against the floor alone. This finds the real
                    // edge of a shaped court while ignoring intervening actors and scenery.
                    var body = world.Bodies[floor.Hit.RigidBodyIndex];
                    var bounds = body.CalculateAabb();
                    float2 extent = math.max(math.abs(bounds.Min.xz - start.xz), math.abs(bounds.Max.xz - start.xz));
                    float3 inside = floor.Hit.Position;
                    inside.y -= math.min(.02f, (inside.y - bounds.Min.y) * .5f);
                    if (body.CastRay(new RaycastInput
                        {
                            Start = inside + direction * (math.length(extent) + 1f), End = inside,
                            Filter = MushroomShotGeometry.Filter
                        }, out RaycastHit edge))
                        return new float3(edge.Position.x, start.y, edge.Position.z);
                }
            }

            var minimum = arena.Center.xz - math.max(float2.zero, arena.Extents.xz);
            var maximum = arena.Center.xz + math.max(float2.zero, arena.Extents.xz);
            float2 origin = math.clamp(start.xz, minimum, maximum);
            float2 edgeFacing = math.select(minimum, maximum, direction.xz > 0f);
            float2 distance = math.select(new float2(float.PositiveInfinity), (edgeFacing - origin) / direction.xz,
                direction.xz != 0f);
            start.xz = origin + direction.xz * math.cmin(distance);
            return start;
        }

        private struct ArenaFloorCollector : ICollector<RaycastHit>
        {
            public ComponentLookup<Enemy> Enemies;
            public int FirstStaticBody;
            public RaycastHit Hit;
            public bool EarlyOutOnFirstHit => false;
            public float MaxFraction { get; set; }
            public int NumHits { get; private set; }

            public bool AddHit(RaycastHit hit)
            {
                if (hit.RigidBodyIndex < FirstStaticBody || Enemies.HasComponent(hit.Entity) || hit.SurfaceNormal.y < .9f
                    || hit.Material.CollisionResponse is CollisionResponsePolicy.None or CollisionResponsePolicy.RaiseTriggerEvents)
                    return false;
                Hit = hit;
                MaxFraction = hit.Fraction;
                NumHits = 1;
                return true;
            }
        }
    }
}
