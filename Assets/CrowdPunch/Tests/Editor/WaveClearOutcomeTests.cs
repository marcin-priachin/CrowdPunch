using System.Reflection;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Initialization;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class WaveClearOutcomeTests
    {
        private const float Step = 1f / 60f;
        private World world;
        private EntityManager em;
        private GamePostPhysicsGroup postPhysics;
        private GauntletCompletionSystem presentation;
        private WaveClearOutcomeSystem outcome;
        private Entity wave;
        private PlayerHealth health;
        private PlayerEcsBridge bridge;
        private PlayerEcsBridge previousBridge;
        private GameObject player;

        [SetUp]
        public void SetUp()
        {
            world = new World("Wave outcome test");
            em = world.EntityManager;
            postPhysics = world.GetOrCreateSystemManaged<GamePostPhysicsGroup>();
            outcome = world.GetOrCreateSystemManaged<WaveClearOutcomeSystem>();
            postPhysics.AddSystemToUpdateList(outcome);
            postPhysics.AddSystemToUpdateList(world.GetOrCreateSystemManaged<RangedProjectileSystem>());
            postPhysics.AddSystemToUpdateList(world.GetOrCreateSystem<ProtectedPointBreachSystem>());
            postPhysics.SortSystems();
            presentation = world.GetOrCreateSystemManaged<GauntletCompletionSystem>();

            em.CreateSingleton(new PlayerSnapshot { IsAvailable = true, Radius = .5f, CollisionLayer = 1 });
            wave = em.CreateEntity(typeof(EnemyWaveSequence), typeof(EnemyWaveEncounterComplete));
            em.SetComponentData(wave, new EnemyWaveSequence
            {
                Initialized = 1, RunGeneration = 1, SpawnedCount = 1, DefeatedCount = 1,
                Phase = EnemyWaveRuntimePhase.AwaitingActivation
            });
            em.SetComponentEnabled<EnemyWaveEncounterComplete>(wave, false);
            em.AddBuffer<EnemyWaveDefinition>(wave).Add(new EnemyWaveDefinition
            {
                TotalEnemyCount = 1, ActivationMode = (byte)EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated
            });

            player = new GameObject("Wave outcome player") { hideFlags = HideFlags.HideAndDontSave };
            bridge = player.AddComponent<PlayerEcsBridge>();
            health = player.AddComponent<PlayerHealth>();
            typeof(PlayerHealth).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(health, null);
            health.ResetHealth();
            health.ApplyDamage(90);
            PlayerBridgeRegistry.TryGetBridge(out previousBridge);
            PlayerBridgeRegistry.Register(bridge);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerBridgeRegistry.Unregister(bridge);
            if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
            Object.DestroyImmediate(player);
            world.Dispose();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Loop006_LateProjectileCannotReverseFinalClear(bool presentBetweenSteps)
        {
            Entity shot = SpawnShot(2 * Step);
            Entity score = em.CreateSingleton(new LevelClearScore { IsScored = true, Defeats = 1 });
            uint before = GauntletCompletionRegistry.Sequence;
            Tick(1);
            Assert.That(health.CurrentHealth, Is.EqualTo(10));
            Assert.That(em.Exists(shot), Is.True);
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before));
            if (presentBetweenSteps) presentation.Update();

            // Catch-up ticks can happen before the campaign controller enables level-clear protection.
            em.SetComponentData(score, new LevelClearScore { IsScored = true, Defeats = 2 });
            Tick(2);
            Assert.That(em.Exists(shot), Is.False);
            Assert.That(health.CurrentHealth, Is.EqualTo(10));
            presentation.Update();
            presentation.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before + 1));
            Assert.That(GauntletCompletionRegistry.Score.Points, Is.EqualTo(100));
        }

        [Test]
        public void Loop004_LethalContactOnClearStepStillFails()
        {
            SpawnShot(Step);
            uint before = GauntletCompletionRegistry.Sequence;
            Tick(1);
            presentation.Update();
            Assert.That(health.IsDefeated, Is.True);
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before));
        }

        [Test]
        public void Loop006_PersistentHazardWaveWaitsForSpawnerCompletion()
        {
            var waves = em.GetBuffer<EnemyWaveDefinition>(wave);
            var definition = waves[0];
            definition.WaitForPersistentHazards = 1;
            waves[0] = definition;
            em.AddBuffer<EnemyWaveProfile>(wave);
            em.AddBuffer<EnemyWaveEliteProfile>(wave);
            em.AddBuffer<EnemyWaveSpawnRange>(wave);
            em.CreateSingleton<PhysicsWorldSingleton>();
            var zone = em.CreateSingleton(new WizardZone { Sequence = wave, RunGeneration = 1, ExpiresAt = 2 * Step });
            var spawner = world.GetOrCreateSystem<EnemyWaveSpawnSystem>();
            uint before = GauntletCompletionRegistry.Sequence;

            world.SetTime(new TimeData(Step, Step));
            spawner.Update(world.Unmanaged);
            Tick(1);
            presentation.Update();
            Assert.That(em.IsComponentEnabled<EnemyWaveEncounterComplete>(wave), Is.False);
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before));
            Assert.That(health.IsInvincible, Is.False);

            world.SetTime(new TimeData(em.GetComponentData<WizardZone>(zone).ExpiresAt, Step));
            spawner.Update(world.Unmanaged);
            Tick(2);
            presentation.Update();
            Assert.That(em.IsComponentEnabled<EnemyWaveEncounterComplete>(wave), Is.True);
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before + 1));
        }

        [Test]
        public void Loop004_RestartDropsAnUnpresentedWinAndItsProtection()
        {
            uint before = GauntletCompletionRegistry.Sequence;
            Tick(1);
            Assert.That(health.IsInvincible, Is.True);
            GameRestartRegistry.RequestRestart();
            em.SetComponentData(wave, new EnemyWaveSequence { UndefeatedCount = 1 });
            presentation.Update();
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before));

            SpawnShot(Step);
            Tick(2);
            Assert.That(health.IsDefeated, Is.True);
            Assert.That(GauntletCompletionRegistry.Sequence, Is.EqualTo(before));
        }

        private void Tick(int tick)
        {
            world.SetTime(new TimeData(tick * (double)Step, Step));
            postPhysics.Update();
        }

        private Entity SpawnShot(float duration)
        {
            float3 start = new(-2, 0, 0);
            var shot = em.CreateEntity(typeof(RangedProjectile), typeof(LocalTransform));
            em.SetComponentData(shot, LocalTransform.FromPosition(start));
            em.SetComponentData(shot, new RangedProjectile
            {
                Start = start, Target = float3.zero, TravelDuration = duration,
                MinimumAltitude = -2, Lifetime = 6, Radius = .4f, Damage = 10, PlayerCollisionLayers = 1
            });
            return shot;
        }
    }
}
