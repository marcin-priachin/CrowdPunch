using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Movement;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    [BurstCompile, UpdateInGroup(typeof(GamePrePhysicsGroup))]
    [UpdateAfter(typeof(EnemyMovementSystem)), UpdateAfter(typeof(EnemyLaunchHomingSystem))]
    public partial struct LinkedPairConstraintSystem : ISystem
    {
        public void OnCreate(ref SystemState state) { state.RequireForUpdate<LinkedPair>(); state.RequireForUpdate<PhysicsWorldSingleton>(); }
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager; float dt = SystemAPI.Time.DeltaTime;
            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var enemies = SystemAPI.GetComponentLookup<Enemy>(true);
            var endpoints = SystemAPI.GetComponentLookup<LinkedPairEndpoint>();
            if (dt <= 0f) return;
            foreach (var (pairRef, tuning) in SystemAPI.Query<RefRW<LinkedPair>, RefRO<LinkedPairTuning>>()) {
                var pair = pairRef.ValueRO; var t = tuning.ValueRO;
                if (!LinkedPairLaunchResolution.TryGet(em, pair.A, out _, out _) || !em.IsEnabled(pair.A) || !em.IsEnabled(pair.B)) continue;
                var launchA = em.GetComponentData<EnemyLaunchState>(pair.A);
                var launchB = em.GetComponentData<EnemyLaunchState>(pair.B);
                var bodySwingA = ConsumeBodySwing(endpoints, pair.A);
                var bodySwingB = ConsumeBodySwing(endpoints, pair.B);
                var phaseA = launchA.Phase;
                var phaseB = launchB.Phase;
                bool walking = phaseA == EnemyLaunchPhase.Active && phaseB == EnemyLaunchPhase.Active;
                bool flyingA = phaseA == EnemyLaunchPhase.Launched;
                bool flyingB = phaseB == EnemyLaunchPhase.Launched;
                if (!walking && !flyingA && !flyingB)
                {
                    pairRef.ValueRW.Swing = default;
                    continue;
                }

                float3 a = em.GetComponentData<LocalTransform>(pair.A).Position, b = em.GetComponentData<LocalTransform>(pair.B).Position;
                var va = em.GetComponentData<PhysicsVelocity>(pair.A); var vb = em.GetComponentData<PhysicsVelocity>(pair.B);
                bool blocked = LinkedPairGeometry.Blocked(world, enemies, a, b);
                var swing = pairRef.ValueRO.Swing;
                bool swinging = false;
                if (!blocked && flyingA != flyingB)
                {
                    swinging = flyingA
                        ? TrySwing(em, world, enemies, pair.A, launchA, pair.FlightA, bodySwingA, a, b, vb, t, dt, ref swing, ref va)
                        : TrySwing(em, world, enemies, pair.B, launchB, pair.FlightB, bodySwingB, b, a, va, t, dt, ref swing, ref vb);
                }
                pairRef.ValueRW.Swing = swinging ? swing : default;
                if (blocked) {
                    float decay = math.exp(-t.SnagBraking * dt);
                    if (flyingA) va.Linear.xz *= decay;
                    if (flyingB) vb.Linear.xz *= decay;
                } else if (!swinging) {
                    float2 offset = b.xz - a.xz; float length = math.length(offset);
                    if (length > t.MaximumLength && length > .001f) {
                        float2 axis = offset / length;
                        float extension = length - t.MaximumLength;
                        if (walking)
                        {
                            float change = TensionStep(t, extension, math.dot(vb.Linear.xz - va.Linear.xz, axis), dt);
                            va.Linear.xz += axis * change;
                            vb.Linear.xz -= axis * change;
                        }
                        else
                        {
                            // Each launched endpoint takes its own tether correction.
                            if (flyingA) va.Linear.xz += axis * TensionStep(t, extension, -math.dot(va.Linear.xz, axis), dt);
                            if (flyingB) vb.Linear.xz -= axis * TensionStep(t, extension, math.dot(vb.Linear.xz, axis), dt);
                        }
                    }
                }
                // Velocity corrections are swept against solids; never project endpoint positions through a wall.
                if (walking || flyingA)
                {
                    if (LinkedPairGeometry.Blocked(world, enemies, a, a + va.Linear * dt)) va.Linear.xz = float2.zero;
                    em.SetComponentData(pair.A, va);
                }
                if (walking || flyingB)
                {
                    if (LinkedPairGeometry.Blocked(world, enemies, b, b + vb.Linear * dt)) vb.Linear.xz = float2.zero;
                    em.SetComponentData(pair.B, vb);
                }
            }
        }

        private static LinkedPairBodySwing ConsumeBodySwing(ComponentLookup<LinkedPairEndpoint> endpoints, Entity entity)
        {
            // Body impacts resolve after physics, where lifecycle can already observe the launch.
            if (!endpoints.TryGetComponent(entity, out var endpoint)) return default;
            var bodySwing = endpoint.BodySwing;
            if (bodySwing.Pending)
            {
                endpoint.BodySwing = default;
                endpoints[entity] = endpoint;
            }
            return bodySwing;
        }

        private static bool TrySwing(EntityManager em, CollisionWorld world, ComponentLookup<Enemy> enemies,
            Entity endpoint, EnemyLaunchState launch, in LinkedPairFlight flight, in LinkedPairBodySwing bodySwing,
            float3 position, float3 pivot,
            in PhysicsVelocity pivotVelocity, in LinkedPairTuning tuning, float dt,
            ref LinkedPairSwing swing, ref PhysicsVelocity velocity)
        {
            bool startingPunch = launch.LastCause == EnemyLaunchCause.PlayerPunch && flight.Sequence != launch.LaunchSequence;
            bool startingBodySwing = launch.LastCause == EnemyLaunchCause.EnemyCollision
                && bodySwing.Pending && bodySwing.LaunchSequence == launch.LaunchSequence;
            bool starting = startingPunch || startingBodySwing;
            if (!starting && (swing.Endpoint != endpoint || swing.LaunchSequence != launch.LaunchSequence)) return false;
            float2 offset = position.xz - pivot.xz;
            float radius = math.length(offset);
            if (radius < LinkedPairGeometry.MinimumSwingRadius || radius > tuning.MaximumLength + .005f) return false;

            if (starting)
            {
                // Homing may already have turned the body this step. Use the original hit direction.
                float2 direction = startingPunch ? em.GetComponentData<ExternalImpulse>(endpoint).Value.xz : bodySwing.Direction;
                swing = new LinkedPairSwing { Endpoint = endpoint, LaunchSequence = launch.LaunchSequence,
                    Direction = LinkedPairGeometry.SwingDirection(offset, direction),
                    RadiansRemaining = LinkedPairGeometry.FullSwing };
            }

            // Use the solver's surviving momentum. A stop or a rebound can end the swing.
            float speed = starting ? math.length(velocity.Linear.xz)
                : math.dot(velocity.Linear.xz - pivotVelocity.Linear.xz,
                    LinkedPairGeometry.SwingTangent(offset) * swing.Direction);
            float stepRadians = math.min(LinkedPairGeometry.MaximumSwingStep, speed * dt / radius);
            float radians = math.min(swing.RadiansRemaining, stepRadians);
            if (speed <= .01f || radians <= .0001f) return false;

            float3 nextPivot = pivot + pivotVelocity.Linear * dt;
            float2 nextOffset = LinkedPairGeometry.RotateSwingOffset(offset, radians * swing.Direction);
            // Spend the remainder of the last step moving off the circle at the exit tangent.
            float2 exitTravel = LinkedPairGeometry.SwingTangent(nextOffset) * (swing.Direction * (stepRadians - radians) * radius);
            float3 next = position + new float3(0f, velocity.Linear.y * dt, 0f);
            next.xz = nextPivot.xz + nextOffset + exitTravel;
            if (LinkedPairGeometry.Blocked(world, enemies, position, next)
                || LinkedPairGeometry.Blocked(world, enemies, next, nextPivot)) return false;

            if (starting)
            {
                CommittedLaunchPlan.Reset(em, endpoint);
                LaunchAimPrediction.StopHoming(ref launch);
                em.SetComponentData(endpoint, launch);
            }
            velocity.Linear.xz = (next.xz - position.xz) / dt;
            swing.RadiansRemaining -= radians;
            return true;
        }

        private static float TensionStep(in LinkedPairTuning tuning, float extension, float outwardSpeed, float dt)
            => math.min(tuning.MaximumTensionAcceleration,
                tuning.Tension * extension + tuning.RadialDamping * math.max(0f, outwardSpeed)) * dt;
    }
}
