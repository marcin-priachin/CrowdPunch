using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Lifetime;
using CrowdPunch.Systems.Physics;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Collections;
using Unity.Core;
using Unity.Deformations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class EnemyLandingLifetimeTests
    {
        [TestCase(0, 1.3333334f)]
        [TestCase(1, .16666667f)]
        public void Enemy013BombRetainsItsAuthoredDefeatVisualWithoutPriorLaunch(byte exploded, float duration)
        {
            using var world = new World("Bomb defeat visual");
            var em = world.EntityManager;
            var enemy = em.CreateEntity(typeof(Enemy), typeof(RespawnRequest), typeof(DeathRequest),
                typeof(EnemyLaunchState), typeof(EnemyLandingAnimation), typeof(ExplosiveEnemyState));
            em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentData(enemy, new ExplosiveEnemyState { HasExploded = exploded });
            em.SetComponentData(enemy, new EnemyLandingAnimation { Duration = .16666667f, OrdinaryDefeatDuration = 1.3333334f });
            em.SetComponentEnabled<RespawnRequest>(enemy, false);
            world.SetTime(new TimeData(10, .02f));
            var system = world.GetOrCreateSystem<DefeatedEnemyLifecycleSystem>();
            system.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<RespawnRequest>(enemy).PoolNotBefore, Is.EqualTo(10 + duration).Within(.0001));
            Assert.That(em.GetComponentData<EnemyLaunchState>(enemy).Phase, Is.EqualTo(EnemyLaunchPhase.Defeated));
            Assert.That(em.GetComponentData<ExplosiveEnemyState>(enemy).HasExploded, Is.EqualTo(exploded));
            world.SetTime(new TimeData(10.1, .02f));
            system.Update(world.Unmanaged);
            Assert.That(em.GetComponentData<RespawnRequest>(enemy).PoolNotBefore, Is.EqualTo(10 + duration).Within(.0001),
                "The death visual cannot extend its own pooling deadline each frame.");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat018VisibleDefeatKeepsTheGroundedHeightAndHorizontalMomentum(bool detonated)
        {
            using var world = new World("Defeat ground constraint");
            var em = world.EntityManager;
            em.CreateEntity(typeof(ArenaBounds));
            var enemy = em.CreateEntity(typeof(Enemy), typeof(RespawnRequest), typeof(DeathRequest),
                typeof(EnemyLaunchState), typeof(EnemyLandingAnimation), typeof(LocalTransform),
                typeof(Health), typeof(HealthBar), typeof(EnemyDamageState), typeof(EnemyRespawnSettings),
                typeof(PhysicsVelocity), typeof(KnockbackRecovery), typeof(DesiredMovement), typeof(EnemyGroundConstraint));
            em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentData(enemy, new EnemyGroundConstraint { HasGround = 1, Height = .75f });
            em.SetComponentData(enemy, new EnemyLandingAnimation { Duration = .17f, OrdinaryDefeatDuration = 1.33f });
            if (detonated) em.AddComponentData(enemy, new ExplosiveEnemyState { HasExploded = 1 });
            em.SetComponentEnabled<RespawnRequest>(enemy, false);

            var defeat = world.GetOrCreateSystem<DefeatedEnemyLifecycleSystem>();
            var respawn = world.GetOrCreateSystem<EnemyRespawnSystem>();
            world.SetTime(new TimeData(10, .02f));
            defeat.Update(world.Unmanaged);

            // Exercise the first defeat step and another step after a solver displacement.
            for (int step = 0; step < 2; step++)
            {
                world.SetTime(new TimeData(10 + step * .02, .02f));
                em.SetComponentData(enemy, LocalTransform.FromPosition(new float3(2f + step, 2f, 3f)));
                em.SetComponentData(enemy, new PhysicsVelocity { Linear = new float3(3f, 4f, -5f) });
                respawn.Update(world.Unmanaged);

                Assert.That(em.GetComponentData<LocalTransform>(enemy).Position,
                    Is.EqualTo(new float3(2f + step, .75f, 3f)));
                Assert.That(em.GetComponentData<PhysicsVelocity>(enemy).Linear, Is.EqualTo(new float3(3f, 0f, -5f)));
                Assert.That(em.GetComponentData<EnemyGroundConstraint>(enemy).IsLocked, Is.EqualTo(1));
                Assert.That(em.GetComponentData<RespawnRequest>(enemy).IsPooled, Is.Zero);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Combat011DefeatedBodyStaysVisibleDuringImpact(bool alienSpike)
        {
            using var world = new World("Landing lifetime test");
            var em = world.EntityManager;
            em.CreateEntity(typeof(ArenaBounds));
            var enemy = em.CreateEntity(typeof(Enemy), typeof(RespawnRequest), typeof(DeathRequest),
                typeof(EnemyLaunchState), typeof(EnemyLandingAnimation), typeof(LocalTransform),
                typeof(Health), typeof(HealthBar), typeof(EnemyDamageState), typeof(EnemyRespawnSettings), typeof(EnemyLifetime),
                typeof(PhysicsVelocity), typeof(KnockbackRecovery), typeof(DesiredMovement), typeof(EnemyGroundConstraint),
                typeof(EnemyMovementSettings));
            em.SetComponentData(enemy, LocalTransform.FromPosition(new float3(2f, 1f, 3f)));
            em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated, LaunchSequence = 1 });
            em.SetComponentData(enemy, new EnemyLandingAnimation { Duration = 1.4f });
            em.SetComponentEnabled<RespawnRequest>(enemy, false);
            em.SetComponentEnabled<KnockbackRecovery>(enemy, false);
            em.AddSharedComponent(enemy, new PhysicsWorldIndex());
            using var shape = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f });
            em.AddComponentData(enemy, new PhysicsCollider { Value = shape });
            em.AddBuffer<CollisionDamageHistory>(enemy);
            if (alienSpike)
            {
                em.AddComponent<AlienSpikeTuning>(enemy);
                em.SetComponentData(enemy, new PhysicsVelocity { Linear = new float3(3, 0, 4) });
            }
            world.SetTime(new TimeData(10d, 0.02f));
            if (alienSpike) world.GetOrCreateSystem<DefeatedEnemyColliderSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<DefeatedEnemyLifecycleSystem>().Update(world.Unmanaged);
            world.GetOrCreateSystem<DefeatedEnemyColliderSystem>().Update(world.Unmanaged);
            Assert.That(em.GetComponentData<PhysicsCollider>(enemy).IsValid, Is.False);
            Assert.That(em.GetComponentData<RespawnRequest>(enemy).PoolNotBefore, Is.EqualTo(11.4d).Within(0.0001d));
            Assert.That(em.IsComponentEnabled<DeathRequest>(enemy), Is.False);
            world.SetTime(new TimeData(10.8d, 0.02f));
            world.GetOrCreateSystem<EnemyRespawnSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            Assert.That(em.GetComponentData<RespawnRequest>(enemy).IsPooled, Is.Zero);
            Assert.That(em.GetSharedComponent<PhysicsWorldIndex>(enemy).Value, Is.Zero,
                "The solver must still integrate the visible body's motion.");
            Assert.That(em.GetComponentData<LocalTransform>(enemy).Position, Is.EqualTo(new float3(2f, 1f, 3f)));
            if (alienSpike)
            {
                float3 sliding = em.GetComponentData<PhysicsVelocity>(enemy).Linear;
                Assert.That(math.length(sliding), Is.InRange(0.05f, 4.99f));
                Assert.That(math.distance(math.normalize(sliding), new float3(.6f, 0, .8f)), Is.LessThan(.0001f));
                var respawn = world.GetOrCreateSystem<EnemyRespawnSystem>();
                for (int tick = 1; tick <= 20; tick++)
                {
                    world.SetTime(new TimeData(10.8d + tick * .02d, .02f));
                    respawn.Update(world.Unmanaged);
                    em.CompleteAllTrackedJobs();
                }
                Assert.That(em.GetComponentData<PhysicsVelocity>(enemy).Linear, Is.EqualTo(float3.zero));
                Assert.That(em.GetComponentData<RespawnRequest>(enemy).IsPooled, Is.Zero);
            }
            world.SetTime(new TimeData(11.5d, 0.02f));
            world.GetOrCreateSystem<EnemyRespawnSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            Assert.That(em.GetComponentData<RespawnRequest>(enemy).IsPooled, Is.EqualTo(1));
            Assert.That(em.GetSharedComponent<PhysicsWorldIndex>(enemy).Value, Is.EqualTo(uint.MaxValue),
                "Hidden pooled bodies must not collide with one another.");

            // Exercise an actual respawn after pooling, including restoration for the next physics build.
            em.SetComponentData(enemy, new EnemyRespawnSettings { Enabled = 1 });
            var request = em.GetComponentData<RespawnRequest>(enemy);
            request.RespawnAt = 12;
            em.SetComponentData(enemy, request);
            world.SetTime(new TimeData(12.1d, 0.02f));
            world.GetOrCreateSystem<EnemyRespawnSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
            Assert.That(em.IsComponentEnabled<RespawnRequest>(enemy), Is.False);
            Assert.That(em.GetSharedComponent<PhysicsWorldIndex>(enemy).Value, Is.Zero);
            Assert.That(em.GetComponentData<PhysicsCollider>(enemy).Value, Is.EqualTo(shape));
        }

        [Test]
        public void Loop006_ClearedEliteWaveDoesNotRestoreAPendingRespawn()
        {
            using var world = new World("Final elite defeat and pending respawn");
            var em = world.EntityManager;
            em.CreateEntity(typeof(ArenaBounds));
            var sequence = em.CreateEntity(typeof(EnemyWaveSequence));
            em.SetComponentData(sequence, new EnemyWaveSequence { RunGeneration = 1, DefeatedCount = 2 });
            var enemy = em.CreateEntity(typeof(Enemy), typeof(RespawnRequest), typeof(LocalTransform),
                typeof(Health), typeof(HealthBar), typeof(EnemyDamageState), typeof(EnemyRespawnSettings),
                typeof(PhysicsVelocity), typeof(DesiredMovement), typeof(EnemyWaveOwnership),
                typeof(EliteWaveReplenishment));
            em.SetComponentData(enemy, new EnemyWaveOwnership { Sequence = sequence, RunGeneration = 1, DefeatCounted = 1 });
            em.SetComponentData(enemy, new RespawnRequest { IsPooled = 1, RespawnAt = 10d });
            em.SetComponentData(enemy, new EnemyRespawnSettings { Enabled = 1 });

            world.SetTime(new TimeData(10d, .02f));
            world.GetOrCreateSystem<EnemyRespawnSystem>().Update(world.Unmanaged);

            Assert.That(em.GetComponentData<RespawnRequest>(enemy).RespawnAt, Is.EqualTo(double.MaxValue));
            Assert.That(em.GetComponentData<EnemyWaveSequence>(sequence).UndefeatedCount, Is.Zero);
        }

        [Test]
        public void Combat011PoolAndDustWaitForTheLastSample()
        {
            using var world = new World("Defeat dust lifetime");
            var em = world.EntityManager;
            em.CreateEntity(typeof(ArenaBounds));
            em.CreateSingleton(new ArenaGroundPlane { SurfaceHeight = .25f });
            var enemy = em.CreateEntity(typeof(Enemy), typeof(RespawnRequest), typeof(DeathRequest),
                typeof(EnemyLaunchState), typeof(EnemyLandingAnimation), typeof(LocalTransform),
                typeof(Health), typeof(HealthBar), typeof(EnemyDamageState), typeof(EnemyRespawnSettings), typeof(EnemyLifetime),
                typeof(PhysicsVelocity), typeof(KnockbackRecovery), typeof(DesiredMovement), typeof(EnemyGroundConstraint),
                typeof(EnemyMovementSettings), typeof(EnemyImpactFeedback));
            var position = new float3(2f, 1f, 3f);
            em.SetComponentData(enemy, LocalTransform.FromPosition(position));
            em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Defeated });
            em.SetComponentData(enemy, new EnemyDamageState { PlayDefeatAnimation = 1 });
            em.SetComponentEnabled<RespawnRequest>(enemy, false);
            em.SetComponentEnabled<KnockbackRecovery>(enemy, false);
            em.AddSharedComponent(enemy, new PhysicsWorldIndex());
            em.AddBuffer<CollisionDamageHistory>(enemy);

            using var builder = new BlobBuilder(Allocator.Temp);
            ref var root = ref builder.ConstructRoot<EnemyAnimationSamples>();
            root.BoneCount = 1;
            var samples = builder.CreateBlobAssetReference<EnemyAnimationSamples>(Allocator.Persistent);
            var visual = em.CreateEntity(typeof(EnemyAnimation), typeof(EnemyAnimationPlayback));
            em.AddBuffer<SkinMatrix>(visual).Add(default);
            em.SetComponentData(visual, new EnemyAnimation { Owner = enemy, Samples = samples });
            em.SetComponentData(enemy, new EnemyLandingAnimation { Visual = visual, Duration = .5f });

            var go = new GameObject("Dust test bridge");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            bridge.FeedbackSettings = settings;
            PlayerBridgeRegistry.TryGetBridge(out var previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            int puffs = 0;
            Vector3 origin = default;
            bridge.ImpactReceived += impact =>
            {
                if (impact.Kind != CombatImpactKind.DefeatDust) return;
                puffs++;
                origin = impact.Position;
            };
            try
            {
                var respawn = world.GetOrCreateSystem<EnemyRespawnSystem>();
                var feedback = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
                world.SetTime(new TimeData(10, .02f));
                feedback.Update(world.Unmanaged);
                world.GetOrCreateSystem<DefeatedEnemyLifecycleSystem>().Update(world.Unmanaged);
                world.SetTime(new TimeData(14, .02f));
                respawn.Update(world.Unmanaged);
                feedback.Update(world.Unmanaged);
                Assert.That(em.GetComponentData<RespawnRequest>(enemy).IsPooled, Is.Zero);
                Assert.That(puffs, Is.Zero);

                em.SetComponentData(visual, new EnemyAnimationPlayback { DefeatFinished = 1 });
                respawn.Update(world.Unmanaged);
                Assert.That(em.GetComponentData<RespawnRequest>(enemy).IsPooled, Is.EqualTo(1));
                feedback.Update(world.Unmanaged);
                feedback.Update(world.Unmanaged);
                Assert.That(puffs, Is.EqualTo(1));
                Assert.That(origin, Is.EqualTo(new Vector3(position.x, .25f, position.z)));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(settings);
                samples.Dispose();
            }
        }
    }
}
