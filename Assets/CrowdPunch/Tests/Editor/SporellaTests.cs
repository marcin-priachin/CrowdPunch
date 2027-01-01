using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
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
    public sealed class SporellaTests
    {
        private World world;
        private EntityManager em;
        private Entity player, arena, physicsEntity;
        private PhysicsWorld physics;
        private BlobAssetReference<Unity.Physics.Collider> collider;
        private readonly List<Entity> bodies = new();
        private PlayerEcsBridge bridge, previousBridge;
        private GameObject playerObject;
        private int playerHits;
        private double now;

        [SetUp]
        public void SetUp()
        {
            world = new World("Sporella");
            em = world.EntityManager;
            player = em.CreateEntity(typeof(PlayerSnapshot), typeof(PunchRequest));
            em.SetComponentEnabled<PunchRequest>(player, false);
            arena = em.CreateEntity(typeof(ArenaGroundPlane));
            physicsEntity = em.CreateEntity(typeof(PhysicsWorldSingleton));
            collider = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .45f });
            playerObject = new GameObject("Sporella test player");
            bridge = playerObject.AddComponent<PlayerEcsBridge>();
            bridge.PublishPlayerHealth(100f, 100f);
            PlayerBridgeRegistry.TryGetBridge(out previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            bridge.EnemyContactHitReceived += (_, _, _) => playerHits++;
            playerHits = 0;
            now = 0;
            MovePlayer(new float3(0, .94f, 11.24f));
            RebuildPhysics();
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBridgeRegistry.Unregister(bridge);
            if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
            Object.DestroyImmediate(playerObject);
            world.Dispose();
            physics.Dispose();
            collider.Dispose();
            bodies.Clear();
        }

        [Test]
        public void OpenSideLaneAllowsWindupAndNewCoverCanStillStopTheShot()
        {
            var shooter = Shooter();
            var cover = Body(new float3(0, .94f, 3.74f));
            RebuildPhysics();
            Tick<SporellaAttackSystem>(.02f);
            Assert.That(em.GetComponentData<RangedAttackState>(shooter).Phase, Is.EqualTo(RangedAttackPhase.Ready));

            Move(cover, new float3(0, .94f, 10f)); // The center lane is blocked while both outside lanes are open.
            RebuildPhysics();
            Tick<SporellaAttackSystem>(.02f);
            Assert.That(em.GetComponentData<RangedAttackState>(shooter).Phase, Is.EqualTo(RangedAttackPhase.WindUp));

            Move(cover, new float3(0, .94f, 3.74f));
            RebuildPhysics();
            Tick<SporellaAttackSystem>(.64f);
            Assert.That(CountShots(), Is.Zero);
            Tick<SporellaAttackSystem>(.01f);
            Assert.That(CountShots(), Is.EqualTo(1));
            Tick<SporellaProjectileSystem>(1f); // A large step must not skip the cover.
            Assert.That(CountShots(), Is.Zero);
            Assert.That(playerHits, Is.Zero);
        }

        [Test]
        public void FirstShotLocksTwoLeftToRightPassesOnTheSampledTarget()
        {
            var audioEntity = em.CreateSingletonBuffer<EnemyAttackAudioEvent>();
            var shooter = Shooter();
            Tick<SporellaAttackSystem>(.05f);
            var sampled = new float3(2, .94f, 14f);
            var shooterAtRelease = new float3(-2, 0, 1);
            MovePlayer(sampled);
            Move(shooter, shooterAtRelease);
            Tick<SporellaAttackSystem>(.65f);

            float3 forward = math.normalize(new float3(sampled.x - shooterAtRelease.x, 0, sampled.z - shooterAtRelease.z));
            float3 right = math.cross(math.up(), forward);
            float3 origin = new float3(shooterAtRelease.x, .94f, shooterAtRelease.z) + forward * 1.24f;
            float[] expectedOffsets = { -1.5f, 0, 1.5f, -1.5f, 0, 1.5f };
            var seen = new HashSet<Entity>();
            using var query = em.CreateEntityQuery(typeof(SporellaProjectile));

            MovePlayer(new float3(-8f, .94f, 5f));
            Move(shooter, new float3(8f, 0, 0));
            for (int i = 0; i < expectedOffsets.Length; i++)
            {
                if (i > 0)
                {
                    Tick<SporellaAttackSystem>(.17f);
                    Assert.That(CountShots(), Is.EqualTo(i));
                    Tick<SporellaAttackSystem>(.01f);
                }

                Assert.That(CountShots(), Is.EqualTo(i + 1));
                var audio = em.GetBuffer<EnemyAttackAudioEvent>(audioEntity);
                Assert.That(audio.Length, Is.EqualTo(i + 2));
                Assert.That(audio[0].Kind, Is.EqualTo(EnemyAttackAudioKind.SporellaWindup));
                Assert.That(audio[i + 1].Kind, Is.EqualTo(EnemyAttackAudioKind.SporellaFire));
                Assert.That(math.distance(audio[i + 1].Position, origin), Is.LessThan(.001f));
                using var entities = query.ToEntityArray(Allocator.Temp);
                foreach (var entity in entities)
                {
                    if (!seen.Add(entity)) continue;
                    var shot = em.GetComponentData<SporellaProjectile>(entity);
                    Assert.That(shot.Speed, Is.EqualTo(14f));
                    Assert.That(math.distance(PositionOf(entity), origin), Is.LessThan(.001f));
                    float travel = math.dot(sampled - origin, forward) / math.dot(shot.Direction, forward);
                    float3 aimPoint = origin + shot.Direction * travel;
                    Assert.That(math.distance(aimPoint, sampled + right * expectedOffsets[i]), Is.LessThan(.001f));
                }
            }

            Tick<SporellaProjectileSystem>(.2f);
            Tick<SporellaProjectileSystem>(.2f);
            foreach (var entity in seen)
            {
                var shot = em.GetComponentData<SporellaProjectile>(entity);
                Assert.That(math.distance(PositionOf(entity), origin + shot.Direction * 5.6f), Is.LessThan(.001f));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LaunchCancelsOnlyUnfiredNormalShots(bool released)
        {
            var shooter = Shooter();
            Tick<SporellaAttackSystem>(.02f);
            if (released) Tick<SporellaAttackSystem>(.65f);
            em.SetComponentData(shooter, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched });
            Tick<SporellaAttackSystem>(1f);
            Assert.That(CountShots(), Is.EqualTo(released ? 1 : 0));
            Assert.That(em.GetComponentData<SporellaNormalBurst>(shooter).ShotsRemaining, Is.Zero);
        }

        [Test]
        public void ImpactShotStopsAtFirstEligibleEnemyWithoutLaunching()
        {
            MovePlayer(new float3(0, .94f, 0));
            var boss = Body(new float3(0, .94f, 4f), true);
            em.SetComponentData(boss, new EnemyTier { Value = EnemyCombatTier.Boss });
            var objective = Body(new float3(0, .94f, 6f), true);
            em.AddComponent<Barricade>(objective);
            var first = Body(new float3(0, .94f, 8f), true);
            var second = Body(new float3(0, .94f, 10f), true);
            Body(new float3(0, .94f, 12f));
            var behindCover = Body(new float3(0, .94f, 14f), true);
            RebuildPhysics();
            var contacts = new List<Vector3>();
            bridge.ProjectileBurstReceived += (visual, point, _, _, owner) =>
            {
                contacts.Add(point);
                Assert.That(visual, Is.EqualTo(ProjectileVisualKind.SporellaPlayer));
                Assert.That(owner, Is.EqualTo(EnemyLaunchOwner.Player));
            };

            var shot = Shot(new float3(0, .94f, .9f), math.forward(), SporellaShotKind.ImpactShot);
            Assert.That(HealthOf(first), Is.EqualTo(30f));
            Assert.That(em.GetComponentData<EnemyLaunchState>(first).Phase, Is.EqualTo(EnemyLaunchPhase.Active));

            Tick<SporellaProjectileSystem>(.1f);
            Assert.That(playerHits, Is.Zero);
            Tick<SporellaProjectileSystem>(1f);
            Assert.That(HealthOf(first), Is.EqualTo(20f));
            Assert.That(HealthOf(second), Is.EqualTo(30f));
            Assert.That(em.GetComponentData<EnemyDamageState>(first).LastDamageOwner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(em.GetComponentData<EnemyLaunchState>(first).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Assert.That(HealthOf(boss), Is.EqualTo(30f));
            Assert.That(HealthOf(objective), Is.EqualTo(30f));
            Assert.That(HealthOf(behindCover), Is.EqualTo(30f));
            Assert.That(em.Exists(shot), Is.False);
            Assert.That(contacts.Count, Is.EqualTo(1), "SPORELLA-003: one splash at the first eligible hit.");
            Assert.That(contacts[0].z, Is.EqualTo(7.55f).Within(.03f));
        }

        [Test]
        public void Ach001_Sporella002_ThreeLethalSeedsFromOneSweep()
        {
            var owner = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            var emitter = em.CreateEntity();
            for (int i = 0; i < 3; i++)
            {
                var origin = new float3(i * 3, .94f, 0);
                var target = Body(origin + 3 * math.forward(), true);
                em.SetComponentData(target, new Health { Current = 5, Max = 5 });
                var shot = Shot(origin, math.forward(), SporellaShotKind.ImpactShot);
                var seed = em.GetComponentData<SporellaProjectile>(shot);
                seed.Emitter = emitter;
                seed.PunchSequence = 77;
                em.SetComponentData(shot, seed);
            }
            RebuildPhysics();
            Tick<SporellaProjectileSystem>(1f);
            var awards = new List<CampaignAchievement>();
            var attempt = new CampaignAchievements(awards.Add);
            attempt.Begin("cp-043", null);
            foreach (var signal in em.GetBuffer<AchievementSignal>(em.GetComponentData<AchievementInbox>(owner).Score))
                attempt.Observe(signal);
            CollectionAssert.AreEqual(new[] { CampaignAchievement.FriendlyFire }, awards);
        }

        [Test]
        public void Enemy013_LethalSporellaSeedDetonatesAndCarriesThePunchIntoTheNextGroup()
        {
            var origin = new float3(0, .94f, 0);
            var first = Body(origin + new float3(0, 0, 3), true);
            var second = Body(origin + new float3(3, 0, 3), true);
            var survivor = Body(origin + new float3(6, 0, 3), true);
            foreach (var exploder in new[] { first, second })
            {
                em.SetComponentData(exploder, new Health { Current = 5, Max = 5 });
                em.AddComponentData(exploder, new ExplosiveEnemySettings { Radius = 4, Damage = 10 });
                em.AddComponent<ExplosiveEnemyState>(exploder);
                em.AddComponent<ExplosiveDetonationRequest>(exploder);
                em.SetComponentEnabled<ExplosiveDetonationRequest>(exploder, false);
                em.AddComponent<ExternalImpulse>(exploder);
            }
            em.AddComponent<ExternalImpulse>(survivor);
            RebuildPhysics();
            var shot = Shot(origin, math.forward(), SporellaShotKind.ImpactShot);
            var seed = em.GetComponentData<SporellaProjectile>(shot);
            seed.PunchSequence = 42;
            seed.ChainDepth = 2;
            em.SetComponentData(shot, seed);

            var group = world.GetOrCreateSystemManaged<CrowdPunch.Systems.Groups.GamePostPhysicsGroup>();
            group.AddSystemToUpdateList(world.GetOrCreateSystemManaged<EnemyAttackDetonationSystem>());
            group.AddSystemToUpdateList(world.GetOrCreateSystem<SporellaProjectileSystem>());
            group.AddSystemToUpdateList(world.GetOrCreateSystemManaged<ExplosionResolutionSystem>());
            group.SortSystems();
            world.SetTime(new TimeData(1, 1));
            group.Update();

            Assert.That(em.Exists(shot), Is.False);
            Assert.That(HealthOf(first), Is.Zero);
            Assert.That(em.GetComponentData<ExplosiveEnemyState>(first).HasExploded, Is.EqualTo(1));
            Assert.That(em.GetComponentData<ExplosiveEnemyState>(second).HasExploded, Is.EqualTo(1));
            var launch = em.GetComponentData<EnemyLaunchState>(survivor);
            Assert.That(launch.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
            Assert.That(launch.OriginatingPunchSequence, Is.EqualTo(42));
            Assert.That(launch.FeedbackChainDepth, Is.EqualTo(4));
            Assert.That(em.GetComponentData<DamageRequest>(survivor).Amount, Is.EqualTo(10));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void Sporella003_ImpactShotStopsAtArmoredEnemy(int stages)
        {
            var origin = new float3(0, .94f, 0);
            var armored = Body(origin + math.forward() * 2f, true);
            em.AddComponentData(armored, new EnemyArmor { Stages = (byte)stages });
            var behindArmor = Body(origin + math.forward() * 4f, true);
            RebuildPhysics();
            var splashes = new List<Vector3>();
            bridge.ProjectileBurstReceived += (_, point, _, _, _) => splashes.Add(point);

            var shot = Shot(origin, math.forward(), SporellaShotKind.ImpactShot);
            Tick<SporellaProjectileSystem>(1f);

            Assert.That(em.Exists(shot), Is.False);
            Assert.That(HealthOf(armored), Is.EqualTo(stages > 0 ? 30f : 20f));
            Assert.That(em.GetComponentData<EnemyArmor>(armored).Stages, Is.EqualTo(stages));
            Assert.That(HealthOf(behindArmor), Is.EqualTo(30f));
            Assert.That(splashes.Count, Is.EqualTo(1));
            Assert.That(splashes[0].z, Is.EqualTo(1.55f).Within(.03f));
        }

        [TestCase(SporellaShotKind.EnemyShot)]
        [TestCase(SporellaShotKind.ImpactShot)]
        public void CoverConsumesShotWithOneSplashOnItsSurface(SporellaShotKind kind)
        {
            var origin = new float3(0, .94f, 0);
            Body(origin + math.forward() * 2f);
            var enemy = Body(origin + math.forward() * 4f, true);
            RebuildPhysics();
            int splashes = 0;
            bridge.ProjectileBurstReceived += (visual, point, normal, _, owner) =>
            {
                splashes++;
                Assert.That(point.z, Is.EqualTo(1.55f).Within(.03f));
                Assert.That(normal.z, Is.LessThan(-.9f));
                bool hostile = kind == SporellaShotKind.EnemyShot;
                Assert.That(visual, Is.EqualTo(hostile ? ProjectileVisualKind.SporellaEnemy : ProjectileVisualKind.SporellaPlayer));
                Assert.That(owner, Is.EqualTo(hostile ? EnemyLaunchOwner.Enemy : EnemyLaunchOwner.Player));
            };

            var shot = Shot(origin, math.forward(), kind);
            Tick<SporellaProjectileSystem>(1f);

            Assert.That(em.Exists(shot), Is.False);
            Assert.That(splashes, Is.EqualTo(1));
            Assert.That(HealthOf(enemy), Is.EqualTo(30f));
            Assert.That(playerHits, Is.Zero);
        }

        [TestCase(SporellaShotKind.EnemyShot, false)]
        [TestCase(SporellaShotKind.ImpactShot, false)]
        [TestCase(SporellaShotKind.ImpactShot, true)]
        public void Combat019_SporellaShotsRespectPlayerAndEnemyEligibility(SporellaShotKind kind, bool damagePlayer)
        {
            var origin = new float3(0, .94f, 0);
            float3 direction = math.forward();
            var first = Body(origin + direction * 2f, true);
            var second = Body(origin + direction * 5f, true);
            MovePlayer(origin + direction * 8f, damagePlayer);
            RebuildPhysics();
            var splashes = new List<Vector3>();
            bridge.ProjectileBurstReceived += (_, point, _, _, _) => splashes.Add(point);
            Shot(origin, math.forward(), kind);
            Tick<SporellaProjectileSystem>(1f);

            bool impact = kind == SporellaShotKind.ImpactShot;
            Assert.That(HealthOf(first), Is.EqualTo(impact ? 20f : 30f));
            Assert.That(HealthOf(second), Is.EqualTo(30f));
            Assert.That(playerHits, Is.EqualTo(impact ? 0 : 1));
            Assert.That(CountShots(), Is.Zero);
            Assert.That(splashes.Count, Is.EqualTo(1));
            Assert.That(splashes[0].z, Is.EqualTo(impact ? 1.55f : 7.5f).Within(.03f));

            if (!impact) return;
            Shot(origin, math.forward(), kind);
            MovePlayer(origin + direction * 1f, damagePlayer);
            Tick<SporellaProjectileSystem>(1f);
            Assert.That(playerHits, Is.EqualTo(damagePlayer ? 1 : 0));
            Assert.That(HealthOf(first), Is.EqualTo(damagePlayer ? 20f : 10f),
                "A harmless shot crosses the player and still hits the first enemy.");
        }

        [TestCase(SporellaShotKind.EnemyShot)]
        [TestCase(SporellaShotKind.ImpactShot)]
        public void Sporella003_PunchLeavesIncomingShotInFlight(SporellaShotKind kind)
        {
            MovePlayer(new float3(0, .94f, 0), damagePlayer: true);
            var shot = Shot(new float3(0, .94f, 1.4f), -math.forward(), kind);
            var before = em.GetComponentData<SporellaProjectile>(shot);
            Punch();
            var request = em.GetComponentData<PunchRequest>(player);
            Assert.That(request.IsResolved, Is.True);
            Assert.That(request.HitEnemy, Is.False);
            Assert.That(request.RedirectedProjectile, Is.False);
            Assert.That(em.GetComponentData<SporellaProjectile>(shot), Is.EqualTo(before));

            Tick<SporellaProjectileSystem>(.1f);
            Assert.That(playerHits, Is.EqualTo(1));
            Assert.That(em.Exists(shot), Is.False);
        }

        [TestCase(SporellaImpactBurstMode.Disabled, SporellaImpactDirection.AnyPlayerLaunch, false, false)]
        [TestCase(SporellaImpactBurstMode.LegacyLaunchTrigger, SporellaImpactDirection.AnyPlayerLaunch, true, true)]
        [TestCase(SporellaImpactBurstMode.Enabled, SporellaImpactDirection.IncomingOnly, true, false)]
        public void BurstAndDirectionSettingsAreIndependent(SporellaImpactBurstMode mode,
            SporellaImpactDirection direction, bool canFireOnPropagation, bool canFireOnPunch)
        {
            var settings = SporellaSettings.Default;
            settings.ImpactBurstMode = mode;
            settings.ImpactDirection = direction;

            var shooter = Shooter(settings);
            Launch(shooter, EnemyLaunchCause.PlayerPunch, 1);
            Tick<SporellaImpactBurstSystem>(.02f);
            int afterPunch = canFireOnPunch ? 1 : 0;
            Assert.That(CountShots(), Is.EqualTo(afterPunch));

            Launch(shooter, EnemyLaunchCause.EnemyCollision, 2);
            Tick<SporellaImpactBurstSystem>(.02f);
            Assert.That(CountShots(), Is.EqualTo(afterPunch + (canFireOnPropagation ? 1 : 0)));
        }

        [TestCase(false, 3, 2, 15f, 2f, .18f)]
        [TestCase(true, 3, 2, 15f, 1f, .18f)]
        [TestCase(true, 2, 4, 30f, 2f, .09f)]
        [TestCase(true, 2, 2, 0f, .5f, .36f)]
        [TestCase(true, 1, 1, 30f, 1f, .18f)]
        [TestCase(true, 3, 2, 15f, 0f, .18f)]
        public void Sporella002_CounterattackKeepsNormalShotCountAndPlantedBurstTurnsOnce(
            bool fireInPlace, int shotsPerPass, int passes, float halfAngle, float sweepSpeed, float expectedInterval)
        {
            var settings = SporellaSettings.Default;
            settings.FireInPlaceOnHit = fireInPlace;
            settings.InPlaceSweepHalfAngle = halfAngle;
            settings.InPlaceSweepSpeedMultiplier = sweepSpeed;
            settings.ShotsPerPass = shotsPerPass;
            settings.SweepPasses = passes;
            int shotCount = shotsPerPass * passes;
            var shooter = Shooter(settings);
            float3 position = new float3(0f, .94f, 1.5f);
            Move(shooter, position);
            MovePlayer(position + math.forward() * 10f);
            RebuildPhysics();
            Tick<SporellaAttackSystem>(.02f);
            Tick<SporellaAttackSystem>(settings.Windup);
            using var query = em.CreateEntityQuery(typeof(SporellaProjectile));
            var normalDirections = new List<float3>();
            var normalOrigins = new List<float3>();
            var seen = new HashSet<Entity>();
            for (int i = 0; i < shotCount; i++)
            {
                if (i > 0) Tick<SporellaAttackSystem>(settings.ShotInterval);
                using var shots = query.ToEntityArray(Allocator.Temp);
                foreach (var shot in shots)
                {
                    if (!seen.Add(shot)) continue;
                    var projectile = em.GetComponentData<SporellaProjectile>(shot);
                    Assert.That(projectile.Speed, Is.EqualTo(settings.ForwardSpeed));
                    normalDirections.Add(projectile.Direction);
                    normalOrigins.Add(PositionOf(shot));
                }
                Assert.That(normalDirections.Count, Is.EqualTo(i + 1));
            }
            em.DestroyEntity(query);
            seen.Clear();

            if (fireInPlace)
            {
                em.SetComponentData(shooter, new Health { Current = 5f, Max = 5f });
                em.SetComponentData(shooter, new PhysicsVelocity { Linear = math.right() * 8f });
            }
            Punch();
            if (fireInPlace)
            {
                Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
                Assert.That(em.IsComponentEnabled<ExternalImpulse>(shooter), Is.False);
                Assert.That(em.GetComponentData<PhysicsVelocity>(shooter).Linear, Is.EqualTo(float3.zero));
                EnemyDamageResolution.ApplyPending(em, shooter, now);
                Assert.That(HealthOf(shooter), Is.Zero);
                Assert.That(em.IsComponentEnabled<DeathRequest>(shooter), Is.False);
                Tick<SporellaAttackSystem>(.02f);
                Assert.That(em.GetComponentData<RangedAttackState>(shooter).Phase, Is.EqualTo(RangedAttackPhase.FiringInPlace));
            }
            else
            {
                Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
                em.SetComponentData(shooter, new PhysicsVelocity { Linear = math.forward() * 8f });
            }

            Tick<SporellaImpactBurstSystem>(.02f);
            for (int i = 0; i < shotCount; i++)
            {
                if (i > 0)
                {
                    Tick<SporellaImpactBurstSystem>(expectedInterval - .01f);
                    Assert.That(CountShots(), Is.EqualTo(i));
                    if (fireInPlace && i == 1 && halfAngle > 0f)
                    {
                        Tick<EnemyFacingSystem>(0f);
                        var forward = math.forward(em.GetComponentData<LocalTransform>(shooter).Rotation);
                        float angle = math.degrees(math.atan2(forward.x, forward.z));
                        Assert.That(angle, Is.GreaterThan(-halfAngle));
                        Assert.That(angle, Is.LessThan(-halfAngle + 2f * halfAngle / (shotCount - 1)));
                    }
                    Tick<SporellaImpactBurstSystem>(.01f);
                }
                using var shots = query.ToEntityArray(Allocator.Temp);
                Assert.That(shots.Length, Is.EqualTo(i + 1));
                foreach (var entity in shots)
                {
                    if (!seen.Add(entity)) continue;
                    var shot = em.GetComponentData<SporellaProjectile>(entity);
                    Assert.That(shot.Kind, Is.EqualTo(SporellaShotKind.ImpactShot));
                    Assert.That(shot.PunchSequence, Is.EqualTo(7u));
                    Assert.That(shot.PlayerLayers, Is.Zero, "COMBAT-019 protects the player for the entire direct punch burst.");
                    Assert.That(shot.Speed, Is.EqualTo(settings.ForwardSpeed));
                    float angle = shotCount == 1 ? 0f : math.lerp(-halfAngle, halfAngle, (float)i / (shotCount - 1));
                    var expectedDirection = fireInPlace
                        ? math.mul(quaternion.RotateY(math.radians(angle)), math.forward()) : normalDirections[i];
                    float3 expectedOrigin = fireInPlace ? position + expectedDirection * 1.24f : normalOrigins[i];
                    Assert.That(math.distance(shot.Direction, expectedDirection), Is.LessThan(.0001f));
                    Assert.That(math.distance(PositionOf(entity), expectedOrigin), Is.LessThan(.0001f));
                    if (fireInPlace)
                    {
                        Tick<EnemyFacingSystem>(0f);
                        var forward = math.forward(em.GetComponentData<LocalTransform>(shooter).Rotation);
                        Assert.That(math.distance(forward, shot.Direction), Is.LessThan(.0001f));
                    }
                }
                if (!fireInPlace) Move(shooter, position + math.right() * i);
            }

            if (fireInPlace)
            {
                Assert.That(PositionOf(shooter), Is.EqualTo(position));
                Assert.That(em.IsComponentEnabled<DeathRequest>(shooter), Is.False);
                Tick<SporellaImpactBurstSystem>(.02f);
                Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase, Is.EqualTo(EnemyLaunchPhase.Defeated));
            }
            else
            {
                Launch(shooter, EnemyLaunchCause.EnemyCollision, 7);
                Tick<SporellaImpactBurstSystem>(.2f);
                Assert.That(CountShots(), Is.EqualTo(shotCount));
            }
        }

        [TestCase(false, false, EnemyLaunchOwner.Player, SporellaImpactBurstMode.Enabled)]
        [TestCase(true, false, EnemyLaunchOwner.Player, SporellaImpactBurstMode.Enabled)]
        [TestCase(true, true, EnemyLaunchOwner.Player, SporellaImpactBurstMode.Enabled)]
        [TestCase(true, true, EnemyLaunchOwner.Enemy, SporellaImpactBurstMode.Enabled)]
        [TestCase(true, true, EnemyLaunchOwner.Player, SporellaImpactBurstMode.Disabled)]
        public void Sporella002_BodyHitUsesIncomingDirectionAndPlantedSporellaReboundsSafely(
            bool fireInPlace, bool headOn, EnemyLaunchOwner owner, SporellaImpactBurstMode mode)
        {
            var settings = SporellaSettings.Default;
            settings.FireInPlaceOnHit = fireInPlace;
            settings.ImpactDirection = SporellaImpactDirection.IncomingOnly;
            settings.ImpactBurstMode = mode;
            Assert.That(settings.FiresInPlace(EnemyLaunchCause.PlayerPunch), Is.False);
            var shooter = Shooter(settings);
            Move(shooter, new float3(0f, .94f, 1.04f));
            var hitter = Body(new float3(0f, .94f, 0f), true);
            em.AddComponent<PhysicsVelocity>(hitter);
            em.AddComponent<EnemyImpactFeedback>(hitter);
            MovePlayer(headOn ? new float3(0f, .94f, -10f) : new float3(10f, .94f, 0f));
            float3 incoming = headOn ? new float3(0f, 0f, 10f) : new float3(4f, 0f, 10f);
            var material = Unity.Physics.Material.Default;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            using var shape = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f },
                CollisionFilter.Default, material);
            foreach (var body in new[] { shooter, hitter })
            {
                em.AddComponent<LocalToWorld>(body);
                em.AddComponent<Simulate>(body);
                em.AddSharedComponent(body, new PhysicsWorldIndex());
                em.AddComponentData(body, new PhysicsCollider { Value = shape });
                em.AddComponentData(body, PhysicsMass.CreateDynamic(shape.Value.MassProperties, 1f));
            }
            em.DestroyEntity(physicsEntity);
            Launch(hitter, EnemyLaunchCause.PlayerPunch, 13, owner);
            em.SetComponentData(hitter, new PhysicsVelocity { Linear = incoming });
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
            var collisions = world.GetOrCreateSystem<EnemyLaunchCollisionSystem>();
            for (int i = 0; i < 8; i++)
            {
                world.SetTime(new TimeData(now += .02, .02f));
                world.GetOrCreateSystem<ImpactVelocityCaptureSystem>().Update(world.Unmanaged);
                simulation.Update();
                collisions.Update(world.Unmanaged);
                em.CompleteAllTrackedJobs();
                if (em.GetComponentData<SporellaImpactBurst>(shooter).InPlace
                    || em.GetComponentData<EnemyLaunchState>(shooter).Phase == EnemyLaunchPhase.Launched
                    || em.GetComponentData<PhysicsVelocity>(hitter).Linear.z < -.1f) break;
            }
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase,
                Is.EqualTo(fireInPlace ? EnemyLaunchPhase.Active : EnemyLaunchPhase.Launched));
            if (fireInPlace)
            {
                Assert.That(PositionOf(shooter).z, Is.EqualTo(1.04f).Within(.0001f));
                Assert.That(math.lengthsq(em.GetComponentData<PhysicsVelocity>(shooter).Linear.xz), Is.Zero);
                var reflected = em.GetComponentData<PhysicsVelocity>(hitter).Linear;
                Assert.That(math.length(reflected.xz), Is.EqualTo(math.length(incoming.xz)).Within(.05f));
                Assert.That(reflected.z, Is.LessThan(0f));
                if (headOn) Assert.That(math.abs(reflected.x), Is.GreaterThan(8f));
            }
            Tick<SporellaImpactBurstSystem>(.02f);
            using var shots = em.CreateEntityQuery(typeof(SporellaProjectile));
            if (owner != EnemyLaunchOwner.Player || mode == SporellaImpactBurstMode.Disabled)
            {
                Assert.That(shots.IsEmpty, Is.True);
                return;
            }
            var shot = shots.GetSingleton<SporellaProjectile>();
            Assert.That(shot.Kind, Is.EqualTo(SporellaShotKind.ImpactShot));
            Assert.That(shot.PunchSequence, Is.EqualTo(13u));
            Assert.That(shot.PlayerLayers, Is.EqualTo(1u));
            var sweep = em.GetComponentData<SporellaImpactBurst>(shooter).Sweep;
            Assert.That(math.distance(sweep.Forward, math.normalize(incoming)), Is.LessThan(.0001f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LaunchEndingOnTheShotTickCancelsUnfiredShots(bool lethalLaunch)
        {
            var shooter = Shooter();
            if (lethalLaunch) em.SetComponentData(shooter, new Health { Current = 0, Max = 30 });
            em.CreateSingleton(new EnemyLaunchSettings { UsefulMomentumSpeed = 1f, RecoveryDuration = .5f });
            var postPhysics = world.GetOrCreateSystemManaged<GamePostPhysicsGroup>();
            postPhysics.AddSystemToUpdateList(world.GetOrCreateSystem<SporellaImpactBurstSystem>());
            postPhysics.AddSystemToUpdateList(world.GetOrCreateSystem<EnemyRecoverySystem>());
            postPhysics.AddSystemToUpdateList(world.GetOrCreateSystem<EnemyLaunchCollisionSystem>());
            postPhysics.SortSystems();

            Launch(shooter, EnemyLaunchCause.PlayerPunch, 12);
            em.SetComponentData(shooter, new PhysicsVelocity { Linear = math.forward() * 8 });
            world.SetTime(new TimeData(.02d, .02f));
            postPhysics.Update();
            Assert.That(CountShots(), Is.EqualTo(1));

            em.SetComponentData(shooter, default(PhysicsVelocity));
            world.SetTime(new TimeData(.20d, .18f));
            postPhysics.Update();
            Assert.That(em.GetComponentData<EnemyLaunchState>(shooter).Phase,
                Is.EqualTo(lethalLaunch ? EnemyLaunchPhase.Defeated : EnemyLaunchPhase.Recovering));
            Assert.That(CountShots(), Is.EqualTo(1));
            world.SetTime(new TimeData(1.2d, 1f));
            postPhysics.Update();
            Assert.That(CountShots(), Is.EqualTo(1));
        }

        [Test]
        public void PropagatedLaunchWithoutPunchSequenceDeduplicatesBySourceLifetime()
        {
            var shooter = Shooter();
            var origin = new LaunchChainOrigin { Source = Body(float3.zero, true), Lifetime = 1, Sequence = 1 };
            Launch(shooter, EnemyLaunchCause.EnemyCollision, 0, fallback: origin);
            Tick<SporellaImpactBurstSystem>(.02f);
            Assert.That(CountShots(), Is.EqualTo(1));

            Launch(shooter, EnemyLaunchCause.EnemyCollision, 0, fallback: origin);
            Tick<SporellaImpactBurstSystem>(.18f);
            Assert.That(CountShots(), Is.EqualTo(1));

            origin.Lifetime++;
            Launch(shooter, EnemyLaunchCause.EnemyCollision, 0, fallback: origin);
            Tick<SporellaImpactBurstSystem>(.02f);
            Assert.That(CountShots(), Is.EqualTo(2));
        }

        [Test]
        public void Loop006_FinalProjectileDefeatReportsCompletionWhileDieIsPending()
        {
            var sporella = Shooter();
            Move(sporella, new float3(0, .94f, 4f));
            em.SetComponentData(sporella, new Health { Current = 5f, Max = 5f });
            const float dieDuration = 5f / 3f;
            em.AddComponentData(sporella, new EnemyLandingAnimation { Duration = dieDuration, OrdinaryDefeatDuration = dieDuration });
            RebuildPhysics();

            Shot(new float3(0, .94f, 1f), math.forward(), SporellaShotKind.ImpactShot);
            Tick<SporellaProjectileSystem>(.3f);
            var launch = em.GetComponentData<EnemyLaunchState>(sporella);
            Assert.That(launch.Phase, Is.EqualTo(EnemyLaunchPhase.Defeated));
            Assert.That(launch.LaunchSequence, Is.Zero);
            Assert.That(em.GetComponentData<EnemyDamageState>(sporella).PlayDefeatAnimation, Is.EqualTo(1));
            Tick<DefeatedEnemyLifecycleSystem>(.02f);
            Assert.That(em.GetComponentData<RespawnRequest>(sporella).PoolNotBefore, Is.EqualTo(now + dieDuration).Within(.0001d));

            var sequence = em.CreateEntity(typeof(EnemyWaveSequence), typeof(EnemyWaveEncounterComplete));
            em.SetComponentEnabled<EnemyWaveEncounterComplete>(sequence, true);
            var completion = world.GetOrCreateSystemManaged<GauntletCompletionSystem>();
            uint reported = GauntletCompletionRegistry.Sequence;
            world.GetOrCreateSystemManaged<WaveClearOutcomeSystem>().Update();
            completion.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(reported + 1));

            world.SetTime(new TimeData(now + dieDuration + .02d, .02f));
            completion.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(reported + 1));
        }

        private Entity Shooter(SporellaSettings? settings = null)
        {
            var entity = Body(float3.zero, true);
            em.AddComponentData(entity, settings ?? SporellaSettings.Default);
            em.AddComponentData(entity, RangedSettings());
            em.AddComponentData(entity, new RangedAttackState { Phase = RangedAttackPhase.Ready });
            em.AddComponent<SporellaNormalBurst>(entity);
            em.AddComponent<SporellaImpactBurst>(entity);
            em.AddBuffer<SporellaImpactHistory>(entity);
            em.AddComponent<PhysicsVelocity>(entity);
            em.AddComponent<ExternalImpulse>(entity);
            em.SetComponentEnabled<ExternalImpulse>(entity, false);
            return entity;
        }

        private void Launch(Entity entity, EnemyLaunchCause cause, uint punchSequence,
            EnemyLaunchOwner owner = EnemyLaunchOwner.Player, LaunchChainOrigin fallback = default)
        {
            var launch = em.GetComponentData<EnemyLaunchState>(entity);
            EnemyLaunchTransition.Begin(ref launch, cause, 5f, owner, punchSequence);
            launch.FallbackChain = fallback;
            em.SetComponentData(entity, launch);
        }

        private Entity Body(float3 position, bool enemy = false)
        {
            var entity = em.CreateEntity(typeof(LocalTransform));
            Move(entity, position);
            if (enemy)
            {
                em.AddComponent<Enemy>(entity);
                em.AddComponent<EnemyTier>(entity);
                em.AddComponent<EnemyLaunchState>(entity);
                em.AddComponent<EnemyDamageState>(entity);
                em.AddComponent<EnemyHealthBarVisibility>(entity);
                em.SetComponentEnabled<EnemyHealthBarVisibility>(entity, false);
                em.AddComponentData(entity, new Health { Current = 30, Max = 30 });
                em.AddComponent<RespawnRequest>(entity);
                em.SetComponentEnabled<RespawnRequest>(entity, false);
                em.AddComponent<DeathRequest>(entity);
                em.SetComponentEnabled<DeathRequest>(entity, false);
                em.AddComponent<DamageRequest>(entity);
                em.SetComponentEnabled<DamageRequest>(entity, false);
            }
            bodies.Add(entity);
            return entity;
        }

        private Entity Shot(float3 origin, float3 direction, SporellaShotKind kind)
        {
            var shot = SporellaShotEmission.Create(arena, Entity.Null, 0, kind, SporellaSettings.Default, RangedSettings());
            shot.Direction = direction;
            var entity = em.CreateEntity(typeof(LocalTransform));
            Move(entity, origin);
            em.AddComponentData(entity, shot);
            em.AddBuffer<BodyProjectileHit>(entity);
            return entity;
        }

        private static RangedEnemySettings RangedSettings() => new RangedEnemySettings
        {
            ProjectileRadius = .38f, EngagementRange = 25, Cooldown = 2, ProjectileDamage = 10,
            PlayerInvincibilitySeconds = .5f, ProjectilePlayerLayers = 1
        };

        private void RebuildPhysics()
        {
            if (physics.Bodies.IsCreated) physics.Dispose();
            physics = new PhysicsWorld(bodies.Count, 0, 0);
            var rigid = physics.Bodies;
            for (int i = 0; i < bodies.Count; i++)
            {
                var pose = em.GetComponentData<LocalTransform>(bodies[i]);
                rigid[i] = new RigidBody { Entity = bodies[i], Collider = collider,
                    WorldFromBody = new RigidTransform(pose.Rotation, pose.Position), Scale = 1f };
            }
            physics.CollisionWorld.BuildBroadphase(ref physics, .02f, float3.zero, true);
            em.SetComponentData(physicsEntity, new PhysicsWorldSingleton { PhysicsWorld = physics });
        }

        private void Move(Entity entity, float3 position) => em.SetComponentData(entity, LocalTransform.FromPosition(position));
        private void MovePlayer(float3 position, bool damagePlayer = false) => em.SetComponentData(player,
            new PlayerSnapshot { Position = position, IsAvailable = true, Radius = .5f, CollisionLayer = 1,
                PlayerOwnedAttacksDamagePlayer = damagePlayer });
        private float3 PositionOf(Entity entity) => em.GetComponentData<LocalTransform>(entity).Position;
        private float HealthOf(Entity entity) => em.GetComponentData<Health>(entity).Current;
        private int CountShots()
        {
            using var query = em.CreateEntityQuery(typeof(SporellaProjectile));
            return query.CalculateEntityCount();
        }

        private void Punch()
        {
            em.SetComponentData(player, new PunchRequest
            {
                Origin = new float3(0, .94f, 0), Direction = math.forward(), Range = 3f, Radius = 1f,
                Strength = 12f, Damage = 5f, Sequence = 7
            });
            em.SetComponentEnabled<PunchRequest>(player, true);
            Tick<PunchDetectionSystem>(.02f);
        }

        private void Tick<T>(float dt) where T : unmanaged, ISystem
        {
            world.SetTime(new TimeData(now += dt, dt));
            world.GetOrCreateSystem<T>().Update(world.Unmanaged);
        }
    }
}
