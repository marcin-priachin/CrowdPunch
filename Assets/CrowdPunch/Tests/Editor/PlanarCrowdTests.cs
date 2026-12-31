using System;
using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Physics;
using CrowdPunch.Systems.Physics.Planar;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

namespace CrowdPunch.Tests
{
    // VISION-004, COMBAT-002/003/012/018. Exercise the real picker, order, export
    // and launch resolver in a disposable world, including a return to Unity.
    public sealed class PlanarCrowdTests
    {
        private World world;
        private EntityManager em;
        private Entity settings;
        private PhysicsSystemGroup physics;
        private SystemHandle impacts;
        private readonly List<BlobAssetReference<Collider>> shapes = new List<BlobAssetReference<Collider>>();
        private const float Dt = 1f / 60;
        private int tick;

        [SetUp]
        public void SetUp()
        {
            world = new World("Grounded planar crowd tests");
            em = world.EntityManager;
            world.GetOrCreateSystemManaged<SimulationSystemGroup>();
            world.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>();
            var systems = new List<Type>
            {
                typeof(CrowdSolverRetireSystem), typeof(CrowdSolverOrderSystem), typeof(CrowdExportOrderSystem),
                typeof(CrowdRestoreOrderSystem), typeof(PlanarCrowdSystem), typeof(PlanarStepRestoreSystem),
                typeof(LaunchSweepPairSystem), typeof(AuthoritativeLaunchContactSystem),
                typeof(LinkedPairContactSystem), typeof(CoverEnclosureContactSystem),
                typeof(SnakeContactSystem), typeof(NinjaDashContactSystem),
                typeof(LaunchImpactResistanceContactSystem), typeof(LaunchImpactResistanceJacobianSystem)
            };
            foreach (var type in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
                if (type.Namespace == "Unity.Physics.Systems") systems.Add(type);
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world, systems);
            physics = world.GetOrCreateSystemManaged<PhysicsSystemGroup>();
            impacts = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            settings = em.CreateEntity(typeof(PlanarCrowdStep));
            em.AddBuffer<PlanarImpact>(settings);
            var step = PhysicsStep.Default;
            step.Gravity = float3.zero;
            em.AddComponentData(settings, step);
            em.AddComponentData(settings, new EnemyLaunchSettings
            {
                MinimumPropagationImpulse = 1.5f, MinimumDamageImpulse = 2,
                BaseCollisionDamageMultiplier = 1, MaximumCollisionDamageMultiplier = 1
            });
            tick = 0;
        }

        [TearDown]
        public void TearDown()
        {
            world.Dispose();
            foreach (var shape in shapes) shape.Dispose();
            shapes.Clear();
        }

        private Entity Body(BlobAssetReference<Collider> shape, float3 p)
        {
            shapes.Add(shape);
            var e = em.CreateEntity(typeof(LocalTransform), typeof(LocalToWorld), typeof(PhysicsWorldIndex),
                typeof(Simulate), typeof(PhysicsCollider));
            em.SetComponentData(e, LocalTransform.FromPosition(p));
            em.SetComponentData(e, new PhysicsCollider { Value = shape });
            return e;
        }

        private Entity EnemyAt(float x, float z, float radius, float speed = 0, bool ghost = false)
        {
            var material = Material.Default;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            material.Restitution = .75f;
            material.Friction = .05f;
            var filter = new CollisionFilter { BelongsTo = 128, CollidesWith = ghost ? ~128u : uint.MaxValue };
            var shape = CapsuleCollider.Create(new CapsuleGeometry
            {
                Vertex0 = -.5f * math.up(), Vertex1 = .5f * math.up(), Radius = radius
            }, filter, material);
            var e = Body(shape, new float3(x, 0, z));
            em.AddComponent<Enemy>(e);
            em.AddComponent<EnemyTier>(e);
            em.AddComponentData(e, new EnemyGroundConstraint { IsLocked = 1, HasGround = 1 });
            var mass = PhysicsMass.CreateDynamic(shape.Value.MassProperties, 1);
            mass.InverseInertia.xz = 0;
            em.AddComponentData(e, mass);
            em.AddComponentData(e, new PhysicsVelocity { Linear = new float3(speed, 0, 0) });
            em.AddComponentData(e, new Health { Current = 100, Max = 100 });
            em.AddComponent<DamageRequest>(e);
            em.SetComponentEnabled<DamageRequest>(e, false);
            em.AddBuffer<CollisionDamageHistory>(e);
            em.AddComponentData(e, speed == 0 ? default : new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Launched, Owner = EnemyLaunchOwner.Player, LaunchSequence = 1,
                LaunchDamage = 30, OriginatingPunchSequence = 7, LastCause = EnemyLaunchCause.PlayerPunch
            });
            return e;
        }

        private bool Step(bool wizard = false)
        {
            world.SetTime(new TimeData(++tick * Dt, Dt));
            physics.Update();
            if (wizard) world.GetOrCreateSystem<WizardImpactZoneSystem>().Update(world.Unmanaged);
            impacts.Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            Assert.AreEqual(SimulationType.UnityPhysics, em.GetComponentData<PhysicsStep>(settings).SimulationType);
            bool active = em.GetComponentData<PlanarCrowdStep>(settings).Active;
            using var query = em.CreateEntityQuery(typeof(SimulationSingleton));
            Assert.AreEqual(active ? SimulationType.NoPhysics : SimulationType.UnityPhysics,
                query.GetSingleton<SimulationSingleton>().Type);
            return active;
        }

        private void Floor(float friction = .6f, float height = -1, bool ice = false)
        {
            var step = PhysicsStep.Default;
            step.Gravity = new float3(0, -9.81f, 0);
            em.SetComponentData(settings, step);
            var material = Material.Default;
            material.Friction = friction;
            material.FrictionCombinePolicy = ice ? Material.CombinePolicy.Minimum : Material.CombinePolicy.ArithmeticMean;
            Body(BoxCollider.Create(new BoxGeometry { Size = new float3(40, 1, 40),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material),
                math.up() * (height - .5f));
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void Combat003FloorTractionMatchesNativeCrossingAndChainOpportunity(bool native, bool ice)
        {
            world.Unmanaged.ResolveSystemStateRef(world.GetOrCreateSystem<PlanarCrowdSystem>()).Enabled = !native;
            Floor(ice ? 0 : .6f, ice: ice);
            var target = EnemyAt(1.5f, -1.1f, .5f);
            // Reproduce a chase body's 18 m/s^2 approach across a shot.
            // At 30 ticks, ignoring friction puts the receiver past the lane.
            for (int i = 0; i < 30; ++i)
            {
                var velocity = em.GetComponentData<PhysicsVelocity>(target);
                velocity.Linear.z += 18 * Dt;
                em.SetComponentData(target, velocity);
                Assert.AreEqual(!native, Step());
            }
            float increment = (18 - (ice ? 0 : .325f * 9.81f)) * Dt;
            Assert.AreEqual(30 * increment, em.GetComponentData<PhysicsVelocity>(target).Linear.z, .001f);
            Assert.AreEqual(-1.1f + 465 * increment * Dt, em.GetComponentData<LocalTransform>(target).Position.z, .001f);
            Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(target));
            var source = EnemyAt(0, 0, .5f, 180);
            Assert.AreEqual(!native, Step());
            var launch = em.GetComponentData<EnemyLaunchState>(target);
            Assert.AreEqual(!ice, launch.Phase == EnemyLaunchPhase.Launched);
            Assert.AreEqual(!ice, em.IsComponentEnabled<DamageRequest>(target));
            if (ice) return;
            Assert.AreEqual(EnemyLaunchOwner.Player, launch.Owner);
            Assert.AreEqual(7, launch.OriginatingPunchSequence);
            Assert.AreEqual(1, launch.FeedbackChainDepth);
            var history = em.GetBuffer<CollisionDamageHistory>(target);
            Assert.AreEqual(1, history.Length);
            Assert.AreEqual(source, history[0].Source);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat018FloorFrictionSharesOneLimitWithSpin(bool native)
        {
            world.Unmanaged.ResolveSystemStateRef(world.GetOrCreateSystem<PlanarCrowdSystem>()).Enabled = !native;
            Floor();
            var e = EnemyAt(0, 0, .5f, 3);
            float inverseInertia = em.GetComponentData<PhysicsMass>(e).InverseInertia.y;
            em.AddComponentData(e, new PhysicsGravityFactor { Value = .5f });
            em.SetComponentData(e, new PhysicsVelocity
            {
                Linear = math.right() * 3, Angular = math.up() * (4 * inverseInertia)
            });
            Assert.AreEqual(!native, Step());
            float ratio = 1 - .325f * .5f * 9.81f * Dt / 5;
            var result = em.GetComponentData<PhysicsVelocity>(e);
            Assert.AreEqual(3 * ratio, result.Linear.x, .0001f);
            Assert.AreEqual(4 * inverseInertia * ratio, result.Angular.y, .001f);
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
        }

        [Test]
        public void Combat018SupportNeverReversesMotionAndIgnoresCeilingsAndGaps()
        {
            Floor(height: -1.04f);
            Floor(height: 2);
            var e = EnemyAt(0, 0, .5f, .01f);
            Assert.IsTrue(Step());
            Assert.AreEqual(.01f, em.GetComponentData<PhysicsVelocity>(e).Linear.x, .00001f);
            Floor();
            Assert.IsTrue(Step());
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(e).Linear.x, .00001f);
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
        }

        [Test]
        public void Combat003SeveralSweepsSpendOneFloorLoadAndKeepTheMotorAndChain()
        {
            Floor();
            Floor(); // Overlapping flat leaves must not multiply support.
            var observer = EnemyAt(-5, 6, .5f, 10);
            var zeroGravity = EnemyAt(-5, -6, .5f, 10);
            em.AddComponentData(zeroGravity, new PhysicsGravityFactor());
            var driver = Motor(12, 90);
            EnemyAt(1.2f, 0, .5f);
            EnemyAt(2.6f, 0, .5f);
            var last = EnemyAt(4, 0, .5f);
            Assert.IsTrue(Step());
            Assert.AreEqual(10 - .325f * 9.81f * Dt, em.GetComponentData<PhysicsVelocity>(observer).Linear.x, .0001f);
            Assert.AreEqual(10, em.GetComponentData<PhysicsVelocity>(zeroGravity).Linear.x, .0001f);
            Assert.AreEqual(12, em.GetComponentData<PhysicsVelocity>(driver).Linear.x, .0001f);
            Assert.AreEqual(3, em.GetComponentData<EnemyLaunchState>(last).FeedbackChainDepth);
            Assert.AreEqual(1, em.GetBuffer<CollisionDamageHistory>(last).Length);
        }

        [TestCase(PillarPhase.Waiting, false, true)]
        [TestCase(PillarPhase.Consumed, false, true)]
        [TestCase(PillarPhase.Upright, false, false)]
        [TestCase(PillarPhase.Waiting, true, false)]
        public void Pillar005OnlyHiddenNonSolidPillarsCanLeaveTheSurfaceList(
            PillarPhase phase, bool solid, bool planar)
        {
            var box = new BoxGeometry { Size = new float3(.2f, 4, 6), Orientation = quaternion.identity, BevelRadius = 0 };
            var filter = solid ? CollisionFilter.Default : default;
            var hidden = Body(BoxCollider.Create(box, filter, Material.Default), math.right() * 1.2f);
            em.AddComponentData(hidden, new FallingPillar { Phase = phase });
            em.SetComponentData(hidden, LocalTransform.FromPositionRotationScale(math.right() * 1.2f, quaternion.identity, 0));
            var wall = Body(BoxCollider.Create(box), math.right() * 2.5f);
            var shot = EnemyAt(0, 0, .5f, 180);
            if (planar) Falling(0, 8);
            Assert.AreEqual(planar, Step());
            if (!planar)
            {
                Assert.AreEqual(PlanarFallback.StaticBody, em.GetComponentData<PlanarCrowdStep>(settings).Fallback);
                return;
            }
            // The contact still refers to the original static index after compaction.
            Assert.AreEqual(wall, em.GetBuffer<PlanarImpact>(settings)[0].EntityB);
            if (phase != PillarPhase.Waiting) return;
            em.SetComponentData(hidden, new FallingPillar { Phase = PillarPhase.Upright });
            em.SetComponentData(hidden, LocalTransform.FromPosition(math.right() * 1.2f));
            var upright = BoxCollider.Create(box);
            shapes.Add(upright);
            em.SetComponentData(hidden, new PhysicsCollider { Value = upright });
            em.SetComponentData(shot, LocalTransform.FromPosition(float3.zero));
            em.SetComponentData(shot, new PhysicsVelocity { Linear = math.right() * 180 });
            Assert.IsTrue(Step());
            Assert.AreEqual(hidden, em.GetBuffer<PlanarImpact>(settings)[0].EntityB);
        }

        private Entity Dash(bool player, bool filtered = true)
        {
            var e = EnemyAt(0, 0, .5f, 60, filtered);
            if (!player) em.SetComponentData(e, default(EnemyLaunchState));
            em.AddComponentData(e, new DasherState
            {
                Phase = DasherPhase.Dashing, LockedDirection = math.right(), DashSequence = 3,
                NormalizedLaunchSequence = 1, DashDistanceTravelled = 5, HasHitPlayer = 1,
                PreservedLaunchedVelocity = math.right() * 60
            });
            em.AddComponentData(e, new DasherSettings
            {
                DashSpeed = 60, MaximumDistance = 6, RecoveryDuration = .4f,
                LaunchedEnemyDamage = 8, LaunchedEnemyKnockback = 20
            });
            em.AddComponentData(e, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.AddBuffer<DasherHitHistory>(e);
            return e;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Enemy006And007OnlyLaunchedDashSweepsTheVictim(bool player)
        {
            var source = Dash(player);
            var victim = EnemyAt(1.5f, 0, .5f);
            em.AddComponentData(victim, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.AddComponent<KnockbackResponse>(victim);
            em.AddComponent<ExternalImpulse>(victim);
            em.SetComponentEnabled<ExternalImpulse>(victim, false);
            Assert.IsTrue(Step());
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
            var sweep = world.GetOrCreateSystem<DasherEnemyImpactSystem>();
            sweep.Update(world.Unmanaged);
            sweep.Update(world.Unmanaged);
            Assert.AreEqual(1, em.GetComponentData<LocalTransform>(source).Position.x, .0001f);
            Assert.AreEqual(60, em.GetComponentData<PhysicsVelocity>(source).Linear.x, .0001f);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(victim).Linear.x, .0001f);
            Assert.AreEqual(player, em.IsComponentEnabled<DamageRequest>(victim));
            Assert.AreEqual(player, em.IsComponentEnabled<ExternalImpulse>(victim));
            Assert.AreEqual(player ? 1 : 0, em.GetBuffer<DasherHitHistory>(source).Length);
            var launch = em.GetComponentData<EnemyLaunchState>(victim);
            Assert.AreEqual(player ? EnemyLaunchPhase.Launched : EnemyLaunchPhase.Active, launch.Phase);
            if (player)
            {
                Assert.AreEqual(8, em.GetComponentData<DamageRequest>(victim).Amount);
                Assert.AreEqual(20, em.GetComponentData<ExternalImpulse>(victim).Value.x);
                Assert.AreEqual(EnemyLaunchOwner.Player, launch.Owner);
                Assert.AreEqual(7, launch.OriginatingPunchSequence);
                Assert.AreEqual(1, launch.FeedbackChainDepth);
            }
            world.GetOrCreateSystem<CrowdPunch.Systems.Movement.DasherMovementSystem>().Update(world.Unmanaged);
            var recovered = em.GetComponentData<DasherState>(source);
            Assert.AreEqual(DasherPhase.Recovering, recovered.Phase);
            Assert.AreEqual(.4f, recovered.SecondsRemaining);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Enemy005WallRedirectKeepsSpeedAndBudgetOnBothPaths(bool player, bool native)
        {
            var e = Dash(player);
            world.Unmanaged.ResolveSystemStateRef(world.GetOrCreateSystem<PlanarCrowdSystem>()).Enabled = !native;
            // A positive contact gap on a zero-restitution wall permits
            // forward motion up to the face in Unity's speculative solve.
            // Compare the stopped head-on case at the face itself.
            Body(BoxCollider.Create(new BoxGeometry { Size = new float3(.2f, 4, 6),
                Orientation = quaternion.identity, BevelRadius = 0 }), math.right() * .6f);
            Assert.AreEqual(!native, Step());
            world.GetOrCreateSystem<DasherObstacleRedirectSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            var dash = em.GetComponentData<DasherState>(e);
            Assert.AreEqual(DasherPhase.Dashing, dash.Phase);
            Assert.AreEqual(-1, dash.LockedDirection.x, .001f);
            Assert.AreEqual(-60, em.GetComponentData<PhysicsVelocity>(e).Linear.x, .001f);
            Assert.AreEqual(5, dash.DashDistanceTravelled);
            Assert.AreEqual(3, dash.DashSequence);
            Assert.AreEqual(1, dash.HasHitPlayer);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Enemy005GlancingWallTakesSolvedDirectionAndRestoresDashSpeed(bool native)
        {
            var e = Dash(false);
            world.Unmanaged.ResolveSystemStateRef(world.GetOrCreateSystem<PlanarCrowdSystem>()).Enabled = !native;
            var material = Material.Default;
            material.Restitution = .75f;
            material.Friction = 0;
            Body(BoxCollider.Create(new BoxGeometry { Size = new float3(.2f, 4, 6),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material), math.right() * 1.2f);
            em.SetComponentData(e, new PhysicsVelocity { Linear = new float3(48, 0, 36) });
            var dash = em.GetComponentData<DasherState>(e);
            dash.LockedDirection = new float3(.8f, 0, .6f);
            em.SetComponentData(e, dash);
            Assert.AreEqual(!native, Step());
            var solved = em.GetComponentData<PhysicsVelocity>(e).Linear.xz;
            Assert.Less(solved.x, -30);
            Assert.Greater(solved.y, 30);
            world.GetOrCreateSystem<DasherObstacleRedirectSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            var velocity = em.GetComponentData<PhysicsVelocity>(e).Linear.xz;
            Assert.AreEqual(60, math.length(velocity), .001f);
            Assert.Less(math.distance(math.normalize(solved), em.GetComponentData<DasherState>(e).LockedDirection.xz), .001f);
        }

        [Test]
        public void Enemy006StaleSolidDashMaskRejectsTheStep()
        {
            Dash(false, false);
            Assert.IsFalse(Step());
            Assert.AreEqual(PlanarFallback.Dash, em.GetComponentData<PlanarCrowdStep>(settings).Fallback);
        }

        private Entity Falling(float x, float height, float speed = 0, float vertical = -6)
        {
            var e = EnemyAt(x, 0, .5f, speed);
            em.SetComponentData(e, LocalTransform.FromPosition(new float3(x, height, 0)));
            em.SetComponentData(e, new EnemyGroundConstraint { HasGround = 1 });
            em.SetComponentData(e, new PhysicsVelocity { Linear = new float3(speed, vertical, 0) });
            return e;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat018FreeFallUsesNativeGravityThenDampingOnce(bool native)
        {
            var e = Falling(0, 4, 12);
            var step = PhysicsStep.Default;
            step.Gravity = -math.up() * 12;
            em.SetComponentData(settings, step);
            em.AddComponentData(e, new PhysicsGravityFactor { Value = .5f });
            em.AddComponentData(e, new PhysicsDamping { Linear = 3 });
            world.Unmanaged.ResolveSystemStateRef(world.GetOrCreateSystem<PlanarCrowdSystem>()).Enabled = !native;
            Assert.AreEqual(!native, Step());
            var p = em.GetComponentData<LocalTransform>(e).Position;
            var v = em.GetComponentData<PhysicsVelocity>(e).Linear;
            Assert.AreEqual(4 - 6.1f * Dt, p.y, .0001f);
            Assert.AreEqual(-6.1f * .95f, v.y, .0001f);
            Assert.AreEqual(.2f, p.x, .0001f);
            Assert.AreEqual(11.4f, v.x, .0001f);
            Assert.AreEqual(0, em.GetComponentData<EnemyGroundConstraint>(e).IsLocked);
        }

        [Test]
        public void Combat018LandingLocksOnlyHeightOnTheAuthoredPlane()
        {
            // The authored ground plane can exist without a physical floor.
            var e = Falling(0, .08f, 12);
            Assert.IsTrue(Step());
            world.GetOrCreateSystem<EnemyGroundReconciliationSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            Assert.AreEqual(1, em.GetComponentData<EnemyGroundConstraint>(e).IsLocked);
            Assert.AreEqual(0, em.GetComponentData<LocalTransform>(e).Position.y);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(e).Linear.y);
            Assert.AreEqual(12, em.GetComponentData<PhysicsVelocity>(e).Linear.x);
            Assert.IsTrue(Step());
            Assert.AreEqual(.4f, em.GetComponentData<LocalTransform>(e).Position.x, .001f);
        }

        [Test]
        public void Combat018SolidFloorKeepsSpeculativeBounceAndReturnsToPlanarFlight()
        {
            var material = Material.Default;
            material.Restitution = .75f;
            Body(BoxCollider.Create(new BoxGeometry { Size = new float3(12, 1, 12),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material), -math.up() * 1.5f);
            var e = Falling(0, .08f);
            Assert.IsFalse(Step());
            Assert.AreEqual(PlanarFallback.Vertical, em.GetComponentData<PlanarCrowdStep>(settings).Fallback);
            world.GetOrCreateSystem<EnemyGroundReconciliationSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            var height = em.GetComponentData<LocalTransform>(e).Position.y;
            float rising = em.GetComponentData<PhysicsVelocity>(e).Linear.y;
            Assert.Greater(rising, 0);
            Assert.AreEqual(0, em.GetComponentData<EnemyGroundConstraint>(e).IsLocked);
            Assert.IsTrue(Step());
            Assert.AreEqual(height + rising * Dt, em.GetComponentData<LocalTransform>(e).Position.y, .0001f);
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
        }

        [TestCase(0.5f, true)]
        [TestCase(4f, false)]
        public void Combat018HeightSeparatesCrossingsFromLateralChainHits(float height, bool hits)
        {
            var first = EnemyAt(1.2f, 0, .5f);
            var next = EnemyAt(2.4f, 0, .5f);
            var e = Falling(0, height, 180);
            Assert.IsTrue(Step());
            Assert.AreEqual(hits, em.IsComponentEnabled<DamageRequest>(first));
            Assert.AreEqual(hits, em.IsComponentEnabled<DamageRequest>(next));
            Assert.AreEqual(hits ? 2 : 0, em.GetComponentData<EnemyLaunchState>(next).FeedbackChainDepth);
            Assert.AreEqual(height - .1f, em.GetComponentData<LocalTransform>(e).Position.y, .0001f);
            if (!hits) Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat018CapsAndRaisedShelvesNeedNativeVerticalResponse(bool shelf)
        {
            if (shelf)
                Body(BoxCollider.Create(new BoxGeometry { Size = new float3(4, 1, 4),
                    Orientation = quaternion.identity, BevelRadius = 0 }), math.up() * .5f);
            else EnemyAt(0, 0, .5f);
            var e = Falling(0, 2.05f);
            Assert.IsFalse(Step());
            Assert.AreEqual(PlanarFallback.Vertical, em.GetComponentData<PlanarCrowdStep>(settings).Fallback);
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
            Assert.GreaterOrEqual(em.GetComponentData<LocalTransform>(e).Position.y, 1.999f);
        }

        [TestCase(.45f, .45f, .95f, false)]
        [TestCase(.45f, .60f, .99f, true)]
        [TestCase(.55f, .60f, 1.1f, true)]
        [TestCase(.60f, .60f, 1.21f, false)]
        public void SweptGrazesUseBothRadii(float a, float b, float offset, bool hit)
        {
            var victim = EnemyAt(1.5f, offset, b);
            EnemyAt(0, 0, a, 180);
            Assert.IsTrue(Step());
            Assert.AreEqual(hit, em.GetComponentData<EnemyLaunchState>(victim).Phase == EnemyLaunchPhase.Launched);
            Assert.AreEqual(hit, em.IsComponentEnabled<DamageRequest>(victim));
            if (hit) Assert.Greater(math.abs(em.GetComponentData<PhysicsVelocity>(victim).Angular.y), .01f);
        }

        [Test]
        public void FilteredPairPassesThroughWithoutContacts()
        {
            var target = EnemyAt(1.5f, 0, .6f, ghost: true);
            var source = EnemyAt(0, 0, .6f, 180);
            Assert.IsTrue(Step());
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
            Assert.AreEqual(3, em.GetComponentData<LocalTransform>(source).Position.x, .001f);
            Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(target));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SameStepChainKeepsOwnershipDepthAndOneDamageRequest(bool reversed)
        {
            Entity first, second;
            if (reversed)
            {
                second = EnemyAt(2.4f, 0, .6f);
                first = EnemyAt(1.2f, 0, .45f);
                EnemyAt(0, 0, .5f, 90);
            }
            else
            {
                EnemyAt(0, 0, .5f, 90);
                first = EnemyAt(1.2f, 0, .45f);
                second = EnemyAt(2.4f, 0, .6f);
            }
            Assert.IsTrue(Step());
            foreach (var e in new[] { first, second })
            {
                var launch = em.GetComponentData<EnemyLaunchState>(e);
                Assert.AreEqual(EnemyLaunchPhase.Launched, launch.Phase);
                Assert.AreEqual(EnemyLaunchOwner.Player, launch.Owner);
                Assert.AreEqual(7, launch.OriginatingPunchSequence);
                Assert.AreEqual(e == first ? 1 : 2, launch.FeedbackChainDepth);
                Assert.AreEqual(1, em.GetBuffer<CollisionDamageHistory>(e).Length);
                Assert.AreEqual(30, em.GetComponentData<DamageRequest>(e).Amount);
            }
            Assert.Greater(em.GetComponentData<PhysicsVelocity>(second).Linear.x, 60);
        }

        [TestCase(0f)]
        [TestCase(1.57079633f)]
        [TestCase(3.14159265f)]
        [TestCase(-1.57079633f)]
        [TestCase(.61f)]
        public void SweepsThinTransformedWallFromEverySide(float angle)
        {
            var q = quaternion.RotateY(angle);
            var forward = math.rotate(q, new float3(1, 0, 0));
            var material = Material.Default;
            material.Restitution = .75f;
            var shape = BoxCollider.Create(new BoxGeometry { Size = new float3(.04f, 4, 6),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material);
            var wall = Body(shape, forward * 1.5f);
            em.SetComponentData(wall, LocalTransform.FromPositionRotationScale(forward * 1.5f, q, 1.5f));
            var seed = EnemyAt(0, 0, .6f, 180);
            em.SetComponentData(seed, new PhysicsVelocity { Linear = forward * 180 });
            Assert.IsTrue(Step());
            Assert.AreEqual(-135, math.dot(forward, em.GetComponentData<PhysicsVelocity>(seed).Linear), .1f);
            Assert.Less(math.dot(forward, em.GetComponentData<LocalTransform>(seed).Position), 0);
            var impact = em.GetBuffer<PlanarImpact>(settings)[0];
            Assert.AreEqual(wall, impact.EntityB);
            Assert.Less(math.dot(forward, impact.Normal), -.999f);
            Assert.AreEqual(1.47f, math.dot(forward, impact.Point), .004f);
        }

        // COMBAT-012. Compare the speed available for the next transfer after
        // a real bank, with both a low-bounce wall and a high-bounce surface.
        [TestCase(0f, false)]
        [TestCase(0f, true)]
        [TestCase(.95f, false)]
        [TestCase(.95f, true)]
        public void SecondaryBankMatchesNativeSurfaceMaterial(float bounce, bool native)
        {
            var solver = world.GetOrCreateSystem<PlanarCrowdSystem>();
            world.Unmanaged.ResolveSystemStateRef(solver).Enabled = !native;
            var material = Material.Default;
            material.Restitution = bounce;
            material.RestitutionCombinePolicy = Material.CombinePolicy.ArithmeticMean;
            var box = BoxCollider.Create(new BoxGeometry { Size = new float3(.2f, 4, 6),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material);
            Body(box, math.right() * 1.2f);
            var victim = EnemyAt(0, 0, .5f, 60);
            var launch = em.GetComponentData<EnemyLaunchState>(victim);
            launch.LastCause = EnemyLaunchCause.EnemyCollision;
            launch.FeedbackChainDepth = 2;
            em.SetComponentData(victim, launch);
            Assert.AreEqual(!native, Step());
            float expected = -60 * (.75f + bounce) * .5f;
            Assert.AreEqual(expected, em.GetComponentData<PhysicsVelocity>(victim).Linear.x, .01f);
            Assert.AreEqual(2, em.GetComponentData<EnemyLaunchState>(victim).FeedbackChainDepth);
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        public void GlancingBankUsesCombinedFriction(float friction)
        {
            var material = Material.Default;
            material.Restitution = .75f;
            material.Friction = friction;
            material.FrictionCombinePolicy = Material.CombinePolicy.GeometricMean;
            Body(BoxCollider.Create(new BoxGeometry { Size = new float3(.2f, 4, 8),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material),
                math.right() * 1.2f);
            var seed = EnemyAt(0, 0, .5f, 60);
            em.SetComponentData(seed, new PhysicsVelocity { Linear = new float3(60,0,60) });
            Assert.IsTrue(Step());
            var v = em.GetComponentData<PhysicsVelocity>(seed).Linear;
            Assert.AreEqual(-45, v.x, .01f);
            Assert.AreEqual(60 - 105 * math.sqrt(.05f * friction), v.z, .01f);
        }

        [Test]
        public void RangedArcRetainsItsBodySlotWithoutParticipatingInTheChain()
        {
            var material = Material.Default;
            material.CollisionResponse = CollisionResponsePolicy.RaiseTriggerEvents;
            var shape = SphereCollider.Create(new SphereGeometry { Radius = .3f }, CollisionFilter.Default, material);
            var projectile = Body(shape, new float3(.6f, 0, 0));
            em.AddComponent<RangedProjectile>(projectile);
            em.AddComponent<PhysicsVelocity>(projectile);
            em.AddComponentData(projectile, PhysicsMass.CreateKinematic(shape.Value.MassProperties));
            var source = EnemyAt(0, 0, .5f, 90);
            var target = EnemyAt(1.25f, 0, .5f);
            Assert.IsTrue(Step());
            Assert.AreEqual(.6f, em.GetComponentData<LocalTransform>(projectile).Position.x);
            Assert.AreEqual(7, em.GetComponentData<EnemyLaunchState>(target).OriginatingPunchSequence);
            var contact = em.GetBuffer<PlanarImpact>(settings)[0];
            using var q = em.CreateEntityQuery(typeof(PhysicsWorldSingleton));
            var bodies = q.GetSingleton<PhysicsWorldSingleton>().PhysicsWorld.Bodies;
            Assert.AreEqual(source, bodies[contact.BodyIndexA].Entity);
            Assert.AreEqual(target, bodies[contact.BodyIndexB].Entity);
            em.SetComponentData(projectile, new PhysicsVelocity { Linear = math.up() });
            Assert.IsFalse(Step());
        }

        [TestCase(1.25f, false)]
        [TestCase(10f, true)]
        public void OnlyAnActualPlantedTargetHitRequiresTheResistanceJacobian(float x, bool expectedPlanar)
        {
            EnemyAt(0, 0, .5f, 60);
            var shooter = EnemyAt(x, 0, .55f);
            em.AddBuffer<MushroomBodyHit>(shooter);
            em.AddBuffer<MushroomBeamImpact>(shooter);
            Assert.AreEqual(expectedPlanar, Step());
            Assert.AreEqual(EnemyLaunchPhase.Active, em.GetComponentData<EnemyLaunchState>(shooter).Phase);
            Assert.AreEqual(expectedPlanar ? 0 : 1, em.GetBuffer<MushroomBeamImpact>(shooter).Length);
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
        }

        [Test]
        public void EveryMeshBranchCanStopAHighSpeedDisc()
        {
            const int count = 16;
            using var vertexData = new NativeArray<float3>(4 * count, Allocator.Temp);
            using var indexData = new NativeArray<int3>(2 * count, Allocator.Temp);
            var vertices = vertexData;
            var triangles = indexData;
            var sources = new Entity[count];
            for (int i = 0; i < count; ++i)
            {
                int j = i * 4;
                float z = 4 * i;
                sources[i] = EnemyAt(0, z, .45f, 180);
                vertices[j] = new float3(0, -2, z - 1);
                vertices[j + 1] = new float3(0, -2, z + 1);
                vertices[j + 2] = new float3(0, 2, z + 1);
                vertices[j + 3] = new float3(0, 2, z - 1);
                triangles[2 * i] = new int3(j, j + 1, j + 2);
                triangles[2 * i + 1] = new int3(j, j + 2, j + 3);
            }
            var material = Material.Default;
            material.Restitution = .75f;
            Body(MeshCollider.Create(vertices, triangles, CollisionFilter.Default, material), new float3(1.5f, 0, 0));
            Assert.IsTrue(Step());
            foreach (var e in sources)
                Assert.AreEqual(-135, em.GetComponentData<PhysicsVelocity>(e).Linear.x, .1f);
        }

        [Test]
        public void UnsupportedStepRunsUnityAndClearsPreviousContactsThenReturns()
        {
            var a = EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(1.2f, 0, .5f);
            Assert.IsTrue(Step());
            Assert.Greater(em.GetBuffer<PlanarImpact>(settings).Length, 0);
            em.SetComponentData(a, default(EnemyGroundConstraint));
            float x = em.GetComponentData<LocalTransform>(b).Position.x;
            float v = em.GetComponentData<PhysicsVelocity>(b).Linear.x;
            Assert.IsFalse(Step());
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
            Assert.AreEqual(x + v * Dt, em.GetComponentData<LocalTransform>(b).Position.x, .001f);
            em.SetComponentData(a, new EnemyGroundConstraint { IsLocked = 1, HasGround = 1 });
            Assert.IsTrue(Step());
            em.AddComponentData(a, new PhysicsMassOverride { IsKinematic = 1 });
            Assert.IsFalse(Step());
            em.SetComponentData(a, default(PhysicsMassOverride));
            Assert.IsTrue(Step());
        }

        private void Arcade(bool native = false, float deceleration = 25f)
        {
            world.Unmanaged.ResolveSystemStateRef(world.GetOrCreateSystem<PlanarCrowdSystem>()).Enabled = !native;
            var tuning = em.GetComponentData<EnemyLaunchSettings>(settings);
            tuning.UsefulMomentumSpeed = 25f;
            tuning.LowMomentumPeriod = .25f;
            tuning.Arcade = new ArcadeFlight { Enabled = true, Retain = .25f, Transfer = .9f,
                Bank = .9f, WalkingInfluence = .25f, Deceleration = deceleration };
            em.SetComponentData(settings, tuning);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat003ArcadeCenterHitTransfersWithoutChangingDamageOrOwnership(bool native)
        {
            Arcade(native);
            var a = EnemyAt(0, 0, .4f, 60);
            var b = EnemyAt(1, 0, .6f);
            em.SetComponentData(b, new PhysicsVelocity { Linear = math.forward() * 4f });
            Assert.AreEqual(!native, Step());
            var launched = em.GetComponentData<EnemyLaunchState>(b);
            Assert.AreEqual(EnemyLaunchPhase.Launched, launched.Phase);
            Assert.AreEqual(EnemyLaunchOwner.Player, launched.Owner);
            Assert.AreEqual(7, launched.OriginatingPunchSequence);
            Assert.AreEqual(30, launched.LaunchDamage);
            Assert.IsTrue(em.IsComponentEnabled<DamageRequest>(b));
            Assert.AreEqual(15f, em.GetComponentData<PhysicsVelocity>(a).Linear.x, .1f);
            Assert.AreEqual(54f, em.GetComponentData<PhysicsVelocity>(b).Linear.x, .1f);
            Assert.AreEqual(1f, em.GetComponentData<PhysicsVelocity>(b).Linear.z, .1f);
        }

        [TestCase(30f)]
        [TestCase(65f)]
        [TestCase(80f)]
        public void Combat002ArcadeCutKeepsTheTangentAndUsesTheActualLineOfCenters(float degrees)
        {
            Arcade();
            float2 n = new float2(math.cos(math.radians(degrees)), math.sin(math.radians(degrees)));
            var a = EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(n.x, n.y, .5f);
            em.SetComponentData(a, new PhysicsVelocity { Linear = math.right() * 60, Angular = math.up() * 30 });
            Assert.IsTrue(Step());
            float2 first = em.GetComponentData<PhysicsVelocity>(a).Linear.xz;
            float2 second = em.GetComponentData<PhysicsVelocity>(b).Linear.xz;
            Assert.Less(math.distance(second, n * (54 * n.x)), .02f);
            Assert.Less(math.distance(first, new float2(60, 0) - n * (45 * n.x)), .02f);
        }

        private void SetInheritanceDepth(int depth)
        {
            var tuning = em.GetComponentData<EnemyLaunchSettings>(settings);
            tuning.LaunchDirectionInheritanceDepth = depth;
            em.SetComponentData(settings, tuning);
        }

        [TestCase(false, 0)]
        [TestCase(true, 0)]
        [TestCase(false, 1)]
        [TestCase(true, 1)]
        public void Combat012InheritanceRotatesOnlyTheReceiverAndPreservesCutSpeed(bool native, int depth)
        {
            Arcade(native);
            SetInheritanceDepth(depth);
            var a = EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(.8f, .6f, .5f);
            Assert.AreEqual(!native, Step());
            var direction = depth == 0 ? new float2(.8f, .6f) : new float2(1, 0);
            Assert.Less(math.distance(em.GetComponentData<PhysicsVelocity>(b).Linear.xz, direction * 43.2f), .02f);
            Assert.Less(math.distance(em.GetComponentData<PhysicsVelocity>(a).Linear.xz, new float2(31.2f, -21.6f)), .02f);
            Assert.AreEqual(7, em.GetComponentData<EnemyLaunchState>(b).OriginatingPunchSequence);
            Assert.AreEqual(30, em.GetComponentData<DamageRequest>(b).Amount);
        }

        [TestCase(false, 1)]
        [TestCase(false, 2)]
        [TestCase(true, 1)]
        [TestCase(true, 2)]
        public void Combat012InheritanceCountsTransfersWithinOneStep(bool native, int depth)
        {
            Arcade(native);
            SetInheritanceDepth(depth);
            var c = EnemyAt(1.8f, .6f, .5f);
            var b = EnemyAt(1, 0, .5f);
            // Keep C outside A's swept bounds so only B can launch it in either solver.
            EnemyAt(0, 0, .5f, 36);
            Assert.AreEqual(!native, Step());
            Assert.AreEqual(1, em.GetComponentData<EnemyLaunchState>(b).PunchTransferDepth);
            Assert.AreEqual(2, em.GetComponentData<EnemyLaunchState>(c).PunchTransferDepth);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(b).Linear.z, .001f);
            var last = em.GetComponentData<PhysicsVelocity>(c).Linear;
            Assert.Greater(last.x, 1);
            if (depth == 1) Assert.Greater(last.z, 1);
            else Assert.AreEqual(0, last.z, .001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat012InheritanceKeepsGentleSteeringAndUsesTheNewHeading(bool native)
        {
            ArcadeGuidance(native);
            SetInheritanceDepth(2);
            EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(1, 0, .5f);
            var rescue = EnemyAt(5, 1.1f, .5f);
            Assert.AreEqual(!native, Step());
            Assert.AreEqual(rescue, em.GetComponentData<EnemyLaunchState>(b).HomingTarget);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(b).Linear.z, .001f);
            world.GetOrCreateSystem<EnemyLaunchHomingSystem>().Update(world.Unmanaged);
            var incoming = math.normalize(em.GetComponentData<PhysicsVelocity>(b).Linear.xz);
            Assert.AreEqual(45f * Dt, math.degrees(math.atan2(incoming.y, incoming.x)), .001f);
            var pos = em.GetComponentData<LocalTransform>(b).Position;
            var c = EnemyAt(pos.x + .8f, pos.z - .6f, .5f);
            Assert.AreEqual(!native, Step());
            Assert.AreEqual(2, em.GetComponentData<EnemyLaunchState>(c).PunchTransferDepth);
            Assert.Less(math.distance(incoming, math.normalize(em.GetComponentData<PhysicsVelocity>(c).Linear.xz)), .0001f);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat012InheritanceRepunchRestartsEachBranch(bool native)
        {
            Arcade(native);
            SetInheritanceDepth(1);
            var source = EnemyAt(0, 0, .5f, 36);
            var state = em.GetComponentData<EnemyLaunchState>(source);
            state.PunchTransferDepth = 2;
            EnemyLaunchTransition.Begin(ref state, EnemyLaunchCause.PlayerPunch, 30, EnemyLaunchOwner.Player, 8);
            em.SetComponentData(source, state);
            var left = EnemyAt(.8f, -.6f, .5f);
            var right = EnemyAt(.8f, .6f, .5f);
            Assert.AreEqual(!native, Step());
            foreach (var target in new[] { left, right })
            {
                var launch = em.GetComponentData<EnemyLaunchState>(target);
                Assert.AreEqual(1, launch.PunchTransferDepth);
                Assert.AreEqual(8, launch.OriginatingPunchSequence);
                var velocity = em.GetComponentData<PhysicsVelocity>(target).Linear;
                Assert.Greater(velocity.x, 1);
                Assert.AreEqual(0, velocity.z, .001f);
            }
        }

        [TestCase(EnemyLaunchCause.Explosion, EnemyLaunchOwner.Player)]
        [TestCase(EnemyLaunchCause.BossAttack, EnemyLaunchOwner.Boss)]
        public void Combat012InheritanceDoesNotCarryOverToOtherLaunches(EnemyLaunchCause cause, EnemyLaunchOwner owner)
        {
            Arcade();
            SetInheritanceDepth(4);
            var a = EnemyAt(0, 0, .5f, 60);
            var state = em.GetComponentData<EnemyLaunchState>(a);
            state.PunchTransferDepth = 1;
            EnemyLaunchTransition.Begin(ref state, cause, 30, owner);
            em.SetComponentData(a, state);
            var b = EnemyAt(.8f, .6f, .5f);
            Assert.IsTrue(Step());
            Assert.AreEqual(0, em.GetComponentData<EnemyLaunchState>(b).PunchTransferDepth);
            Assert.Greater(em.GetComponentData<PhysicsVelocity>(b).Linear.z, 10f);
        }

        [Test]
        public void Combat003ArcadeSimultaneousForkDoesNotApplyTwoFullTransfers()
        {
            Arcade();
            var a = EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(.8f, .6f, .5f);
            var c = EnemyAt(.8f, -.6f, .5f);
            Assert.IsTrue(Step());
            float momentum = 0;
            foreach (var e in new[] { a, b, c })
            {
                Assert.AreEqual(EnemyLaunchPhase.Launched, em.GetComponentData<EnemyLaunchState>(e).Phase);
                momentum += em.GetComponentData<PhysicsVelocity>(e).Linear.x;
            }
            Assert.AreEqual(60f, momentum, .01f);
            Assert.AreEqual(em.GetComponentData<PhysicsVelocity>(b).Linear.x,
                em.GetComponentData<PhysicsVelocity>(c).Linear.x, .1f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Combat012ArcadeBankMirrorsBeforeGuidanceAndCountsOnce(bool native)
        {
            Arcade(native);
            var material = Material.Default;
            material.Restitution = .25f;
            Body(BoxCollider.Create(new BoxGeometry { Size = new float3(1, 4, 10),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material), math.right());
            var a = EnemyAt(0, 0, .5f, 60);
            em.SetComponentData(a, new PhysicsVelocity { Linear = new float3(60, 0, 20) });
            Assert.AreEqual(!native, Step());
            var outgoing = em.GetComponentData<PhysicsVelocity>(a).Linear;
            Assert.Less(math.distance(new float3(-54, 0, 18), outgoing), .01f);
            var bank = world.GetOrCreateSystem<EnemyRicochetAimSystem>();
            bank.Update(world.Unmanaged);
            bank.Update(world.Unmanaged);
            Assert.AreEqual(1, em.GetComponentData<EnemyLaunchState>(a).WallBankCount);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Combat018ArcadeFlightLosesSpeedOnceOnSupportAndCannotReverse(bool native)
        {
            Arcade(native, 30);
            Floor();
            var a = EnemyAt(0, 0, .5f, 60);
            em.AddComponent<EnemyDamageState>(a);
            var slow = EnemyAt(4, 0, .5f, .2f);
            em.AddComponent<EnemyDamageState>(slow);
            Assert.AreEqual(!native, Step());
            world.GetOrCreateSystem<EnemyRecoverySystem>().Update(world.Unmanaged);
            Assert.AreEqual(59.5f, em.GetComponentData<PhysicsVelocity>(a).Linear.x, .001f);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(slow).Linear.x);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Combat012ArcadePrefersTheFirstDiscInTheLaneThenRescuesAMiss(bool inLane)
        {
            Arcade();
            var tuning = em.GetComponentData<EnemyLaunchSettings>(settings);
            tuning.PropagationAimCorrectionRadius = 7;
            tuning.PropagationAimMaximumAngleDegrees = 25;
            tuning.LaunchHomingDuration = .25f;
            em.SetComponentData(settings, tuning);
            EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(1, 0, .5f);
            var near = EnemyAt(4.8f, inLane ? .9f : 1.15f, .5f);
            var far = EnemyAt(7, -.1f, .5f);
            Assert.IsTrue(Step());
            Assert.AreEqual(inLane ? near : far, em.GetComponentData<EnemyLaunchState>(b).HomingTarget);
            Assert.AreEqual(0f, em.GetComponentData<PhysicsVelocity>(b).Linear.z, .001f);
        }

        [Test]
        public void Combat012ArcadeBankGuidanceStartsOnTheFollowingTick()
        {
            Arcade();
            var tuning = em.GetComponentData<EnemyLaunchSettings>(settings);
            tuning.PropagationAimCorrectionRadius = 6;
            tuning.PropagationAimMaximumAngleDegrees = 20;
            tuning.LaunchHomingDegreesPerSecond = 45;
            tuning.LaunchHomingMaximumAngleDegrees = 20;
            tuning.LaunchHomingDuration = .25f;
            em.SetComponentData(settings, tuning);
            Body(BoxCollider.Create(new BoxGeometry { Size = new float3(1, 4, 10),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, Material.Default), math.right());
            var a = EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(-5, 1.2f, .5f);
            Assert.IsTrue(Step());
            world.GetOrCreateSystem<EnemyRicochetAimSystem>().Update(world.Unmanaged);
            Assert.AreEqual(b, em.GetComponentData<EnemyLaunchState>(a).HomingTarget);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(a).Linear.z, .001f);
            world.GetOrCreateSystem<EnemyLaunchHomingSystem>().Update(world.Unmanaged);
            var turned = em.GetComponentData<PhysicsVelocity>(a).Linear;
            Assert.Greater(turned.z, 0f);
            Assert.AreEqual(54f, math.length(turned.xz), .01f);
            Assert.LessOrEqual(math.degrees(math.atan2(turned.z, -turned.x)), 45f * Dt + .001f);
        }

        [Test]
        public void Combat012ArcadeRescuesNearMissOutsideBothDiscs()
        {
            Arcade();
            var tuning = em.GetComponentData<EnemyLaunchSettings>(settings);
            tuning.PropagationAimCorrectionRadius = 6;
            tuning.PropagationAimMaximumAngleDegrees = 25;
            tuning.LaunchHomingDuration = .25f;
            em.SetComponentData(settings, tuning);
            EnemyAt(0, 0, .5f, 60);
            var b = EnemyAt(1, 0, .5f);
            var rescue = EnemyAt(5, 1.1f, .5f);
            Assert.IsTrue(Step());
            Assert.AreEqual(rescue, em.GetComponentData<EnemyLaunchState>(b).HomingTarget);
            var outgoing = em.GetComponentData<PhysicsVelocity>(b).Linear;
            Assert.Greater(outgoing.z, 1f);
            Assert.AreEqual(54f, math.length(outgoing.xz), .01f);
        }

        private void ArcadeGuidance(bool native, float range = 24f)
        {
            Arcade(native);
            var tuning = em.GetComponentData<EnemyLaunchSettings>(settings);
            tuning.PropagationAimCorrectionRadius = 6f;
            tuning.PropagationAimMaximumAngleDegrees = 20f;
            tuning.LaunchHomingDegreesPerSecond = 45f;
            tuning.LaunchHomingMaximumAngleDegrees = 20f;
            tuning.LaunchHomingDuration = .25f;
            tuning.Arcade.GuidanceRange = range;
            em.SetComponentData(settings, tuning);
        }

        [TestCase(true, true)]
        [TestCase(false, true)]
        [TestCase(false, false)]
        public void Combat012ArcadeGuidanceExtendsRealChainWithoutSnapping(bool native, bool enabled)
        {
            ArcadeGuidance(native, enabled ? 24 : 0);
            var a = EnemyAt(0, 0, .5f, 60f);
            var first = em.GetComponentData<EnemyLaunchState>(a);
            first.FeedbackChainDepth = 1;
            em.SetComponentData(a, first);
            var b = EnemyAt(1, 0, .5f);
            var c = EnemyAt(13, 1.4f, .5f);
            Assert.AreEqual(!native, Step());
            Assert.AreEqual(enabled ? c : Entity.Null, em.GetComponentData<EnemyLaunchState>(b).HomingTarget);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(b).Linear.z, .001f);
            Assert.AreEqual(EnemyLaunchPhase.Active, em.GetComponentData<EnemyLaunchState>(c).Phase);
            var homing = world.GetOrCreateSystem<EnemyLaunchHomingSystem>();
            for (int i = 0; i < 17; i++)
            {
                homing.Update(world.Unmanaged);
                if (i == 0)
                {
                    var v = em.GetComponentData<PhysicsVelocity>(b).Linear;
                    Assert.AreEqual(54f, math.length(v.xz), .01f);
                    Assert.AreEqual(enabled ? 45f * Dt : 0, math.degrees(math.atan2(v.z, v.x)), .001f);
                }
                Step();
            }
            var end = em.GetComponentData<EnemyLaunchState>(c);
            Assert.AreEqual(enabled ? EnemyLaunchPhase.Launched : EnemyLaunchPhase.Active, end.Phase);
            if (!enabled) return;
            Assert.AreEqual(EnemyLaunchOwner.Player, end.Owner);
            Assert.AreEqual(7, end.OriginatingPunchSequence);
            Assert.AreEqual(1, end.PropagatedLaunchCount);
            Assert.AreEqual(3, end.FeedbackChainDepth);
        }

        [TestCase(60f, 12f, 1.4f, false, true)]
        [TestCase(60f, 12f, 3.8f, false, false)]
        [TestCase(60f, 12f, 1.4f, true, false)]
        [TestCase(24f, 12f, 1.4f, false, false)]
        [TestCase(60f, 21f, 1.4f, false, false)]
        public void Combat012ArcadeGuidanceBankRequiresReachAndClearance(float speed, float distance,
            float lateral, bool blocked, bool acquire)
        {
            ArcadeGuidance(false);
            var wall = new BoxGeometry { Size = new float3(1, 4, 10), Orientation = quaternion.identity, BevelRadius = 0 };
            Body(BoxCollider.Create(wall), math.right());
            if (blocked) Body(BoxCollider.Create(wall), -5 * math.right());
            var a = EnemyAt(0, 0, .5f, speed);
            var b = EnemyAt(-distance, lateral, .5f);
            Assert.IsTrue(Step());
            world.GetOrCreateSystem<EnemyRicochetAimSystem>().Update(world.Unmanaged);
            var launch = em.GetComponentData<EnemyLaunchState>(a);
            Assert.AreEqual(acquire ? b : Entity.Null, launch.HomingTarget);
            Assert.AreEqual(1, launch.WallBankCount);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(a).Linear.z, .001f);
            Assert.AreEqual(-.9f * speed, em.GetComponentData<PhysicsVelocity>(a).Linear.x, .01f);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Combat012ArcadeGuidanceKeepsEarlierContactRegardlessOfSpawnOrder(bool nearFirst)
        {
            ArcadeGuidance(false);
            EnemyAt(0, 0, .5f, 60f);
            var b = EnemyAt(1, 0, .5f);
            if (!nearFirst) EnemyAt(12, 0, .5f);
            var near = EnemyAt(5, .8f, .5f);
            if (nearFirst) EnemyAt(12, 0, .5f);
            Assert.IsTrue(Step());
            Assert.AreEqual(near, em.GetComponentData<EnemyLaunchState>(b).HomingTarget);
        }

        [TestCase(13.5f, true)]
        [TestCase(16.5f, false)]
        public void Combat012ArcadeGuidanceRespectsCampaignLimit(float distance, bool expected)
        {
            ArcadeGuidance(false, 14f);
            EnemyAt(0, 0, .5f, 90);
            var b = EnemyAt(1, 0, .5f);
            var c = EnemyAt(1 + distance, 1.25f, .5f);
            Assert.IsTrue(Step());
            float actual = math.distance(em.GetComponentData<LocalTransform>(b).Position.xz,
                em.GetComponentData<LocalTransform>(c).Position.xz);
            Assert.AreEqual(expected, actual <= 14, "Set up bodies on opposite sides of the configured bound");
            Assert.AreEqual(expected ? c : Entity.Null, em.GetComponentData<EnemyLaunchState>(b).HomingTarget);
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(b).Linear.z, .001f);
        }

        [Test]
        public void Combat012ArcadeGuidanceRespectsHomingAndCorrectionSwitches()
        {
            ArcadeGuidance(false);
            var tuning = em.GetComponentData<EnemyLaunchSettings>(settings);
            Assert.AreEqual(24, ArcadeLaunchResponse.GuidanceRange(100, tuning));
            Assert.AreEqual(6, ArcadeLaunchResponse.GuidanceRange(25, tuning));
            Assert.AreEqual(6 + 60 * .25f - 12.5f * .25f * .25f, ArcadeLaunchResponse.GuidanceRange(60, tuning), .0001f);
            tuning.LaunchHomingDegreesPerSecond = 0;
            Assert.AreEqual(6, ArcadeLaunchResponse.GuidanceRange(100, tuning));
            tuning.LaunchHomingDegreesPerSecond = 45;
            tuning.PropagationAimCorrectionRadius = 0;
            Assert.AreEqual(0, ArcadeLaunchResponse.GuidanceRange(100, tuning));
        }

        private Entity Motor(float speed, float flightSpeed, Entity preceding = default)
        {
            var e = EnemyAt(0, 0, .5f, speed);
            em.AddComponentData(e, new PhysicsMassOverride { IsKinematic = 1 });
            em.AddComponentData(e, new AuthoritativeLaunchPath
            {
                LaunchSequence = 1, IncomingVelocity = math.right() * flightSpeed,
                CrowdIncomingVelocity = math.right() * 90, CrowdSurface = preceding,
                ScheduledPosition = math.right() * (speed * Dt)
            });
            return e;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Combat012EmptyPlanarBufferStillHonorsOnlyEnabledMotorSweeps(bool enabled)
        {
            var motor = Motor(12, 90);
            em.AddComponent<EnemyImpactFeedback>(motor);
            var path = em.GetComponentData<AuthoritativeLaunchPath>(motor);
            path.Contact = em.CreateEntity();
            path.ContactNormal = -math.right();
            path.ContactImpulse = 22;
            path.ContactPoint = math.right() * 2;
            em.SetComponentData(motor, path);
            if (!enabled)
            {
                em.SetComponentEnabled<AuthoritativeLaunchPath>(motor, false);
                em.SetComponentData(motor, new PhysicsMassOverride());
            }
            Assert.IsTrue(Step());
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
            var feedback = em.GetComponentData<EnemyImpactFeedback>(motor);
            Assert.AreEqual(enabled ? 1 : 0, feedback.Pending);
            if (!enabled) return;
            Assert.AreEqual(CombatImpactKind.Obstacle, feedback.Kind);
            Assert.AreEqual(90f, feedback.Speed);
            Assert.AreEqual(22f, feedback.Impulse);
            Assert.AreEqual(1, feedback.PlayerOwned);
        }

        // PLAYER-003, COMBAT-003/012. A short vertex must transfer full flight
        // momentum without changing the displayed trajectory or inventing a hit.
        [TestCase(false)]
        [TestCase(true)]
        public void CommittedVertexPushesOnlyLiveVictims(bool remainder)
        {
            var victim = EnemyAt(1.2f, 0, .5f);
            var source = Motor(12, remainder ? 12 : 90, remainder ? victim : Entity.Null);
            var missed = EnemyAt(.2f, 1.01f, .5f);
            Assert.IsTrue(Step());
            Assert.AreEqual(.2f, em.GetComponentData<LocalTransform>(source).Position.x, .0001f);
            Assert.AreEqual(12, em.GetComponentData<PhysicsVelocity>(source).Linear.x, .001f);
            Assert.AreEqual(78.75f, em.GetComponentData<PhysicsVelocity>(victim).Linear.x, .01f);
            Assert.AreEqual(7, em.GetComponentData<EnemyLaunchState>(victim).OriginatingPunchSequence);
            Assert.IsTrue(em.IsComponentEnabled<DamageRequest>(victim));
            Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(missed));
        }

        // PLAYER-003, COMBAT-003. The native constraint acts before integration.
        // Reaching a saved vertex at the end of the tick must not cost a victim
        // an entire fixed step of travel, even with a very short motor segment.
        [TestCase(12f, false)]
        [TestCase(12f, true)]
        [TestCase(36f, false)]
        [TestCase(36f, true)]
        [TestCase(90f, false)]
        [TestCase(90f, true)]
        public void CommittedVertexMatchesNativeTransferAndTravel(float speed, bool native)
        {
            var solver = world.GetOrCreateSystem<PlanarCrowdSystem>();
            world.Unmanaged.ResolveSystemStateRef(solver).Enabled = !native;
            float start = 1 + speed * Dt;
            var victim = EnemyAt(start, 0, .5f);
            var source = Motor(speed, 90);
            Assert.AreEqual(!native, Step());
            // The unshortened motor can exert the full kinematic response.
            float transfer = speed == 90 ? 157.5f : 78.75f;
            Assert.AreEqual(transfer, em.GetComponentData<PhysicsVelocity>(victim).Linear.x, .01f);
            Assert.AreEqual(start + transfer * Dt, em.GetComponentData<LocalTransform>(victim).Position.x, .001f);
            Assert.AreEqual(speed * Dt, em.GetComponentData<LocalTransform>(source).Position.x, .001f);
            Assert.AreEqual(1, em.GetBuffer<CollisionDamageHistory>(victim).Length);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat003ObliqueDriveUsesTheNativeNormalAndRebound(bool native)
        {
            var solver = world.GetOrCreateSystem<PlanarCrowdSystem>();
            world.Unmanaged.ResolveSystemStateRef(solver).Enabled = !native;
            var step = em.GetComponentData<PhysicsStep>(settings);
            step.Gravity = new float3(0, -9.81f, 0);
            em.SetComponentData(settings, step);
            var victim = EnemyAt(1.5f, .4f, .5f);
            var source = Motor(60, 90);
            em.AddComponentData(source, new PhysicsGravityFactor());
            em.AddComponentData(victim, new PhysicsGravityFactor());
            Assert.AreEqual(!native, Step());
            var incoming = new float2(1.5f, .4f);
            var normal = math.normalize(incoming);
            float closing = 60 * normal.x;
            float rebound = math.sqrt(math.square((closing - 9.81f * Dt) * .75f)
                - 2 * 9.81f * (math.length(incoming) - 1));
            var v = em.GetComponentData<PhysicsVelocity>(victim).Linear;
            Assert.AreEqual(closing + rebound, math.dot(v.xz, normal), .01f);
            Assert.AreEqual(0, v.y, .001f);
            Assert.Less(math.distance(incoming + v.xz * Dt,
                em.GetComponentData<LocalTransform>(victim).Position.xz), .001f);
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void Combat003VertexStartsAnOwnedChainInEitherOrder(bool reverse, bool mixed)
        {
            // ENEMY-006, COMBAT-018. A simultaneous ghost dash and a spawn
            // above the first recipient must not load or suppress this chain.
            Entity dash = mixed ? Dash(false) : Entity.Null;
            Entity overhead = mixed ? Falling(1.2f, 4) : Entity.Null;
            var targets = new Entity[3];
            for (int i = 0; i < targets.Length; ++i)
            {
                int k = reverse ? 2 - i : i;
                targets[k] = EnemyAt(1.2f + 1.4f * k, 0, .5f);
            }
            var motor = Motor(12, 90);
            var launch = em.GetComponentData<EnemyLaunchState>(motor);
            launch.FeedbackChainDepth = 1;
            em.SetComponentData(motor, launch);
            Assert.IsTrue(Step());
            for (int k = 0; k < targets.Length; ++k)
            {
                var target = targets[k];
                var state = em.GetComponentData<EnemyLaunchState>(target);
                Assert.AreEqual(EnemyLaunchPhase.Launched, state.Phase);
                Assert.AreEqual(EnemyLaunchOwner.Player, state.Owner);
                Assert.AreEqual(7, state.OriginatingPunchSequence);
                Assert.AreEqual(k + 2, state.FeedbackChainDepth);
                var history = em.GetBuffer<CollisionDamageHistory>(target);
                Assert.AreEqual(1, history.Length);
                Assert.AreEqual(k == 0 ? motor : targets[k-1], history[0].Source);
            }
            Assert.AreEqual(78.75f * .875f * .875f,
                em.GetComponentData<PhysicsVelocity>(targets[2]).Linear.x, .01f);
            if (mixed)
            {
                Assert.AreEqual(1, em.GetComponentData<LocalTransform>(dash).Position.x, .0001f);
                Assert.AreEqual(3.9f, em.GetComponentData<LocalTransform>(overhead).Position.y, .0001f);
                Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(dash));
                Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(overhead));
            }
        }

        [Test]
        public void EarlierCrossingCanMoveAVictimOutOfTheCommittedSweep()
        {
            var target = EnemyAt(1.2f, 0, .5f);
            var motor = Motor(12, 90);
            var crossing = EnemyAt(1.2f, -1.05f, .5f, 90);
            em.SetComponentData(crossing, new PhysicsVelocity { Linear = math.forward() * 90 });
            Assert.IsTrue(Step());
            Assert.AreEqual(1, em.GetBuffer<CollisionDamageHistory>(target).Length);
            Assert.AreEqual(crossing, em.GetBuffer<CollisionDamageHistory>(target)[0].Source);
            foreach (var hit in em.GetBuffer<PlanarImpact>(settings))
                Assert.IsFalse(hit.EntityA == motor || hit.EntityB == motor);
        }

        [Test]
        public void CommittedFlightDoesNotApplyMomentumRepairToArmor()
        {
            var victim = EnemyAt(1.2f, 0, .5f);
            em.AddComponentData(victim, new EnemyArmor { Stages = 1 });
            em.AddComponent<EnemyArmorSettings>(victim);
            em.AddBuffer<ArmorHitHistory>(victim);
            Motor(12, 90);
            Assert.IsTrue(Step());
            Assert.AreEqual(21f, em.GetBuffer<PlanarImpact>(settings)[0].Impulse, .01f);
            Assert.AreEqual(1, em.GetBuffer<ArmorHitHistory>(victim).Length);
            Assert.AreEqual(0, em.GetComponentData<EnemyArmor>(victim).Stages);
            Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(victim));
        }

        [Test]
        public void CommittedSweepDoesNotRecoilOrPushAnotherMotor()
        {
            var a = Motor(180, 180);
            var b = Motor(-180, -180);
            Assert.IsTrue(Step());
            Assert.AreEqual(3, em.GetComponentData<LocalTransform>(a).Position.x, .0001f);
            Assert.AreEqual(-3, em.GetComponentData<LocalTransform>(b).Position.x, .0001f);
            var events = em.GetBuffer<PlanarImpact>(settings);
            Assert.Greater(events.Length, 0);
            foreach (var hit in events) Assert.AreEqual(0, hit.Impulse);
        }

        [Test]
        public void IncorrectMotorSequenceRetainsUnitySimulation()
        {
            var e = Motor(12, 90);
            em.SetComponentData(e, default(AuthoritativeLaunchPath));
            Assert.IsFalse(Step());
            Assert.AreEqual(PlanarFallback.InvalidMotor, em.GetComponentData<PlanarCrowdStep>(settings).Fallback);
        }

        // COMBAT-010/011. A suspended collider keeps its pose, damping and slot.
        [TestCase(true)]
        [TestCase(false)]
        public void DefeatSlideIsIntegratedOnceEvenOnFallback(bool supported)
        {
            var dead = EnemyAt(1.5f, 0, .5f, 12);
            em.SetComponentData(dead, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentData(dead, default(PhysicsCollider));
            em.AddComponentData(dead, new PhysicsDamping { Linear = 3 });
            var live = EnemyAt(0, 0, .5f, 180);
            if (!supported) em.SetComponentData(live, default(EnemyGroundConstraint));
            Assert.AreEqual(supported, Step());
            Assert.AreEqual(1.7f, em.GetComponentData<LocalTransform>(dead).Position.x, .0001f);
            Assert.AreEqual(11.4f, em.GetComponentData<PhysicsVelocity>(dead).Linear.x, .001f);
            Assert.AreEqual(3f, em.GetComponentData<LocalTransform>(live).Position.x, .0001f);
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
        }

        [Test]
        public void DefeatOnlyStepMovesAndDeferredLethalLaunchStillHits()
        {
            var dead = EnemyAt(-5, 0, .5f, 12);
            em.SetComponentData(dead, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentData(dead, default(PhysicsCollider));
            Assert.IsTrue(Step());
            Assert.AreEqual(-4.8f, em.GetComponentData<LocalTransform>(dead).Position.x, .001f);
            var source = EnemyAt(0, 0, .5f, 120);
            em.SetComponentData(source, new Health { Current = 0, Max = 100 });
            var victim = EnemyAt(1.2f, 0, .5f);
            Assert.IsTrue(Step());
            Assert.IsTrue(em.IsComponentEnabled<DamageRequest>(victim));
        }

        [Test]
        public void Link002FlyingEndpointCrossesPartnerButHitsAnotherPair()
        {
            var record = em.CreateEntity();
            var other = em.CreateEntity();
            var a = EnemyAt(0,0,.5f,180);
            var b = EnemyAt(1.25f,0,.5f);
            var c = EnemyAt(3,0,.5f);
            em.AddComponentData(a, new LinkedPairEndpoint { Pair = record });
            em.AddComponentData(b, new LinkedPairEndpoint { Pair = record });
            em.AddComponentData(c, new LinkedPairEndpoint { Pair = other });
            Assert.IsTrue(Step());
            Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(b));
            Assert.IsTrue(em.IsComponentEnabled<DamageRequest>(c));
            Assert.AreEqual(7, em.GetComponentData<EnemyLaunchState>(c).OriginatingPunchSequence);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Cover003OnlyLaunchedBodiesIgnoreEnclosure(bool launched)
        {
            var wall = Body(BoxCollider.Create(new BoxGeometry { Size = new float3(.1f, 3, 5),
                Orientation = quaternion.identity }), math.right() * 1.5f);
            em.AddComponent<CoverEnclosure>(wall);
            var a = EnemyAt(0,0,.5f,180);
            if (!launched) em.SetComponentData(a, default(EnemyLaunchState));
            Assert.IsTrue(Step());
            Assert.AreEqual(launched, em.GetComponentData<PhysicsVelocity>(a).Linear.x > 0);
            Assert.AreEqual(launched, em.GetBuffer<PlanarImpact>(settings).IsEmpty);
        }

        [Test]
        public void DinoResistsLaunchAndReceivesExactlyOneArmorCue()
        {
            var mat = Material.Default;
            mat.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            var shape = SphereCollider.Create(new SphereGeometry { Radius = 1 }, CollisionFilter.Default, mat);
            var boss = Body(shape, new float3(2,0,0));
            var mass = PhysicsMass.CreateDynamic(shape.Value.MassProperties, 10);
            mass.InverseInertia = 0;
            em.AddComponentData(boss, mass);
            em.AddComponent<DinoBoss>(boss);
            em.AddComponent<PhysicsVelocity>(boss);
            em.AddComponent<PhysicsGravityFactor>(boss);
            var source = EnemyAt(0,0,.5f,90);
            Assert.IsTrue(Step());
            Assert.AreEqual(2, em.GetComponentData<LocalTransform>(boss).Position.x, .001f);
            // Dino uses zero restitution. Momentum is absorbed without displacing Dino.
            Assert.AreEqual(0, em.GetComponentData<PhysicsVelocity>(source).Linear.x, .001f);
            Assert.AreEqual(90, em.GetBuffer<PlanarImpact>(settings)[0].Impulse, .01f);
            var listener = world.GetOrCreateSystem<DinoContactSystem>();
            listener.Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            Assert.AreEqual(1, em.GetComponentData<DinoBoss>(boss).ArmorContactSequence);
        }

        [Test]
        public void Wizard005RealContactCreatesSingleOwnedZoneBeforePropagation()
        {
            var caster = EnemyAt(1.2f, 0, .5f);
            em.AddComponent<WizardSettings>(caster);
            em.AddComponent<WizardCastState>(caster);
            em.AddBuffer<WizardIncomingImpactHistory>(caster);
            Motor(12, 90);
            Assert.IsTrue(Step(wizard: true));
            using var zones = em.CreateEntityQuery(typeof(WizardZone));
            var zone = zones.GetSingleton<WizardZone>();
            Assert.AreEqual(caster, zone.Source);
            Assert.AreEqual(EnemyLaunchOwner.Player, zone.Trigger.Owner);
            Assert.AreEqual(7, zone.Trigger.PunchSequence);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Ninja003DashIgnoresWalkingBodiesButStopsForFlight(bool flight)
        {
            var ninja = EnemyAt(0,0,.5f,180);
            em.SetComponentData(ninja, default(EnemyLaunchState));
            em.AddComponentData(ninja, new NinjaState { Phase = NinjaPhase.Dashing });
            EnemyAt(1.5f,0,.5f,flight ? -10 : 0);
            Assert.IsTrue(Step());
            Assert.AreEqual(flight, em.GetBuffer<PlanarImpact>(settings).Length > 0);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Snake001DetachedTailContactsOwnerOnlyAfterOutsideBank(bool banked)
        {
            var owner = EnemyAt(1.5f,0,.5f);
            var shot = EnemyAt(0,0,.5f,180);
            em.AddComponentData(shot, new SnakeSegment { Head = owner, Detached = 1,
                BouncedOutsideOwner = (byte)(banked ? 1 : 0) });
            Assert.IsTrue(Step());
            Assert.AreEqual(banked, em.GetBuffer<PlanarImpact>(settings).Length > 0);
        }

        [Test]
        public void MotorEndpointFinishesAtDisplayedPointAndRestoresDynamicMass()
        {
            var source = Motor(12,90);
            var path = em.GetComponentData<AuthoritativeLaunchPath>(source);
            path.NextPoint = 1;
            path.ReachedPoint = 1;
            em.SetComponentData(source, path);
            var points = em.AddBuffer<CommittedLaunchPathPoint>(source);
            points.Add(default);
            points.Add(default);
            Assert.IsTrue(Step());
            world.GetOrCreateSystem<AuthoritativeLaunchFinishSystem>().Update(world.Unmanaged);
            Assert.IsFalse(em.IsComponentEnabled<AuthoritativeLaunchPath>(source));
            Assert.AreEqual(0, em.GetComponentData<PhysicsMassOverride>(source).IsKinematic);
            Assert.AreEqual(.2f, em.GetComponentData<LocalTransform>(source).Position.x, .0001f);
            Assert.AreEqual(float3.zero, em.GetComponentData<PhysicsVelocity>(source).Linear);
            Assert.IsTrue(Step());
        }

        [Test]
        public void Snake004ProtectedHeadAndScaledAttachedOrbUseTheirOwnMotionSlots()
        {
            var head = EnemyAt(0,0,.5f);
            var orb = EnemyAt(-.2f,0,.5f);
            var original = em.GetComponentData<PhysicsMass>(head);
            em.AddComponentData(head, new SnakeHead { AttachedCount = 1, DynamicMass = original });
            original.InverseMass = 0;
            original.InverseInertia = 0;
            em.SetComponentData(head, original);
            em.SetComponentData(head, new PhysicsVelocity { Linear = math.right() * 6 });
            em.AddComponentData(orb, new SnakeSegment { Head = head });
            em.SetComponentData(orb, LocalTransform.FromPositionRotationScale(new float3(-.2f,0,0), quaternion.identity, .6f));
            Assert.IsTrue(Step());
            Assert.AreEqual(.1f, em.GetComponentData<LocalTransform>(head).Position.x, .001f);
            Assert.AreEqual(-.2f, em.GetComponentData<LocalTransform>(orb).Position.x, .001f);
            Assert.AreEqual(0, em.GetBuffer<PlanarImpact>(settings).Length);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void BossHeadListenerKeepsSafetyRedirectOnPlanarContacts(int variant)
        {
            var mat = Material.Default;
            mat.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            mat.Restitution = .25f;
            var shape = SphereCollider.Create(new SphereGeometry { Radius = 1 }, CollisionFilter.Default, mat);
            var boss = Body(shape, new float3(2,0,0));
            var mass = variant == 2 ? PhysicsMass.CreateDynamic(shape.Value.MassProperties, 20)
                : PhysicsMass.CreateKinematic(shape.Value.MassProperties);
            mass.InverseInertia = 0;
            em.AddComponentData(boss, mass);
            if (variant == 0) em.AddComponent<BossEncounter>(settings);
            if (variant == 0) em.AddComponentData(boss, new BossPart { Kind = BossPartKind.Head });
            if (variant == 1) em.AddComponent<ChickenBoss>(boss);
            if (variant == 2) em.AddComponent<RollingBoss>(boss);
            em.AddComponent<PhysicsVelocity>(boss);
            em.AddComponent<PhysicsGravityFactor>(boss);
            em.AddComponentData(settings, new PlayerSnapshot { IsAvailable = true, Position = new float3(-4,0,0) });
            var body = EnemyAt(0,0,.5f,90);
            Assert.IsTrue(Step());
            var incoming = em.GetComponentData<PhysicsVelocity>(body).Linear;
            Assert.Less(incoming.x, 0);
            world.GetOrCreateSystem<BossHeadBounceSystem>().Update(world.Unmanaged);
            var result = em.GetComponentData<PhysicsVelocity>(body).Linear;
            Assert.Greater(math.abs(result.z), 1f);
            Assert.AreEqual(math.length(incoming), math.length(result), .01f);
        }
    }
}
