using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Movement;
using CrowdPunch.Utilities;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Tests
{
    public sealed class LoveHeartTests
    {
        private static readonly ArenaBounds Arena = new() { Extents = new float3(40, 8, 40) };

        private static LoveHeart Flying => new()
        {
            Phase = LoveHeartPhase.Flying, Remaining = 30, Heading = new float2(1, 0),
            Radius = 1.35f, CruiseSpeed = 4.5f, EscapeSpeed = 24f
        };

        [TestCase(3, 2)]
        [TestCase(3, 4)]
        [TestCase(3, 6)]
        [TestCase(4, 3)]
        public void Heart001_WaitsForCommittedBatchAndLaunchableBodyThenPlaysEntranceOnce(int wave, int batch)
        {
            using var world = new World("HEART-001 campaign");
            var em = world.EntityManager;
            var target = em.CreateEntity(typeof(LoveHeart), typeof(LoveHeartSpawn), typeof(LoveHeartSweep), typeof(LocalTransform));
            var heart = Flying;
            heart.Phase = LoveHeartPhase.Waiting;
            em.SetComponentData(target, heart);
            em.SetComponentData(em.CreateEntity(typeof(ArenaBounds)), Arena);
            var player = new PlayerSnapshot { IsAvailable = true, Position = new float3(38, 0, 38), Forward = new float3(0, 0, 1) };
            em.SetComponentData(em.CreateEntity(typeof(PlayerSnapshot)), player);
            var sequence = em.CreateEntity(typeof(EnemyWaveSequence), typeof(EnemyWaveDefinition));
            var waves = em.GetBuffer<EnemyWaveDefinition>(sequence);
            for (int i = 0; i < wave; i++) waves.Add(new EnemyWaveDefinition { BatchSize = 8, TotalEnemyCount = 64 });
            em.SetComponentData(target, new LoveHeartSpawn
                { Sequence = sequence, WaveIndex = wave - 1, Batch = batch, Duration = .5f, Lifetime = 30 });
            var progress = new EnemyWaveSequence { Initialized = 1, RunGeneration = 2,
                Phase = EnemyWaveRuntimePhase.Spawning, CurrentWaveIndex = wave - 2, SpawnedCount = 64 };
            var enemy = em.CreateEntity(typeof(Enemy), typeof(EnemyLaunchState), typeof(EnemyTier),
                typeof(Health), typeof(EnemyWaveOwnership), typeof(EnemyArmor), typeof(EnemySpawnAnimation));
            em.SetComponentEnabled<EnemySpawnAnimation>(enemy, false);
            em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Active });
            em.SetComponentData(enemy, new EnemyWaveOwnership { Sequence = sequence, RunGeneration = 2 });
            em.SetComponentData(enemy, new Health { Current = 1 });
            var trigger = world.GetOrCreateSystem<LoveHeartSpawnSystem>();
            var flight = world.GetOrCreateSystem<LoveHeartSystem>();
            world.SetTime(new TimeData(.25, .25f));
            LoveHeartPhase Tick()
            {
                em.SetComponentData(sequence, progress);
                flight.Update(world.Unmanaged);
                trigger.Update(world.Unmanaged);
                return em.GetComponentData<LoveHeart>(target).Phase;
            }
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Waiting));
            progress.CurrentWaveIndex++;
            progress.SpawnedCount = batch * 8 - 1;
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Waiting));
            progress.SpawnedCount++;
            em.SetComponentEnabled<EnemySpawnAnimation>(enemy, true);
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Waiting));
            em.SetComponentEnabled<EnemySpawnAnimation>(enemy, false);
            em.SetComponentData(enemy, new EnemyArmor { Stages = 1 });
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Waiting));
            em.SetComponentData(enemy, default(EnemyArmor));
            em.SetComponentData(enemy, new EnemyTier { Value = EnemyCombatTier.Elite });
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Waiting));
            em.SetComponentData(enemy, default(EnemyTier));
            em.SetComponentData(enemy, default(Health));
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Waiting));
            em.SetComponentData(enemy, new Health { Current = 1 });
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Spawning));
            var position = em.GetComponentData<LocalTransform>(target).Position;
            Assert.That(math.distance(position.xz, player.Position.xz), Is.EqualTo(22).Within(.01f));
            Assert.That(math.cmax(math.abs(position.xz)), Is.LessThanOrEqualTo(36));
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Spawning));
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Flying));
            heart = em.GetComponentData<LoveHeart>(target);
            Assert.That(heart.Remaining, Is.EqualTo(30));
            heart.Phase = LoveHeartPhase.Spent;
            em.SetComponentData(target, heart);
            progress.CurrentWaveIndex++;
            Assert.That(Tick(), Is.EqualTo(LoveHeartPhase.Spent));
        }

        [Test]
        public void Heart001_CruisesThenEscapesEvenWhenCorneredByDash()
        {
            var heart = Flying;
            const float dt = 1f / 60;
            LoveHeartFlight.Move(ref heart, Arena, new float2(0, -26), 10.1f, dt);
            Assert.That(math.length(heart.Position.xz) / dt, Is.EqualTo(4.5f).Within(.01f));
            heart.Position = new float3(37.5f, 1, 37.5f);
            var player = new float2(30, 30);
            for (int i = 0; i < 1800; i++)
            {
                player += math.normalizesafe(heart.Position.xz - player) * (i % 120 < 18 ? 33.33f : 12f) * dt;
                LoveHeartFlight.Move(ref heart, Arena, player, 10.1f, dt);
                Assert.That(math.cmax(math.abs(heart.Position.xz)), Is.LessThanOrEqualTo(37.61f));
                Assert.That(math.distance(heart.Position.xz, player), Is.GreaterThan(10.1f + heart.Radius));
                if (i == 0) Assert.That(heart.Urgency, Is.EqualTo(1));
            }
        }

        [Test]
        public void Heart001_SpawnFlightAndDashCorrectionClearTheWholeObstacle()
        {
            using var rocks = new NativeArray<NavigationRectangle>(new[]
            {
                new NavigationRectangle { Minimum = new float2(-3, -15), Maximum = new float2(3, 15) }
            }, Allocator.Temp);
            using var blob = NavigationGridConstruction.Build(new float2(-40), new float2(40), 2f,
                new float3(.5f, 1, 2), rocks, Allocator.Persistent);
            var grid = new NavigationGrid { Data = blob };
            var player = new PlayerSnapshot { Position = new float3(-22, 0, 0), Forward = new float3(1, 0, 0) };
            Assert.That(LoveHeartSpawnSystem.TryEntrance(player, Arena, grid, 1.35f, out var offset), Is.True);
            var entrance = player.Position.xz + offset;
            Assert.That(NavigationGeometry.Segment(ref blob.Value, entrance, entrance, 2.4f), Is.True);

            var heart = Flying;
            heart.Position = new float3(-6, 1.5f, 0);
            // A close dash would push the heart right through the rock without a sweep.
            player.Position = new float3(-6.5f, 0, 0);
            for (int i = 0; i < 1800; i++)
            {
                var start = heart.Position.xz;
                LoveHeartFlight.Move(ref heart, Arena, player.Position.xz, 10.1f, 1f / 60, grid);
                Assert.That(NavigationGeometry.Segment(ref blob.Value, start, heart.Position.xz, 2.4f), Is.True);
                if (i == 0) Assert.That(math.distance(heart.Position.xz, player.Position.xz), Is.GreaterThan(11.45f));
                player.Position.xz = new float2(-7, 29 * math.sin(i * .02f));
            }
        }

        [Test]
        public void Heart001_RecoveryFeedbackReportsOnlyActualGainAndIgnoresReset()
        {
            var root = new UnityEngine.GameObject("HEART-001 health");
            try
            {
                var health = root.AddComponent<PlayerHealth>();
                health.ResetHealth();
                float gained = 0f;
                int count = 0;
                health.Restored += amount => { gained += amount; count++; };
                health.ApplyDamage(15f);
                health.Restore(50f);
                health.Restore(50f);
                health.ApplyDamage(20f);
                health.ResetHealth();
                Assert.That(count, Is.EqualTo(1));
                Assert.That(gained, Is.EqualTo(15f));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase(EnemyLaunchOwner.Player, EnemyLaunchPhase.Launched, true)]
        [TestCase(EnemyLaunchOwner.Boss, EnemyLaunchPhase.Launched, false)]
        [TestCase(EnemyLaunchOwner.Enemy, EnemyLaunchPhase.Launched, false)]
        [TestCase(EnemyLaunchOwner.Player, EnemyLaunchPhase.Active, false)]
        [TestCase(EnemyLaunchOwner.Player, EnemyLaunchPhase.Recovering, false)]
        public void Heart001_OnlyPlayerLaunchCanClaimAndFinishAfterDeadline(
            EnemyLaunchOwner owner, EnemyLaunchPhase phase, bool qualifies)
        {
            using var world = new World("HEART-001");
            var em = world.EntityManager;
            var target = em.CreateEntity(typeof(LoveHeart), typeof(LoveHeartSweep));
            var heart = Flying;
            heart.Remaining = .02f;
            em.SetComponentData(target, heart);
            em.SetComponentData(em.CreateEntity(typeof(ArenaBounds)), Arena);
            em.SetComponentData(em.CreateEntity(typeof(PlayerSnapshot)), new PlayerSnapshot
                { IsAvailable = true, Position = new float3(0, 0, -24) });
            var body = em.CreateEntity(typeof(Enemy), typeof(EnemyLaunchState), typeof(EnemyContactDamageSettings),
                typeof(LocalTransform), typeof(RespawnRequest));
            em.SetComponentEnabled<RespawnRequest>(body, false);
            em.SetComponentData(body, new EnemyLaunchState
                { Owner = owner, Phase = phase, LastCause = EnemyLaunchCause.EnemyCollision });
            em.SetComponentData(body, LocalTransform.FromPosition(0, 0, -4));
            var capture = world.GetOrCreateSystem<LoveHeartSweepSystem>();
            var resolve = world.GetOrCreateSystem<LoveHeartSystem>();
            world.SetTime(new TimeData(.02, .02f));
            capture.Update(world.Unmanaged);
            em.SetComponentData(body, LocalTransform.FromPosition(0, 0, 4));
            resolve.Update(world.Unmanaged);
            var result = em.GetComponentData<LoveHeart>(target);
            Assert.That(result.Phase, Is.EqualTo(qualifies ? LoveHeartPhase.Returning : LoveHeartPhase.Expired));
            Assert.That(result.ReturnProgress, Is.Zero);
            for (int i = 1; i <= 50; i++)
            {
                world.SetTime(new TimeData(.02 * (i + 1), .02f));
                capture.Update(world.Unmanaged);
                resolve.Update(world.Unmanaged);
                if (i == 5 && qualifies)
                    Assert.That(em.GetComponentData<LoveHeart>(target).Phase, Is.EqualTo(LoveHeartPhase.Returning));
            }
            Assert.That(em.GetComponentData<LoveHeart>(target).Phase,
                Is.EqualTo(qualifies ? LoveHeartPhase.Arrived : LoveHeartPhase.Expired));
        }
    }
}
