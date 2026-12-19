using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Physics;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class MushroomShooterTests
    {
        private World world;
        private EntityManager em;
        private Entity player, arena, physicsEntity;
        private PhysicsWorld physics;
        private BlobAssetReference<Unity.Physics.Collider> ball;
        private readonly List<Entity> bodies = new List<Entity>();
        private PlayerEcsBridge bridge, previousBridge;
        private GameObject go;
        private int playerHits;
        private float playerDamage, playerProtection;
        private double now;

        [SetUp]
        public void SetUp()
        {
            world = new World("Mushroom Shooter");
            em = world.EntityManager;
            player = em.CreateEntity(typeof(PlayerSnapshot), typeof(PunchRequest));
            em.SetComponentEnabled<PunchRequest>(player, false);
            arena = em.CreateEntity(typeof(ArenaGroundPlane));
            physicsEntity = em.CreateEntity(typeof(PhysicsWorldSingleton));
            ball = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f });
            MovePlayer(new float3(0, 1, 12));
            RebuildCollision();
            go = new GameObject("Test player");
            bridge = go.AddComponent<PlayerEcsBridge>();
            bridge.PublishPlayerHealth(100f, 100f);
            PlayerBridgeRegistry.TryGetBridge(out previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            bridge.EnemyContactHitReceived += (damage, protection, push) =>
            {
                playerDamage = damage * bridge.MaxHealth;
                playerProtection = protection;
                playerHits++;
            };
            playerHits = 0;
            now = 0;
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBridgeRegistry.Unregister(bridge);
            if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
            Object.DestroyImmediate(go);
            world.Dispose();
            physics.Dispose();
            ball.Dispose();
            bodies.Clear();
        }

        [Test]
        public void WarningCommitsAimAtClearStartAndBeamSharesItsCoveredLine()
        {
            var audioEntity = em.CreateSingletonBuffer<EnemyAttackAudioEvent>();
            var shooter = Shooter();
            var cover = Body(new float3(0, .95f, 5), false);
            RebuildCollision();
            Attack(.05f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.Ready));
            Assert.That(em.GetBuffer<EnemyAttackAudioEvent>(audioEntity).IsEmpty, Is.True);
            Move(cover, new float3(8, .95f, 5));
            RebuildCollision();
            Attack(.05f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.WindUp));
            var initial = Lane(shooter);
            Assert.That(initial.Direction, Is.EqualTo(math.forward()));
            Assert.That(initial.Length, Is.EqualTo(45f));
            MovePlayer(new float3(3, 1, 12));
            Move(shooter, new float3(.2f, 1, 0));
            Move(cover, new float3(0, .95f, 5));
            RebuildCollision();
            Attack(.15f);
            Assert.That(Lane(shooter).Direction, Is.EqualTo(initial.Direction));
            Assert.That(Lane(shooter).Origin, Is.EqualTo(initial.Origin));
            Attack(.59f);
            var warning = Lane(shooter);
            Assert.That(AttackOf(shooter).ProjectilesSpawned, Is.Zero);
            Assert.That(em.GetBuffer<EnemyAttackAudioEvent>(audioEntity).Length, Is.EqualTo(1));
            Assert.That(warning.Direction, Is.EqualTo(initial.Direction));
            Assert.That(warning.Origin, Is.EqualTo(initial.Origin));
            Assert.That(warning.Length, Is.LessThan(6f));
            Attack(.01f);
            using var q = em.CreateEntityQuery(typeof(MushroomBeam));
            var shot = q.GetSingleton<MushroomBeam>();
            Assert.That(shot.Direction, Is.EqualTo(warning.Direction));
            Assert.That(shot.Origin, Is.EqualTo(warning.Origin));
            Assert.That(shot.ExpiresAt - now, Is.EqualTo(.25).Within(.0001));
            var audio = em.GetBuffer<EnemyAttackAudioEvent>(audioEntity);
            Assert.That(audio.Length, Is.EqualTo(2));
            Assert.That(audio[0].Kind, Is.EqualTo(EnemyAttackAudioKind.MushroomWindup));
            Assert.That(audio[1].Kind, Is.EqualTo(EnemyAttackAudioKind.MushroomFire));
            Assert.That(audio[1].Position, Is.EqualTo(warning.Origin));
            Beam(.01f);
            Assert.That(q.GetSingleton<MushroomBeam>().Length, Is.EqualTo(warning.Length).Within(.001f));
            Beam(.25f);
            Assert.That(q.CalculateEntityCount(), Is.Zero);
            Assert.That(playerHits, Is.Zero);
        }

        [Test]
        public void WarningDrawsOneTranslucentStrip()
        {
            using var warning = new MushroomLanePresentation(go.transform);
            warning.Begin();
            warning.Add(new ProjectileVisualSample
            {
                Kind = ProjectileVisualKind.MushroomLane, Velocity = Vector3.forward, LaneLength = 14f, Radius = .55f
            });
            warning.End();
            var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
            Assert.That(go.GetComponentInChildren<MeshRenderer>().enabled, Is.True);
            Assert.That(mesh.vertexCount, Is.EqualTo(4));
            foreach (var color in mesh.colors)
                Assert.That(color.a, Is.EqualTo(.24f).Within(.001f));
        }

        [TestCase(.1f)]
        [TestCase(.74f)]
        public void LaunchCancelsWarningAndCooldownWaitsForRecovery(float windUpElapsed)
        {
            var shooter = Shooter();
            Attack(.05f);
            Attack(windUpElapsed);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.WindUp));
            Phase(shooter, EnemyLaunchPhase.Launched);
            Attack(1f);
            Assert.That(AttackOf(shooter).CancelledWindUps, Is.EqualTo(1u));
            Assert.That(AttackOf(shooter).ProjectilesSpawned, Is.Zero);
            Assert.That(Lane(shooter).Length, Is.Zero);
            Phase(shooter, EnemyLaunchPhase.Recovering);
            Attack(3f);
            Assert.That(AttackOf(shooter).SecondsRemaining, Is.EqualTo(2f));
            Phase(shooter, EnemyLaunchPhase.Active);
            Attack(1.95f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.Cooldown));
            Attack(.05f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.WindUp));
        }

        [Test]
        public void PunchingShooterReplacesHostileBeamWithEnemyOnlyBeamAlongLaunch()
        {
            MovePlayer(new float3(0, 1, 0));
            var shooter = Shooter(new float3(0, .95f, 2));
            var tuning = MushroomShooterSettings.Default;
            tuning.LaunchSweepHalfAngle = 0f;
            em.SetComponentData(shooter, tuning);
            var first = Body(new float3(0, .95f, 4), true);
            var second = Body(new float3(0, .95f, 5), true);
            em.SetComponentData(second, new Health { Current = 10, Max = 10 });
            var armored = Body(new float3(0, .95f, 6), true);
            em.AddComponentData(armored, new EnemyArmor { Stages = 1 });
            Body(new float3(0, .95f, 8), false);
            var behindCover = Body(new float3(0, .95f, 10), true);
            RebuildCollision();
            var hostile = HostileBeam(shooter, new float3(0, .95f, 2), -math.forward());
            int bursts = 0;
            int sparks = 0;
            bridge.ImpactReceived += message =>
            {
                if (message.Kind != CombatImpactKind.MushroomBeamHit) return;
                sparks++;
                Assert.That(message.PlayerOwned, Is.True);
            };
            bridge.ProjectileBurstReceived += (kind, point, _, _, owner) =>
            {
                bursts++;
                Assert.That(kind, Is.EqualTo(ProjectileVisualKind.MushroomBeam));
                Assert.That(owner, Is.EqualTo(EnemyLaunchOwner.Player));
            };

            em.SetComponentData(player, new PunchRequest
            {
                Origin = new float3(0, .95f, 0), Direction = new float3(0, .4f, 1),
                Range = 3f, Radius = 1f, Strength = 12f, Damage = 5f, Sequence = 7u
            });
            em.SetComponentEnabled<PunchRequest>(player, true);
            world.GetOrCreateSystem<PunchDetectionSystem>().Update(world.Unmanaged);

            var punch = em.GetComponentData<PunchRequest>(player);
            Assert.That(punch.HitEnemy, Is.True);
            Assert.That(punch.RedirectedProjectile, Is.False);
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
            Assert.That(em.GetComponentData<EnemyLaunchState>(first).Phase, Is.EqualTo(EnemyLaunchPhase.Active));

            Move(shooter, new float3(0, .95f, 3)); // A physics step can move the Shooter past the impact point.
            MovePlayer(new float3(0, 1, 3));
            Attack(.01f);
            Beam(.01f);
            Assert.That(em.Exists(hostile), Is.False);
            using var beams = em.CreateEntityQuery(typeof(MushroomBeam));
            var returned = beams.GetSingleton<MushroomBeam>();

            Assert.That(returned.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(returned.Origin.z, Is.EqualTo(3f));
            Assert.That(returned.Direction, Is.EqualTo(math.forward()));
            Assert.That(returned.Length, Is.LessThan(6f));
            Assert.That(em.GetComponentData<Health>(first).Current, Is.Zero);
            Assert.That(em.GetComponentData<EnemyDamageState>(first).DefeatOwner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(em.GetComponentData<EnemyDamageState>(first).DefeatPunchSequence, Is.EqualTo(7u));
            Assert.That(em.GetComponentData<Health>(second).Current, Is.EqualTo(5f));
            Assert.That(em.GetComponentData<EnemyDamageState>(second).PlayDefeatAnimation, Is.Zero);
            Assert.That(em.GetComponentData<Health>(armored).Current, Is.EqualTo(5f));
            Assert.That(em.GetComponentData<Health>(behindCover).Current, Is.EqualTo(5f));

            Beam(.05f);
            Assert.That(sparks, Is.EqualTo(2), "MUSHROOM-003: one spark per damaged enemy.");
            Assert.That(bursts, Is.EqualTo(1), "MUSHROOM-003: only cover emits a projectile burst.");
            Assert.That(em.GetComponentData<Health>(second).Current, Is.EqualTo(5f));
            Assert.That(em.GetComponentData<EnemyLaunchState>(second).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Assert.That(playerHits, Is.Zero);
        }

        [TestCase(EnemyLaunchPhase.Recovering, false)]
        [TestCase(EnemyLaunchPhase.Defeated, false)]
        [TestCase(EnemyLaunchPhase.Launched, true)]
        public void Mushroom003_LaserTracksMuzzleThenFinishesFromLastTrackedPosition(
            EnemyLaunchPhase interruption, bool replacementLaunch)
        {
            var shooter = Shooter(new float3(0f, 1f, 0f));
            var source = new float3(0f, -.468f, .637f);
            em.AddComponentData(shooter, new MushroomShotSource { LocalPosition = source });
            var launch = new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched, LaunchSequence = 1, ContinuousFlight = 1 };
            em.SetComponentData(shooter, launch);
            em.GetBuffer<MushroomBeamImpact>(shooter).Add(new MushroomBeamImpact
            {
                Position = new float3(0f, 1f, 0f), Direction = math.forward(), LaunchSequence = 1, ContinuousFlight = 1
            });
            var moved = LocalTransform.FromPositionRotationScale(new float3(8f, 2f, 1f), quaternion.RotateY(math.PI / 2f), 1f);
            float3 muzzle = moved.TransformPoint(source);
            var middleTarget = Body(muzzle + math.forward() * 8f, true);
            float3 endDirection = math.mul(quaternion.RotateY(math.radians(15f)), math.forward());
            var endTarget = Body(muzzle + endDirection * 12f, true);
            RebuildCollision();
            Attack(.01f);
            using var beams = em.CreateEntityQuery(typeof(MushroomBeam));
            Beam(0f);
            Assert.That(beams.GetSingleton<MushroomBeam>().Origin, Is.EqualTo(new float3(0f, 1f, 0f) + source));

            em.SetComponentData(shooter, moved);
            Beam(.125f);
            var center = beams.GetSingleton<MushroomBeam>();
            Assert.That(center.Origin, Is.EqualTo(muzzle));
            Assert.That(math.distance(center.Direction, math.forward()), Is.LessThan(.0001f));
            Assert.That(em.GetComponentData<Health>(middleTarget).Current, Is.Zero);
            Assert.That(em.GetComponentData<Health>(endTarget).Current, Is.EqualTo(5f));

            launch.Phase = interruption;
            if (replacementLaunch) launch.LaunchSequence++;
            em.SetComponentData(shooter, launch);
            Move(shooter, new float3(-10f, 1f, 0f));
            Beam(.05f);
            Assert.That(beams.GetSingleton<MushroomBeam>().Origin, Is.EqualTo(muzzle));
            Assert.That(beams.GetSingleton<MushroomBeam>().FollowEmitter, Is.False);

            launch.Phase = EnemyLaunchPhase.Launched;
            launch.LaunchSequence++;
            em.SetComponentData(shooter, launch);
            Beam(.075f);
            var end = beams.GetSingleton<MushroomBeam>();
            Assert.That(end.Origin, Is.EqualTo(muzzle));
            Assert.That(math.distance(end.Direction, endDirection), Is.LessThan(.0001f));
            Assert.That(em.GetComponentData<Health>(endTarget).Current, Is.Zero);
        }

        [TestCase(15f)]
        [TestCase(30f)]
        public void Mushroom003_LaunchSweepContinuesAfterEmitterRemovalAndWaveClear(float halfAngle)
        {
            var shooter = Shooter();
            var tuning = MushroomShooterSettings.Default;
            tuning.LaunchSweepHalfAngle = halfAngle;
            em.SetComponentData(shooter, tuning);
            float3 origin = new float3(0f, .95f, 0f);
            float3 Ray(float degrees) => math.mul(quaternion.RotateY(math.radians(degrees)), math.right());
            Entity Target(float degrees) => Body(origin + 25f * Ray(degrees), true);
            var left = Target(-halfAngle);
            var betweenTicks = Target(-halfAngle * .5f);
            var behindCover = Target(0f);
            Body(origin + 12f * Ray(0f), false);
            var right = Target(halfAngle);
            var outside = Target(halfAngle + 6f);
            RebuildCollision();
            em.GetBuffer<MushroomBeamImpact>(shooter).Add(new MushroomBeamImpact { Direction = math.right() });
            Phase(shooter, EnemyLaunchPhase.Launched);
            Attack(.01f);
            using var beams = em.CreateEntityQuery(typeof(MushroomBeam));
            Beam(0f);
            Assert.That(math.distance(beams.GetSingleton<MushroomBeam>().Direction, Ray(-halfAngle)), Is.LessThan(.0001f));
            Assert.That(em.GetComponentData<Health>(left).Current, Is.Zero);
            Assert.That(em.GetComponentData<Health>(betweenTicks).Current, Is.EqualTo(5f));

            em.DestroyEntity(shooter);
            em.CreateEntity(typeof(EnemyWaveSequence), typeof(EnemyWaveEncounterComplete));
            var completion = world.GetOrCreateSystemManaged<GauntletCompletionSystem>();
            uint before = GauntletCompletionRegistry.Sequence;
            Beam(.125f);
            var center = beams.GetSingleton<MushroomBeam>();
            Assert.That(math.distance(center.Direction, math.right()), Is.LessThan(.0001f));
            Assert.That(center.Length, Is.InRange(10f, 12f));
            Assert.That(em.GetComponentData<Health>(betweenTicks).Current, Is.Zero);
            Assert.That(em.GetComponentData<Health>(behindCover).Current, Is.EqualTo(5f));
            Assert.That(em.GetComponentData<Health>(right).Current, Is.EqualTo(5f));
            world.SetTime(new TimeData(now + .13d, .016f));
            world.GetOrCreateSystemManaged<WaveClearOutcomeSystem>().Update();
            completion.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before + 1));

            Beam(.14f); // Cross expiry between physics steps.
            Assert.That(math.distance(beams.GetSingleton<MushroomBeam>().Direction, Ray(halfAngle)), Is.LessThan(.0001f));
            Assert.That(em.GetComponentData<Health>(right).Current, Is.Zero);
            Assert.That(em.GetComponentData<Health>(outside).Current, Is.EqualTo(5f));
            Beam(.02f);
            Assert.That(beams.IsEmpty, Is.True);
            completion.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before + 1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Loop006_LethalBeamClearsBeforeDefeatPlaybackAndPooling(bool launched)
        {
            var target = Body(new float3(0f, .95f, 4f), true);
            em.AddComponentData(target, new EnemyLandingAnimation { Duration = .8f });
            em.AddComponent<PhysicsVelocity>(target);
            if (launched)
                em.SetComponentData(target, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched, LaunchSequence = 1 });
            var sequence = em.CreateEntity(typeof(EnemyWaveSequence), typeof(EnemyWaveEncounterComplete));
            em.SetComponentData(sequence, new EnemyWaveSequence
            {
                RunGeneration = 1, UndefeatedCount = 1, Phase = EnemyWaveRuntimePhase.AwaitingActivation
            });
            em.SetComponentEnabled<EnemyWaveEncounterComplete>(sequence, false);
            em.AddBuffer<EnemyWaveDefinition>(sequence).Add(default);
            em.AddComponentData(target, new EnemyWaveOwnership { Sequence = sequence, RunGeneration = 1 });
            RebuildCollision();

            var beam = em.CreateEntity(typeof(MushroomBeam));
            em.SetComponentData(beam, new MushroomBeam
            {
                Arena = arena, Origin = new float3(0f, .95f, 0f), Direction = math.forward(), Owner = EnemyLaunchOwner.Player,
                Radius = .55f, Range = 20f, ExpiresAt = now + .25d, Damage = 5f, PunchSequence = 7
            });
            em.AddBuffer<BodyProjectileHit>(beam);
            Beam(.02f);
            Assert.That(em.GetComponentData<EnemyDamageState>(target).PlayDefeatAnimation, Is.EqualTo(1));

            var count = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            count.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<EnemyWaveSequence>(sequence).UndefeatedCount, Is.Zero);
            var completion = world.GetOrCreateSystemManaged<GauntletCompletionSystem>();
            uint before = GauntletCompletionRegistry.Sequence;
            world.GetOrCreateSystemManaged<WaveClearOutcomeSystem>().Update();
            completion.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before + 1));
            Assert.That(em.Exists(beam), Is.True);

            if (launched)
            {
                Assert.That(em.GetComponentData<EnemyLaunchState>(target).Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
                Beam(.3f);
                Assert.That(em.Exists(beam), Is.False);
                em.CreateSingleton(new EnemyLaunchSettings { UsefulMomentumSpeed = 1f });
                world.GetOrCreateSystem<EnemyRecoverySystem>().Update(world.Unmanaged);
            }
            Assert.That(em.GetComponentData<EnemyLaunchState>(target).Phase, Is.EqualTo(EnemyLaunchPhase.Defeated));
            world.GetOrCreateSystem<DefeatedEnemyLifecycleSystem>().Update(world.Unmanaged);
            var respawn = em.GetComponentData<RespawnRequest>(target);
            Assert.That(respawn.PoolNotBefore, Is.EqualTo(now + .8d).Within(.0001d));

            em.SetComponentEnabled<EnemyWaveEncounterComplete>(sequence, true);
            completion.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before + 1));
        }

        [Test]
        public void HostileBeamIgnoresEnemiesAndHitsPlayerAtMostOnceDuringItsHold()
        {
            var shooter = Shooter();
            var enemy = Body(new float3(0, 1, 5), true);
            var contacts = new List<Vector3>();
            bridge.ProjectileBurstReceived += (kind, point, _, _, owner) =>
            {
                contacts.Add(point);
                Assert.That(kind, Is.EqualTo(ProjectileVisualKind.MushroomBeam));
                Assert.That(owner, Is.EqualTo(EnemyLaunchOwner.Enemy));
            };
            RebuildCollision();
            MovePlayer(new float3(2, 1, 12));
            var beam = HostileBeam(shooter, new float3(0, 1, 0), math.forward());
            Beam(.02f);
            Assert.That(playerHits, Is.Zero);
            Assert.That(contacts, Is.Empty);
            MovePlayer(new float3(0, 1, 12));
            Beam(.02f);
            Beam(.02f);
            Assert.That(em.Exists(beam), Is.True);
            Assert.That(em.GetComponentData<Health>(enemy).Current, Is.EqualTo(5f));
            Assert.That(playerHits, Is.EqualTo(1));
            Assert.That(playerDamage, Is.EqualTo(10f));
            Assert.That(playerProtection, Is.EqualTo(.5f));
            Assert.That(contacts.Count, Is.EqualTo(1), "MUSHROOM-002: holding the beam does not repeat player VFX.");
            Assert.That(contacts[0].z, Is.EqualTo(11.5f).Within(.03f));
            Body(new float3(0, 1, 9), false);
            RebuildCollision();
            Beam(.02f);
            Beam(.02f);
            Assert.That(contacts.Count, Is.EqualTo(2), "MUSHROOM-002: cover contact emits once while blocked.");
            Assert.That(contacts[1].z, Is.EqualTo(8.5f).Within(.03f));
            Beam(.20f);
            Assert.That(em.Exists(beam), Is.False);
        }

        [TestCase(EnemyLaunchOwner.Player, false, 1, false, 4f)]
        [TestCase(EnemyLaunchOwner.Enemy, false, 0, false, 0f)]
        [TestCase(EnemyLaunchOwner.Player, true, 1, true, 0f)]
        [TestCase(EnemyLaunchOwner.Enemy, true, 1, true, 0f)]
        [TestCase(EnemyLaunchOwner.Player, true, 1, false, 0f)]
        [TestCase(EnemyLaunchOwner.Player, true, 1, false, 4f)]
        public void PhysicsImpactEmitsBeamForPlayerOwnedLaunchesOrInPlaceMode(
            EnemyLaunchOwner owner, bool fireInPlace, int expectedBeams, bool playerBehindSource, float incomingX)
        {
            em.DestroyEntity(physicsEntity); // The live physics group owns this singleton in this test.
            var shooter = Shooter(new float3(0, .95f, 1.04f));
            if (fireInPlace) EnableInPlaceFire(shooter);
            var source = Body(new float3(0, .95f, 0), true);
            MovePlayer(playerBehindSource ? new float3(0, .95f, -10) : new float3(10, .95f, 0));
            var material = Unity.Physics.Material.Default;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            using var sphere = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f },
                CollisionFilter.Default, material);
            foreach (var body in new[] { source, shooter })
            {
                em.AddComponent<LocalToWorld>(body);
                em.AddComponent<Simulate>(body);
                em.AddSharedComponent(body, new PhysicsWorldIndex());
                em.AddComponentData(body, new PhysicsCollider { Value = sphere });
                em.AddComponentData(body, PhysicsMass.CreateDynamic(sphere.Value.MassProperties, 1f));
                em.AddComponent<PhysicsVelocity>(body);
            }
            em.SetComponentData(source, new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Launched, Owner = owner, OriginatingPunchSequence = 13u, FeedbackChainDepth = 1
            });
            var incoming = new float3(incomingX, 0f, 10f);
            em.SetComponentData(source, new PhysicsVelocity { Linear = incoming });
            em.AddComponent<EnemyImpactFeedback>(source);
            em.CreateSingleton(new EnemyLaunchSettings { MinimumPropagationImpulse = .1f });
            var step = PhysicsStep.Default;
            step.Gravity = float3.zero;
            em.CreateSingleton(step);

            world.GetOrCreateSystemManaged<SimulationSystemGroup>();
            world.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>();
            var systems = new List<System.Type>();
            foreach (var type in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
                if (type.Namespace == "Unity.Physics.Systems") systems.Add(type);
            systems.Add(typeof(LaunchImpactResistanceContactSystem));
            systems.Add(typeof(LaunchImpactResistanceJacobianSystem));
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world, systems);
            var simulation = world.GetOrCreateSystemManaged<PhysicsSystemGroup>();
            for (int i = 0; i < 8; i++)
            {
                world.SetTime(new TimeData(now += .02, .02f));
                world.GetOrCreateSystem<ImpactVelocityCaptureSystem>().Update(world.Unmanaged);
                simulation.Update();
                world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
                em.CompleteAllTrackedJobs();
                if (!em.GetBuffer<MushroomBeamImpact>(shooter).IsEmpty
                    || em.GetComponentData<EnemyLaunchState>(shooter).Phase == EnemyLaunchPhase.Launched) break;
            }
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase,
                Is.EqualTo(fireInPlace ? EnemyLaunchPhase.Active : EnemyLaunchPhase.Launched));
            if (fireInPlace)
            {
                Assert.That(math.lengthsq(em.GetComponentData<PhysicsVelocity>(shooter).Linear.xz), Is.Zero);
                Assert.That(em.GetComponentData<LocalTransform>(shooter).Position.z, Is.EqualTo(1.04f).Within(.0001f));
                var reflected = em.GetComponentData<PhysicsVelocity>(source).Linear;
                Assert.That(math.length(reflected.xz), Is.EqualTo(math.length(incoming.xz)).Within(.05f));
                Assert.That(reflected.z, Is.LessThan(0f));
                if (incomingX == 0f)
                    Assert.That(math.abs(reflected.x), playerBehindSource ? Is.GreaterThan(8f) : Is.LessThan(.05f));
                world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
                em.CompleteAllTrackedJobs();
                Assert.That(em.GetBuffer<MushroomBeamImpact>(shooter).Length, Is.EqualTo(1));
            }
            world.GetOrCreateSystem<MushroomShooterAttackSystem>().Update(world.Unmanaged);
            using var beams = em.CreateEntityQuery(typeof(MushroomBeam));
            Assert.That(beams.CalculateEntityCount(), Is.EqualTo(expectedBeams));
            if (expectedBeams == 1)
            {
                var beam = beams.GetSingleton<MushroomBeam>();
                Assert.That(beam.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
                Assert.That(math.distance(beam.LaunchDirection, math.normalize(incoming)), Is.LessThan(.0001f));
                Assert.That(beam.LaunchSequence, Is.EqualTo(em.GetComponentData<EnemyLaunchState>(shooter).LaunchSequence));
                Assert.That(beam.PunchSequence, Is.EqualTo(13u));
                Assert.That(beam.FollowEmitter, Is.EqualTo(!fireInPlace));
            }
        }

        [TestCase(1f, EnemyLaunchPhase.Active, false, false)]
        [TestCase(1f, EnemyLaunchPhase.Active, true, false)]
        [TestCase(1f, EnemyLaunchPhase.Active, true, true)]
        [TestCase(5f, EnemyLaunchPhase.Defeated, true, false)]
        public void Combat019_InPlacePunchSweepsAndOnlyHitsEligiblePlayer(float damage, EnemyLaunchPhase phase,
            bool damagePlayer, bool cover)
        {
            var shooter = Shooter(new float3(0f, .95f, 2f));
            EnableInPlaceFire(shooter);
            em.AddComponentData(shooter, new PhysicsVelocity { Linear = math.right() });
            var hostile = HostileBeam(shooter, new float3(0f, .95f, 2f), -math.forward());
            RebuildCollision();
            Attack(.01f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.WindUp));

            em.SetComponentData(player, new PunchRequest
            {
                Origin = new float3(0f, .95f, 0f), Direction = math.forward(),
                Range = 3f, Radius = 1f, Strength = 12f, Damage = damage, Sequence = 7u
            });
            em.SetComponentEnabled<PunchRequest>(player, true);
            world.GetOrCreateSystem<PunchDetectionSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<PunchRequest>(player).HitEnemy, Is.True);
            Assert.That(em.IsComponentEnabled<ExternalImpulse>(shooter), Is.False);
            Assert.That(em.GetComponentData<PhysicsVelocity>(shooter).Linear, Is.EqualTo(float3.zero));
            EnemyDamageResolution.ApplyPending(em, shooter, now);
            Assert.That(em.GetComponentData<Health>(shooter).Current, Is.EqualTo(5f - damage));
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(EnemyLaunchPhase.Active));

            Attack(.01f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.FiringInPlace));
            Assert.That(AttackOf(shooter).CancelledWindUps, Is.EqualTo(1));
            Assert.That(Lane(shooter).Length, Is.Zero);
            Beam(0f);
            Assert.That(em.Exists(hostile), Is.False);
            using var beams = em.CreateEntityQuery(typeof(MushroomBeam));
            var initial = beams.GetSingleton<MushroomBeam>();
            Assert.That(initial.FollowEmitter, Is.False);
            Assert.That(initial.Origin, Is.EqualTo(new float3(0f, .95f, 2f)));

            MovePlayer(new float3(0f, .95f, 8f), damagePlayer);
            if (cover)
            {
                Body(new float3(0f, .95f, 5f), false);
                RebuildCollision();
            }
            Move(shooter, new float3(10f, .95f, 2f));
            Attack(.25f);
            Beam(.01f);
            var finished = beams.GetSingleton<MushroomBeam>();
            Assert.That(finished.Origin, Is.EqualTo(initial.Origin));
            Assert.That(finished.Direction.x, Is.EqualTo(math.sin(math.radians(15f))).Within(.0001f));
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Beam(.02f);
            Assert.That(playerHits, Is.EqualTo(damagePlayer && !cover ? 1 : 0));
            if (playerHits > 0)
            {
                Assert.That(playerDamage, Is.EqualTo(10f));
                Assert.That(playerProtection, Is.EqualTo(.5f));
            }
            Attack(.02f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.Cooldown));
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(phase));
        }

        [TestCase(false, false, 22u)]
        [TestCase(false, true, 22u)]
        [TestCase(true, false, 22u)]
        [TestCase(true, true, 22u)]
        [TestCase(false, false, 0u)]
        [TestCase(true, false, 0u)]
        public void Mushroom003_Sporella002_StrongestBodyImpactChoosesOnePlantedSweep(
            bool sporella, bool strongestFirst, uint punchSequence)
        {
            var position = new float3(0f, .95f, 2f);
            var shooter = sporella ? Body(position, true) : Shooter(position);
            if (sporella)
            {
                var tuning = SporellaSettings.Default;
                tuning.FireInPlaceOnHit = true;
                tuning.InPlaceSweepHalfAngle = 0f;
                em.AddComponentData(shooter, tuning);
                em.AddComponent<SporellaImpactBurst>(shooter);
                em.AddBuffer<SporellaImpactHistory>(shooter);
                em.AddComponent<RangedAttackState>(shooter);
                em.AddComponentData(shooter, new RangedEnemySettings { ProjectileRadius = .2f });
                em.AddComponent<ExternalImpulse>(shooter);
                em.SetComponentEnabled<ExternalImpulse>(shooter, false);
            }
            else EnableInPlaceFire(shooter);
            em.AddComponentData(shooter, new PhysicsVelocity { Linear = math.right() });
            em.AddComponent<KnockbackResponse>(shooter);
            em.AddComponentData(shooter, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.SetComponentData(shooter, new Health { Current = 10f, Max = 10f });
            MovePlayer(new float3(0f, .95f, -5f));
            var first = strongestFirst
                ? SweptDasher(position, math.forward() * 18f, .5f, punchSequence)
                : SweptDasher(position, math.right() * 24f, 1f, 11);
            var second = strongestFirst
                ? SweptDasher(position, math.right() * 24f, 1f, 11)
                : SweptDasher(position, math.forward() * 18f, .5f, punchSequence);
            var strongest = strongestFirst ? first : second;
            var weaker = strongestFirst ? second : first;
            var fallback = punchSequence == 0
                ? new LaunchChainOrigin { Source = strongest, Lifetime = 4, Sequence = 3 }
                : default;
            var impact = world.GetOrCreateSystem<DasherEnemyImpactSystem>();
            impact.Update(world.Unmanaged);
            impact.Update(world.Unmanaged);
            EnemyDamageResolution.ApplyPending(em, shooter, now);
            Assert.That(em.GetComponentData<Health>(shooter).Current, Is.EqualTo(6f));
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Assert.That(em.IsComponentEnabled<ExternalImpulse>(shooter), Is.False);
            Assert.That(em.GetComponentData<PhysicsVelocity>(shooter).Linear, Is.EqualTo(float3.zero));
            Assert.That(em.GetComponentData<LocalTransform>(shooter).Position, Is.EqualTo(position));
            Assert.That(em.GetComponentData<LocalTransform>(strongest).Position.z, Is.EqualTo(.998f).Within(.001f));
            var rebound = em.GetComponentData<PhysicsVelocity>(strongest).Linear;
            Assert.That(math.abs(rebound.x), Is.GreaterThan(15f));
            Assert.That(em.GetComponentData<DasherState>(strongest).PreservedLaunchedVelocity, Is.EqualTo(rebound));
            Assert.That(em.GetComponentData<PhysicsVelocity>(weaker).Linear.x, Is.LessThan(0f));

            var burstSystem = world.GetOrCreateSystem<SporellaImpactBurstSystem>();
            using var beams = em.CreateEntityQuery(typeof(MushroomBeam));
            using var seeds = em.CreateEntityQuery(typeof(SporellaProjectile));
            for (int step = 0; step < 2; step++)
            {
                if (step == 1)
                {
                    // A harder hit on the following step still damages the shooter during its sweep.
                    SweptDasher(position, -math.right() * 40f, .5f, 33);
                    impact.Update(world.Unmanaged);
                    EnemyDamageResolution.ApplyPending(em, shooter, now);
                    Assert.That(em.GetComponentData<Health>(shooter).Current, Is.EqualTo(4f));
                }

                if (sporella)
                {
                    world.SetTime(new TimeData(now += .01f, .01f));
                    burstSystem.Update(world.Unmanaged);
                    var seed = seeds.GetSingleton<SporellaProjectile>();
                    Assert.That(seed.PunchSequence, Is.EqualTo(punchSequence));
                    Assert.That(seed.FallbackChain, Is.EqualTo(fallback));
                    Assert.That(seed.Direction, Is.EqualTo(math.forward()));
                    var history = em.GetBuffer<SporellaImpactHistory>(shooter);
                    Assert.That(history.Length, Is.EqualTo(1));
                    Assert.That(history[0].PunchSequence, Is.EqualTo(punchSequence));
                }
                else
                {
                    Attack(.01f);
                    Beam(0f);
                    var beam = beams.GetSingleton<MushroomBeam>();
                    Assert.That(beam.InPlace, Is.True);
                    Assert.That(beam.PunchSequence, Is.EqualTo(punchSequence));
                    Assert.That(beam.FallbackChain, Is.EqualTo(fallback));
                    Assert.That(beam.LaunchDirection, Is.EqualTo(math.forward()));
                }
                world.GetOrCreateSystem<EnemyFacingSystem>().Update(world.Unmanaged);
                float3 facing = math.forward(em.GetComponentData<LocalTransform>(shooter).Rotation);
                float3 firingDirection = sporella ? seeds.GetSingleton<SporellaProjectile>().Direction
                    : beams.GetSingleton<MushroomBeam>().Direction;
                Assert.That(math.distance(facing, firingDirection), Is.LessThan(.0001f));
            }
        }

        private Entity SweptDasher(float3 target, float3 velocity, float inverseMass, uint punchSequence)
        {
            float3 offset = math.normalizesafe(velocity) * 2f;
            var dasher = Body(target + offset, true);
            em.AddComponentData(dasher, new PhysicsVelocity { Linear = velocity });
            em.AddComponentData(dasher, new PhysicsMass { InverseMass = inverseMass });
            em.AddComponentData(dasher, new EnemyContactDamageSettings { ContactRadius = .5f });
            em.AddComponentData(dasher, new DasherSettings { LaunchedEnemyDamage = 2f, LaunchedEnemyKnockback = 12f });
            em.AddComponentData(dasher, new DasherState
            {
                Phase = DasherPhase.Dashing, NormalizedLaunchSequence = 1,
                PreviousPosition = target - offset, PreservedLaunchedVelocity = velocity
            });
            em.AddBuffer<DasherHitHistory>(dasher);
            em.SetComponentData(dasher, new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Launched, Owner = EnemyLaunchOwner.Player, LaunchSequence = 1,
                OriginatingPunchSequence = punchSequence,
                FallbackChain = punchSequence == 0
                    ? new LaunchChainOrigin { Source = dasher, Lifetime = 4, Sequence = 3 }
                    : default
            });
            return dasher;
        }

        [Test]
        public void Mushroom003_PlantedShooterTurnsWithItsMuzzleDuringTheSweep()
        {
            var pivot = new float3(2f, 1f, 4f);
            var shooter = Shooter(pivot);
            EnableInPlaceFire(shooter);
            var muzzle = new float3(.1f, -.468f, .637f);
            em.AddComponentData(shooter, new MushroomShotSource { LocalPosition = muzzle });
            em.AddComponent<PhysicsVelocity>(shooter);
            em.GetBuffer<MushroomBeamImpact>(shooter).Add(new MushroomBeamImpact
            {
                Position = pivot, Direction = math.right(), InPlace = true
            });
            Attack(.01f);
            using var beams = em.CreateEntityQuery(typeof(MushroomBeam));
            foreach (float step in new[] { 0f, .125f, .125f })
            {
                Beam(step);
                world.GetOrCreateSystem<EnemyFacingSystem>().Update(world.Unmanaged);
                var pose = em.GetComponentData<LocalTransform>(shooter);
                var beam = beams.GetSingleton<MushroomBeam>();
                Assert.That(pose.Position, Is.EqualTo(pivot));
                Assert.That(math.distance(math.forward(pose.Rotation), beam.Direction), Is.LessThan(.0001f));
                Assert.That(math.distance(pose.TransformPoint(muzzle), beam.Origin), Is.LessThan(.0001f));
            }
        }

        [TestCase(false, true, true)]
        [TestCase(false, false, true)]
        [TestCase(false, true, false)]
        [TestCase(true, true, true)]
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        public void PlantedShooterAimReachesTheArenaEdgeWithoutEnemyAssist(bool sporella, bool dotted, bool hasFloor)
        {
            var position = new float3(0f, .95f, 0f);
            var shooter = sporella ? Body(position, true) : Shooter(position);
            if (sporella)
            {
                var tuning = SporellaSettings.Default;
                tuning.FireInPlaceOnHit = true;
                tuning.Range = .75f;
                em.AddComponentData(shooter, tuning);
                em.AddComponent<SporellaImpactBurst>(shooter);
                em.AddBuffer<SporellaImpactHistory>(shooter);
                em.AddComponent<ExternalImpulse>(shooter);
                em.SetComponentEnabled<ExternalImpulse>(shooter, false);
            }
            else EnableInPlaceFire(shooter);
            var temptingTarget = Body(new float3(1f, .95f, 3f), true);
            var staleAim = new PunchAimAssistTarget
            {
                Target = temptingTarget, PreviewTarget = temptingTarget, PreviewDirection = math.right(),
                PreviewRevision = 12, Facing = math.forward(), DirectionLimitDegrees = 90f
            };
            em.AddComponentData(shooter, staleAim);
            Body(new float3(0f, .95f, 2f), true);
            Body(new float3(0f, .95f, 4f), false);
            em.AddComponentData(arena, new ArenaBounds { Extents = new float3(10f, 5f, 10f) });
            using var floorShape = Unity.Physics.BoxCollider.Create(new BoxGeometry
            {
                Size = new float3(8f, 1f, 8f), Orientation = quaternion.RotateY(math.PI / 4f)
            });
            var floor = hasFloor ? Body(new float3(0f, -.5f, 0f), false) : Entity.Null;
            RebuildCollision(floor, floorShape);
            bridge.PublishPunchPreview(new Vector3(0f, .95f, -1f), Vector3.forward,
                1f, 2f, .5f, 0f, 10f, 35f, useDottedTrajectory: dotted, trajectoryRenderToFirstContact: true);
            world.GetOrCreateSystem<PunchAimAssistSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<PunchAimAssistTarget>(shooter).Target, Is.EqualTo(Entity.Null));
            world.GetOrCreateSystem<PresentationBridgeSystem>().Update(world.Unmanaged);

            Assert.That(bridge.TrajectoryPreviewSegments.Count, Is.EqualTo(1));
            var segment = bridge.TrajectoryPreviewSegments[0];
            Assert.That(segment.IsDotted, Is.EqualTo(dotted));
            Assert.That(segment.Start, Is.EqualTo(new float3(0f, .95f, 0f)));
            Assert.That(segment.End.x, Is.Zero.Within(.0001f));
            Assert.That(segment.End.z, Is.EqualTo(hasFloor ? 4f * math.sqrt(2f) : 10f).Within(.0001f));
            Assert.That(bridge.TrajectoryPreviewImpacts, Is.Empty);

            em.SetComponentData(shooter, staleAim);
            em.SetComponentData(player, new PunchRequest
            {
                Origin = segment.Start - math.forward(), Direction = math.forward(),
                Range = 2f, Radius = 1f, Strength = 12f, AimRevision = 12
            });
            em.SetComponentEnabled<PunchRequest>(player, true);
            world.GetOrCreateSystem<PunchDetectionSystem>().Update(world.Unmanaged);
            if (sporella)
            {
                var burst = em.GetComponentData<SporellaImpactBurst>(shooter);
                Assert.That(burst.InPlace, Is.True);
                Assert.That(burst.Sweep.Forward, Is.EqualTo(math.forward()));
            }
            else Assert.That(em.GetBuffer<MushroomBeamImpact>(shooter)[0].Direction, Is.EqualTo(math.forward()));
        }

        private void EnableInPlaceFire(Entity shooter)
        {
            var tuning = em.GetComponentData<MushroomShooterSettings>(shooter);
            tuning.FireInPlaceOnHit = true;
            em.SetComponentData(shooter, tuning);
            em.AddBuffer<MushroomBodyHit>(shooter);
        }

        [Test]
        public void LowShotSourceAnchorsTheWarningAndReleaseWhileCoverStillStopsBeam()
        {
            var shooter = Shooter(new float3(0, 1, 0));
            em.AddComponentData(shooter, new MushroomShotSource { LocalPosition = new float3(0, -.468f, .637f) });
            MovePlayer(new float3(12, 1, 0));
            var floor = Body(new float3(0, -.5f, 0), false);
            using var floorShape = Unity.Physics.BoxCollider.Create(new BoxGeometry
            {
                Size = new float3(50, 1, 50), Orientation = quaternion.identity
            });
            RebuildCollision(floor, floorShape);
            Attack(.05f);
            var origin = Lane(shooter).Origin;
            Assert.That(math.distance(origin, new float3(.637f, .532f, 0)), Is.LessThan(.00001f));
            Attack(.30f);
            Assert.That(Lane(shooter).Origin, Is.EqualTo(origin));
            Body(new float3(4, .532f, 0), false);
            RebuildCollision(floor, floorShape);
            Attack(.45f);
            using var shots = em.CreateEntityQuery(typeof(MushroomBeam));
            var shot = shots.GetSingletonEntity();
            Assert.That(em.GetComponentData<MushroomBeam>(shot).Origin, Is.EqualTo(origin));
            Beam(.025f);
            Assert.That(em.Exists(shot), Is.True);
            Assert.That(em.GetComponentData<MushroomBeam>(shot).Length, Is.InRange(1f, 3.5f));
            Beam(.25f);
            Assert.That(em.Exists(shot), Is.False);
            Assert.That(playerHits, Is.Zero);
        }

        [TestCase("EnemyMushroomShooter", EnemyAnimationProfile.MushroomShooter)]
        [TestCase("EnemyAlienSpike", EnemyAnimationProfile.AlienSpike)]
        public void EnemyPrefabUsesItsOwnAnimationProfile(string name, EnemyAnimationProfile expected)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                $"Assets/CrowdPunch/Prefabs/{name}.prefab");
            Assert.That(prefab, Is.Not.Null);
            var animators = prefab.GetComponentsInChildren<CrowdPunch.Authoring.EnemyAnimationAuthoring>(true);
            Assert.That(animators, Is.Not.Empty);
            foreach (var animation in animators)
            {
                Assert.That(animation.Profile, Is.EqualTo(expected));
                Assert.That(animation.Samples, Is.Not.Null);
            }
        }

        [Test]
        public void Barricade008_ShooterCannotStartWarningAcrossRoomBoundary()
        {
            var shooter = Shooter();
            var room = em.CreateEntity(typeof(BarricadeRoom));
            em.SetComponentData(room, new BarricadeRoom { Minimum = new float2(-8), Maximum = new float2(8), Activated = 1 });
            em.AddComponentData(shooter, new EnemyWaveOwnership { Sequence = room });
            RebuildCollision();
            Attack(.05f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.Ready));
            Assert.That(Lane(shooter).Length, Is.Zero);

            MovePlayer(new float3(0, 1, 6));
            Attack(.05f);
            Assert.That(AttackOf(shooter).Phase, Is.EqualTo(RangedAttackPhase.WindUp));
        }

        private Entity Shooter(float3 position = default)
        {
            var entity = Body(position, true);
            em.AddComponentData(entity, MushroomShooterSettings.Default);
            em.AddComponent<MushroomWarningLane>(entity);
            em.AddBuffer<MushroomBeamImpact>(entity);
            em.AddComponent<ExternalImpulse>(entity);
            em.SetComponentEnabled<ExternalImpulse>(entity, false);
            em.AddComponentData(entity, new RangedAttackState { Phase = RangedAttackPhase.Ready });
            em.AddComponentData(entity, new RangedEnemySettings
            {
                ProjectileRadius = .55f, EngagementRange = 32, Cooldown = 2, WindUpDuration = .75f,
                ProjectileDamage = 10, PlayerInvincibilitySeconds = .5f, ProjectilePlayerLayers = 1
            });
            return entity;
        }

        private Entity Body(float3 position, bool enemy)
        {
            var entity = em.CreateEntity(typeof(LocalTransform));
            Move(entity, position);
            if (enemy)
            {
                em.AddComponent<Enemy>(entity);
                em.AddComponent<EnemyTier>(entity);
                em.AddComponent<EnemyLaunchState>(entity);
                em.AddComponent<EnemyDamageState>(entity);
                em.AddComponentData(entity, new Health { Current = 5, Max = 5 });
                em.AddComponent<RespawnRequest>(entity);
                em.SetComponentEnabled<RespawnRequest>(entity, false);
                em.AddComponent<DeathRequest>(entity);
                em.SetComponentEnabled<DeathRequest>(entity, false);
                em.AddComponent<DamageRequest>(entity);
                em.SetComponentEnabled<DamageRequest>(entity, false);
                em.AddComponent<EnemyHealthBarVisibility>(entity);
                em.SetComponentEnabled<EnemyHealthBarVisibility>(entity, false);
            }
            bodies.Add(entity);
            return entity;
        }

        [Test]
        public void Mushroom003_BeamHistoryAppliesOnlyToTheCurrentLifetime()
        {
            var sparks = new List<CombatFeedbackMessage>();
            bridge.ImpactReceived += message => sparks.Add(message);
            var origin = new float3(0, .95f, 0);
            var target = Body(origin + math.forward() * 4, true);
            if (!em.HasComponent<EnemyLifetime>(target)) em.AddComponent<EnemyLifetime>(target);
            em.SetComponentData(target, new Health { Current = 20, Max = 20 });
            RebuildCollision();
            var entity = HostileBeam(Entity.Null, origin, math.forward());
            var beam = em.GetComponentData<MushroomBeam>(entity);
            beam.Owner = EnemyLaunchOwner.Player;
            beam.Damage = 5;
            em.SetComponentData(entity, beam);
            em.AddBuffer<BodyProjectileHit>(entity);
            Beam(.02f);
            Beam(.02f);
            Assert.That(em.GetComponentData<Health>(target).Current, Is.EqualTo(15));
            Assert.That(sparks.Count, Is.EqualTo(1));
            Assert.That(sparks[0].Kind, Is.EqualTo(CombatImpactKind.MushroomBeamHit));
            Assert.That(sparks[0].PlayerOwned, Is.True);
            Assert.That(sparks[0].Position.z, Is.InRange(3f, 4f));
            em.SetComponentData(target, new EnemyLifetime { Generation = 2 });
            Beam(.02f);
            Assert.That(em.GetComponentData<Health>(target).Current, Is.EqualTo(10));
            Assert.That(em.GetBuffer<BodyProjectileHit>(entity).Length, Is.EqualTo(2));
            Assert.That(sparks.Count, Is.EqualTo(2));
        }

        [TestCase(5, true)]
        [TestCase(6, false)]
        public void Enemy013_PlayerBeamDetonatesOnLethalDamage(float health, bool detonates)
        {
            var origin = new float3(0, .95f, 0);
            var target = Body(origin + math.forward() * 4, true);
            em.SetComponentData(target, new Health { Current = health, Max = health });
            em.AddComponent<ExplosiveEnemyState>(target);
            em.AddComponent<ExplosiveDetonationRequest>(target);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(target, false);
            RebuildCollision();
            var entity = HostileBeam(Entity.Null, origin, math.forward());
            var beam = em.GetComponentData<MushroomBeam>(entity);
            beam.Owner = EnemyLaunchOwner.Player;
            beam.Damage = 5;
            beam.PunchSequence = 42;
            em.SetComponentData(entity, beam);
            em.AddBuffer<BodyProjectileHit>(entity);

            Beam(.02f);

            Assert.That(em.GetComponentData<Health>(target).Current, Is.EqualTo(health - 5));
            Assert.That(em.IsComponentEnabled<ExplosiveDetonationRequest>(target), Is.EqualTo(detonates));
            if (detonates)
                Assert.That(em.GetComponentData<ExplosiveDetonationRequest>(target).Trigger.PunchSequence, Is.EqualTo(42));
        }

        private Entity HostileBeam(Entity shooter, float3 origin, float3 direction)
        {
            var entity = em.CreateEntity(typeof(MushroomBeam));
            em.SetComponentData(entity, new MushroomBeam
            {
                Arena = arena, Emitter = shooter, Owner = EnemyLaunchOwner.Enemy, Origin = origin,
                Direction = direction, Radius = .55f, Range = 45, ExpiresAt = now + .25,
                PlayerDamage = 10, PlayerInvincibility = .5f, PlayerLayers = 1
            });
            return entity;
        }

        private void RebuildCollision(Entity floor = default, BlobAssetReference<Unity.Physics.Collider> floorShape = default)
        {
            if (physics.Bodies.IsCreated) physics.Dispose();
            physics = new PhysicsWorld(bodies.Count, 0, 0);
            var rigid = physics.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                var pose = em.GetComponentData<LocalTransform>(bodies[i]);
                rigid[i] = new RigidBody { Entity = bodies[i], Collider = bodies[i] == floor ? floorShape : ball,
                    WorldFromBody = new RigidTransform(pose.Rotation, pose.Position), Scale = 1f };
            }
            physics.CollisionWorld.BuildBroadphase(ref physics, .05f, float3.zero, true);
            em.SetComponentData(physicsEntity, new PhysicsWorldSingleton { PhysicsWorld = physics });
        }

        private void Move(Entity entity, float3 position) => em.SetComponentData(entity, LocalTransform.FromPosition(position));
        private void MovePlayer(float3 position, bool damagePlayer = false) => em.SetComponentData(player,
            new PlayerSnapshot { Position = position, IsAvailable = true, Radius = .5f, CollisionLayer = 1,
                PlayerOwnedAttacksDamagePlayer = damagePlayer });
        private void Phase(Entity entity, EnemyLaunchPhase phase) => em.SetComponentData(entity, new EnemyLaunchState { Phase = phase });
        private RangedAttackState AttackOf(Entity entity) => em.GetComponentData<RangedAttackState>(entity);
        private MushroomWarningLane Lane(Entity entity) => em.GetComponentData<MushroomWarningLane>(entity);
        private void Attack(float dt)
        {
            world.SetTime(new TimeData(now += dt, dt));
            world.GetOrCreateSystem<MushroomShooterAttackSystem>().Update(world.Unmanaged);
        }
        private void Beam(float dt)
        {
            world.SetTime(new TimeData(now += dt, dt));
            world.GetOrCreateSystem<MushroomBeamSystem>().Update(world.Unmanaged);
        }
    }
}
