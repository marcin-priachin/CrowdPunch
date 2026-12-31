using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;

namespace CrowdPunch.Systems.Physics.Planar
{
    // VISION-004, COMBAT-002/003/012/018. Pick one solver for the entire world.
    // Unity still owns world construction, queries, motion export and the 3D path.
    [BurstCompile, UpdateInGroup(typeof(PhysicsSystemGroup))]
    [UpdateAfter(typeof(PhysicsInitializeGroup)), UpdateBefore(typeof(CrowdSolverOrderSystem))]
    public partial struct PlanarCrowdSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PlanarCrowdStep>();
            state.RequireForUpdate<CrowdSolverSlot>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        public void OnUpdate(ref SystemState state)
        {
            // Complete world construction before examining motion arrays. No write to
            // the world is made until the candidate solution has passed every check.
            state.Dependency.Complete();
            var active = SystemAPI.GetSingletonRW<PlanarCrowdStep>();
            active.ValueRW = default;
            var impacts = SystemAPI.GetSingletonBuffer<PlanarImpact>();
            impacts.Clear();
            PlanarFallback reason = TryStep(ref state, impacts);
            active.ValueRW = new PlanarCrowdStep { Active = reason == PlanarFallback.None, Fallback = reason };
        }

        private PlanarFallback TryStep(ref SystemState state, DynamicBuffer<PlanarImpact> impacts)
        {
            if (!SystemAPI.TryGetSingleton<PhysicsStep>(out var step)
                || step.SimulationType != SimulationType.UnityPhysics || step.SynchronizeCollisionWorld != 0
                || math.any(step.Gravity.xz != 0)) return PlanarFallback.Settings;

            var world = SystemAPI.GetSingletonRW<PhysicsWorldSingleton>().ValueRW.PhysicsWorld;
            float dt = SystemAPI.Time.DeltaTime;
            if (world.NumDynamicBodies == 0) return PlanarFallback.Empty;
            if (world.NumJoints != 0 || !math.isfinite(dt) || dt <= 0 || dt > 1f / 15)
                return PlanarFallback.JointOrTimeStep;

            using var indices = new NativeList<int>(world.NumDynamicBodies, Allocator.Temp);
            using var slides = new NativeList<int>(Allocator.Temp);
            var reason = MapCrowd(ref state, ref world, indices, slides);
            if (reason != PlanarFallback.None) return reason;
            var solver = ArenaSolver.Create(indices.Length, world.NumStaticBodies - 1, Allocator.Temp);
            solver.Dt = dt;
            solver.GravityMagnitude = math.length(step.Gravity);
            reason = Prepare(ref state, ref solver, ref world, indices, step.Gravity.y);
            if (reason == PlanarFallback.None)
            {
                solver.Solve();
                if (solver.RequiresVerticalSolve) reason = PlanarFallback.Vertical;
                else if (solver.Stats.Fallbacks != 0) reason = PlanarFallback.SweepBudget;
                else if (!Valid(ref solver)) reason = PlanarFallback.NonFinite;
                else if (NeedsResistance(ref state, ref solver)) reason = PlanarFallback.Resistance;
            }
            if (reason == PlanarFallback.None)
            {
                Export(ref solver, ref world, indices, SystemAPI.GetSingletonBuffer<CrowdSolverSlot>(), impacts);
                // Suspended colliders retain their Unity motion slots. Integrate
                // only after acceptance so a rejected candidate cannot slide twice.
                var velocities = world.MotionVelocities;
                foreach (int i in slides)
                {
                    var v = velocities[i];
                    v.LinearVelocity += step.Gravity * (dt * v.GravityFactor);
                    velocities[i] = v;
                    Integrator.Integrate(world.MotionDatas.GetSubArray(i, 1),
                        world.MotionVelocities.GetSubArray(i, 1), dt);
                }
                step.SimulationType = SimulationType.NoPhysics;
                SystemAPI.SetSingleton(step);
            }
            solver.Dispose();
            return reason;
        }

        private PlanarFallback MapCrowd(ref SystemState state, ref PhysicsWorld world, NativeList<int> indices, NativeList<int> slides)
        {
            var projectiles = SystemAPI.GetComponentLookup<RangedProjectile>(true);
            var launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true);
            var enemies = SystemAPI.GetComponentLookup<Enemy>(true);
            for (int i = 0; i < world.NumDynamicBodies; ++i)
            {
                var body = world.Bodies[i];
                var v = world.MotionVelocities[i];
                if (!math.all(math.isfinite(v.LinearVelocity)) || !math.all(math.isfinite(v.AngularVelocity))
                    || !math.isfinite(v.InverseMass) || v.InverseMass < 0 ||
                    !math.all(math.isfinite(body.WorldFromBody.pos))) return PlanarFallback.NonFinite;
                if (projectiles.HasComponent(body.Entity))
                {
                    if (v.InverseMass != 0 || math.any(v.LinearVelocity != 0) || math.any(v.AngularVelocity != 0)
                        || !body.Collider.IsCreated || body.Collider.Value.Type != ColliderType.Sphere
                        || body.Collider.Value.GetCollisionResponse() != CollisionResponsePolicy.RaiseTriggerEvents)
                        return PlanarFallback.Projectile;
                    continue;
                }

                // COMBAT-010/011. A lethal launch stays solid until actual defeat.
                if (enemies.HasComponent(body.Entity) && launches.TryGetComponent(body.Entity, out var launch)
                    && launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    if (body.Collider.IsCreated) return PlanarFallback.DefeatedCollider;
                    slides.Add(i);
                }
                else indices.Add(i);
            }
            return indices.IsEmpty && slides.IsEmpty ? PlanarFallback.OnlyTriggers : PlanarFallback.None;
        }

        private PlanarFallback Prepare(ref SystemState state, ref ArenaSolver solver, ref PhysicsWorld world, NativeList<int> indices, float stepGravity)
        {
            var enemies = SystemAPI.GetComponentLookup<Enemy>(true);
            var constraints = SystemAPI.GetComponentLookup<EnemyGroundConstraint>(true);
            var launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true);
            var tiers = SystemAPI.GetComponentLookup<EnemyTier>(true);
            var dashers = SystemAPI.GetComponentLookup<DasherState>(true);
            var paths = SystemAPI.GetComponentLookup<AuthoritativeLaunchPath>(true);
            var masses = SystemAPI.GetComponentLookup<PhysicsMass>(true);
            var overrides = SystemAPI.GetComponentLookup<PhysicsMassOverride>(true);
            var armors = SystemAPI.GetComponentLookup<EnemyArmor>(true);
            var heads = SystemAPI.GetComponentLookup<SnakeHead>(true);
            var segments = SystemAPI.GetComponentLookup<SnakeSegment>(true);
            var ninjas = SystemAPI.GetComponentLookup<NinjaState>(true);
            var endpoints = SystemAPI.GetComponentLookup<LinkedPairEndpoint>(true);
            bool arcade = SystemAPI.TryGetSingleton<EnemyLaunchSettings>(out var settings) && settings.Arcade.Enabled;
            var bodies = world.Bodies;
            for (int slot = 0; slot < indices.Length; ++slot)
            {
                int i = indices[slot];
                var body = bodies[i];
                var entity = body.Entity;
                var velocity = world.MotionVelocities[i];
                var rules = new ArenaContactRules { InitialVelocity = velocity.LinearVelocity.xz };
                bool falling = false;
                bool kinematicBoss = SystemAPI.HasComponent<BossPart>(entity) || SystemAPI.HasComponent<ChickenBoss>(entity);
                rules.Dino = SystemAPI.HasComponent<DinoBoss>(entity);
                rules.Boss = kinematicBoss || rules.Dino || SystemAPI.HasComponent<RollingBoss>(entity);
                if (rules.Boss)
                {
                    if (kinematicBoss != (velocity.InverseMass == 0) || velocity.GravityFactor != 0 ||
                        math.any(velocity.InverseInertia != 0)) return PlanarFallback.DynamicBody;
                }
                else
                {
                    if (!enemies.HasComponent(entity)) return PlanarFallback.DynamicBody;
                    if (!constraints.TryGetComponent(entity, out var ground)) return PlanarFallback.Ground;
                    falling = ground.IsLocked == 0;
                    if (falling)
                    {
                        // COMBAT-018. Only the pre-landing interval with a resolved
                        // floor can fall freely. Punch snaps are owned by pre-physics.
                        if (ground.HasGround == 0 || ground.SnapRequested != 0 || !math.isfinite(ground.Height)
                            || body.WorldFromBody.pos.y <= ground.Height) return PlanarFallback.Ground;
                        float speed = velocity.LinearVelocity.y + stepGravity * (solver.Dt * velocity.GravityFactor);
                        // A speculative floor response can leave the spawn rising
                        // before the ground projection has ever locked it.
                        if (!math.isfinite(speed) || velocity.InverseMass <= 0 || stepGravity > 0 || velocity.GravityFactor < 0)
                            return PlanarFallback.Vertical;
                        solver.SetFall(slot, speed);
                    }
                    if (!launches.TryGetComponent(entity, out var launch)) return PlanarFallback.MissingLaunch;
                    bool hasTier = tiers.TryGetComponent(entity, out var tier);
                    if (hasTier && tier.Value != EnemyCombatTier.Normal) return PlanarFallback.Tier;
                    // ENEMY-005/006/007. The live collider must already exclude
                    // ordinary enemies. The post-step sweep owns gameplay hits.
                    bool dashing = dashers.TryGetComponent(entity, out var dash) && dash.Phase == DasherPhase.Dashing;
                    if (dashing && (!body.Collider.IsCreated ||
                        (body.Collider.Value.GetCollisionFilter().CollidesWith & DasherColliderModeSystem.EnemyCategory) != 0))
                        return PlanarFallback.Dash;
                    rules.Dashing = dashing;
                    rules.NormalTier = hasTier;
                    rules.Launched = launch.Phase == EnemyLaunchPhase.Launched;
                    if (endpoints.TryGetComponent(entity, out var endpoint)) rules.PartnerRecord = endpoint.Pair;
                    if (ninjas.TryGetComponent(entity, out var ninja))
                        rules.NinjaPass = NinjaDashContactSystem.Suppress(ninja, launch.Phase,
                            EnemyLaunchPhase.Active, EnemyCombatTier.Normal);
                    rules.Segment = segments.TryGetComponent(entity, out rules.Snake);
                    if (!masses.TryGetComponent(entity, out var mass)) return PlanarFallback.EnemyMass;
                    rules.GameplayInverseMass = mass.InverseMass;
                    rules.Motor = paths.HasComponent(entity) && paths.IsComponentEnabled(entity);
                    if (rules.Motor)
                    {
                        var path = paths[entity];
                        if (!rules.Launched || launch.Owner != EnemyLaunchOwner.Player || launch.LaunchSequence != path.LaunchSequence ||
                            velocity.InverseMass != 0 || !overrides.TryGetComponent(entity, out var mode) || mode.IsKinematic == 0 ||
                            mass.InverseMass <= 0 || !math.all(math.isfinite(path.IncomingVelocity)) ||
                            !math.all(math.isfinite(path.CrowdIncomingVelocity))) return PlanarFallback.InvalidMotor;
                        rules.Incoming = path.IncomingVelocity.xz;
                        rules.CrowdSurface = path.CrowdSurface;
                        rules.CrowdIncoming = path.CrowdIncomingVelocity.xz;
                    }
                    else if (velocity.InverseMass != 1)
                    {
                        // SNAKE-001/004. The head motor is kinematic until the
                        // last orb detaches. Scaled tail orbs retain their baked
                        // gameplay mass for damage and world mass for solving.
                        bool protectedHead = velocity.InverseMass == 0 &&
                            heads.TryGetComponent(entity, out var head) && SnakeHitRules.Protected(head);
                        if (!protectedHead && !(rules.Segment && velocity.InverseMass > 0))
                            return PlanarFallback.EnemyMass;
                    }
                    rules.CanReceive = !dashing && mass.InverseMass > 0 && hasTier && EnemyLaunchTransition.IsLaunchable(tier)
                        && (launch.Phase == EnemyLaunchPhase.Active || launch.Phase == EnemyLaunchPhase.Recovering)
                        && !(armors.TryGetComponent(entity, out var armor) &&
                            (armor.Stages > 0 || SystemAPI.Time.ElapsedTime < armor.ProtectedUntil))
                        && !SnakeHitRules.Protected(entity, heads, segments);
                }
                if (!falling && math.abs(velocity.LinearVelocity.y) > .001f) return PlanarFallback.Vertical;
                if (math.lengthsq(velocity.AngularVelocity.xz) > 1e-6f) return PlanarFallback.Spin;
                if (math.distancesq(world.MotionDatas[i].WorldFromMotion.pos.xz, body.WorldFromBody.pos.xz) > 1e-8f)
                    return PlanarFallback.CenterOffset;
                if (!ArenaSolver.TryRadius(body, out float radius)) return PlanarFallback.Shape;
                if (body.Collider.Value.GetCollisionResponse() != CollisionResponsePolicy.CollideRaiseCollisionEvents)
                    return PlanarFallback.Response;
                solver.SetBody(slot, body, radius, velocity.InverseInertia.y, velocity.LinearVelocity.xz, velocity.AngularVelocity.y);
                // Ordinary flight loses speed once in recovery. A walking
                // enemy still pays the real supporting surface's friction.
                rules.Arcade = arcade && rules.Launched && !rules.Boss && !rules.Segment && !heads.HasComponent(entity)
                    && rules.NormalTier && !dashers.HasComponent(entity)
                    && !endpoints.HasComponent(entity);
                if (!falling && velocity.InverseMass > 0 && !rules.Arcade)
                    rules.FloorAcceleration = math.max(0, -stepGravity * velocity.GravityFactor);
                solver.Rules[slot] = rules;
                var disc = solver.D[slot];
                disc.InverseMass = velocity.InverseMass;
                solver.D[slot] = disc;
            }
            // The final body is Unity's collider-less default joint anchor.
            int surfaceCount = 0;
            for (int i = world.NumDynamicBodies; i < world.NumBodies - 1; ++i)
            {
                var body = bodies[i];
                if (!body.Collider.IsCreated || enemies.HasComponent(body.Entity)) return PlanarFallback.StaticBody;
                if (body.Scale <= 0)
                {
                    // PILLAR-002/005. Regeneration hides the unavailable collider
                    // at zero scale. Never send it through a scaled shape query.
                    if (body.Scale == 0 && SystemAPI.HasComponent<FallingPillar>(body.Entity))
                    {
                        var phase = SystemAPI.GetComponent<FallingPillar>(body.Entity).Phase;
                        var filter = body.Collider.Value.GetCollisionFilter();
                        if ((phase == PillarPhase.Waiting || phase == PillarPhase.Consumed)
                            && filter.BelongsTo == 0 && filter.CollidesWith == 0 && filter.GroupIndex == 0) continue;
                    }
                    return PlanarFallback.StaticBody;
                }
                solver.SetSurface(surfaceCount++, body, i, SystemAPI.HasComponent<CoverEnclosure>(body.Entity));
            }
            solver.SurfaceCount = surfaceCount;
            return PlanarFallback.None;
        }

        // Planted shooters need the Unity mass-factor Jacobian only when struck.
        // Discard the candidate before export and let that step run unmodified.
        private bool NeedsResistance(ref SystemState state, ref ArenaSolver solver)
        {
            if (solver.Events.IsEmpty) return false;
            var launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true);
            var tiers = SystemAPI.GetComponentLookup<EnemyTier>(true);
            var dinos = SystemAPI.GetComponentLookup<DinoBoss>(true);
            var sporellas = SystemAPI.GetComponentLookup<SporellaSettings>(true);
            var mushrooms = SystemAPI.GetBufferLookup<MushroomBodyHit>(true);
            foreach (var pair in solver.Events)
            {
                if (pair.B < 0 || solver.Rules[pair.A].Dino || solver.Rules[pair.B].Dino) continue;
                Entity a = solver.Shapes[pair.A].Entity, b = solver.Shapes[pair.B].Entity;
                if (LaunchImpactResistanceContactSystem.Resists(a, b, tiers, dinos, launches, mushrooms, sporellas)
                    || LaunchImpactResistanceContactSystem.Resists(b, a, tiers, dinos, launches, mushrooms, sporellas))
                    return true;
            }
            return false;
        }

        private static bool Valid(ref ArenaSolver solver)
        {
            foreach (var d in solver.D)
                if (!math.all(math.isfinite(new float4(d.P, d.V))) ||
                    !math.all(math.isfinite(new float2(d.Spin, d.Turn)))) return false;
            return true;
        }

        private static void Export(ref ArenaSolver solver, ref PhysicsWorld world, NativeList<int> indices,
            DynamicBuffer<CrowdSolverSlot> slots, DynamicBuffer<PlanarImpact> impacts)
        {
            var poses = world.MotionDatas;
            var velocities = world.MotionVelocities;
            slots.ResizeUninitialized(world.NumDynamicBodies);
            for (int i = 0; i < slots.Length; ++i)
                slots[i] = new CrowdSolverSlot { ExportIndex = i, Incoming = velocities[i].LinearVelocity };
            foreach (var d in solver.D)
            {
                int i = indices[d.Slot];
                var pose = poses[i];
                var v = velocities[i];
                pose.WorldFromMotion.pos.xz = d.P;
                pose.WorldFromMotion.rot = math.mul(quaternion.RotateY(d.Turn), pose.WorldFromMotion.rot);
                float damping = math.max(0, 1 - pose.LinearDamping * solver.Dt);
                v.LinearVelocity.xz = d.V * damping;
                if (solver.Falls.IsCreated && solver.Falls[d.Slot].Active)
                {
                    float speed = solver.Falls[d.Slot].Speed;
                    pose.WorldFromMotion.pos.y += speed * solver.Dt;
                    v.LinearVelocity.y = speed * damping;
                }
                v.AngularVelocity.y = d.Spin * math.max(0, 1 - pose.AngularDamping * solver.Dt);
                poses[i] = pose;
                velocities[i] = v;
            }

            var bodies = world.Bodies;
            foreach (var pair in solver.Events)
            {
                int a = indices[pair.A];
                int b = pair.B >= 0 ? indices[pair.B] : solver.Surfaces[-1 - pair.B].Index;
                impacts.Add(new PlanarImpact
                {
                    EntityA = bodies[a].Entity, EntityB = bodies[b].Entity,
                    BodyIndexA = a, BodyIndexB = b,
                    // Unity's event normal points from B towards A.
                    Normal = new float3(-pair.N.x, 0, -pair.N.y),
                    Point = new float3(pair.Point.x, poses[a].WorldFromMotion.pos.y, pair.Point.y),
                    Impulse = pair.J
                });
            }
        }
    }

    [BurstCompile, UpdateInGroup(typeof(PhysicsSystemGroup))]
    [UpdateAfter(typeof(PhysicsSimulationGroup)), UpdateBefore(typeof(ExportPhysicsWorld))]
    public partial struct PlanarStepRestoreSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<PlanarCrowdStep>();

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (SystemAPI.GetSingleton<PlanarCrowdStep>().Active)
                SystemAPI.GetSingletonRW<PhysicsStep>().ValueRW.SimulationType = SimulationType.UnityPhysics;
        }
    }
}
