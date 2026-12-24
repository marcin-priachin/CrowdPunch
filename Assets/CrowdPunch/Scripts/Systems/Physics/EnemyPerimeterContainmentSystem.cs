using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup), OrderFirst = true)]
    [UpdateAfter(typeof(TrackCharacterPushSystem))]
    public partial struct EnemyPerimeterContainmentSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<ArenaPerimeter>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (!SystemAPI.TryGetSingleton<ArenaPerimeter>(out var perimeter)) return;
            if (SystemAPI.TryGetSingleton<PhysicsWorldSingleton>(out var physics))
                new DefeatSlideJob { World = physics.CollisionWorld }.ScheduleParallel();
            new ContainJob { Geometry = perimeter.Geometry }.ScheduleParallel();
        }

        [BurstCompile, WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)]
        private partial struct DefeatSlideJob : IJobEntity
        {
            [ReadOnly] public CollisionWorld World;

            private void Execute(ref LocalTransform pose, ref PhysicsVelocity velocity,
                in EnemyPerimeterStep step, in RespawnRequest respawn)
            {
                if (respawn.IsPooled != 0 || !respawn.SuspendedCollider.IsValid) return;

                // COMBAT-010: sweep the suspended shape without restoring crowd contacts.
                float3 start = pose.Position;
                start.xz = step.Start;
                float3 travel = pose.Position - start;
                float distance = math.length(travel);
                if (distance < 1e-5f) return;
                var walls = new WallCollector { DynamicCount = World.NumDynamicBodies, Travel = travel };
                var cast = new ColliderCastInput(respawn.SuspendedCollider.Value, start, pose.Position,
                    pose.Rotation, pose.Scale);
                if (!World.CastCollider(cast, ref walls)) return;
                pose.Position.xz = step.Start + travel.xz * math.max(0f, walls.MaxFraction - .001f / distance);
                velocity.Linear.xz -= walls.Normal * math.min(0f, math.dot(velocity.Linear.xz, walls.Normal));
            }
        }

        private struct WallCollector : ICollector<ColliderCastHit>
        {
            public int DynamicCount;
            public float3 Travel;
            public float2 Normal;
            public bool EarlyOutOnFirstHit => false;
            public float MaxFraction => NumHits == 0 ? 1f : fraction;
            public int NumHits { get; private set; }
            private float fraction;

            public bool AddHit(ColliderCastHit hit)
            {
                if (hit.RigidBodyIndex < DynamicCount || hit.Fraction > MaxFraction
                    || hit.Material.CollisionResponse == CollisionResponsePolicy.RaiseTriggerEvents
                    || hit.Material.CollisionResponse == CollisionResponsePolicy.None
                    || math.dot(Travel, hit.SurfaceNormal) >= -1e-6f) return false;
                fraction = hit.Fraction;
                Normal = math.normalizesafe(hit.SurfaceNormal.xz);
                NumHits++;
                return true;
            }
        }

        [BurstCompile, WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)]
        private partial struct ContainJob : IJobEntity
        {
            public BlobAssetReference<ArenaPerimeterGeometryData> Geometry;

            private void Execute(ref LocalTransform pose, ref PhysicsVelocity velocity,
                in EnemyPerimeterStep step, in NavigationAgent agent, in RespawnRequest respawn)
            {
                // Defeated bodies can still slide with their collider suspended before pooling.
                if (respawn.IsPooled != 0) return;

                // The solver still owns ordinary contacts. Reconcile only an actual escape,
                // including a step that crosses a concave edge and lands back inside.
                float2 position = pose.Position.xz;
                if (!TryContain(ref Geometry.Value.Edges, step.Start, ref position, agent.Radius, out float2 outward)) return;
                pose.Position.xz = position;
                velocity.Linear.xz -= outward * math.max(0f, math.dot(velocity.Linear.xz, outward));
            }
        }

        internal static bool TryContain(ref BlobArray<ArenaPerimeterEdge> edges, float2 start, ref float2 end,
            float radius, out float2 outward)
        {
            const float skin = .025f;
            outward = default;
            float2 displacement = end - start;
            float firstExit = float.PositiveInfinity;
            float exitDistance = 0f;
            bool inside = false;
            bool onBoundary = false;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                float2 normal = Outward(edge);
                float2 edgeEnd = edges[(i + 1) % edges.Length].Start;
                float endSide = math.dot(end - edge.Start, normal);
                float endAlong = math.dot(end - edge.Start, edge.Tangent);
                onBoundary |= math.abs(endSide) <= 1e-4f && endAlong >= 0f && endAlong <= edge.Length;
                if ((edge.Start.y > end.y) != (edgeEnd.y > end.y) && (endSide > 0f) == (edgeEnd.y > edge.Start.y))
                    inside = !inside;

                float travel = math.dot(displacement, normal);
                if (endSide <= 0f || travel <= 0f) continue;
                float fraction = 1f - endSide / travel;
                if (fraction < 0f || fraction >= firstExit) continue;
                float along = math.dot(start + displacement * fraction - edge.Start, edge.Tangent);
                if (along < -1e-4f || along > edge.Length + 1e-4f) continue;
                firstExit = fraction;
                exitDistance = travel;
                outward = normal;
            }

            if (firstExit < float.PositiveInfinity)
            {
                float safeFraction = math.max(0f, firstExit - (math.max(0f, radius) + skin) / exitDistance);
                end = start + displacement * safeFraction;
                // A step can also begin outside (for example after an external reposition).
                if (IsInside(ref edges, end)) return true;
            }
            else if (inside || onBoundary)
            {
                return false;
            }

            float bestDistance = float.PositiveInfinity;
            float2 nearest = default;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                float along = math.clamp(math.dot(end - edge.Start, edge.Tangent), 0f, edge.Length);
                float2 point = edge.Start + edge.Tangent * along;
                float distance = math.distancesq(end, point);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                nearest = point;
                outward = Outward(edge);
                if (along <= 0f)
                    outward = math.normalizesafe(outward + Outward(edges[(i + edges.Length - 1) % edges.Length]), outward);
                else if (along >= edge.Length)
                    outward = math.normalizesafe(outward + Outward(edges[(i + 1) % edges.Length]), outward);
            }
            end = nearest - outward * skin;
            return true;
        }

        private static bool IsInside(ref BlobArray<ArenaPerimeterEdge> edges, float2 point)
        {
            bool inside = false;
            for (int i = 0; i < edges.Length; i++)
            {
                var edge = edges[i];
                float2 next = edges[(i + 1) % edges.Length].Start;
                if ((edge.Start.y > point.y) != (next.y > point.y)
                    && (math.dot(point - edge.Start, Outward(edge)) > 0f) == (next.y > edge.Start.y))
                    inside = !inside;
            }
            return inside;
        }

        private static float2 Outward(ArenaPerimeterEdge edge) => new float2(edge.Tangent.y, -edge.Tangent.x);
    }
}
