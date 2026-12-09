using CrowdPunch.Components;
using CrowdPunch.Systems.AI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Initialization;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Tests
{
    public sealed class TrailInteractionTests
    {
        private World world;
        private EntityManager em;
        private Entity target, source, record, section, player;
        [SetUp] public void Setup()
        {
            world = new World("TRAIL interaction contracts"); em = world.EntityManager;
            target = em.CreateEntity(typeof(Enemy), typeof(Health), typeof(EnemyLifetime), typeof(EnemyArchetype),
                typeof(EnemyTier), typeof(EnemyLaunchState), typeof(LocalTransform), typeof(NavigationAgent),
                typeof(EnemyDamageState), typeof(DamageRequest), typeof(DeathRequest), typeof(RespawnRequest),
                typeof(EnemyHealthBarVisibility), typeof(PhysicsVelocity), typeof(DesiredMovement), typeof(NavigationIntent));
            em.SetComponentData(target, new Health { Current = 100, Max = 100 });
            em.SetComponentData(target, new EnemyLifetime { Generation = 1 });
            em.SetComponentData(target, LocalTransform.Identity);
            em.SetComponentData(target, new NavigationAgent { Radius = .5f });
            em.SetComponentEnabled<RespawnRequest>(target, false); em.SetComponentEnabled<DamageRequest>(target, false);
            em.SetComponentEnabled<DeathRequest>(target, false);
            source = em.CreateEntity(); record = em.CreateEntity(typeof(TrailSource)); em.AddBuffer<TrailDamageTarget>(record);
            em.SetComponentData(record, new TrailSource { Enemy = source, Lifetime = 1, ExpiresAt = 10 });
            section = em.CreateEntity(typeof(TrailSection));
            em.SetComponentData(section, new TrailSection { Record = record, Source = source, SourceLifetime = 1,
                Start = new float3(-1, -20, 0), End = new float3(1, -20, 0), Width = 1, Damage = 4,
                DamagesEnemies = 1, TickInterval = .25f, PlayerProtection = 1, ExpiresAt = 10,
                Avoidance = TrailAvoidanceMode.DamagingTrails });
            player = em.CreateEntity(typeof(PlayerSnapshot));
        }
        [TearDown] public void TearDown() => world.Dispose();
        private void Step(double time)
        {
            world.SetTime(new TimeData(time, .02f));
            world.GetOrCreateSystem<TrailDamageSystem>().Update(world.Unmanaged); em.CompleteAllTrackedJobs();
        }
        private float Hp => em.GetComponentData<Health>(target).Current;

        [Test] public void Trail004_IntactArmorReceivesNoDamageOrConsumedClock()
        {
            em.AddComponentData(target, EnemyArmor.Fresh); Step(0); Assert.That(Hp, Is.EqualTo(100));
            Assert.That(em.GetBuffer<TrailDamageTarget>(record).Length, Is.Zero);
            em.SetComponentData(target, new EnemyArmor()); Step(.01); Assert.That(Hp, Is.EqualTo(96));
        }
        [Test] public void Trail004_EliteDamagesWithoutLaunchingOrChangingVelocity()
        {
            em.SetComponentData(target, new EnemyTier { Value = EnemyCombatTier.Elite });
            em.SetComponentData(target, new PhysicsVelocity { Linear = new float3(2, 3, 4) }); Step(0);
            Assert.That(Hp, Is.EqualTo(96));
            Assert.That(em.GetComponentData<EnemyLaunchState>(target).Phase, Is.EqualTo(EnemyLaunchPhase.Active));
            Assert.That(em.GetComponentData<PhysicsVelocity>(target).Linear, Is.EqualTo(new float3(2, 3, 4)));
        }
        [Test] public void Trail004_BossAndEnvironmentAreUnaffected()
        {
            em.AddComponent<BossPart>(target); Step(0); Assert.That(Hp, Is.EqualTo(100));
            em.RemoveComponent<BossPart>(target); em.RemoveComponent<Enemy>(target); Step(1); Assert.That(Hp, Is.EqualTo(100));
        }
        [TestCase(EnemyLaunchOwner.Player, 4, true)]
        [TestCase(EnemyLaunchOwner.Player, 5, false)]
        [TestCase(EnemyLaunchOwner.None, 4, false)]
        [TestCase(EnemyLaunchOwner.Boss, 4, false)]
        public void Trail004_OnlyLethalPlayerOwnedDamageRequestsExplosion(EnemyLaunchOwner owner, float health, bool detonates)
        {
            var trail = em.GetComponentData<TrailSection>(section);
            trail.Owner = owner;
            trail.OriginatingPunchSequence = owner == EnemyLaunchOwner.Player ? 42u : 0u;
            trail.ChainDepth = 2;
            em.SetComponentData(section, trail);
            em.AddComponent<ExplosiveEnemyState>(target); em.AddComponent<ExplosiveDetonationRequest>(target);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(target, false);
            em.SetComponentData(target, new Health { Current = health, Max = health }); Step(0);
            Assert.That(Hp, Is.EqualTo(health - 4));
            Assert.That(em.IsComponentEnabled<ExplosiveDetonationRequest>(target), Is.EqualTo(detonates));
            if (detonates)
            {
                var trigger = em.GetComponentData<ExplosiveDetonationRequest>(target).Trigger;
                Assert.That(trigger.Owner, Is.EqualTo(EnemyLaunchOwner.Player));
                Assert.That(trigger.PunchSequence, Is.EqualTo(42));
            }
        }

        [TestCase(EnemyLaunchOwner.Player, 41u)]
        [TestCase(EnemyLaunchOwner.Player, 0u)]
        [TestCase(EnemyLaunchOwner.Boss, 0u)]
        public void Trail006_ChainExplosionsCarryLaunchOwnershipIntoDamagingGroundTrail(EnemyLaunchOwner owner, uint punch)
        {
            em.DestroyEntity(section);
            em.SetComponentData(target, LocalTransform.FromPosition(new float3(2, 0, 0)));
            em.AddComponentData(source, new Enemy());
            em.AddComponentData(source, LocalTransform.Identity);
            em.AddComponentData(source, new EnemyLifetime { Generation = 1 });
            em.AddComponentData(source, new Health { Current = 100, Max = 100 });
            em.AddComponent<TrailEmitter>(source);
            em.AddComponent<EnemyLaunchState>(source);
            em.AddComponent<PhysicsVelocity>(source);
            em.AddComponent<ExternalImpulse>(source);
            em.AddComponent<DamageRequest>(source);
            em.SetComponentEnabled<ExternalImpulse>(source, false);
            em.SetComponentEnabled<DamageRequest>(source, false);
            var trail = TrailSettings.Default;
            trail.EnemyDamage = TrailEnemyDamageMode.LaunchedOnly;
            em.AddComponentData(source, trail);
            using var physics = new PhysicsWorld(0, 0, 0);
            em.AddComponentData(em.CreateEntity(), new PhysicsWorldSingleton { PhysicsWorld = physics });
            var emit = world.GetOrCreateSystem<TrailEmissionSystem>();
            world.SetTime(new TimeData(0, .02f));
            emit.Update(world.Unmanaged);

            var first = CreateExploder(-6);
            var second = CreateExploder(-3);
            em.SetComponentData(first, new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Launched, Owner = owner, OriginatingPunchSequence = punch,
                LaunchSequence = 5, FeedbackChainDepth = owner == EnemyLaunchOwner.Player ? 1 : 0
            });
            BossCollisionSystem.RequestExplosiveContact(em, first);
            world.GetOrCreateSystemManaged<ExplosionResolutionSystem>().Update();

            Assert.That(em.GetComponentData<ExplosiveEnemyState>(second).HasExploded, Is.EqualTo(1));
            var launch = em.GetComponentData<EnemyLaunchState>(source);
            Assert.That(launch.Owner, Is.EqualTo(owner));
            Assert.That(launch.OriginatingPunchSequence, Is.EqualTo(punch));
            Assert.That(launch.FeedbackChainDepth, Is.EqualTo(owner == EnemyLaunchOwner.Player ? 3 : 0));
            if (owner == EnemyLaunchOwner.Player && punch == 0)
            {
                Assert.That(launch.FallbackChain.Source, Is.EqualTo(first));
                Assert.That(launch.FallbackChain.Lifetime, Is.EqualTo(7));
                Assert.That(launch.FallbackChain.Sequence, Is.EqualTo(5));
            }

            em.SetComponentData(source, LocalTransform.FromPosition(new float3(2, 0, 0)));
            emit.Update(world.Unmanaged);
            using var sections = em.CreateEntityQuery(typeof(TrailSection));
            var emitted = sections.GetSingleton<TrailSection>();
            Assert.That(emitted.Owner, Is.EqualTo(owner));
            Assert.That(CombatOwnershipTint.PlayerTintWeight(emitted.Owner), Is.EqualTo(owner == EnemyLaunchOwner.Player ? 1f : 0f));
            Step(.01);
            Assert.That(Hp, Is.EqualTo(100f - trail.LaunchedDamage));
        }

        private Entity CreateExploder(float x)
        {
            var enemy = em.CreateEntity(typeof(Enemy), typeof(EnemyLaunchState), typeof(EnemyLifetime),
                typeof(ExplosiveEnemySettings), typeof(ExplosiveEnemyState), typeof(ExplosiveDetonationRequest),
                typeof(Health), typeof(EnemyDamageState), typeof(LocalTransform),
                typeof(DamageRequest), typeof(DeathRequest), typeof(ExternalImpulse));
            em.SetComponentData(enemy, LocalTransform.FromPosition(new float3(x, 0, 0)));
            em.SetComponentData(enemy, new EnemyLifetime { Generation = 7 });
            em.SetComponentData(enemy, new Health { Current = 100, Max = 100 });
            em.SetComponentData(enemy, new ExplosiveEnemySettings { Radius = 4, Damage = 20, NormalEnemyKnockbackForce = 10 });
            em.SetComponentEnabled<ExplosiveDetonationRequest>(enemy, false);
            em.SetComponentEnabled<DamageRequest>(enemy, false);
            em.SetComponentEnabled<DeathRequest>(enemy, false);
            em.SetComponentEnabled<ExternalImpulse>(enemy, false);
            return enemy;
        }
        [TestCase(false)]
        [TestCase(true)]
        public void Combat019_PlayerOwnedTrailOnlyTicksAgainstEligiblePlayer(bool damagePlayer)
        {
            var trail = em.GetComponentData<TrailSection>(section);
            trail.Owner = EnemyLaunchOwner.Player;
            trail.Launched = 1;
            em.SetComponentData(section, trail);
            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Radius = .5f, PlayerOwnedAttacksDamagePlayer = damagePlayer });
            Step(0);
            using var hits = em.CreateEntityQuery(typeof(TrailPlayerHit));
            Assert.That(hits.GetSingletonBuffer<TrailPlayerHit>().Length, Is.EqualTo(damagePlayer ? 1 : 0));
            Assert.That(Hp, Is.EqualTo(96));
        }
        [Test] public void Trail003_PlayerProtectionIsPerSourceAndIndependentOfEnemyTimer()
        {
            em.SetComponentData(player, new PlayerSnapshot { IsAvailable = true, Radius = .5f });
            Step(0); using var q = em.CreateEntityQuery(typeof(TrailPlayerHit));
            Assert.That(q.GetSingletonBuffer<TrailPlayerHit>().Length, Is.EqualTo(1));
            Step(.3); Assert.That(q.GetSingletonBuffer<TrailPlayerHit>().Length, Is.Zero); Assert.That(Hp, Is.EqualTo(92));
            Entity secondRecord = em.CreateEntity(typeof(TrailSource)); em.AddBuffer<TrailDamageTarget>(secondRecord);
            var second = em.GetComponentData<TrailSection>(section); second.Record = secondRecord;
            em.AddComponentData(em.CreateEntity(), second); Step(.31);
            Assert.That(q.GetSingletonBuffer<TrailPlayerHit>().Length, Is.EqualTo(1), "Different source stacks during first source protection");
            Step(1.01); Assert.That(q.GetSingletonBuffer<TrailPlayerHit>().Length, Is.EqualTo(1), "Only first source is ready again");
        }
        [Test] public void Trail003_PooledTargetLifetimeStartsNewContactClock()
        {
            Step(0); Assert.That(Hp, Is.EqualTo(96));
            em.SetComponentData(target, new EnemyLifetime { Generation = 2 }); Step(.01); Assert.That(Hp, Is.EqualTo(92));
        }
        [TestCase(EnemyLaunchPhase.Active, DasherPhase.Positioning, true)]
        [TestCase(EnemyLaunchPhase.Active, DasherPhase.Dashing, false)]
        [TestCase(EnemyLaunchPhase.Launched, DasherPhase.Positioning, false)]
        public void Trail005_AvoidanceRespectsCommittedDashAndLaunch(EnemyLaunchPhase phase, DasherPhase dash, bool avoids)
        {
            em.AddComponentData(target, new DasherState { Phase = dash });
            em.SetComponentData(target, new EnemyLaunchState { Phase = phase });
            world.GetOrCreateSystem<TrailAvoidanceSystem>().Update(world.Unmanaged); em.CompleteAllTrackedJobs();
            Assert.That(math.lengthsq(em.GetComponentData<NavigationIntent>(target).Separation) > 0, Is.EqualTo(avoids));
        }
        [Test] public void Trail002_SourceDeathDoesNotExpireButSceneOwnerLossDoes()
        {
            em.DestroyEntity(source);
            world.GetOrCreateSystem<TrailExpirySystem>().Update(world.Unmanaged); Assert.That(em.Exists(section), Is.True);
            var scene = em.CreateEntity(); var r = em.GetComponentData<TrailSource>(record); r.SceneOwner = scene; em.SetComponentData(record, r);
            em.DestroyEntity(scene); world.GetExistingSystem<TrailExpirySystem>().Update(world.Unmanaged);
            Assert.That(em.Exists(section), Is.False); Assert.That(em.Exists(record), Is.False);
        }

        [TestCase(EnemyWaveRuntimePhase.AwaitingActivation, 0, true)]
        [TestCase(EnemyWaveRuntimePhase.AwaitingActivation, 1, false)]
        [TestCase(EnemyWaveRuntimePhase.Spawning, 0, false)]
        [TestCase(EnemyWaveRuntimePhase.PreWaveDelay, 0, false)]
        [TestCase(EnemyWaveRuntimePhase.Complete, 0, true)]
        public void Trail007_ClearSectionsAndClocksOnlyAfterAllSpawnedEnemiesDefeated(EnemyWaveRuntimePhase phase, int remaining, bool clears)
        {
            Entity sequence = em.CreateEntity(typeof(EnemyWaveSequence));
            em.SetComponentData(sequence, new EnemyWaveSequence { RunGeneration = 1, Phase = phase, UndefeatedCount = remaining });
            var owner = em.GetComponentData<TrailSource>(record); owner.Sequence = sequence; owner.RunGeneration = 1;
            owner.ExpiresAt = 60; em.SetComponentData(record, owner);
            world.GetOrCreateSystem<TrailWaveCleanupSystem>().Update(world.Unmanaged);
            Assert.That(em.Exists(section), Is.EqualTo(!clears));
            Assert.That(em.Exists(record), Is.EqualTo(!clears), "Shared damage clocks must clear with their sections");
        }

        [Test] public void Trail007_UnexpiredTrailsCannotBlockClearedWaveAdvancement()
        {
            using var physics = new PhysicsWorld(0, 0, 0);
            em.AddComponentData(em.CreateEntity(), new PhysicsWorldSingleton { PhysicsWorld = physics });
            Entity sequence = em.CreateEntity(typeof(EnemyWaveSequence), typeof(EnemyWaveEncounterComplete));
            em.SetComponentData(sequence, new EnemyWaveSequence { RunGeneration = 1, Initialized = 1,
                Phase = EnemyWaveRuntimePhase.AwaitingActivation, UndefeatedCount = 0, DefeatedCount = 1 });
            var waves = em.AddBuffer<EnemyWaveDefinition>(sequence);
            waves.Add(new EnemyWaveDefinition { ActivationMode = 2, TotalEnemyCount = 1, WaitForPersistentHazards = 1 });
            waves.Add(new EnemyWaveDefinition { DelayBeforeWave = 3 });
            em.AddBuffer<EnemyWaveProfile>(sequence); em.AddBuffer<EnemyWaveEliteProfile>(sequence); em.AddBuffer<EnemyWaveSpawnRange>(sequence);
            var owner = em.GetComponentData<TrailSource>(record); owner.Sequence = sequence; owner.RunGeneration = 1;
            owner.ExpiresAt = 60; em.SetComponentData(record, owner);
            world.GetOrCreateSystem<EnemyWaveSpawnSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<EnemyWaveSequence>(sequence).CurrentWaveIndex, Is.EqualTo(1));
        }
    }
}
