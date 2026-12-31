using System;
using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.AI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.InputBridge;
using CrowdPunch.Systems.Movement;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Physics;
using CrowdPunch.Systems.Presentation;
using CrowdPunch.Utilities;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed partial class AuthoritativeLaunchTests
    {
        private World world;
        private EntityManager em;
        private readonly List<BlobAssetReference<Unity.Physics.Collider>> colliders = new List<BlobAssetReference<Unity.Physics.Collider>>();
        private Entity source;
        private PlayerEcsBridge bridge, previous;
        private GameObject root;
        private const float Dt = 1f / 60;
        private int tick;

        [SetUp]
        public void SetUp()
        {
            world = new World("PLAYER-003 authoritative displayed path"); em = world.EntityManager; tick = 0;
            world.GetOrCreateSystemManaged<SimulationSystemGroup>();
            world.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>();
            var types = new List<Type>();
            foreach (var type in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
                if (type.Namespace == "Unity.Physics.Systems") types.Add(type);
            types.Add(typeof(LaunchSweepPairSystem));
            types.Add(typeof(CrowdSolverRetireSystem));
            types.Add(typeof(CrowdSolverOrderSystem));
            types.Add(typeof(CrowdExportOrderSystem));
            types.Add(typeof(CrowdRestoreOrderSystem));
            types.Add(typeof(CoverEnclosureContactSystem));
            types.Add(typeof(AuthoritativeLaunchContactSystem));
            types.Add(typeof(LaunchImpactResistanceContactSystem));
            types.Add(typeof(LaunchImpactResistanceJacobianSystem));
            types.Add(typeof(LinkedPairContactSystem));
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world, types);
            var step = Unity.Physics.PhysicsStep.Default; step.Gravity = float3.zero;
            em.AddComponentData(em.CreateEntity(), step);
            em.AddComponentData(em.CreateEntity(), new EnemyLaunchSettings { MinimumPropagationImpulse = .1f,
                MinimumDamageImpulse = .1f, BaseCollisionDamageMultiplier = 1, MaximumCollisionDamageMultiplier = 1,
                PropagationAimCorrectionRadius = 6, PropagationAimMaximumAngleDegrees = 20,
                LaunchHomingDuration = .25f, LaunchHomingDegreesPerSecond = 45, LaunchHomingMaximumAngleDegrees = 20,
                UsefulMomentumSpeed = 1, LowMomentumPeriod = .05f, RecoveryDuration = .1f });
            var material = Unity.Physics.Material.Default;
            material.Friction = 0; material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            colliders.Add(Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, CollisionFilter.Default, material));
            source = Body(float3.zero, colliders[0], true);
            var player = em.CreateEntity(typeof(PlayerSnapshot), typeof(PlayerHealthSnapshot), typeof(PunchRequest));
            em.SetComponentEnabled<PunchRequest>(player, false);
            PlayerBridgeRegistry.TryGetBridge(out previous);
            root = new GameObject("Authoritative path bridge"); bridge = root.AddComponent<PlayerEcsBridge>();
            PlayerBridgeRegistry.Register(bridge);
            bridge.PublishPunchPreview(Vector3.back, Vector3.forward, 1, 2, 5, 0, 22, 12,
                previewStrength: 12, releaseAngleDegrees: 16, useDottedTrajectory: true, trajectoryMaximumSeconds: 1);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBridgeRegistry.Unregister(bridge); if (previous != null) PlayerBridgeRegistry.Register(previous);
            UnityEngine.Object.DestroyImmediate(root); world.Dispose();
            foreach (var collider in colliders) collider.Dispose(); colliders.Clear();
        }

        private Entity Body(float3 position, BlobAssetReference<Unity.Physics.Collider> collider, bool enemy)
        {
            Entity entity = em.CreateEntity(typeof(LocalTransform), typeof(LocalToWorld), typeof(PhysicsCollider),
                typeof(PhysicsWorldIndex), typeof(Simulate));
            em.SetComponentData(entity, LocalTransform.FromPosition(position)); em.SetComponentData(entity, new PhysicsCollider { Value = collider });
            if (!enemy) return entity;
            em.AddComponent<Enemy>(entity); em.AddComponent<EnemyTier>(entity); em.AddComponent<EnemyLaunchState>(entity);
            em.AddComponent<RespawnRequest>(entity); em.SetComponentEnabled<RespawnRequest>(entity, false);
            em.AddComponent<EnemyLifetime>(entity);
            em.AddComponent<KnockbackRecovery>(entity); em.SetComponentEnabled<KnockbackRecovery>(entity, false);
            em.AddComponentData(entity, new Health { Current = 100, Max = 100 });
            em.AddComponentData(entity, PhysicsMass.CreateDynamic(collider.Value.MassProperties, 1));
            em.AddComponent<PhysicsMassOverride>(entity); em.AddComponent<PhysicsVelocity>(entity);
            em.AddComponent<EnemyDamageState>(entity); em.AddComponent<DeathRequest>(entity); em.SetComponentEnabled<DeathRequest>(entity, false);
            em.AddComponent<EnemyHealthBarVisibility>(entity);
            em.AddComponent<ExternalImpulse>(entity); em.SetComponentEnabled<ExternalImpulse>(entity, false);
            em.AddComponent<DamageRequest>(entity); em.SetComponentEnabled<DamageRequest>(entity, false);
            em.AddBuffer<CollisionDamageHistory>(entity); em.AddComponent<PunchAimAssistTarget>(entity);
            em.AddComponent<CommittedLaunchFlight>(entity); em.SetComponentEnabled<CommittedLaunchFlight>(entity, false);
            em.AddComponent<AuthoritativeLaunchPath>(entity); em.SetComponentEnabled<AuthoritativeLaunchPath>(entity, false);
            em.AddBuffer<DisplayedLaunchRebound>(entity); em.AddBuffer<CommittedLaunchRebound>(entity);
            em.AddBuffer<DisplayedLaunchPathPoint>(entity); em.AddBuffer<CommittedLaunchPathPoint>(entity);
            return entity;
        }

        private Entity Wall(float z, bool bouncy = false,
            CollisionResponsePolicy collisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents)
        {
            var material = Unity.Physics.Material.Default;
            material.Friction = 0; material.Restitution = bouncy ? 1 : 0;
            material.RestitutionCombinePolicy = Unity.Physics.Material.CombinePolicy.Maximum;
            material.CollisionResponse = collisionResponse;
            var collider = Unity.Physics.BoxCollider.Create(new BoxGeometry { Size = new float3(20, 10, 1),
                Orientation = quaternion.identity, BevelRadius = 0 }, CollisionFilter.Default, material);
            colliders.Add(collider); return Body(new float3(0, 0, z), collider, false);
        }

        private void PhysicsStep()
        {
            world.SetTime(new TimeData(++tick * Dt, Dt));
            world.GetOrCreateSystemManaged<Unity.Physics.Systems.PhysicsSystemGroup>().Update(); em.CompleteAllTrackedJobs();
        }

        [TestCase(false, CollisionResponsePolicy.CollideRaiseCollisionEvents)]
        [TestCase(true, CollisionResponsePolicy.Collide)]
        [TestCase(true, CollisionResponsePolicy.CollideRaiseCollisionEvents)]
        public void Vision005_LaunchedWallHitPublishesOneAccentAtTheContact(bool usesCommittedPath, CollisionResponsePolicy response)
        {
            const float wallZ = 3.5f;
            Wall(wallZ, bouncy: true, collisionResponse: response);
            if (response == CollisionResponsePolicy.Collide)
            {
                var material = Unity.Physics.Material.Default;
                material.CollisionResponse = response;
                var shape = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, CollisionFilter.Default, material);
                colliders.Add(shape);
                em.SetComponentData(source, new PhysicsCollider { Value = shape });
            }
            if (usesCommittedPath)
            {
                Preview();
                Punch();
            }
            else
            {
                var launch = new EnemyLaunchState();
                EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 12f);
                em.SetComponentData(source, launch);
                em.SetComponentData(source, new PhysicsVelocity { Linear = math.forward() * 12f });
            }
            em.AddComponent<EnemyImpactFeedback>(source);
            var settings = ScriptableObject.CreateInstance<CrowdPunch.Configuration.CombatFeedbackSettings>();
            bridge.FeedbackSettings = settings;
            var presenter = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
            var collisions = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            var capture = world.GetOrCreateSystem<ImpactVelocityCaptureSystem>();
            var impacts = new List<CombatFeedbackMessage>();
            bridge.ImpactReceived += impacts.Add;
            try
            {
                presenter.Update(world.Unmanaged);
                for (int frame = 0; frame < 28; frame++)
                {
                    if (usesCommittedPath && em.IsComponentEnabled<AuthoritativeLaunchPath>(source)) Step();
                    else
                    {
                        capture.Update(world.Unmanaged);
                        PhysicsStep();
                        collisions.Update(world.Unmanaged);
                    }
                    presenter.Update(world.Unmanaged);
                }
                Assert.That(impacts.Count, Is.EqualTo(1));
                Assert.That(impacts[0].Kind, Is.EqualTo(CombatImpactKind.Obstacle));
                Assert.That(impacts[0].Position.z, Is.EqualTo(wallZ - .5f).Within(.16f));
                Assert.That(impacts[0].Direction.z, Is.LessThan(-.99f));
            }
            finally
            {
                bridge.ImpactReceived -= impacts.Add;
                bridge.FeedbackSettings = null;
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Link002_SolverOnlyPropagatesToTheEnemyActuallyHit(bool sourceIsPaired)
        {
            Entity hit = Body(new float3(0, 0, sourceIsPaired ? 4 : 2), colliders[0], true);
            float3 partnerPosition = sourceIsPaired ? new float3(0, 0, 2) : new float3(3, 0, 2);
            Entity partner = Body(partnerPosition, colliders[0], true);
            Entity endpoint = sourceIsPaired ? source : hit;
            Entity pair = em.CreateEntity(typeof(LinkedPair), typeof(LinkedPairTuning));
            em.SetComponentData(pair, new LinkedPair { A = endpoint, B = partner });
            em.AddComponentData(endpoint, new LinkedPairEndpoint { Pair = pair });
            em.AddComponentData(partner, new LinkedPairEndpoint { Pair = pair });

            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 20);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0, 0, 12) });
            var collisions = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            for (int i = 0; i < 30; i++)
            {
                PhysicsStep();
                collisions.Update(world.Unmanaged);
                em.CompleteAllTrackedJobs();
            }

            Assert.That(em.GetComponentData<EnemyLaunchState>(hit).LastPropagationImpulse, Is.GreaterThan(0));
            Assert.That(em.GetComponentData<EnemyLaunchState>(partner).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Assert.That(em.GetComponentData<LocalTransform>(partner).Position, Is.EqualTo(partnerPosition));
            Assert.That(em.IsComponentEnabled<DamageRequest>(partner), Is.False);
        }

        private void Preview()
        {
            PhysicsStep(); world.GetOrCreateSystem<PresentationBridgeSystem>().Update(world.Unmanaged);
        }

        [TestCase(PillarPhase.Upright, true)]
        [TestCase(PillarPhase.Falling, false)]
        [TestCase(PillarPhase.Waiting, false)]
        [TestCase(PillarPhase.Consumed, false)]
        public void Pillar006_AimAndCollisionChainUseTheSamePillarAvailability(PillarPhase phase, bool eligible)
        {
            var position = new float3(.65f, -1, 5);
            var shaft = Unity.Physics.BoxCollider.Create(new BoxGeometry { Center = 2 * math.up(),
                Orientation = quaternion.identity, Size = new float3(.5f, 4, .5f) });
            var floor = Unity.Physics.BoxCollider.Create(new BoxGeometry {
                Orientation = quaternion.identity, Size = new float3(20, 1, 20) });
            colliders.Add(shaft);
            colliders.Add(floor);
            Body(new float3(0, -1.45f, 0), floor, false);
            Entity pillar = Body(position, shaft, false);
            em.AddComponentData(pillar, new FallingPillar { Phase = phase });
            em.AddComponentData(pillar, new PillarTuning { InitialPosition = position, Height = 4 });
            AssertObjectiveGuidance(pillar, eligible);
        }

        [TestCase(FinalePhase.Flying, false, true)]
        [TestCase(FinalePhase.Falling, false, false)]
        [TestCase(FinalePhase.Downed, false, false)]
        [TestCase(FinalePhase.TakingOff, false, false)]
        [TestCase(FinalePhase.Flying, true, false)]
        public void Finale002_AimAndCollisionChainUseTheSameAnchorAvailability(FinalePhase phase, bool spent, bool eligible)
        {
            var boss = em.CreateEntity(typeof(FinaleBoss));
            em.SetComponentData(boss, new FinaleBoss { Phase = phase });
            var anchor = Body(new float3(.65f, 0, 5), colliders[0], false);
            em.AddComponentData(anchor, new FinaleAnchor { Boss = boss, Spent = spent ? (byte)1 : (byte)0 });
            em.AddComponentData(anchor, new Barricade { HitsRemaining = 2 });
            AssertObjectiveGuidance(anchor, eligible);
        }

        [TestCase(FinalePhase.Flying, false)]
        [TestCase(FinalePhase.Downed, true)]
        public void Finale005_AimAndCollisionChainUseTheSameBossAvailability(FinalePhase phase, bool eligible)
        {
            var boss = Body(new float3(.65f, 0, 5), colliders[0], false);
            em.AddComponentData(boss, new FinaleBoss { Phase = phase });
            em.AddComponentData(boss, new Barricade { HitsRemaining = 2 });
            AssertObjectiveGuidance(boss, eligible);
        }

        private void AssertObjectiveGuidance(Entity objective, bool eligible)
        {
            Entity expected = eligible ? objective : Entity.Null;
            PhysicsStep();
            world.GetOrCreateSystem<PunchAimAssistSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<PunchAimAssistTarget>(source).Target, Is.EqualTo(expected), "Direct target acquisition");

            // Put contact inside the next fixed step so the solver transfers forward momentum.
            Entity chained = Body(new float3(0, 0, 1.1f), colliders[0], true);
            var punch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref punch, EnemyLaunchCause.PlayerPunch, 20);
            em.SetComponentData(source, punch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = math.forward() * 12f });
            var collisions = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            EnemyLaunchState launch = default;
            for (int step = 0; step < 20 && launch.Phase != EnemyLaunchPhase.Launched; step++)
            {
                PhysicsStep();
                collisions.Update(world.Unmanaged);
                launch = em.GetComponentData<EnemyLaunchState>(chained);
            }

            Assert.That(launch.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(launch.LastPropagationImpulse, Is.GreaterThan(0));
            var velocity = em.GetComponentData<PhysicsVelocity>(chained);
            Assert.That(velocity.Linear.z, Is.GreaterThan(.1f));
            Assert.That(launch.HomingTarget, Is.EqualTo(expected), "Propagated target acquisition");
            Assert.That(velocity.Linear.x > .0001f, Is.EqualTo(eligible));

            // Revalidate an existing lock as if it was acquired before the objective changed phase.
            launch.HomingTarget = objective;
            launch.HomingSecondsRemaining = .25f;
            em.SetComponentData(chained, launch);
            velocity.Linear.x = 0f;
            em.SetComponentData(chained, velocity);
            world.GetOrCreateSystem<EnemyLaunchHomingSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<EnemyLaunchState>(chained).HomingTarget, Is.EqualTo(expected), "Homing revalidation");
            Assert.That(em.GetComponentData<PhysicsVelocity>(chained).Linear.x > .0001f, Is.EqualTo(eligible));
        }

        [TestCase(EnemyLaunchCause.PlayerPunch)]
        [TestCase(EnemyLaunchCause.Explosion)]
        public void Combat010_011_LaunchPassesThroughDefeatedEnemyAndPropagatesToLivingEnemy(EnemyLaunchCause cause)
        {
            Entity defeated = Body(new float3(0, 0, 2), colliders[0], true);
            Entity living = Body(new float3(0, 0, 4), colliders[0], true);
            em.SetComponentData(defeated, new Health { Max = 100 });
            em.SetComponentData(defeated, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched });
            var suspendCollider = world.GetOrCreateSystem<DefeatedEnemyColliderSystem>();
            suspendCollider.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<PhysicsCollider>(defeated).IsValid, Is.True);

            em.SetComponentData(defeated, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentEnabled<DeathRequest>(defeated, true);
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, cause, 12f, EnemyLaunchOwner.Player, 42);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = math.forward() * 12f });
            var collisions = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            for (int step = 0; step < 24; step++)
            {
                suspendCollider.Update(world.Unmanaged);
                PhysicsStep();
                collisions.Update(world.Unmanaged);
            }

            Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.GreaterThan(2.5f));
            Assert.That(em.GetComponentData<LocalTransform>(defeated).Position.z, Is.EqualTo(2f));
            var propagated = em.GetComponentData<EnemyLaunchState>(living);
            Assert.That(propagated.Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
            Assert.That(propagated.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(propagated.OriginatingPunchSequence, Is.EqualTo(42));
        }

        [TestCase(EnemyLaunchOwner.Player, 42u)]
        [TestCase(EnemyLaunchOwner.Boss, 0u)]
        public void Enemy013_SolverContactUsesTheIncomingLaunchToOwnTheBlast(EnemyLaunchOwner owner, uint punch)
        {
            var explosive = Body(new float3(0, 0, 2), colliders[0], true);
            var nearby = Body(new float3(1.5f, 0, 2), colliders[0], true);
            em.AddComponentData(explosive, new ExplosiveEnemySettings { Radius = 2, Damage = 10, NormalEnemyKnockbackForce = 12 });
            em.AddComponent<ExplosiveEnemyState>(explosive);
            em.AddComponent<ExplosiveDetonationRequest>(explosive);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(explosive, false);
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.EnemyCollision, 12, owner, punch);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = math.forward() * 12 });

            var collisions = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            for (int step = 0; step < 24 && !em.IsComponentEnabled<ExplosiveDetonationRequest>(explosive); step++)
            {
                PhysicsStep();
                collisions.Update(world.Unmanaged);
                em.CompleteAllTrackedJobs();
            }

            Assert.That(em.IsComponentEnabled<ExplosiveDetonationRequest>(explosive), Is.True);
            world.GetOrCreateSystemManaged<ExplosionResolutionSystem>().Update();
            var blasted = em.GetComponentData<EnemyLaunchState>(nearby);
            Assert.That(blasted.LastCause, Is.EqualTo(EnemyLaunchCause.Explosion));
            Assert.That(blasted.Owner, Is.EqualTo(owner));
            Assert.That(blasted.OriginatingPunchSequence, Is.EqualTo(punch));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat003_PackedContactsPropagateInOneStep(bool reverse)
        {
            var (middle, end) = PackedChain(reverse);

            PhysicsStep();
            world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();

            var middleLaunch = em.GetComponentData<EnemyLaunchState>(middle);
            var endLaunch = em.GetComponentData<EnemyLaunchState>(end);
            Assert.That(middleLaunch.Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
            Assert.That(endLaunch.Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
            Assert.That(endLaunch.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(endLaunch.OriginatingPunchSequence, Is.EqualTo(42));
            Assert.That(endLaunch.FeedbackChainDepth, Is.EqualTo(3));
            Assert.That(em.GetComponentData<PhysicsVelocity>(end).Linear.z * (reverse ? -1 : 1), Is.GreaterThan(0f));
            var middleHits = em.GetBuffer<CollisionDamageHistory>(middle);
            var endHits = em.GetBuffer<CollisionDamageHistory>(end);
            Assert.That(middleHits.Length, Is.EqualTo(1));
            Assert.That(middleHits[0].Source, Is.EqualTo(source));
            Assert.That(endHits.Length, Is.EqualTo(1));
            Assert.That(endHits[0].Source, Is.EqualTo(middle));
        }

        [TestCase(.1f, true)]
        [TestCase(100f, false)]
        public void Enemy013_PackedContactUsesSameStepLaunchForDetonation(float threshold, bool expectDetonation)
        {
            var (_, end) = PackedChain(true);
            using var settingsQuery = em.CreateEntityQuery(typeof(EnemyLaunchSettings));
            var settings = settingsQuery.GetSingleton<EnemyLaunchSettings>();
            settings.MinimumPropagationImpulse = threshold;
            em.SetComponentData(settingsQuery.GetSingletonEntity(), settings);
            em.AddComponentData(end, new ExplosiveEnemySettings { Radius = 2, Damage = 10, NormalEnemyKnockbackForce = 12 });
            em.AddComponent<ExplosiveEnemyState>(end);
            em.AddComponent<ExplosiveDetonationRequest>(end);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(end, false);

            PhysicsStep();
            world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();

            Assert.That(em.IsComponentEnabled<ExplosiveDetonationRequest>(end), Is.EqualTo(expectDetonation));
            if (!expectDetonation) return;
            var trigger = em.GetComponentData<ExplosiveDetonationRequest>(end).Trigger;
            Assert.That(trigger.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(trigger.PunchSequence, Is.EqualTo(42));
            Assert.That(trigger.Depth, Is.EqualTo(2));
            world.GetOrCreateSystemManaged<ExplosionResolutionSystem>().Update();
            Assert.That(em.GetComponentData<ExplosiveEnemyState>(end).HasExploded, Is.EqualTo(1));
        }

        private (Entity Middle, Entity End) PackedChain(bool reverse)
        {
            // Both neighbor pairs are already in contact when the solver sees the incoming launch.
            float direction = reverse ? -1f : 1f;
            Entity middle = Body(math.forward() * (.98f * direction), colliders[0], true);
            float3 endPosition = math.forward() * (1.96f * direction);
            Entity end;
            if (reverse)
            {
                // Reverse body creation order too, so Unity can report the downstream pair first.
                end = source;
                em.SetComponentData(end, LocalTransform.FromPosition(endPosition));
                source = Body(float3.zero, colliders[0], true);
            }
            else
            {
                end = Body(endPosition, colliders[0], true);
            }
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.EnemyCollision, 12, EnemyLaunchOwner.Player, 42);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = math.forward() * (12 * direction) });
            return (middle, end);
        }

        [Test]
        public void Combat010_CommittedLaunchDropsReboundWhenContactIsDefeated()
        {
            Entity shooter = Body(new float3(0, 0, 3), colliders[0], true);
            em.AddComponentData(shooter, new SporellaSettings { FireInPlaceOnHit = true });
            Preview();
            Punch();
            bool plannedRebound = false;
            foreach (var point in em.GetBuffer<CommittedLaunchPathPoint>(source))
                plannedRebound |= point.Value.Surface == shooter;
            Assert.That(plannedRebound, Is.True);

            em.SetComponentData(shooter, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentEnabled<DeathRequest>(shooter, true);
            for (int step = 0; step < 30 && em.IsComponentEnabled<AuthoritativeLaunchPath>(source); step++)
                Step();

            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.False);
            Assert.That(em.GetComponentData<PhysicsVelocity>(source).Linear.z, Is.GreaterThan(0f));
            for (int step = 0; step < 10; step++) PhysicsStep();
            Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.GreaterThan(3.5f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CommittedLaunchReboundsFromAPlantedShooterWithoutPushingIt(bool sporella)
        {
            var position = new float3(0f, 0f, 3f);
            Entity mushroom = Body(position, colliders[0], true);
            if (sporella)
            {
                em.AddComponentData(mushroom, new SporellaSettings { FireInPlaceOnHit = true });
                em.AddComponent<SporellaImpactBurst>(mushroom);
                em.AddBuffer<SporellaImpactHistory>(mushroom);
            }
            else
            {
                em.AddComponentData(mushroom, new MushroomShooterSettings { FireInPlaceOnHit = true });
                em.AddBuffer<MushroomBodyHit>(mushroom);
                em.AddBuffer<MushroomBeamImpact>(mushroom);
            }
            using var players = em.CreateEntityQuery(typeof(PlayerSnapshot));
            var player = new PlayerSnapshot { IsAvailable = true, Position = new float3(0f, 0f, -5f) };
            em.SetComponentData(players.GetSingletonEntity(), player);

            Preview();
            Punch();
            em.SetComponentData(players.GetSingletonEntity(), player);
            for (int i = 0; i < 30 && em.IsComponentEnabled<AuthoritativeLaunchPath>(source); i++) Step();

            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.False);
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
            Assert.That(em.GetComponentData<LocalTransform>(mushroom).Position, Is.EqualTo(position));
            Assert.That(em.GetComponentData<EnemyLaunchState>(mushroom).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            var incoming = sporella
                ? em.GetComponentData<SporellaImpactBurst>(mushroom).Sweep.Forward
                : em.GetBuffer<MushroomBeamImpact>(mushroom)[0].Direction;
            Assert.That(math.distance(math.normalizesafe(incoming), math.forward()), Is.LessThan(.0001f));
            var velocity = em.GetComponentData<PhysicsVelocity>(source).Linear;
            Assert.That(math.abs(velocity.x), Is.GreaterThan(8f));
            Assert.That(velocity.z, Is.LessThan(0f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Player003ArcadeReleasesAtFirstContactAndCannotTurnOnAMissingReceiver(bool moved)
        {
            using var query = em.CreateEntityQuery(typeof(EnemyLaunchSettings));
            var settings = query.GetSingleton<EnemyLaunchSettings>();
            settings.Arcade = new ArcadeFlight { Enabled = true, Retain = .25f, Transfer = .9f, Bank = .9f };
            em.SetComponentData(query.GetSingletonEntity(), settings);
            var target = Body(new float3(0, 0, 3), colliders[0], true);
            PhysicsStep();
            Preview();
            Punch();
            if (moved) em.SetComponentData(target, LocalTransform.FromPosition(new float3(4, 0, 3)));
            Assert.IsTrue(Step());
            for (int i = 0; i < 15; ++i) Step();
            Assert.IsFalse(em.IsComponentEnabled<AuthoritativeLaunchPath>(source));
            Assert.IsFalse(em.IsComponentEnabled<CommittedLaunchFlight>(source));
            Assert.AreEqual(0, em.GetComponentData<PhysicsMassOverride>(source).IsKinematic);
            Assert.AreEqual(moved ? 12 : 3, em.GetComponentData<PhysicsVelocity>(source).Linear.z, .05f);
            Assert.AreEqual(moved ? 0 : 10.8f, em.GetComponentData<PhysicsVelocity>(target).Linear.z, .05f);
            Assert.AreEqual(!moved, em.GetComponentData<EnemyLaunchState>(target).Phase == EnemyLaunchPhase.Launched);
        }

        private void Punch(float strength = 12, bool expectsAuthoritativePath = true)
        {
            Assert.That(PunchAimAssist.TryGetCommittedDirection(em, source, bridge.TrajectoryPreviewRevision, out _, out _), Is.True,
                "The displayed snapshot must remain consumable before input is bridged.");
            bridge.PublishPunch(Vector3.back, Vector3.forward, 1, 2, strength, .1f, 10, 0);
            world.GetOrCreateSystem<PlayerBridgeSystem>().Update(world.Unmanaged);
            using var requestQuery = em.CreateEntityQuery(typeof(PlayerSnapshot));
            Assert.That(em.GetComponentData<PunchRequest>(requestQuery.GetSingletonEntity()).AimRevision, Is.EqualTo(bridge.PunchAimRevision));
            world.GetOrCreateSystem<PunchDetectionSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<ApplyImpulseSystem>().Update(world.Unmanaged);
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.EqualTo(expectsAuthoritativePath),
                $"shown={em.GetComponentData<PunchAimAssistTarget>(source).PreviewRevision}, click={bridge.PunchAimRevision}, "
                + $"points={em.GetBuffer<DisplayedLaunchPathPoint>(source).Length}/{em.GetBuffer<CommittedLaunchPathPoint>(source).Length}, "
                + $"direction={em.GetComponentData<PunchAimAssistTarget>(source).PreviewDirection}, flight={em.IsComponentEnabled<CommittedLaunchFlight>(source)}, phase={em.GetComponentData<EnemyLaunchState>(source).Phase}");
        }

        private bool Step(bool recovery = false)
        {
            world.SetTime(new TimeData((tick + 1) * Dt, Dt));
            bool dasher = em.HasComponent<DasherState>(source);
            if (dasher)
            {
                world.GetOrCreateSystem<DasherMovementSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<DasherVelocityCaptureSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<DasherColliderModeSystem>().Update(world.Unmanaged);
            }
            world.GetOrCreateSystem<CommittedLaunchValidationSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<EnemyLaunchHomingSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<RotatingCoverSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<AuthoritativeLaunchMotorSystem>().Update(world.Unmanaged);
            bool driven = em.IsComponentEnabled<AuthoritativeLaunchPath>(source);
            float3 expected = em.GetComponentData<AuthoritativeLaunchPath>(source).ScheduledPosition;
            world.GetOrCreateSystem<BarricadeImpactSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<PillarToppleSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<DefeatedEnemyColliderSystem>().Update(world.Unmanaged);
            PhysicsStep();
            world.GetOrCreateSystem<BossCollisionSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<ChickenCollisionSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<RollingCollisionSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<ChickenDamageSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<RollingDamageSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<BarricadeReboundSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<CoverReflectionSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
            if (dasher) world.GetOrCreateSystem<DasherObstacleRedirectSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<CommittedLaunchReboundSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<EnemyRicochetAimSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<AuthoritativeLaunchFinishSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            if (driven) Assert.That(math.distance(em.GetComponentData<LocalTransform>(source).Position, expected), Is.LessThan(.001f),
                "The real Unity Physics step must land on the stored path without a transform correction.");
            Assert.That(em.GetComponentData<PhysicsMass>(source).InverseMass, Is.EqualTo(1), "Gameplay mass data stays intact.");
            if (recovery) world.GetOrCreateSystem<EnemyRecoverySystem>().Update(world.Unmanaged);
            return em.IsComponentEnabled<AuthoritativeLaunchPath>(source);
        }

        [TestCase(0.5f)]
        [TestCase(10f)]
        public void Enemy007LaunchedBodyInterruptsDasherWindup(float windupTicksRemaining)
        {
            const uint punchSequence = 7;
            var filter = CollisionFilter.Default;
            filter.BelongsTo = 1u << 7;
            var material = Unity.Physics.Material.Default;
            material.Friction = 0f;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            var collider = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, filter, material);
            colliders.Add(collider);
            em.SetComponentData(source, new PhysicsCollider { Value = collider });
            Entity target = Body(new float3(0f, 0f, .99f), collider, true);
            em.AddComponentData(target, new DasherState
            {
                Phase = DasherPhase.Preparing,
                SecondsRemaining = windupTicksRemaining * Dt
            });
            em.AddComponentData(target, new DasherSettings { DashSpeed = 12f, MaximumDistance = 6f });
            em.AddComponent<DasherColliderState>(target);
            em.AddComponent<DesiredMovement>(target);
            em.AddComponent<NavigationIntent>(target);
            em.AddComponent<NavigationAgent>(target);
            em.AddComponent<EnemyArchetype>(target);
            em.AddComponent<EnemyMovementSettings>(target);
            em.AddComponent<EnemySeparationDistance>(target);
            em.AddComponent<EnemyArchetypeSeparationDistances>(target);
            using var players = em.CreateEntityQuery(typeof(PlayerSnapshot));
            em.SetComponentData(players.GetSingletonEntity(), new PlayerSnapshot
            {
                Position = new float3(4f, 0f, .99f),
                IsAvailable = true
            });
            var sourceLaunch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref sourceLaunch, EnemyLaunchCause.PlayerPunch, 10f,
                EnemyLaunchOwner.Player, punchSequence);
            em.SetComponentData(source, sourceLaunch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0f, 0f, 12f) });

            var decision = world.GetOrCreateSystem<DasherDecisionSystem>();
            var movement = world.GetOrCreateSystem<DasherMovementSystem>();
            world.SetTime(new TimeData(Dt, Dt));
            decision.Update(world.Unmanaged);
            movement.Update(world.Unmanaged);
            world.GetOrCreateSystem<DasherColliderModeSystem>().Update(world.Unmanaged);
            PhysicsStep();
            world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);

            var targetLaunch = em.GetComponentData<EnemyLaunchState>(target);
            Assert.That(targetLaunch.Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
            Assert.That(targetLaunch.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(targetLaunch.OriginatingPunchSequence, Is.EqualTo(punchSequence));
            Assert.That(em.GetComponentData<Health>(target).Current, Is.EqualTo(90f));

            world.SetTime(new TimeData(2 * Dt, Dt));
            decision.Update(world.Unmanaged);
            movement.Update(world.Unmanaged);
            var dash = em.GetComponentData<DasherState>(target);
            Assert.That(DasherMovementSystem.IsPlayerDash(dash, targetLaunch), Is.True);
            Assert.That(dash.LockedDirection.z, Is.GreaterThan(.99f));
        }

        [Test]
        public void Enemy007PunchedDasherMatchesHostileDashThroughCrowdAndWall()
        {
            Wall(4f);
            var filter = CollisionFilter.Default;
            filter.BelongsTo = 1u << 7;
            var material = Unity.Physics.Material.Default;
            material.Friction = 0;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            var collider = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, filter, material);
            colliders.Add(collider);
            em.SetComponentData(source, new PhysicsCollider { Value = collider });
            Entity hostile = Body(new float3(4f, 0f, 0f), collider, true);
            Entity victim = Body(new float3(0f, 0f, 1.5f), collider, true);
            Entity hostileLane = Body(new float3(4f, 0f, 1.5f), collider, true);
            var tuning = new DasherSettings { DashSpeed = 12f, MaximumDistance = 6f, RecoveryDuration = .4f,
                LaunchedEnemyDamage = 25f, LaunchedEnemyKnockback = 18f };
            foreach (var dasher in new[] { source, hostile })
            {
                em.AddComponentData(dasher, tuning);
                em.AddComponent<DasherState>(dasher);
                em.AddComponent<DasherColliderState>(dasher);
                em.AddBuffer<DasherHitHistory>(dasher);
            }
            foreach (var enemy in new[] { source, hostile, victim, hostileLane })
            {
                em.AddComponent<KnockbackResponse>(enemy);
                em.AddComponentData(enemy, new EnemyContactDamageSettings { ContactRadius = .5f });
            }
            var dash = new DasherState();
            DasherMovementSystem.BeginDash(ref dash, new float3(4f, 0f, 0f), math.forward());
            em.SetComponentData(hostile, dash);
            Assert.That(PunchResolution.TryApply(em, source, new PunchSpecification
            {
                Origin = new float3(0f, 0f, -1f), Direction = math.forward(), Range = 2f, Radius = 1f,
                Strength = 5f, Damage = 10f, Cause = EnemyLaunchCause.PlayerPunch, AffectActive = 1, PunchSequence = 7,
                CommitDisplayedPlan = 1, HasAssistedLaunchDirection = 1, AssistedLaunchDirection = math.forward(),
                AssistedLaunchTarget = victim, HomingDuration = 1f
            }), Is.True);
            world.GetOrCreateSystem<ApplyImpulseSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).HomingTarget, Is.EqualTo(Entity.Null));
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.False);

            bool redirected = false, victimHit = false;
            for (int i = 0; i < 60; i++)
            {
                world.SetTime(new TimeData((tick + 1) * Dt, Dt));
                world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<ApplyImpulseSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<DasherMovementSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<DasherVelocityCaptureSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<DasherColliderModeSystem>().Update(world.Unmanaged);
                PhysicsStep();
                world.GetOrCreateSystem<DasherEnemyImpactSystem>().Update(world.Unmanaged);
                var inherited = em.GetComponentData<EnemyLaunchState>(victim);
                if (!victimHit && inherited.Phase == EnemyLaunchPhase.Launched)
                {
                    Assert.That(inherited.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
                    Assert.That(inherited.OriginatingPunchSequence, Is.EqualTo(7));
                    Assert.That(inherited.LaunchDamage, Is.EqualTo(10f), "COMBAT-012: Propagate the originating punch damage.");
                    Assert.That(em.IsComponentEnabled<ExternalImpulse>(victim), Is.True);
                    victimHit = true;
                }
                world.GetOrCreateSystem<DasherObstacleRedirectSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<EnemyRecoverySystem>().Update(world.Unmanaged);
                em.CompleteAllTrackedJobs();

                var launchedDash = em.GetComponentData<DasherState>(source);
                var hostileDash = em.GetComponentData<DasherState>(hostile);
                Assert.That(launchedDash.Phase, Is.EqualTo(hostileDash.Phase));
                Assert.That(math.distance(launchedDash.LockedDirection, hostileDash.LockedDirection), Is.LessThan(.001f));
                Assert.That(launchedDash.DashDistanceTravelled, Is.EqualTo(hostileDash.DashDistanceTravelled).Within(.001f));
                if (launchedDash.Phase == DasherPhase.Dashing)
                {
                    redirected |= launchedDash.LockedDirection.z < -.99f;
                    continue;
                }

                var launch = em.GetComponentData<EnemyLaunchState>(source);
                Assert.That(launch.Phase, Is.EqualTo(EnemyLaunchPhase.Recovering));
                Assert.That(launch.RecoverySecondsRemaining, Is.EqualTo(tuning.RecoveryDuration));
                break;
            }

            Assert.That(redirected, Is.True, "Both dashes must redirect from a real solver contact and keep rolling.");
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).Phase, Is.EqualTo(EnemyLaunchPhase.Recovering));
            Assert.That(victimHit, Is.True);
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<Health>(victim).Current, Is.EqualTo(75));
            Assert.That(em.GetComponentData<EnemyLaunchState>(hostileLane).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Assert.That(em.GetComponentData<Health>(hostileLane).Current, Is.EqualTo(100));
        }

        [TestCase(-.75f, false)]
        [TestCase(.75f, false)]
        [TestCase(-.75f, true)]
        [TestCase(.75f, true)]
        public void Player004_DirectionOnlyIgnoresOffsetAndOldLockWhileKeepingDisplayedPath(float lateral, bool dotted)
        {
            em.SetComponentData(source, LocalTransform.FromPosition(new float3(lateral, 0, 0)));
            Entity target = Body(new float3(lateral + 1, 0, 18), colliders[0], true);
            em.SetComponentData(source, new PunchAimAssistTarget { Target = target });
            Preview();
            Assert.That(em.GetComponentData<PunchAimAssistTarget>(source).PreviewTarget, Is.EqualTo(target));
            var settings = ScriptableObject.CreateInstance<CrowdPunch.Configuration.PlayerPunchSettings>();
            try
            {
                var serialized = new UnityEditor.SerializedObject(settings);
                serialized.FindProperty("usePlayerDirectionOnly").boolValue = true;
                serialized.FindProperty("directionPositionWeight").floatValue = 1;
                serialized.FindProperty("aimAssistRange").floatValue = 22;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                bridge.PublishPunchPreview(Vector3.back, Vector3.forward, 1, 2, 5,
                    settings.DirectionPositionWeight, settings.AimAssistRange, 12,
                    previewStrength: 12, useDottedTrajectory: dotted, trajectoryMaximumSeconds: 1);
                var aimSystem = world.GetOrCreateSystem<PunchAimAssistSystem>();
                aimSystem.Update(world.Unmanaged);
                Assert.That(em.GetComponentData<PunchAimAssistTarget>(source).PreviewRevision, Is.Zero,
                    "Switching modes cannot consume an old assisted path.");
                Preview();
                foreach (var segment in bridge.TrajectoryPreviewSegments)
                    Assert.That(math.distance(math.normalizesafe(segment.End - segment.Start), math.forward()), Is.LessThan(.0001f));
                Assert.That(bridge.TrajectoryPreviewSegments.Count, Is.GreaterThan(0));
                // Match the real pre-physics order: aim update also runs between display and click resolution.
                aimSystem.Update(world.Unmanaged);
                bridge.PublishPunch(Vector3.back, Vector3.forward, 1, 2, 12, .1f, 10, settings.DirectionPositionWeight);
                world.GetOrCreateSystem<PlayerBridgeSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<PunchDetectionSystem>().Update(world.Unmanaged);
                Assert.That(math.distance(math.normalizesafe(em.GetComponentData<ExternalImpulse>(source).Value), math.forward()), Is.LessThan(.0001f));
                Assert.That(em.GetComponentData<EnemyLaunchState>(source).HomingTarget, Is.EqualTo(Entity.Null));
                Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.EqualTo(dotted));
                world.GetOrCreateSystem<ApplyImpulseSystem>().Update(world.Unmanaged);
                if (dotted)
                {
                    var path = em.GetBuffer<CommittedLaunchPathPoint>(source);
                    float3 end = path[path.Length - 1].Value.Position;
                    int steps = 0;
                    while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 100) Step();
                    Assert.That(steps, Is.LessThan(100));
                    Assert.That(math.distance(em.GetComponentData<LocalTransform>(source).Position, end), Is.LessThan(.001f));
                    Assert.That(end.x, Is.EqualTo(lateral).Within(.001f));
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(settings); }
        }

        [TestCase("free")]
        [TestCase("bounce")]
        [TestCase("enemy")]
        public void Player003_RealPhysicsFollowsEveryDisplayedPathVertex(string kind)
        {
            Entity victim = Entity.Null;
            if (kind == "bounce") Wall(6, true);
            if (kind == "enemy") victim = Body(new float3(0, 0, 5), colliders[0], true);
            Preview();
            var displayed = em.GetBuffer<DisplayedLaunchPathPoint>(source).ToNativeArray(Allocator.Temp);
            using (displayed)
            {
                Assert.That(displayed.Length, Is.GreaterThan(2)); Punch();
                em.GetBuffer<DisplayedLaunchPathPoint>(source).Clear();
                int steps = 0;
                while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
                Assert.That(steps, Is.LessThan(250));
                Assert.That(math.distance(em.GetComponentData<LocalTransform>(source).Position, displayed[displayed.Length - 1].Value.Position), Is.LessThan(.001f));
                Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
                Assert.That(em.GetComponentData<EnemyLaunchState>(source).LaunchSequence, Is.EqualTo(1));
                if (victim != Entity.Null)
                {
                    Assert.That(em.GetComponentData<EnemyLaunchState>(victim).Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
                    Assert.That(em.GetComponentData<EnemyLaunchState>(victim).Owner, Is.EqualTo(EnemyLaunchOwner.Player));
                    Assert.That(em.GetBuffer<CollisionDamageHistory>(victim).Length, Is.EqualTo(1));
                }
            }
        }

        [TestCase(3.05f, 0f)]
        [TestCase(3.5f, 0f)]
        [TestCase(3.95f, 0f)]
        [TestCase(4.45f, 0f)]
        [TestCase(3.95f, .5f)]
        [TestCase(3.95f, .8f)]
        [TestCase(2.4f, 0f, 6f)]
        public void Combat003_PropagatedMomentumDoesNotDependOnContactVertexTiming(float distance, float lateral, float strength = 90)
        {
            var material = Unity.Physics.Material.Default; material.Restitution = .75f; material.Friction = .05f;
            material.RestitutionCombinePolicy = Unity.Physics.Material.CombinePolicy.Maximum;
            material.FrictionCombinePolicy = Unity.Physics.Material.CombinePolicy.Minimum;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            // Level 8 Baseline/Ranged prefabs: 1kg, 0 damping, 2m capsule, .75 bounce/.05 friction.
            var shape = Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry { Radius = .5f,
                Vertex0 = new float3(0,-.5f,0), Vertex1 = new float3(0,.5f,0) }, CollisionFilter.Default, material);
            colliders.Add(shape); em.SetComponentData(source, new PhysicsCollider { Value = shape });
            Entity victim = Body(new float3(lateral,0,distance), shape, true);
            var mass = em.GetComponentData<PhysicsMass>(victim); mass.InverseInertia.xz = float2.zero; em.SetComponentData(victim, mass);
            using var query = em.CreateEntityQuery(typeof(EnemyLaunchSettings));
            var settings = query.GetSingleton<EnemyLaunchSettings>(); settings.UsefulMomentumSpeed = 15;
            settings.LowMomentumPeriod = .25f; settings.RecoveryDuration = .6f;
            em.SetComponentData(query.GetSingletonEntity(), settings);
            bridge.PublishPunchPreview(Vector3.back, Vector3.forward, 1, 2, 5, 0, 22, 12,
                previewStrength: strength, releaseAngleDegrees: 16, useDottedTrajectory: true, trajectoryMaximumSeconds: 1);
            Preview(); Punch(strength);
            float firstSpeed = -1, maximumSpeed = 0, firstZ = 0;
            int ticksLaunched = 0;
            for (int i = 0; i < 60; i++)
            {
                Step(true);
                var launch = em.GetComponentData<EnemyLaunchState>(victim);
                float speed = math.length(em.GetComponentData<PhysicsVelocity>(victim).Linear.xz);
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    if (firstSpeed < 0) { firstSpeed = speed; firstZ = em.GetComponentData<LocalTransform>(victim).Position.z; }
                    maximumSpeed = math.max(maximumSpeed, speed); ticksLaunched++;
                }
            }
            TestContext.WriteLine($"Contact z={distance:F2}, x={lateral:F2}: first={firstSpeed:F3}, max={maximumSpeed:F3}, launchedTicks={ticksLaunched}, distance={em.GetComponentData<LocalTransform>(victim).Position.z-firstZ:F3}");
            if (strength > 15)
                Assert.That(firstSpeed, Is.GreaterThan(15), "A strong isolated body hit must retain incoming momentum, not the shortened vertex motor speed.");
            else
                Assert.That(firstSpeed, Is.InRange(.1f, 10), "A genuinely weak hit must not gain an artificial minimum launch speed.");
            if (lateral > .1f) Assert.That(firstSpeed, Is.LessThan(strength * .875f), "Glancing hits keep their weaker normal momentum.");
            Assert.That(em.GetComponentData<EnemyLaunchState>(victim).Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(em.GetBuffer<CollisionDamageHistory>(victim).Length, Is.EqualTo(1));
        }

        [Test]
        public void Combat003_RepairedContactContinuesThroughAnOrdinaryDynamicSecondGeneration()
        {
            Entity first = Body(new float3(0,0,3.95f), colliders[0], true);
            Entity second = Body(new float3(0,0,10.5f), colliders[0], true);
            bridge.PublishPunchPreview(Vector3.back, Vector3.forward, 1, 2, 5, 0, 22, 12,
                previewStrength: 90, useDottedTrajectory: true, trajectoryMaximumSeconds: 1);
            Preview(); Punch(90);
            int steps = 0;
            while (em.GetComponentData<EnemyLaunchState>(second).Phase != EnemyLaunchPhase.Launched && steps++ < 120) Step(true);
            Assert.That(steps, Is.LessThan(120));
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(first), Is.False);
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(second), Is.False);
            Assert.That(em.GetComponentData<EnemyLaunchState>(second).Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(em.GetBuffer<CollisionDamageHistory>(second)[0].Source, Is.EqualTo(first));
        }

        [Test]
        public void Combat004_OrdinaryDynamicContactsKeepTheirSolverMomentum()
        {
            Entity victim = Body(new float3(0,0,3.95f), colliders[0], true);
            float withRepair = Run();
            world.GetOrCreateSystemManaged<Unity.Physics.Systems.PhysicsSimulationGroup>()
                .RemoveSystemFromUpdateList(world.GetOrCreateSystem<AuthoritativeLaunchContactSystem>());
            em.GetBuffer<CollisionDamageHistory>(victim).Clear();
            float withoutRepair = Run();
            Assert.That(withRepair, Is.EqualTo(withoutRepair).Within(.0001f));
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.False);

            float Run()
            {
                em.SetComponentData(source, LocalTransform.FromPosition(float3.zero));
                em.SetComponentData(victim, LocalTransform.FromPosition(new float3(0,0,3.95f)));
                em.SetComponentData(victim, new EnemyLaunchState()); em.SetComponentData(victim, new PhysicsVelocity());
                var launch = em.GetComponentData<EnemyLaunchState>(source);
                EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 10); em.SetComponentData(source, launch);
                em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0,0,12) });
                int steps = 0;
                while (em.GetComponentData<EnemyLaunchState>(victim).Phase != EnemyLaunchPhase.Launched && steps++ < 120) Step();
                Assert.That(steps, Is.LessThan(120));
                return em.GetComponentData<PhysicsVelocity>(victim).Linear.z;
            }
        }

        [TestCase("armor")]
        [TestCase("protection")]
        [TestCase("elite")]
        [TestCase("dashing")]
        public void Combat003_ContactRepairDoesNotBoostProtectedOrUnlaunchableBodies(string kind)
        {
            Entity victim = Body(new float3(0,0,1), colliders[0], true);
            if (kind == "armor") em.AddComponentData(victim, new EnemyArmor { Stages = 1 });
            if (kind == "protection") em.AddComponentData(victim, new EnemyArmor { ProtectedUntil = 100 });
            if (kind == "elite") em.SetComponentData(victim, new EnemyTier { Value = EnemyCombatTier.Elite });
            if (kind == "dashing") em.AddComponentData(victim, new DasherState { Phase = DasherPhase.Dashing });
            var launch = new EnemyLaunchState(); EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 10);
            em.SetComponentData(source, launch); em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0,0,3) });
            em.SetComponentData(source, new PhysicsMassOverride { IsKinematic = 1 });
            em.SetComponentData(source, new AuthoritativeLaunchPath { LaunchSequence = launch.LaunchSequence,
                IncomingVelocity = new float3(0,0,90), CrowdSurface = victim, CrowdIncomingVelocity = new float3(0,0,90) });
            em.SetComponentEnabled<AuthoritativeLaunchPath>(source, true);
            PhysicsStep();
            Assert.That(math.length(em.GetComponentData<PhysicsVelocity>(victim).Linear), Is.LessThan(10),
                "Protected contacts retain their existing physical response instead of receiving a launch-momentum repair.");
        }

        [Test]
        public void Combat012_EliteTakesDamageWhenTheMotorSlowsAtAContactVertex()
        {
            Entity elite = EliteAtContact();
            em.AddComponent<EnemyImpactFeedback>(elite);
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 10);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0, 0, .5f) });
            em.SetComponentData(source, new PhysicsMassOverride { IsKinematic = 1 });
            em.SetComponentData(source, new AuthoritativeLaunchPath { LaunchSequence = launch.LaunchSequence,
                IncomingVelocity = new float3(0, 0, .5f), CrowdSurface = elite,
                CrowdIncomingVelocity = new float3(0, 0, 12f) });
            em.SetComponentEnabled<AuthoritativeLaunchPath>(source, true);

            for (int i = 0; i < 3; i++) ResolveElitePhysicsStep();

            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(90));
            Assert.That(em.GetBuffer<CollisionDamageHistory>(elite).Length, Is.EqualTo(1));
            Assert.That(em.GetComponentData<EnemyLaunchState>(elite).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Assert.That(em.GetComponentData<PhysicsVelocity>(elite).Linear, Is.EqualTo(float3.zero));
        }

        [TestCase(true, true)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void Combat012_OnlyARealWallBankReopensEliteBodyDamage(bool bouncy, bool assist)
        {
            var owner = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            Wall(3.5f, bouncy);
            Entity elite = DamageEliteBeforeWallBank();
            Entity fresh = Body(new float3(.9f, 0, -.8f), colliders[0], true);
            if (!assist)
            {
                using var query = em.CreateEntityQuery(typeof(EnemyLaunchSettings));
                var settings = query.GetSingleton<EnemyLaunchSettings>();
                settings.PropagationAimCorrectionRadius = 0;
                em.SetComponentData(query.GetSingletonEntity(), settings);
            }
            uint sequence = em.GetComponentData<EnemyLaunchState>(source).LaunchSequence;
            em.SetComponentData(source, new PhysicsVelocity { Linear = 12f * math.forward() });
            for (int i = 0; i < 20; i++)
            {
                world.GetOrCreateSystem<ImpactVelocityCaptureSystem>().Update(world.Unmanaged);
                ResolveElitePhysicsStep();
                world.GetOrCreateSystem<EnemyRicochetAimSystem>().Update(world.Unmanaged);
                if (bouncy && em.GetComponentData<PhysicsVelocity>(source).Linear.z < -.5f) break;
            }

            var rebound = em.GetComponentData<EnemyLaunchState>(source);
            Assert.That(rebound.LaunchSequence, Is.EqualTo(sequence));
            Assert.That(rebound.WallBankCount, Is.EqualTo(bouncy ? 1u : 0u));
            Assert.That(rebound.HomingTarget, Is.EqualTo(bouncy && assist ? elite : Entity.Null));
            if (bouncy)
            {
                for (int i = 0; i < 25; i++) ResolveElitePhysicsStep();
                Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(80f));
                Assert.That(em.GetComponentData<Health>(fresh).Current, Is.EqualTo(100f));
            }

            // Repeat the solver contact without another bank to verify suppression on this leg.
            em.SetComponentData(source, LocalTransform.Identity);
            em.SetComponentData(source, new PhysicsVelocity { Linear = -12f * math.forward() });
            for (int i = 0; i < 3; i++) ResolveElitePhysicsStep();
            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(bouncy ? 80f : 90f));
            var signals = em.GetBuffer<AchievementSignal>(em.GetComponentData<AchievementInbox>(owner).Score);
            Assert.AreEqual(bouncy ? 1 : 0, signals.Length, "ACH-001 counts only the real return hit.");
            if (bouncy) Assert.AreEqual(CampaignAchievement.DoubleTrouble, signals[0].Award);
            Assert.That(em.GetBuffer<CollisionDamageHistory>(elite).Length, Is.EqualTo(1));
        }

        [TestCase(true, 80f)]
        [TestCase(false, 90f)]
        public void Combat012_CommittedWallBankRequiresLiveContact(bool wallPresent, float expectedHealth)
        {
            const float contactZ = 2.5f;
            Entity wall = Wall(wallPresent ? 3.5f : 6f, bouncy: true, collisionResponse: CollisionResponsePolicy.Collide);
            Entity elite = DamageEliteBeforeWallBank();
            var material = Unity.Physics.Material.Default;
            material.CollisionResponse = CollisionResponsePolicy.Collide;
            var shape = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, CollisionFilter.Default, material);
            colliders.Add(shape);
            em.SetComponentData(source, new PhysicsCollider { Value = shape });
            em.SetComponentData(elite, new PhysicsCollider { Value = shape });
            em.SetComponentData(source, new PhysicsVelocity());
            PhysicsStep();

            var launch = em.GetComponentData<EnemyLaunchState>(source);
            float3 incoming = 12f * math.forward();
            var points = em.GetBuffer<CommittedLaunchPathPoint>(source);
            points.Add(new CommittedLaunchPathPoint { Value = new LaunchPathPoint { Velocity = incoming } });
            points.Add(new CommittedLaunchPathPoint { Value = new LaunchPathPoint { Position = math.forward() * contactZ,
                Seconds = contactZ / 12f, Surface = wall, Normal = -math.forward(), Velocity = incoming } });
            points.Add(new CommittedLaunchPathPoint { Value = new LaunchPathPoint { Seconds = 2f * contactZ / 12f,
                Surface = elite, Normal = math.forward(), Velocity = -incoming } });
            em.SetComponentData(source, new AuthoritativeLaunchPath { LaunchSequence = launch.LaunchSequence, NextPoint = 1 });
            em.SetComponentEnabled<AuthoritativeLaunchPath>(source, true);
            for (int i = 0; i < 32 && em.IsComponentEnabled<AuthoritativeLaunchPath>(source); i++) Step();
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);

            Assert.That(em.GetComponentData<EnemyLaunchState>(source).WallBankCount, Is.EqualTo(wallPresent ? 1u : 0u));
            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(expectedHealth));
            Assert.That(em.GetBuffer<CollisionDamageHistory>(elite).Length, Is.EqualTo(1));
        }

        [Test]
        public void Ach001_Combat014_OnlyRepunchingALaunchedEnemyCounts()
        {
            var owner = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            var punch = new PunchSpecification
            {
                Cause = EnemyLaunchCause.PlayerPunch, PunchSequence = 1, Direction = math.forward(),
                Range = 1, Radius = 1, AffectActive = 1, AffectLaunched = 1, Strength = 12
            };
            var score = em.GetComponentData<AchievementInbox>(owner).Score;
            Assert.IsTrue(PunchResolution.TryApply(em, source, punch));
            Assert.AreEqual(0, em.GetBuffer<AchievementSignal>(score).Length);
            punch.PunchSequence++;
            Assert.IsTrue(PunchResolution.TryApply(em, source, punch));
            Assert.AreEqual(CampaignAchievement.SecondOpinion, em.GetBuffer<AchievementSignal>(score)[0].Award);
        }

        [Test]
        public void Ach001_Snake003_DetachedOrbEmitsTailspinOnContactInACrowd()
        {
            var owner = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            em.AddComponentData(source, new SnakeSegment { Detached = 1, Radius = .5f });
            for (int i = 0; i < 144; i++)
                Body(new float3(i % 12 * 1.1f, 0, 2 + i / 12 * 1.1f), colliders[0], true);
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 10f, EnemyLaunchOwner.Player, 1);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = 12f * math.forward() });
            var collisions = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            var score = em.GetComponentData<AchievementInbox>(owner).Score;
            bool hit = false;
            var timer = new System.Diagnostics.Stopwatch();
            for (int frame = 0; frame < 24; frame++)
            {
                PhysicsStep();
                em.CompleteAllTrackedJobs();
                if (frame > 0) timer.Start();
                collisions.Update(world.Unmanaged);
                em.CompleteAllTrackedJobs();
                timer.Stop();
                var signals = em.GetBuffer<AchievementSignal>(score);
                foreach (var signal in signals) hit |= signal.Award == CampaignAchievement.Tailspin;
                signals.Clear();
            }
            TestContext.WriteLine($"144 enemies, 23 collision steps including job completion: {timer.Elapsed.TotalMilliseconds:F2} ms");
            Assert.IsTrue(hit);
        }

        private Entity DamageEliteBeforeWallBank()
        {
            Entity elite = EliteAtContact();
            em.AddComponent<EnemyImpactFeedback>(source);
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 10f);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = 12f * math.forward() });
            for (int i = 0; i < 3; i++) ResolveElitePhysicsStep();
            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(90f));

            // Place the survivor along the return line while preserving the original launch and hit history.
            em.SetComponentData(elite, LocalTransform.FromPosition(-math.forward()));
            em.SetComponentData(source, LocalTransform.Identity);
            return elite;
        }

        [TestCase(EnemyLaunchOwner.Player, EnemyLaunchCause.PlayerPunch, 90)]
        [TestCase(EnemyLaunchOwner.Player, EnemyLaunchCause.EnemyCollision, 90)]
        [TestCase(EnemyLaunchOwner.Enemy, EnemyLaunchCause.ElitePunch, 100)]
        [TestCase(EnemyLaunchOwner.Enemy, EnemyLaunchCause.EnemyCollision, 100)]
        [TestCase(EnemyLaunchOwner.Boss, EnemyLaunchCause.BossAttack, 100)]
        [TestCase(EnemyLaunchOwner.Environment, EnemyLaunchCause.EnvironmentImpact, 100)]
        public void Combat012_EliteCollisionDamageFollowsCurrentLaunchOwnerWithoutPush(
            EnemyLaunchOwner owner, EnemyLaunchCause cause, int expectedHealth)
        {
            Entity elite = EliteAtContact();
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, cause, 10, owner);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0, 0, 12f) });

            for (int i = 0; i < 3; i++) ResolveElitePhysicsStep();

            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(expectedHealth));
            Assert.That(em.GetComponentData<PhysicsVelocity>(elite).Linear, Is.EqualTo(float3.zero));
            Assert.That(em.GetComponentData<LocalTransform>(elite).Position, Is.EqualTo(new float3(0, 0, 1)));
            Assert.That(em.GetComponentData<PhysicsVelocity>(source).Linear.z, Is.LessThan(1f));
        }

        [Test]
        public void Combat012_UnlaunchedCrowdContactKeepsNormalElitePhysics()
        {
            Entity elite = EliteAtContact();
            em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0, 0, 12f) });

            for (int i = 0; i < 3; i++) ResolveElitePhysicsStep();

            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(100f));
            Assert.That(em.GetComponentData<PhysicsVelocity>(elite).Linear.z, Is.GreaterThan(0f));
        }

        [TestCase(0f, false)]
        [TestCase(-2f, false)]
        [TestCase(0f, true)]
        public void Pillar001_LaunchedImpactKeepsDinoOnItsOwnMotion(float dinoSpeed, bool kinematicSource)
        {
            var start = new float3(0, 0, 1);
            var dino = Body(start, colliders[0], false);
            var mass = PhysicsMass.CreateDynamic(colliders[0].Value.MassProperties, 300f);
            mass.InverseInertia = float3.zero;
            em.AddComponentData(dino, mass);
            em.AddComponentData(dino, new DinoBoss { Phase = dinoSpeed == 0f ? DinoPhase.Stagger : DinoPhase.Burst });
            em.AddComponentData(dino, new DinoTuning { BodyRadius = .5f, InitialPosition = start });
            em.AddComponentData(dino, new Health { Current = 3, Max = 3 });
            var dinoVelocity = new float3(0, 0, dinoSpeed);
            em.AddComponentData(dino, new PhysicsVelocity { Linear = dinoVelocity });
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 10f);
            em.SetComponentData(source, launch);
            em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0, 0, 30f) });
            if (kinematicSource) em.SetComponentData(source, new PhysicsMassOverride { IsKinematic = 1 });

            PhysicsStep();
            if (!kinematicSource)
                Assert.That(em.GetComponentData<PhysicsVelocity>(source).Linear.z, Is.LessThan(30f));
            world.GetOrCreateSystem<DinoContactSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();

            Assert.That(em.GetComponentData<PhysicsVelocity>(dino).Linear, Is.EqualTo(dinoVelocity));
            Assert.That(math.distance(em.GetComponentData<LocalTransform>(dino).Position, start + dinoVelocity * Dt),
                Is.LessThan(.00001f));
            Assert.That(em.GetComponentData<Health>(dino).Current, Is.EqualTo(3));
            Assert.That(em.GetComponentData<DinoBoss>(dino).ArmorContactSequence, Is.EqualTo(1));
        }

        [TestCase(CollisionResponsePolicy.Collide)]
        [TestCase(CollisionResponsePolicy.CollideRaiseCollisionEvents)]
        public void Combat012_ConfirmedEliteReboundDamagesOnceWithOrWithoutSolverEvents(CollisionResponsePolicy collisionResponse)
        {
            var material = Unity.Physics.Material.Default;
            material.CollisionResponse = collisionResponse;
            material.Restitution = .75f;
            var shape = Unity.Physics.SphereCollider.Create(
                new SphereGeometry { Radius = .5f }, CollisionFilter.Default, material);
            colliders.Add(shape);
            em.SetComponentData(source, new PhysicsCollider { Value = shape });
            Entity elite = EliteAtContact(3.95f);
            em.SetComponentData(elite, new PhysicsCollider { Value = shape });

            var savedRebound = CommitEliteRebound(elite);
            int steps = 0;
            while (steps++ < 30 && em.GetBuffer<CollisionDamageHistory>(elite).Length == 0) Step();
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);

            var path = em.GetComponentData<AuthoritativeLaunchPath>(source);
            Assert.That(path.Contact, Is.EqualTo(elite));
            Assert.That(math.distance(path.ScheduledPosition, savedRebound.Position), Is.LessThan(.001f));
            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(90f));
            Assert.That(em.GetBuffer<CollisionDamageHistory>(elite).Length, Is.EqualTo(1));
            Assert.That(em.GetComponentData<PhysicsVelocity>(elite).Linear, Is.EqualTo(float3.zero));
        }

        [Test]
        public void Combat012_MovedEliteDoesNotCauseAPhantomReboundOrDamage()
        {
            Entity elite = EliteAtContact(3.95f);
            var savedRebound = CommitEliteRebound(elite);
            int steps = 0;
            while (steps++ < 30 && em.GetComponentData<AuthoritativeLaunchPath>(source).NextPoint <
                em.GetBuffer<CommittedLaunchPathPoint>(source).Length)
            {
                var points = em.GetBuffer<CommittedLaunchPathPoint>(source);
                int next = em.GetComponentData<AuthoritativeLaunchPath>(source).NextPoint;
                if (points[next].Value.Surface == elite) break;
                Step();
            }
            Assert.That(steps, Is.LessThan(30));
            // Leave the physics broadphase stale on the step that would take the saved turn.
            em.SetComponentData(elite, LocalTransform.FromPosition(new float3(4, 0, 3.95f)));
            Assert.That(Step(), Is.False);
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);

            var path = em.GetComponentData<AuthoritativeLaunchPath>(source);
            Assert.That(path.Contact, Is.EqualTo(Entity.Null));
            Assert.That(math.distance(path.ScheduledPosition, savedRebound.Position), Is.LessThan(.001f));
            Assert.That(em.GetComponentData<PhysicsVelocity>(source).Linear.z, Is.GreaterThan(0f));
            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(100f));
            Assert.That(em.GetBuffer<CollisionDamageHistory>(elite).Length, Is.Zero);
        }

        private LaunchPathPoint CommitEliteRebound(Entity elite)
        {
            Preview();
            Punch();
            foreach (var point in em.GetBuffer<CommittedLaunchPathPoint>(source))
                if (point.Value.Surface == elite) return point.Value;
            Assert.Fail("The displayed path must contain an Elite contact.");
            return default;
        }

        private Entity EliteAtContact(float distance = 1f)
        {
            Entity elite = Body(new float3(0, 0, distance), colliders[0], true);
            em.SetComponentData(elite, new EnemyTier { Value = EnemyCombatTier.Elite });
            em.AddComponent<ElitePunchState>(elite);
            em.SetComponentData(elite, PhysicsMass.CreateDynamic(colliders[0].Value.MassProperties, 8f));
            using var query = em.CreateEntityQuery(typeof(EnemyLaunchSettings));
            var settings = query.GetSingleton<EnemyLaunchSettings>();
            settings.MinimumDamageImpulse = 5f;
            em.SetComponentData(query.GetSingletonEntity(), settings);
            return elite;
        }

        [TestCase(EnemyLaunchOwner.Player, 85)]
        [TestCase(EnemyLaunchOwner.Enemy, 100)]
        public void Combat012_LaunchedDasherOnlyDamagesEliteWithPlayerOwnership(EnemyLaunchOwner owner, int expectedHealth)
        {
            Entity elite = EliteAtContact();
            em.AddComponentData(elite, new KnockbackResponse { Tier = KnockbackResponseTier.PlayerElite });
            em.AddComponentData(elite, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.AddComponentData(source, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.AddComponentData(source, new DasherSettings { EliteDamage = 15f, EliteKnockback = 8f });
            em.AddComponentData(source, new DasherState { Phase = DasherPhase.Dashing, NormalizedLaunchSequence = 1,
                PreviousPosition = new float3(0, 0, -1),
                PreservedLaunchedVelocity = new float3(0, 0, 18f) });
            em.AddBuffer<DasherHitHistory>(source);
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.EnemyCollision, 10, owner);
            em.SetComponentData(source, launch);

            world.GetOrCreateSystem<DasherEnemyImpactSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);

            Assert.That(em.GetComponentData<Health>(elite).Current, Is.EqualTo(expectedHealth));
            Assert.That(em.IsComponentEnabled<ExternalImpulse>(elite), Is.False);
        }

        private void ResolveElitePhysicsStep()
        {
            PhysicsStep();
            world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);
        }

        private BlobAssetReference<Unity.Physics.Collider> EmptyCollider()
        {
            var shape = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, new CollisionFilter());
            colliders.Add(shape); return shape;
        }

        private Entity Gate(int hits = 3)
        {
            Entity gate = Wall(3.05f);
            em.AddComponentData(gate, new Barricade { HitsRemaining = hits, RequiredHits = hits,
                Sources = BarricadeLaunchSources.All, Size = new float3(20, 10, 1), ReboundMultiplier = 1,
                IntactCollider = em.GetComponentData<PhysicsCollider>(gate).Value, BrokenCollider = EmptyCollider() });
            em.AddBuffer<BarricadeHitHistory>(gate); em.AddBuffer<BarricadeRebound>(gate);
            return gate;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Finale002_Track004_DockedCartBlocksDirectLaunch(bool dockBeforePreview)
        {
            const float contactZ = 2.05f;
            var cart = Gate();
            var collider = em.GetComponentData<PhysicsCollider>(cart).Value;
            var track = new TrackObject { Start = new float3(30, 0, 3.05f), Direction = new float3(-1, 0, 0),
                Length = 30, RequiredNetHits = 1, SlideDuration = .4f };
            em.SetComponentData(cart, LocalTransform.FromPosition(track.Start));
            em.AddComponentData(cart, track);
            em.AddComponentData(cart, new TrackObjectState { TargetStep = 1, Moving = 1,
                Elapsed = track.SlideDuration, NextDistance = track.Length });
            em.AddComponentData(cart, PhysicsMass.CreateKinematic(collider.Value.MassProperties));
            em.AddComponent<PhysicsVelocity>(cart);

            var boss = em.CreateEntity(typeof(FinaleBoss), typeof(FinaleTuning), typeof(LocalTransform));
            em.SetComponentData(boss, new FinaleBoss { Phase = FinalePhase.Flying });
            em.AddComponentData(cart, new FinaleAnchor { Boss = boss });
            var arrival = world.GetOrCreateSystem<TrackObjectArrivalSystem>();

            if (dockBeforePreview) arrival.Update(world.Unmanaged);
            Preview();
            var forecast = em.GetBuffer<DisplayedLaunchPathPoint>(source, true);
            bool forecastContact = false;
            foreach (var point in forecast)
                forecastContact |= point.Value.Surface == cart;
            Assert.That(forecastContact, Is.EqualTo(dockBeforePreview));
            Punch();
            if (!dockBeforePreview) arrival.Update(world.Unmanaged);

            bool contacted = false;
            for (int i = 0; i < 30 && em.IsComponentEnabled<AuthoritativeLaunchPath>(source); i++)
            {
                Step();
                Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.LessThanOrEqualTo(contactZ + .002f));
                if (em.GetComponentData<AuthoritativeLaunchPath>(source).Contact != cart) continue;
                contacted = true;
                Assert.That(em.GetComponentData<PhysicsVelocity>(source).Linear.z, Is.LessThan(0));
                break;
            }
            Assert.That(contacted, Is.True);
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.EqualTo(dockBeforePreview));
            Assert.That(em.GetComponentData<Barricade>(cart).HitsRemaining, Is.Zero);
            Assert.That(em.GetComponentData<Barricade>(cart).HitSequence, Is.Zero);
            Assert.That(em.GetComponentData<PhysicsCollider>(cart).Value, Is.EqualTo(collider));
            var motion = em.GetComponentData<TrackObjectState>(cart);
            Assert.That(motion.Locked, Is.EqualTo(1));
            Assert.That(motion.Moving, Is.Zero);
            Assert.That(motion.Distance, Is.EqualTo(track.Length));
        }

        private Entity RotatingTarget(float angle, out Entity cover, out Entity enclosure)
        {
            float3 center = new float3(0,0,8);
            var material = Unity.Physics.Material.Default;
            material.Friction = 0; material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            var targetShape = Unity.Physics.BoxCollider.Create(new BoxGeometry { Size = new float3(1.2f,4,1.2f),
                Orientation = quaternion.identity, BevelRadius = .01f }, CollisionFilter.Default, material);
            colliders.Add(targetShape);
            Entity target = Body(center, targetShape, false);
            em.AddComponentData(target, new Barricade { RequiredHits = 4, HitsRemaining = 4, CompleteOnDestruction = 1,
                Size = new float3(1.2f,4,1.2f), Sources = BarricadeLaunchSources.All, ReboundMultiplier = 1,
                IntactCollider = targetShape, BrokenCollider = EmptyCollider() });
            em.AddBuffer<BarricadeHitHistory>(target); em.AddBuffer<BarricadeRebound>(target);
            var data = new RotatingCover { Target = target, Radius = 5, Height = 4, Thickness = .45f,
                OpeningRadians = math.radians(75), InitialAngle = angle, ReflectionMultiplier = 1 };
            var pieces = new NativeArray<CompoundCollider.ColliderBlobInstance>(CoverGeometry.PanelCount, Allocator.Temp);
            for (int i = 0; i < pieces.Length; i++)
            {
                CoverGeometry.Panel(data, i, out var position, out var rotation, out var size);
                var shape = Unity.Physics.BoxCollider.Create(new BoxGeometry { Size = size, Orientation = quaternion.identity,
                    BevelRadius = .01f }, CollisionFilter.Default, material);
                colliders.Add(shape);
                pieces[i] = new CompoundCollider.ColliderBlobInstance { Collider = shape, CompoundFromChild = new RigidTransform(rotation, position) };
            }
            var compound = CompoundCollider.Create(pieces); colliders.Add(compound); pieces.Dispose();
            cover = Body(center, compound, false);
            em.SetComponentData(cover, LocalTransform.FromPositionRotation(center, quaternion.RotateY(angle)));
            em.AddComponentData(cover, data); em.AddComponentData(cover, new RotatingCoverState { Angle = angle });
            em.AddBuffer<CoverReflection>(cover);
            var cylinder = Unity.Physics.CylinderCollider.Create(new CylinderGeometry { Height = data.Height,
                Radius = data.Radius - data.Thickness, Orientation = quaternion.RotateX(math.PI * .5f), SideCount = 32,
                BevelRadius = .01f }, CollisionFilter.Default, material);
            colliders.Add(cylinder); enclosure = Body(center, cylinder, false); em.AddComponent<CoverEnclosure>(enclosure);
            var wall = em.GetComponentData<Barricade>(target); wall.Cover = cover; em.SetComponentData(target, wall);
            return target;
        }

        [TestCase(true, false)]
        [TestCase(true, true)]
        [TestCase(false, false)]
        [TestCase(false, true)]
        public void Cover001_AuthoritativeLaunchUsesTheRealOpeningAndProtectedTarget(bool opening, bool explosive)
        {
            Entity target = RotatingTarget(opening ? math.PI : 0, out var cover, out var enclosure);
            if (explosive)
            {
                em.AddComponent<ExplosiveEnemyState>(source); em.AddComponent<ExplosiveDetonationRequest>(source);
                em.SetComponentEnabled<ExplosiveDetonationRequest>(source, false);
            }
            Preview();
            bool predictedCore = false, predictedShield = false;
            foreach (var p in em.GetBuffer<DisplayedLaunchPathPoint>(source))
            {
                Assert.That(p.Value.Surface, Is.Not.EqualTo(enclosure), "The walking-only enclosure must never become a flight vertex.");
                predictedCore |= p.Value.Surface == target; predictedShield |= p.Value.Surface == cover;
            }
            Assert.That(predictedCore, Is.EqualTo(opening)); Assert.That(predictedShield, Is.EqualTo(!opening));
            Punch(); int steps = 0;
            while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250));
            Assert.That(em.GetComponentData<Barricade>(target).HitsRemaining, Is.EqualTo(opening ? 3 : 4));
            Assert.That(em.GetBuffer<BarricadeHitHistory>(target).Length, Is.EqualTo(opening ? 1 : 0));
            if (explosive) Assert.That(em.IsComponentEnabled<ExplosiveDetonationRequest>(source), Is.EqualTo(opening));
        }

        [Test]
        public void Cover003_ClosingOpeningAfterPreviewReflectsTheRealImpactWithoutCoreDamage()
        {
            Entity target = RotatingTarget(math.PI, out var cover, out _); Preview(); Punch();
            var motion = em.GetComponentData<RotatingCoverState>(cover); motion.Angle = 0; em.SetComponentData(cover, motion);
            int steps = 0; while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250));
            Assert.That(em.GetComponentData<AuthoritativeLaunchPath>(source).Contact, Is.EqualTo(cover));
            Assert.That(em.GetComponentData<Barricade>(target).HitsRemaining, Is.EqualTo(4));
            Assert.That(em.GetComponentData<PhysicsVelocity>(source).Linear.z, Is.LessThan(0));
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).LaunchSequence, Is.EqualTo(1));
        }

        [TestCase(0f)]
        [TestCase(3f)]
        public void Cover003_ReturnShotUsesPlayerAtImpactInsteadOfOverwritingItWithTheSavedPath(float playerX)
        {
            Entity target = RotatingTarget(0, out var cover, out _); Preview(); Punch();
            float3 playerPosition = new float3(playerX,0,-2);
            using var query = em.CreateEntityQuery(typeof(PlayerSnapshot));
            em.SetComponentData(query.GetSingletonEntity(), new PlayerSnapshot { IsAvailable = true, Position = playerPosition });
            int steps = 0;
            while (em.GetComponentData<AuthoritativeLaunchPath>(source).Contact != cover && steps++ < 120) Step();
            Assert.That(steps, Is.LessThan(120));
            float3 position = em.GetComponentData<LocalTransform>(source).Position;
            float3 velocity = em.GetComponentData<PhysicsVelocity>(source).Linear;
            Assert.That(math.dot(math.normalizesafe(velocity.xz), math.normalizesafe((playerPosition - position).xz)), Is.GreaterThan(.9999f));
            Assert.That(math.length(velocity.xz), Is.EqualTo(12).Within(.001f));
            Assert.That(em.GetComponentData<Barricade>(target).HitsRemaining, Is.EqualTo(4));
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).LaunchSequence, Is.EqualTo(1));
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.EqualTo(playerX == 0));
        }

        [Test]
        public void Cover001_RealWalkingEnclosureStillBlocksUnlaunchedEnemies()
        {
            Entity target = RotatingTarget(math.PI, out _, out _);
            em.SetComponentData(source, new PhysicsVelocity { Linear = new float3(0,0,12) });
            for (int i = 0; i < 60; i++) PhysicsStep();
            Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.LessThan(3.1f));
            Assert.That(em.GetComponentData<Barricade>(target).HitsRemaining, Is.EqualTo(4));
        }

        [TestCase("gate")]
        [TestCase("destroying-gate")]
        [TestCase("shell")]
        [TestCase("core")]
        [TestCase("track")]
        [TestCase("cover")]
        [TestCase("pillar")]
        [TestCase("anchor")]
        [TestCase("gate", true)]
        [TestCase("core", true)]
        [TestCase("pillar", true)]
        public void Combat012_AuthoritativeContactsUseEveryObjectiveRule(string kind, bool unexpected = false)
        {
            Entity target = Gate(kind == "destroying-gate" || kind == "anchor" ? 1 : 3);
            Entity boss = Entity.Null;
            if (kind == "shell" || kind == "core")
                em.AddComponentData(target, new ShellTarget { RequiredExplosions = 2,
                    ExplosionsRemaining = kind == "shell" ? 2 : 0, CoreHealth = 30, CoreMaxHealth = 30 });
            if (kind == "track")
            {
                em.AddComponentData(target, new TrackObject { Start = new float3(0,0,3.05f), Direction = math.forward(),
                    Length = 10, RequiredNetHits = 5, SlideDuration = .4f });
                em.AddComponent<TrackObjectState>(target); em.AddComponent<PhysicsVelocity>(target);
                em.AddBuffer<TrackPushHistory>(target); em.AddBuffer<TrackPushContact>(target);
            }
            if (kind == "cover")
            {
                em.AddComponentData(target, new RotatingCover { ReflectionMultiplier = 1 }); em.AddBuffer<CoverReflection>(target);
            }
            if (kind == "pillar")
            {
                boss = em.CreateEntity(typeof(DinoBoss), typeof(LocalTransform));
                em.SetComponentData(boss, LocalTransform.FromPosition(new float3(0,0,10)));
                em.AddComponentData(target, new FallingPillar { Boss = boss });
                em.AddComponentData(target, new PillarTuning { InitialPosition = new float3(0,0,3.05f),
                    UnavailableCollider = EmptyCollider() }); em.AddBuffer<PillarFallHit>(target);
            }
            if (kind == "anchor")
            {
                boss = em.CreateEntity(typeof(FinaleBoss), typeof(FinaleTuning), typeof(LocalTransform));
                em.SetComponentData(boss, new FinaleBoss { Phase = FinalePhase.Flying });
                em.SetComponentData(boss, new FinaleTuning { FallSeconds = 2 });
                em.AddComponentData(target, new FinaleAnchor { Boss = boss });
            }
            // Last contact segment is shorter than one tick; its motor speed must not replace impact speed.
            using var settingsQuery = em.CreateEntityQuery(typeof(EnemyLaunchSettings));
            var settings = settingsQuery.GetSingleton<EnemyLaunchSettings>(); settings.MinimumDamageImpulse = 10;
            em.SetComponentData(settingsQuery.GetSingletonEntity(), settings);
            if (unexpected)
            {
                var initial = em.GetComponentData<LocalTransform>(target);
                em.SetComponentData(target, LocalTransform.FromPosition(new float3(30,0,3.05f)));
                Preview(); em.SetComponentData(target, initial); PhysicsStep();
            }
            else Preview();
            Punch();
            int steps = 0; while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250));
            if (kind == "gate") Assert.That(em.GetComponentData<Barricade>(target).HitsRemaining, Is.EqualTo(2));
            if (kind == "destroying-gate") Assert.That(em.GetComponentData<Barricade>(target).HitsRemaining, Is.Zero);
            if (kind == "shell") Assert.That(em.GetComponentData<ShellTarget>(target).CoreHealth, Is.EqualTo(30));
            if (kind == "core") Assert.That(em.GetComponentData<ShellTarget>(target).CoreHealth, Is.EqualTo(20));
            if (kind == "track") Assert.That(em.GetComponentData<TrackObjectState>(target).TargetStep, Is.EqualTo(1));
            if (kind == "cover") Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.LessThan(2));
            if (kind == "pillar")
            {
                Assert.That(em.GetComponentData<FallingPillar>(target).Phase, Is.EqualTo(PillarPhase.Falling));
                if (!unexpected) Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.GreaterThan(4), "A toppling pillar lets its source pass through.");
            }
            if (kind == "anchor") Assert.That(em.GetComponentData<FinaleBoss>(boss).Phase, Is.EqualTo(FinalePhase.Falling));
            if (kind == "gate" || kind == "core" || kind == "track")
                Assert.That(em.GetBuffer<BarricadeHitHistory>(target).Length, Is.EqualTo(1), "Exactly one hit for a continuous launch.");
        }

        [TestCase("head")]
        [TestCase("hand")]
        [TestCase("active-hand")]
        [TestCase("chicken")]
        [TestCase("rolling")]
        [TestCase("rolling-protected")]
        [TestCase("finale")]
        [TestCase("finale-protected")]
        [TestCase("dino")]
        [TestCase("head", true)]
        [TestCase("chicken", true)]
        [TestCase("rolling", true)]
        [TestCase("finale", true)]
        [TestCase("head", false, true)]
        [TestCase("chicken", false, true)]
        [TestCase("rolling", false, true)]
        [TestCase("head", false, false, 1)]
        [TestCase("chicken", false, false, 1)]
        [TestCase("rolling", false, false, 1)]
        [TestCase("head", false, false, 2)]
        [TestCase("chicken", false, false, 2)]
        [TestCase("rolling", false, false, 2)]
        public void Combat012_AuthoritativeContactsRespectBossDamageAndOwnership(string kind, bool unexpected = false, bool dasher = false, int safety = 0)
        {
            Entity boss = kind.StartsWith("finale") ? Gate() : Wall(3.05f, true);
            if (kind == "head" || kind.Contains("hand"))
            {
                em.AddComponentData(boss, new BossEncounter { Stage = 1, Cycle = BossCycle.Attacking });
                em.AddComponentData(boss, new BossTuning { StageTwoThreshold = .5f, StageThreeThreshold = .25f,
                    StaggerMinimumImpulse = kind == "active-hand" ? 1000 : .1f, StaggerDuration = 1,
                    ScatterSpeed = 15, ScatterDamage = 5 });
                em.AddComponentData(boss, new BossPart { Encounter = boss, Kind = kind == "head" ? BossPartKind.Head : BossPartKind.LeftHand });
                em.AddComponent<BossImpactFeedback>(boss); em.AddBuffer<CollisionDamageHistory>(boss);
                if (kind != "head")
                {
                    em.AddComponentData(boss, new BossHand { Phase = kind == "active-hand" ? BossHandPhase.Active : BossHandPhase.Ready,
                        AttackSequence = 1, Direction = math.forward() }); em.AddBuffer<BossScatterHistory>(boss);
                }
            }
            else if (kind == "chicken")
            {
                em.AddComponentData(boss, new ChickenBoss { Stage = 1, Phase = ChickenPhase.Pause });
                em.AddComponentData(boss, new ChickenTuning { BodyDamageMultiplier = 1, StageTwoThreshold = .5f, StageThreeThreshold = .25f });
                em.AddComponent<PhysicsVelocity>(boss); em.AddBuffer<ChickenHit>(boss); em.AddBuffer<ChickenHitHistory>(boss);
            }
            else if (kind.StartsWith("rolling"))
            {
                em.AddComponentData(boss, new RollingBoss { Stage = 1, Phase = kind == "rolling" ? RollingPhase.Pause : RollingPhase.Roll,
                    RollSequence = 1, Direction = math.forward() });
                em.AddComponentData(boss, new RollingTuning { BodyDamageMultiplier = 1, StageTwoThreshold = .5f, StageThreeThreshold = .25f,
                    LaunchSpeed = 15, CrowdDamage = 5 });
                em.AddComponent<PhysicsVelocity>(boss); em.AddBuffer<RollingHit>(boss); em.AddBuffer<RollingHitHistory>(boss);
                em.AddBuffer<RollingCrowdContact>(boss);
            }
            else if (kind.StartsWith("finale"))
            {
                em.AddComponentData(boss, new FinaleBoss { Health = 100, Phase = kind == "finale" ? FinalePhase.Downed : FinalePhase.Flying });
                em.AddComponentData(boss, new FinaleTuning { ReboundSafetyDegrees = 35 }); em.AddBuffer<FinaleHit>(boss);
            }
            else em.AddComponent<DinoBoss>(boss);
            em.AddComponentData(boss, new Health { Current = 100, Max = 100 });
            if (dasher)
            {
                em.AddComponentData(source, new DasherSettings { BossDamage = 23, DashSpeed = 12, MaximumDistance = 6 });
                em.AddComponent<DasherState>(source);
                em.AddComponent<DasherColliderState>(source);
            }
            em.AddComponent<ExplosiveEnemyState>(source); em.AddComponent<ExplosiveDetonationRequest>(source);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(source, false);
            if (safety != 0)
            {
                using var query = em.CreateEntityQuery(typeof(PlayerSnapshot));
                em.SetComponentData(query.GetSingletonEntity(), new PlayerSnapshot { IsAvailable = true, Position = new float3(0,0,safety == 1 ? 10 : -10) });
            }
            if (unexpected)
            {
                var initial = em.GetComponentData<LocalTransform>(boss);
                em.SetComponentData(boss, LocalTransform.FromPosition(new float3(30,0,3.05f)));
                Preview(); em.SetComponentData(boss, initial); PhysicsStep();
            }
            else Preview();
            var shown = em.GetBuffer<DisplayedLaunchPathPoint>(source);
            if (dasher)
                Assert.That(shown.Length, Is.GreaterThan(2), "The preview still forecasts the committed dash and its bounce.");
            float3 endpoint = shown[shown.Length - 1].Value.Position;
            Punch(expectsAuthoritativePath: !dasher);
            if (safety != 0)
            {
                using var query = em.CreateEntityQuery(typeof(PlayerSnapshot));
                em.SetComponentData(query.GetSingletonEntity(), new PlayerSnapshot { IsAvailable = true, Position = new float3(0,0,-10) });
            }
            int steps = 0;
            while ((dasher ? em.GetComponentData<EnemyLaunchState>(source).Phase == EnemyLaunchPhase.Launched
                       : em.IsComponentEnabled<AuthoritativeLaunchPath>(source)) && steps++ < 250)
                Step(recovery: dasher);
            Assert.That(steps, Is.LessThan(250));
            if (kind == "head" || kind == "chicken" || kind == "rolling")
                Assert.That(em.GetComponentData<Health>(boss).Current, Is.EqualTo(dasher ? 77 : 90));
            if (kind == "hand") Assert.That(em.GetComponentData<BossHand>(boss).Phase, Is.EqualTo(BossHandPhase.Staggered));
            if (kind == "active-hand" || kind == "rolling-protected")
                Assert.That(em.GetComponentData<EnemyLaunchState>(source).Owner, Is.EqualTo(EnemyLaunchOwner.Boss));
            if (kind == "finale") Assert.That(em.GetComponentData<FinaleBoss>(boss).Health, Is.EqualTo(90));
            if (kind == "finale-protected") Assert.That(em.GetComponentData<FinaleBoss>(boss).Health, Is.EqualTo(100));
            if (kind == "dino" || kind == "rolling-protected") Assert.That(em.GetComponentData<Health>(boss).Current, Is.EqualTo(100));
            if (kind == "head" || kind == "chicken" || kind == "rolling" || kind == "finale")
                Assert.That(em.IsComponentEnabled<ExplosiveDetonationRequest>(source), Is.True);
            if (safety == 2)
            {
                Assert.That(math.length(em.GetComponentData<PhysicsVelocity>(source).Linear), Is.Zero);
                Assert.That(math.distance(em.GetComponentData<LocalTransform>(source).Position, endpoint), Is.LessThan(.001f));
            }
            if (safety == 1)
            {
                float3 position = em.GetComponentData<LocalTransform>(source).Position;
                float3 velocity = em.GetComponentData<PhysicsVelocity>(source).Linear;
                Assert.That(math.length(velocity.xz), Is.GreaterThan(1));
                Assert.That(math.dot(velocity.xz, math.normalizesafe((new float3(0,0,-10) - position).xz)), Is.LessThanOrEqualTo(.0001f));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Info005_LaunchStopsAtTheLastDisplayedPointEvenWhenTheForecastBudgetEnds(bool bounce)
        {
            if (bounce) Wall(6, true);
            Preview();
            var displayed = em.GetBuffer<DisplayedLaunchPathPoint>(source);
            float3 endpoint = displayed[displayed.Length - 1].Value.Position;
            var segments = bridge.TrajectoryPreviewSegments;
            Assert.That(math.distance(segments[segments.Count - 1].End, endpoint), Is.LessThan(.001f));
            Punch(); int steps = 0;
            while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250));
            Assert.That(math.length(em.GetComponentData<PhysicsVelocity>(source).Linear), Is.Zero);
            for (int i = 0; i < 20; i++) Step(true);
            Assert.That(math.distance(em.GetComponentData<LocalTransform>(source).Position, endpoint), Is.LessThan(.001f));
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).Phase, Is.Not.EqualTo(EnemyLaunchPhase.Launched));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat012_BossCanEscapeTheSavedContactUsingItsLivePoseOrVelocity(bool velocity)
        {
            Entity boss = Body(new float3(0,0,3), colliders[0], false);
            em.AddComponentData(boss, new ChickenBoss { Phase = ChickenPhase.Pause, Stage = 1 });
            em.AddComponentData(boss, new ChickenTuning { BodyDamageMultiplier = 1 });
            em.AddComponentData(boss, new Health { Current = 100, Max = 100 });
            em.AddComponent<PhysicsVelocity>(boss); em.AddBuffer<ChickenHit>(boss); em.AddBuffer<ChickenHitHistory>(boss);
            Preview(); Punch();
            while (em.GetComponentData<LocalTransform>(source).Position.z < 1.79f) Step();
            if (velocity) em.SetComponentData(boss, new PhysicsVelocity { Linear = new float3(30,0,0) });
            else em.SetComponentData(boss, LocalTransform.FromPosition(new float3(30,0,3)));
            int steps = 0; while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250));
            Assert.That(em.GetComponentData<Health>(boss).Current, Is.EqualTo(100));
            Assert.That(em.GetBuffer<ChickenHitHistory>(boss).Length, Is.Zero);
        }

        [Test]
        public void Barricade002_RicochetDamagesGateOnceWithTheCommittedLaunch()
        {
            Wall(3, true); Entity gate = Gate();
            em.SetComponentData(gate, LocalTransform.FromPosition(new float3(0,0,-2)));
            Preview(); Punch(); int steps = 0;
            while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250));
            Assert.That(em.GetComponentData<Barricade>(gate).HitsRemaining, Is.EqualTo(2));
            Assert.That(em.GetBuffer<BarricadeHitHistory>(gate).Length, Is.EqualTo(1));
        }

        [Test]
        public void Combat012_ForecastContactDoesNotDamageAGateThatMovedAway()
        {
            Entity gate = Gate(); Preview();
            em.SetComponentData(gate, LocalTransform.FromPosition(new float3(30,0,3.05f)));
            PhysicsStep(); Punch(); int steps = 0;
            while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250));
            Assert.That(em.GetComponentData<Barricade>(gate).HitsRemaining, Is.EqualTo(3));
            Assert.That(em.GetBuffer<BarricadeHitHistory>(gate).Length, Is.Zero);
        }

        [Test]
        public void Player003_LaterTargetRemovalDoesNotInvalidateTheDisplayedPath()
        {
            Entity target = Body(new float3(.3f, 0, 5), colliders[0], true);
            em.SetComponentData(source, new PunchAimAssistTarget { Target = target, LaunchSpeed = 12,
                LeadSeconds = .2f, LeadMaximumDistance = 2, Facing = math.forward(), DirectionLimitDegrees = 16 });
            Preview();
            em.DestroyEntity(target); PhysicsStep(); Punch();
            int steps = 0; while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 250) Step();
            Assert.That(steps, Is.LessThan(250)); Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Player003_NewSolidOrBossInterruptsTheMotorAndRestoresDynamicPhysics(bool boss)
        {
            Preview(); Entity obstacle = Wall(2);
            if (boss) em.AddComponent<ChickenBoss>(obstacle);
            PhysicsStep(); Punch();
            int steps = 0; while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 30) Step();
            Assert.That(steps, Is.LessThan(30));
            Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.LessThanOrEqualTo(1.01f));
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Player003_PathCompletionUsesNormalRecoveryOrDeferredDefeat(bool dead)
        {
            em.AddComponentData(source, new PhysicsDamping { Linear = 5 });
            Preview(); Punch();
            if (dead) em.SetComponentData(source, new Health());
            int steps = 0;
            while (em.GetComponentData<EnemyLaunchState>(source).Phase == EnemyLaunchPhase.Launched && steps++ < 200) Step(true);
            Assert.That(steps, Is.LessThan(200));
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).Phase, Is.EqualTo(dead ? EnemyLaunchPhase.Defeated : EnemyLaunchPhase.Recovering));
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
        }

        [Test]
        public void AlienSpikeLethalPathEndsAtTheDisplayedEndpointWithRemainingMomentum()
        {
            em.AddComponent<AlienSpikeTuning>(source);
            em.SetComponentData(source, new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Launched, Owner = EnemyLaunchOwner.Player, LaunchSequence = 1
            });
            em.SetComponentData(source, new Health());
            em.SetComponentData(source, new EnemyDamageState { IsDefeatDeferred = 1 });
            em.SetComponentData(source, new AuthoritativeLaunchPath { LaunchSequence = 1, NextPoint = 1 });
            em.SetComponentEnabled<AuthoritativeLaunchPath>(source, true);
            var points = em.GetBuffer<CommittedLaunchPathPoint>(source);
            var velocity = new float3(0, 0, 4);
            var endpoint = new float3(0, 0, 1);
            points.Add(new CommittedLaunchPathPoint { Value = new LaunchPathPoint { Velocity = velocity } });
            points.Add(new CommittedLaunchPathPoint
            {
                Value = new LaunchPathPoint { Seconds = .25f, Position = endpoint, Velocity = velocity }
            });

            int steps = 0;
            while (em.IsComponentEnabled<AuthoritativeLaunchPath>(source) && steps++ < 30) Step(true);
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.False);
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).Phase, Is.EqualTo(EnemyLaunchPhase.Defeated));
            Assert.That(em.GetComponentData<EnemyDamageState>(source).IsDefeatDeferred, Is.Zero);
            Assert.That(em.IsComponentEnabled<DeathRequest>(source), Is.True);
            Assert.That(math.distance(em.GetComponentData<LocalTransform>(source).Position, endpoint), Is.LessThan(.001f));
            Assert.That(em.GetComponentData<PhysicsVelocity>(source).Linear, Is.EqualTo(velocity));
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
        }

        [Test]
        public void Player003_RepunchAndResetReleaseTheOldPhysicsOverride()
        {
            Preview(); Punch(); Step();
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.EqualTo(1));
            var oldStart = em.GetBuffer<CommittedLaunchPathPoint>(source)[0].Value.Position;
            Preview(); Punch();
            Assert.That(em.GetComponentData<EnemyLaunchState>(source).LaunchSequence, Is.EqualTo(2));
            Assert.That(em.GetComponentData<AuthoritativeLaunchPath>(source).NextPoint, Is.EqualTo(1));
            Assert.That(em.GetBuffer<CommittedLaunchPathPoint>(source)[0].Value.Position.z, Is.GreaterThan(oldStart.z));
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
            Step();
            CommittedLaunchPlan.Reset(em, source);
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.False);
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
            Assert.That(em.GetBuffer<CommittedLaunchPathPoint>(source).Length, Is.Zero);
        }

        [Test]
        public void Player003_MovingCoverUsesItsCurrentPoseBeforeTheCollisionWorldRefreshes()
        {
            Entity cover = Wall(100);
            em.AddComponent<RotatingCover>(cover);
            Preview(); Punch(); Step(); Step(); Step();
            float z = em.GetComponentData<LocalTransform>(source).Position.z;
            em.SetComponentData(cover, LocalTransform.FromPosition(new float3(0, 0, z + 1)));
            Step();
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.False);
            Assert.That(em.GetComponentData<PhysicsMassOverride>(source).IsKinematic, Is.Zero);
            Assert.That(em.GetComponentData<LocalTransform>(source).Position.z, Is.LessThanOrEqualTo(z + .01f));
        }

        [TestCase(100)]
        [TestCase(1000)]
        public void Combat003_ProfileContactRepairInATouchingCrowd(int count)
        {
            EliteAtContact(3.95f);
            for (int i = 2; i < count; i++) Body(new float3(30 + i % 32 * .98f, 0, i / 32 * .98f), colliders[0], true);
            Preview(); Punch(); Step();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 20; i++) Step();
            timer.Stop();
            TestContext.WriteLine($"Contact pipeline: {count} bodies including one Elite and one source, {timer.Elapsed.TotalMilliseconds / 20:F3} ms/update (warm Editor fixture, including real physics and assertions).");
        }

        [TestCase(100)]
        [TestCase(1000)]
        public void Player003_ProfileAuthoritativePathAcrossCrowdSizes(int count)
        {
            for (int i = 1; i < count; i++) Body(new float3(30 + i % 32 * 2, 0, i / 32 * 2), colliders[0], true);
            bridge.PublishPunchPreview(Vector3.back, Vector3.forward, 1, 2, 5, 0, 22, 12,
                previewStrength: 12, releaseAngleDegrees: 16, useDottedTrajectory: true, trajectoryMaximumSeconds: 8);
            Preview();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 10; i++) world.GetOrCreateSystem<PresentationBridgeSystem>().Update(world.Unmanaged);
            timer.Stop();
            TestContext.WriteLine($"Authoritative preview: {count} bodies / one source, {timer.Elapsed.TotalMilliseconds / 10:F3} ms/update (warm Editor).");
            Punch();
            var original = em.GetComponentData<AuthoritativeLaunchPath>(source);
            var motor = world.GetOrCreateSystem<AuthoritativeLaunchMotorSystem>();
            var finish = world.GetOrCreateSystem<AuthoritativeLaunchFinishSystem>();
            timer.Restart();
            for (int i = 0; i < 100; i++)
            {
                em.SetComponentData(source, LocalTransform.FromPosition(float3.zero));
                em.SetComponentData(source, original);
                motor.Update(world.Unmanaged);
                var scheduled = em.GetComponentData<AuthoritativeLaunchPath>(source).ScheduledPosition;
                em.SetComponentData(source, LocalTransform.FromPosition(scheduled));
                finish.Update(world.Unmanaged);
            }
            timer.Stop();
            Assert.That(em.IsComponentEnabled<AuthoritativeLaunchPath>(source), Is.True);
            TestContext.WriteLine($"Authoritative motor/finish: {count} bodies / one source, {timer.Elapsed.TotalMilliseconds / 100:F3} ms/update (Editor; physics excluded).");
        }

        [Test]
        public void Player003_AuthoritativeMotorIsOrderedBeforeSweepsAndFinishBeforeRecovery()
        {
            var pre = world.GetOrCreateSystemManaged<GamePrePhysicsGroup>();
            var post = world.GetOrCreateSystemManaged<GamePostPhysicsGroup>();
            var members = new List<Type>();
            foreach (var type in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
            {
                if (type.Namespace == null || !type.Namespace.StartsWith("CrowdPunch.Systems")) continue;
                foreach (UpdateInGroupAttribute group in type.GetCustomAttributes(typeof(UpdateInGroupAttribute), true))
                    if (group.GroupType == typeof(GamePrePhysicsGroup) || group.GroupType == typeof(GamePostPhysicsGroup))
                    { members.Add(type); break; }
            }
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world, members);
            var motor = world.GetOrCreateSystem<AuthoritativeLaunchMotorSystem>();
            var homing = world.GetOrCreateSystem<EnemyLaunchHomingSystem>();
            var pair = world.GetOrCreateSystem<LinkedPairConstraintSystem>();
            var ground = world.GetOrCreateSystem<EnemyGroundConstraintSystem>();
            var barrier = world.GetOrCreateSystem<BarricadeImpactSystem>();
            var cover = world.GetOrCreateSystem<RotatingCoverSystem>();
            pre.SortSystems(); using var before = pre.GetAllSystems();
            Assert.That(Index(before, homing), Is.LessThan(Index(before, motor)));
            Assert.That(Index(before, pair), Is.LessThan(Index(before, motor)));
            Assert.That(Index(before, cover), Is.LessThan(Index(before, motor)));
            Assert.That(Index(before, motor), Is.LessThan(Index(before, barrier)));
            var finish = world.GetOrCreateSystem<AuthoritativeLaunchFinishSystem>();
            var rebound = world.GetOrCreateSystem<CommittedLaunchReboundSystem>();
            var fallback = world.GetOrCreateSystem<EnemyRicochetAimSystem>();
            var recovery = world.GetOrCreateSystem<EnemyRecoverySystem>();
            post.SortSystems(); using var after = post.GetAllSystems();
            Assert.That(Index(after, rebound), Is.LessThan(Index(after, finish)));
            Assert.That(Index(after, fallback), Is.LessThan(Index(after, finish)));
            Assert.That(Index(after, finish), Is.LessThan(Index(after, recovery)));
            var physics = world.GetOrCreateSystemManaged<Unity.Physics.Systems.PhysicsSimulationGroup>();
            physics.SortSystems(); using var simulation = physics.GetAllSystems();
            var contact = world.GetOrCreateSystem<AuthoritativeLaunchContactSystem>();
            Assert.That(Index(simulation, world.GetOrCreateSystemManaged<Unity.Physics.Systems.PhysicsCreateJacobiansGroup>().SystemHandle),
                Is.LessThan(Index(simulation, contact)));
            Assert.That(Index(simulation, contact),
                Is.LessThan(Index(simulation, world.GetOrCreateSystemManaged<Unity.Physics.Systems.PhysicsSolveAndIntegrateGroup>().SystemHandle)));

            int Index(NativeList<SystemHandle> systems, SystemHandle handle)
            {
                for (int i = 0; i < systems.Length; i++) if (systems[i] == handle) return i;
                return -1;
            }
        }
    }
}
