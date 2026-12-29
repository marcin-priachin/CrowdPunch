using CrowdPunch.Components;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;

namespace CrowdPunch.Systems.Physics
{
    // VISION-004 / COMBAT-012. Reject speculative enemy pairs whose relative
    // path misses even the enclosing planar discs. Keep overlap, banks, true
    // grazes and contacts anticipated slightly before the next fixed step.
    [BurstCompile, UpdateInGroup(typeof(PhysicsSimulationGroup))]
    [UpdateAfter(typeof(PhysicsCreateBodyPairsGroup)), UpdateBefore(typeof(PhysicsCreateContactsGroup))]
    public partial struct LaunchSweepPairSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<EnemyLaunchState>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().PhysicsWorld;
            state.Dependency = new Filter
            {
                Launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true),
                Enemies = SystemAPI.GetComponentLookup<Enemy>(true),
                Bodies = world.DynamicBodies, Velocities = world.MotionVelocities
            }.Schedule(SystemAPI.GetSingleton<SimulationSingleton>(), ref world, state.Dependency);
        }

        [BurstCompile]
        private struct Filter : IBodyPairsJob
        {
            [ReadOnly] public ComponentLookup<EnemyLaunchState> Launches;
            [ReadOnly] public ComponentLookup<Enemy> Enemies;
            [ReadOnly] public NativeArray<RigidBody> Bodies;
            [ReadOnly] public NativeArray<MotionVelocity> Velocities;

            public void Execute(ref ModifiableBodyPair pair)
            {
                int a = pair.BodyIndexA, b = pair.BodyIndexB;
                if (a >= Bodies.Length || b >= Bodies.Length || !Enemies.HasComponent(pair.EntityA)
                    || !Enemies.HasComponent(pair.EntityB)
                    || !Launches.TryGetComponent(pair.EntityA, out var first)
                    || !Launches.TryGetComponent(pair.EntityB, out var second)
                    || first.Phase != EnemyLaunchPhase.Launched && second.Phase != EnemyLaunchPhase.Launched) return;
                float2 relative = Velocities[a].LinearVelocity.xz - Velocities[b].LinearVelocity.xz;
                float speedSq = math.lengthsq(relative);
                if (speedSq < .0001f || !Disc(Bodies[a], out var ca, out float ra)
                    || !Disc(Bodies[b], out var cb, out float rb)) return;
                float2 gap = ca - cb;
                float t = math.max(0, -math.dot(gap, relative) / speedSq);
                const float skin = .005f;
                if (math.lengthsq(gap + relative * t) > math.square(ra + rb + skin)) pair.Disable();
            }

            private static bool Disc(RigidBody body, out float2 center, out float radius)
            {
                center = default;
                radius = 0;
                if (!body.Collider.IsCreated) return false;
                ref var shape = ref body.Collider.Value;
                if (shape.Type == ColliderType.Sphere)
                {
                    var sphere = UnsafeUtility.As<Collider, SphereCollider>(ref shape).Geometry;
                    center = math.transform(body.WorldFromBody, sphere.Center * body.Scale).xz;
                    radius = sphere.Radius * math.abs(body.Scale);
                    return true;
                }
                if (shape.Type != ColliderType.Capsule) return false;
                var capsule = UnsafeUtility.As<Collider, CapsuleCollider>(ref shape).Geometry;
                float2 a = math.transform(body.WorldFromBody, capsule.Vertex0 * body.Scale).xz;
                float2 b = math.transform(body.WorldFromBody, capsule.Vertex1 * body.Scale).xz;
                center = (a + b) * .5f;
                radius = capsule.Radius * math.abs(body.Scale) + math.distance(a, b) * .5f;
                return true;
            }
        }
    }
}
