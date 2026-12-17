using System.Runtime.CompilerServices;
using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    // COMBAT-004 / PLAYER-003: one solid-cover test for direct hits and preview sources.
    internal readonly struct DirectPunchCover
    {
        private readonly CollisionWorld world;
        private readonly ComponentLookup<Enemy> enemies;

        public DirectPunchCover(in CollisionWorld world, in ComponentLookup<Enemy> enemies)
        {
            this.world = world;
            this.enemies = enemies;
        }

        public bool BlocksContact(float3 origin, float3 contact, Entity target)
            => world.NumBodies != 0 && Cast(origin, contact, target, out _);

        [MethodImpl(MethodImplOptions.NoInlining)]
        public bool Blocks(EntityManager manager, Entity target, in LocalTransform pose, in PunchSpecification punch,
            out RaycastHit obstruction)
        {
            obstruction = default;
            if (world.NumBodies == 0 || !Cast(punch.Origin, pose.Position, target, out obstruction)) return false;
            if (!manager.HasComponent<PhysicsCollider>(target)) return true;
            var collider = manager.GetComponentData<PhysicsCollider>(target);
            if (!collider.IsValid) return true;

            var body = new RigidBody
            {
                Collider = collider.Value,
                WorldFromBody = new RigidTransform(pose.Rotation, pose.Position),
                Scale = pose.Scale
            };
            Aabb bounds = body.CalculateAabb();
            float3 center = bounds.Center;
            float3 side = math.normalizesafe(math.cross(math.up(), center - punch.Origin));
            const float edgeSample = .8f;
            side *= math.dot(math.abs(side), bounds.Extents * (.5f * edgeSample));
            float3 vertical = math.up() * (bounds.Extents.y * (.5f * edgeSample));
            // Only a ray that actually reaches the target collider inside the fist footprint
            // can rescue a blocked center. This keeps gaps beside a hidden body from counting.
            return !ReachesSurface(body, center, target, punch)
                && !ReachesSurface(body, center + side, target, punch)
                && !ReachesSurface(body, center - side, target, punch)
                && !ReachesSurface(body, center + vertical, target, punch)
                && !ReachesSurface(body, center - vertical, target, punch);
        }

        private bool ReachesSurface(in RigidBody body, float3 sample, Entity target, in PunchSpecification punch)
        {
            var ray = new RaycastInput { Start = punch.Origin, End = sample, Filter = CollisionFilter.Default };
            return body.CastRay(ray, out RaycastHit contact)
                && PunchResolution.Contains(contact.Position, punch)
                && !Cast(ray.Start, contact.Position, target, out _);
        }

        private bool Cast(float3 start, float3 end, Entity target, out RaycastHit hit)
        {
            var collector = new SolidCollector(target, enemies);
            bool blocked = world.CastRay(new RaycastInput
            {
                Start = start, End = end, Filter = CollisionFilter.Default
            }, ref collector);
            hit = collector.Hit;
            return blocked;
        }

        private struct SolidCollector : ICollector<RaycastHit>
        {
            private readonly Entity target;
            private readonly ComponentLookup<Enemy> enemies;

            public SolidCollector(Entity target, ComponentLookup<Enemy> enemies)
            {
                this.target = target;
                this.enemies = enemies;
                Hit = default;
                NumHits = 0;
            }

            public RaycastHit Hit { get; private set; }
            public bool EarlyOutOnFirstHit => false;
            public float MaxFraction => NumHits == 0 ? 1f : Hit.Fraction;
            public int NumHits { get; private set; }

            public bool AddHit(RaycastHit hit)
            {
                if (hit.Entity == target || enemies.HasComponent(hit.Entity)
                    || hit.Material.CollisionResponse == CollisionResponsePolicy.RaiseTriggerEvents
                    || hit.Material.CollisionResponse == CollisionResponsePolicy.None) return false;
                Hit = hit;
                NumHits = 1;
                return true;
            }
        }
    }
}
