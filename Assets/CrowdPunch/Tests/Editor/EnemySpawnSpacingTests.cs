using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Systems.Initialization;
using CrowdPunch.Systems.Movement;
using CrowdPunch.Utilities;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Tests
{
    public sealed class EnemySpawnSpacingTests
    {
        [Test]
        public void Info006_OverlappingWarningsReserveOnlyOnceWhenBothBecomeDue()
        {
            using var world = new World("Simultaneous warnings");
            var em = world.EntityManager;
            var a = Enemy(em, float3.zero, 3);
            var b = Enemy(em, float3.zero, 3);
            foreach (var enemy in new[] { a, b })
            {
                em.AddComponentData(enemy, new EnemySpawnWarning { SecondsRemaining = .15f });
                em.SetEnabled(enemy, false);
            }
            var system = world.GetOrCreateSystem<EnemySpawnWarningSystem>();
            Tick(world, system, 1);
            Assert.IsTrue(em.HasComponent<Disabled>(a) && em.HasComponent<Disabled>(b));
            Tick(world, system, 2);
            Assert.AreNotEqual(em.HasComponent<Disabled>(a), em.HasComponent<Disabled>(b));
            var active = em.HasComponent<Disabled>(a) ? b : a;
            em.AddComponent<RespawnRequest>(active);
            em.SetComponentEnabled<RespawnRequest>(active, false);
            Tick(world, system, 3);
            Assert.AreNotEqual(em.HasComponent<Disabled>(a), em.HasComponent<Disabled>(b));
            em.SetComponentEnabled<RespawnRequest>(active, true);
            Tick(world, system, 4);
            Assert.IsFalse(em.HasComponent<Disabled>(a) || em.HasComponent<Disabled>(b));
        }

        [Test]
        public void Info006_WarningStaysReservedUntilMovingEnemyClearsMinimumDistance()
        {
            using var world = new World("Spawn warning clearance");
            var em = world.EntityManager;
            Entity pending = Enemy(em, float3.zero, 3);
            em.AddComponentData(pending, new EnemySpawnWarning { Position = float3.zero });
            em.SetEnabled(pending, false);
            Entity active = Enemy(em, new float3(2, 9, 0), 7);
            Entity pooled = Enemy(em, new float3(0, 0, 1), 3);
            em.AddComponent<RespawnRequest>(pooled);
            var system = world.GetOrCreateSystem<EnemySpawnWarningSystem>();
            Tick(world, system, 1);
            Assert.IsTrue(em.HasComponent<Disabled>(pending));
            Assert.IsTrue(em.HasComponent<EnemySpawnWarning>(pending));
            em.SetComponentData(active, LocalTransform.FromPosition(new float3(7, 0, 0)));
            Tick(world, system, 2);
            Assert.IsFalse(em.HasComponent<Disabled>(pending));
            Assert.IsFalse(em.HasComponent<EnemySpawnWarning>(pending));
        }

        [Test]
        public void Loop002_BatchesHonorSpacingAcrossSequencesAndResumeAfterSpaceClears()
        {
            using var world = new World("Wave spacing across independent sequences");
            var em = world.EntityManager;
            var physics = new PhysicsWorld(0, 0, 0);
            try
            {
                em.AddComponentData(em.CreateEntity(), new PhysicsWorldSingleton { PhysicsWorld = physics });
                Entity prefab = em.CreateEntity(typeof(Prefab), typeof(Enemy), typeof(LocalTransform),
                    typeof(EnemyMovementSettings), typeof(NavigationAgent), typeof(Health),
                    typeof(EnemyContactDamageSettings), typeof(EnemyContactAttemptState),
                    typeof(EnemySeparationDistance), typeof(EnemyArchetypeSeparationDistances), typeof(KnockbackResponse));
                var profile = new EnemySpawnProfile { EnemyPrefab = prefab, SpawnClearance = .4f,
                    NavigationRadius = .4f, MovementSettings = new EnemyMovementSettings { SeparationDistanceMin = 3, SeparationDistanceMax = 5 } };
                Entity first = Sequence(em, profile);
                Entity second = Sequence(em, profile);
                var system = world.GetOrCreateSystem<EnemyWaveSpawnSystem>();
                Tick(world, system, 0); // Initialize both sequences.
                Tick(world, system, 1);
                Assert.AreEqual(1, Spawned(em, first) + Spawned(em, second), "Only one fits this shared bank.");
                using (var spacing = EnemySpawnSpacing.Capture(em))
                {
                    Assert.AreEqual(1, spacing.Length);
                    Assert.IsFalse(EnemySpawnSpacing.IsClear(new float3(1, 100, 0), 7, spacing));
                    em.SetComponentData(spacing[0].Entity, LocalTransform.FromPosition(new float3(20, 0, 0)));
                    var warning = em.GetComponentData<EnemySpawnWarning>(spacing[0].Entity);
                    warning.Position = new float3(20, 0, 0);
                    em.SetComponentData(spacing[0].Entity, warning);
                }
                Tick(world, system, 3);
                Assert.AreEqual(2, Spawned(em, first) + Spawned(em, second), "Pending counts retry when space becomes available.");
                Tick(world, system, 3.1);
                Assert.AreEqual(2, Spawned(em, first) + Spawned(em, second), "A successful partial batch retains its interval.");
            }
            finally { physics.Dispose(); }
        }

        [Test]
        public void Info006_MotorBrakesForWarningsButLaunchedBodiesRetainMomentum()
        {
            using var world = new World("Movement around spawn reservations");
            var em = world.EntityManager;
            em.AddComponentData(em.CreateEntity(), new ArenaBounds { Extents = new float3(50) });
            Entity pending = Enemy(em, new float3(3, 0, 0), 3);
            em.AddComponentData(pending, new EnemySpawnWarning { Position = new float3(3, 0, 0), SecondsRemaining = .5f });
            em.SetEnabled(pending, false);
            Entity active = Enemy(em, float3.zero, 3);
            em.AddComponent<RespawnRequest>(active); em.SetComponentEnabled<RespawnRequest>(active, false);
            em.AddComponentData(active, new EnemyLaunchState { Phase = EnemyLaunchPhase.Active });
            em.AddComponentData(active, new PhysicsVelocity()); em.AddComponent<PhysicsMass>(active);
            em.AddComponentData(active, new DesiredMovement { Direction = new float3(1, 0, 0), Speed = 8 });
            var movement = em.GetComponentData<EnemyMovementSettings>(active);
            movement.Acceleration = 100; movement.BrakingAcceleration = 100;
            em.SetComponentData(active, movement);
            var system = world.GetOrCreateSystem<EnemyMovementSystem>();
            Tick(world, system, 1);
            Assert.AreEqual(float3.zero, em.GetComponentData<PhysicsVelocity>(active).Linear);
            em.SetComponentData(active, new PhysicsVelocity { Linear = new float3(8, 0, 0) });
            em.SetComponentData(active, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched });
            Tick(world, system, 2);
            Assert.AreEqual(new float3(8, 0, 0), em.GetComponentData<PhysicsVelocity>(active).Linear);
            float2 lateral = EnemySpawnSpacing.LimitApproachVelocity(float2.zero, new float2(-8, 2), new float2(3, 0), 3, 10);
            Assert.AreEqual(new float2(-8, 2), lateral, "Retreat and tangential movement remain available.");
        }

        [Test]
        public void Info006_ExpiredWarningCannotPinTheEliteBlockingItsSpawn()
        {
            using var world = new World("Campaign 23 Elite and overdue spawn");
            var em = world.EntityManager;
            em.AddComponentData(em.CreateEntity(), new ArenaBounds { Extents = new float3(15f) });
            var warningPosition = new float3(11.01132f, 2f, 13.86607f);
            Entity pending = Enemy(em, warningPosition, 4f);
            em.AddComponentData(pending, new EnemySpawnWarning { Position = warningPosition, SecondsRemaining = -5.8f });
            em.SetEnabled(pending, false);

            Entity elite = Enemy(em, new float3(4.039505f, -.5f, 13.3569f), 7f);
            em.AddComponent<RespawnRequest>(elite);
            em.SetComponentEnabled<RespawnRequest>(elite, false);
            em.AddComponentData(elite, new EnemyLaunchState { Phase = EnemyLaunchPhase.Active });
            em.AddComponent<PhysicsVelocity>(elite);
            em.AddComponent<PhysicsMass>(elite);
            var direction = new float3(.9972215f, 0f, .07449355f);
            em.AddComponentData(elite, new DesiredMovement { Direction = direction, Speed = 8.292886f });
            var movement = em.GetComponentData<EnemyMovementSettings>(elite);
            movement.Acceleration = 20f;
            movement.BrakingAcceleration = 40f;
            em.SetComponentData(elite, movement);

            Tick(world, world.GetOrCreateSystem<EnemySpawnWarningSystem>(), 1);
            Assert.That(em.HasComponent<Disabled>(pending), Is.True);
            Assert.That(em.GetComponentData<EnemySpawnWarning>(pending).Position, Is.EqualTo(warningPosition));
            Tick(world, world.GetOrCreateSystem<EnemyMovementSystem>(), 1);
            float3 velocity = em.GetComponentData<PhysicsVelocity>(elite).Linear;
            Assert.That(math.distance(velocity, math.normalize(direction) * 2f), Is.LessThan(.001f));
        }

        // LOOP-011. The introduction check is on the outgoing transition, not
        // every later phase that happens to include the introduced archetype.
        private static bool Checkpoint(int level, int phase) => level switch
        {
            1 or 3 or 5 or 22 or 24 or 34 or 42 or 56 or 62 or 74 => true,
            11 or 14 or 15 or 21 or 23 or 31 or 33 or 41 or 43 or 52 or 61 or 71 => phase == 1,
            28 or 38 => phase == 2,
            48 or 58 or 68 or 78 => phase == 3,
            _ => false
        };

        // CP25 is the first 56 m court with expanded batches (50 m spacing bounds).
        // Wide courts still need a sustained phase, never the isolated introduction.
        private static bool AllowedBatch(int count, float interval, float span, bool sustained) =>
            count > 0 && interval > 0 && (count <= 8 ||
                sustained && span >= 50 && count <= 12 && interval >= 4 && interval <= 6);

        [TestCase(12, 32, true, false), TestCase(12, 50, true, true)]
        [TestCase(9, 70, false, false), TestCase(13, 90, true, false)]
        public void MediumAudit_Loop011_ExpandedBatchesNeedAnEligibleRoom(int batch, float size,
            bool sustained, bool accepted) =>
            Assert.AreEqual(accepted, AllowedBatch(batch, 4, size, sustained));

        private static System.Collections.Generic.IEnumerable<TestCaseData> CampaignPhases()
        {
            var paths = AssetDatabase.FindAssets("t:EnemyWaveSettings", new[] { "Assets/CrowdPunch/Data/Campaign/Waves" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).ToArray();
            foreach (var group in paths.GroupBy(p => int.Parse(System.IO.Path.GetFileName(p).Substring(2, 2))))
            {
                int phase = 0;
                foreach (string path in group)
                    yield return new TestCaseData(path, group.Key, ++phase, group.Count())
                        .SetName("Loop011_" + System.IO.Path.GetFileNameWithoutExtension(path));
            }
        }

        [Test]
        public void Loop011_AllCampaignPhaseBanksArePresent()
        {
            var phases = CampaignPhases().ToArray();
            Assert.That(phases.Length, Is.GreaterThanOrEqualTo(219));
            CollectionAssert.AreEquivalent(Enumerable.Range(1, 80), phases.Select(p => (int)p.Arguments[1]).Distinct());
        }

        [TestCaseSource(nameof(CampaignPhases))]
        public void Loop002Loop009_CampaignWavesUseTheirAuthoredFiniteCadence(string path, int level, int phase, int total)
        {
            var wave = AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(path);
            bool clear = phase == total || Checkpoint(level, phase);
            Assert.AreEqual(clear ? EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated
                : EnemyWaveActivationMode.DurationElapsed, wave.ActivationMode, path);
            Assert.AreEqual(EnemyWaveSpawnMode.Batched, wave.SpawnMode, path);
            if (!clear) Assert.That(wave.Duration, Is.GreaterThanOrEqualTo(0), path);
            float span = 0;
            if (wave.BatchSize > 8)
            {
                var scene = EditorSceneManager.OpenPreviewScene(
                    $"Assets/CrowdPunch/Scenes/Campaign/Campaign_{level:00}/Campaign_{level:00} Sub Scene.unity");
                try
                {
                    var arena = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ArenaAuthoring>()).Single();
                    span = math.cmin(arena.SpacingSize.xz);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            bool sustained = total > 1 && !(phase == 1 && Checkpoint(level, phase))
                && wave.TotalEnemyCount >= wave.BatchSize;
            Assert.IsTrue(AllowedBatch(wave.BatchSize, wave.BatchInterval, span, sustained),
                $"{path} phase {phase}, batch {wave.BatchSize} every {wave.BatchInterval}s, spacing {span}");
        }

        [Test]
        public void Loop002_AllCampaignSpawnBanksRemainConnectedAndInsideRooms()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for (int level = 1; level <= 80; level++)
                {
                    var scene = EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{level:00}/Campaign_{level:00} Sub Scene.unity");
                    var arena = Object.FindFirstObjectByType<ArenaAuthoring>();
                    var navigation = Object.FindFirstObjectByType<NavigationArenaAuthoring>();
                    if (navigation == null)
                    {
                        Assert.AreEqual(0, level % 10, "Only preserved boss arenas may use physical clearance without navigation.");
                        continue;
                    }
                    var obstacles = arena.GetComponentsInChildren<SolidObstacleAuthoring>();
                    var rectangles = new NativeArray<NavigationRectangle>(obstacles.Length, Allocator.Temp);
                    for (int i = 0; i < obstacles.Length; i++)
                    {
                        float2 center = ((float3)obstacles[i].transform.position).xz;
                        float2 half = (float2)obstacles[i].Size * .5f;
                        rectangles[i] = new NavigationRectangle { Minimum = center - half, Maximum = center + half };
                    }
                    float2 origin = ((float3)arena.transform.position).xz + arena.SpacingCenterOffset.xz;
                    using var blob = NavigationGridConstruction.Build(origin - arena.SpacingSize.xz * .5f,
                        origin + arena.SpacingSize.xz * .5f, navigation.settings.cellSize,
                        (float3)navigation.settings.clearanceRadii + navigation.settings.clearanceMargin, rectangles, Allocator.Temp);
                    rectangles.Dispose();
                    blob.Value.Margin = navigation.settings.clearanceMargin;
                    var grid = new NavigationGrid { Data = blob, ParticipationAnchor = navigation.participationAnchor };
                    foreach (var crowd in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EnemyWaveSequenceAuthoring>(true)))
                    foreach (var bank in crowd.Waves.SelectMany(w => w.SpawnRectangles))
                    {
                        string context = $"Level {level}, bank {bank.Center}";
                        Assert.IsTrue(NavigationGeometry.SpawnAllowed(grid, ((float3)bank.Center).xz, .5f), context);
                        var room = crowd.GetComponent<BarricadeRoomAuthoring>();
                        if (room == null) continue;
                        Assert.GreaterOrEqual(bank.Center.x - bank.Width * .5f, room.minimum.x, context);
                        Assert.LessOrEqual(bank.Center.x + bank.Width * .5f, room.maximum.x, context);
                        Assert.GreaterOrEqual(bank.Center.z - bank.Depth * .5f, room.minimum.y, context);
                        Assert.LessOrEqual(bank.Center.z + bank.Depth * .5f, room.maximum.y, context);
                    }
                }
            }
            finally
            {
                if (setup.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static Entity Enemy(EntityManager em, float3 position, float separation)
        {
            Entity enemy = em.CreateEntity(typeof(Enemy), typeof(LocalTransform), typeof(EnemyMovementSettings));
            em.SetComponentData(enemy, LocalTransform.FromPosition(position));
            em.SetComponentData(enemy, new EnemyMovementSettings { SeparationDistanceMin = separation });
            return enemy;
        }

        private static Entity Sequence(EntityManager em, EnemySpawnProfile profile)
        {
            Entity entity = em.CreateEntity(typeof(EnemyWaveSequence), typeof(EnemyWaveEncounterComplete));
            em.SetComponentData(entity, new EnemyWaveSequence { InitialSeed = (uint)entity.Index + 1, PlacementAttemptsPerEnemy = 48 });
            em.AddBuffer<EnemyWaveDefinition>(entity).Add(new EnemyWaveDefinition { IsValid = 1, TotalEnemyCount = 2,
                ProfileCount = 1, TotalProfileWeight = 1, RangeCount = 1, TotalRangeArea = 1,
                SpawnMode = (byte)EnemyWaveSpawnMode.Batched, BatchSize = 2, BatchInterval = 2 });
            em.AddBuffer<EnemyWaveProfile>(entity).Add(new EnemyWaveProfile { Profile = profile, Weight = 1 });
            em.AddBuffer<EnemyWaveEliteProfile>(entity);
            em.AddBuffer<EnemyWaveSpawnRange>(entity).Add(new EnemyWaveSpawnRange { Width = 1, Depth = 1, Area = 1 });
            return entity;
        }

        private static int Spawned(EntityManager em, Entity sequence) => em.GetComponentData<EnemyWaveSequence>(sequence).SpawnedCount;
        private static void Tick(World world, SystemHandle system, double now)
        {
            world.SetTime(new TimeData(now, .1f));
            system.Update(world.Unmanaged);
            world.EntityManager.CompleteAllTrackedJobs();
        }
    }
}
