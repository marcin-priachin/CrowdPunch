using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Systems.Combat;
using NUnit.Framework;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

namespace CrowdPunch.Tests
{
    public sealed class LoveHeartProjectileTests
    {
        private World world;
        private EntityManager em;
        private Entity arena, heart;
        private PhysicsWorld physics;
        private BlobAssetReference<Collider> rock;
        private static readonly float3 Start = new(0, 1, -6);
        private const float Step = .1f;

        [SetUp]
        public void SetUp()
        {
            world = new World("HEART-001 player shots");
            em = world.EntityManager;
            world.SetTime(new TimeData(Step, Step));
            arena = em.CreateEntity(typeof(ArenaGroundPlane), typeof(ArenaBounds));
            em.SetComponentData(arena, new ArenaBounds { Extents = new float3(40, 8, 40) });
            em.SetComponentData(em.CreateEntity(typeof(PlayerSnapshot)), new PlayerSnapshot
                { IsAvailable = true, Position = new float3(0, 0, -26) });
            heart = em.CreateEntity(typeof(LoveHeart), typeof(LoveHeartSweep));
            em.SetComponentData(heart, new LoveHeart
            {
                Phase = LoveHeartPhase.Flying, Remaining = 30, Position = new float3(0, 1.5f, 0),
                Radius = 1.35f, Heading = new float2(1, 0), CruiseSpeed = 4.5f, EscapeSpeed = 24f
            });
        }

        [TearDown]
        public void TearDown()
        {
            world.Dispose();
            if (physics.Bodies.IsCreated) physics.Dispose();
            if (rock.IsCreated) rock.Dispose();
        }

        private void BuildCollisionWorld(bool blocked)
        {
            physics = new PhysicsWorld(1, 0, 0);
            rock = SphereCollider.Create(new SphereGeometry { Radius = .65f });
            var bodies = physics.Bodies;
            bodies[0] = new RigidBody
            {
                Entity = em.CreateEntity(), Collider = rock, Scale = 1,
                WorldFromBody = new RigidTransform(quaternion.identity, new float3(blocked ? 0 : 10, 1, -3))
            };
            physics.CollisionWorld.BuildBroadphase(ref physics, Step, float3.zero, true);
            em.SetComponentData(em.CreateEntity(typeof(PhysicsWorldSingleton)), new PhysicsWorldSingleton { PhysicsWorld = physics });
        }

        private void Tick<T>() where T : unmanaged, ISystem =>
            world.GetOrCreateSystem<T>().Update(world.Unmanaged);

        private void Resolve(bool expected)
        {
            Tick<LoveHeartSystem>();
            var result = em.GetComponentData<LoveHeart>(heart);
            Assert.That(result.Phase, Is.EqualTo(expected ? LoveHeartPhase.Returning : LoveHeartPhase.Flying));
            Assert.That(result.ReturnProgress, Is.Zero);
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void Heart001_SpikesUseActualTravelBeforeDestruction(bool owned, bool blocked)
        {
            BuildCollisionWorld(blocked);
            var entity = em.CreateEntity(typeof(AlienSpikeProjectile), typeof(LocalTransform));
            em.SetComponentData(entity, LocalTransform.FromPosition(Start));
            em.SetComponentData(entity, new AlienSpikeProjectile
            {
                Velocity = math.forward() * 120, Remaining = Step, PlayerOwned = (byte)(owned ? 1 : 0),
                Tuning = new AlienSpikeShotTuning { Radius = .2f }
            });
            Tick<AlienSpikeProjectileSystem>();
            Assert.That(em.Exists(entity), Is.False);
            Resolve(owned && !blocked);
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void Heart001_SporellaRequiresClearPlayerShot(bool owned, bool blocked)
        {
            BuildCollisionWorld(blocked);
            var entity = em.CreateEntity(typeof(SporellaProjectile), typeof(LocalTransform), typeof(BodyProjectileHit));
            em.SetComponentData(entity, LocalTransform.FromPosition(Start));
            em.SetComponentData(entity, new SporellaProjectile
            {
                Direction = math.forward(), Speed = 120, Range = 24, Arena = arena, Radius = .2f,
                Kind = owned ? SporellaShotKind.ImpactShot : SporellaShotKind.EnemyShot
            });
            Tick<SporellaProjectileSystem>();
            Assert.That(em.Exists(entity), Is.EqualTo(!blocked));
            Resolve(owned && !blocked);
        }

        [TestCase(true, false)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void Heart001_MushroomBeamStopsAtCover(bool owned, bool blocked)
        {
            BuildCollisionWorld(blocked);
            var emitter = em.CreateEntity(typeof(EnemyLaunchState));
            em.SetComponentData(emitter, new EnemyLaunchState { Phase = EnemyLaunchPhase.Active });
            var beam = em.CreateEntity(typeof(MushroomBeam), typeof(BodyProjectileHit));
            em.SetComponentData(beam, new MushroomBeam
            {
                Origin = Start, Direction = math.forward(), Range = 12, Arena = arena, Radius = .2f,
                Owner = owned ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Enemy,
                ExpiresAt = 1, Emitter = emitter
            });
            Tick<MushroomBeamSystem>();
            Assert.That(em.GetComponentData<MushroomBeam>(beam).Length < 6, Is.EqualTo(blocked));
            Resolve(owned && !blocked);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Heart001_OnlyReturnedOrbCanClaimAfterBounce(bool owned)
        {
            var boss = em.CreateEntity(typeof(ChickenBoss), typeof(ChickenTuning), typeof(LocalTransform));
            em.SetComponentData(boss, LocalTransform.FromPosition(8, 1, 0));
            em.SetComponentData(boss, new ChickenBoss { Phase = ChickenPhase.Pause });
            em.SetComponentData(boss, new ChickenTuning
                { ArenaHalfSize = new float2(10), Lifetime = 4, BounceLimit = 3, ProjectileRadius = .25f });
            var entity = em.CreateEntity(typeof(ChickenProjectile), typeof(LocalTransform), typeof(ChickenProjectileHit));
            em.SetComponentData(entity, LocalTransform.FromPosition(Start));
            em.SetComponentData(entity, new ChickenProjectile
                { Boss = boss, Velocity = math.forward() * -160f, Redirected = (byte)(owned ? 1 : 0) });
            Tick<ChickenProjectileSystem>();
            Assert.That(em.GetComponentData<ChickenProjectile>(entity).Bounces, Is.EqualTo(1));
            Resolve(owned);
        }

        [Test]
        public void Heart001_ActiveSoundProfileHasDistinctEntranceAndRecovery()
        {
            var profile = UnityEngine.Resources.Load<GameplaySfxProfiles>("GameplaySfxProfiles").Default;
            Assert.That(profile.LoveHeartSpawn[0], Is.Not.Null);
            Assert.That(profile.HealthRestored[0], Is.Not.Null);
            Assert.That(profile.HealthRestored[0], Is.Not.EqualTo(profile.LoveHeartSpawn[0]));
        }
    }
}
