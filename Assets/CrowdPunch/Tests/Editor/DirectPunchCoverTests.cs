using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using BoxCollider = Unity.Physics.BoxCollider;
using CapsuleCollider = Unity.Physics.CapsuleCollider;
using SphereCollider = Unity.Physics.SphereCollider;

namespace CrowdPunch.Tests
{
    public sealed class DirectPunchCoverTests
    {
        [TestCase(0f, 4f, 4f, true, TestName = "DS02_SolidCoverBlocksDirectPunchAndPreview")]
        [TestCase(0f, 4f, 0f, true, TestName = "DS02_PunchOriginInsideSolidStillBlocks")]
        [TestCase(-1.9f, 4f, 4f, false, TestName = "DS02_ExposedSideRemainsPunchable")]
        [TestCase(0f, .72f, 4f, false, TestName = "DS02_ExposedUpperBodyRemainsPunchable")]
        public void Combat004_PreviewAndResolutionAgreeAtCover(float wallX, float height, float wallZ, bool blocked)
        {
            using var world = new World("Direct punch cover");
            using var enemyCollider = SphereCollider.Create(new SphereGeometry { Radius = .6f });
            using var wallCollider = BoxCollider.Create(new BoxGeometry
            {
                Orientation = quaternion.identity, Size = new float3(4f, height, .5f)
            });
            using var physicsOwner = new PhysicsWorld(1, 0, 0);
            var physics = physicsOwner;
            var manager = world.EntityManager;
            var origin = new float3(0f, .65f, 0f);
            Entity wall = manager.CreateEntity();
            var bodies = physics.StaticBodies;
            bodies[0] = Body(wall, wallCollider, new float3(wallX, height * .5f, wallZ));
            physics.CollisionWorld.BuildBroadphase(ref physics, .02f, float3.zero);
            manager.CreateSingleton(new PhysicsWorldSingleton { PhysicsWorld = physics });
            Entity player = manager.CreateEntity(typeof(PlayerSnapshot), typeof(PunchRequest));
            manager.SetComponentEnabled<PunchRequest>(player, false);
            manager.SetComponentData(player, new PlayerSnapshot { Position = origin, IsAvailable = true });
            Entity enemy = CreateEnemy(manager, enemyCollider, origin + math.forward() * 8f);

            var root = new GameObject("Punch preview player");
            var bridge = root.AddComponent<PlayerEcsBridge>();
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            try
            {
                PlayerBridgeRegistry.Register(bridge);
                bridge.PublishPunchPreview(origin, Vector3.forward, 1.15f, 10f, 3f, 0f, 12f, 15f);
                world.GetOrCreateSystem<PunchAimAssistSystem>().Update(world.Unmanaged);
                world.GetOrCreateSystem<PresentationBridgeSystem>().Update(world.Unmanaged);
                Assert.That(manager.GetComponentData<PunchAimAssistTarget>(enemy).IsAiming, Is.EqualTo(blocked ? 0 : 1));
                Assert.That(bridge.TrajectoryPreviewSegments.Count, Is.EqualTo(blocked ? 0 : 1));

                PunchRequest result = Punch(world, player, origin);
                Assert.That(result.HitEnemyBody, Is.EqualTo(!blocked));
                Assert.That(result.ShowBlock, Is.EqualTo(blocked));
                Assert.That(manager.IsComponentEnabled<DamageRequest>(enemy), Is.EqualTo(!blocked));
                Assert.That(manager.IsComponentEnabled<ExternalImpulse>(enemy), Is.EqualTo(!blocked));
                if (blocked)
                {
                    Assert.That(result.BlockContact.z, Is.EqualTo(math.max(0, wallZ - .25f)).Within(.01f));
                    Assert.That(result.ApproachDisplacement, Is.EqualTo(float3.zero));
                }
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(false, TestName = "DS02_BodiesAndTriggersAllowMultiHitAndRepunch")]
        [TestCase(true, TestName = "DS02_ClearTargetStillConnectsWhenCoverBlocksFarTarget")]
        public void Combat004_MultiHitResolvesEveryTargetIndependently(bool solidBetweenEnemies)
        {
            using var world = new World("Unobstructed multi-hit");
            using var collider = SphereCollider.Create(new SphereGeometry { Radius = .5f });
            var triggerMaterial = Unity.Physics.Material.Default;
            if (!solidBetweenEnemies) triggerMaterial.CollisionResponse = CollisionResponsePolicy.RaiseTriggerEvents;
            using var obstacle = SphereCollider.Create(new SphereGeometry { Radius = 1.5f }, CollisionFilter.Default, triggerMaterial);
            using var physicsOwner = new PhysicsWorld(2, 0, 0);
            var physics = physicsOwner;
            var manager = world.EntityManager;
            var origin = new float3(0f, .5f, 0f);
            Entity near = CreateEnemy(manager, collider, origin + math.forward() * 3f);
            Entity far = CreateEnemy(manager, collider, origin + math.forward() * 8f);
            manager.SetComponentData(far, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched });
            var bodies = physics.StaticBodies;
            bodies[0] = Body(near, collider, manager.GetComponentData<LocalTransform>(near).Position);
            bodies[1] = Body(manager.CreateEntity(), obstacle, origin + math.forward() * 5f);
            physics.CollisionWorld.BuildBroadphase(ref physics, .02f, float3.zero);
            manager.CreateSingleton(new PhysicsWorldSingleton { PhysicsWorld = physics });
            Entity player = manager.CreateEntity(typeof(PlayerSnapshot), typeof(PunchRequest));

            var result = Punch(world, player, origin);

            Assert.That(result.HitEnemyBody, Is.True);
            Assert.That(result.ShowBlock, Is.False);
            Assert.That(manager.IsComponentEnabled<DamageRequest>(near), Is.True);
            Assert.That(manager.IsComponentEnabled<DamageRequest>(far), Is.EqualTo(!solidBetweenEnemies));
        }

        [TestCase(typeof(BossPart), false)]
        [TestCase(typeof(ChickenBoss), false)]
        [TestCase(typeof(DinoBoss), false)]
        [TestCase(typeof(RollingBoss), false)]
        [TestCase(typeof(FinaleBoss), false)]
        [TestCase(typeof(DinoBoss), true)]
        [TestCase(typeof(FinaleBoss), true)]
        public void Combat008_BossSurfaceUsesArmoredPunchFeedback(System.Type bossType, bool behindCover)
        {
            using var world = new World("Boss punch feedback");
            using var capsule = CapsuleCollider.Create(new CapsuleGeometry
            {
                Radius = 2f, Vertex0 = -math.up(), Vertex1 = math.up()
            });
            using var obstacle = BoxCollider.Create(new BoxGeometry
            {
                Orientation = quaternion.identity, Size = new float3(4f, 4f, .5f)
            });
            using var physicsOwner = new PhysicsWorld(1, 0, 0);
            var manager = world.EntityManager;
            var origin = new float3(0f, 1f, 0f);
            Entity boss = manager.CreateEntity(ComponentType.ReadWrite(bossType), typeof(LocalTransform),
                typeof(PhysicsCollider), typeof(Health));
            manager.SetComponentData(boss, LocalTransform.FromPosition(origin + math.forward() * 11.5f));
            manager.SetComponentData(boss, new Health { Current = 100f, Max = 100f });
            manager.SetComponentData(boss, new PhysicsCollider { Value = capsule });
            if (bossType == typeof(BossPart))
                manager.SetComponentData(boss, new BossPart
                {
                    Kind = BossPartKind.LeftHand, Encounter = manager.CreateEntity(typeof(BossEncounter))
                });
            if (bossType == typeof(FinaleBoss))
            {
                manager.SetComponentData(boss, new FinaleBoss { Phase = FinalePhase.Downed, Health = 100f });
                manager.AddComponentData(boss, new Barricade { Size = new float3(4f, 6f, 4f), HitsRemaining = 1 });
            }
            if (behindCover)
            {
                var physics = physicsOwner;
                var bodies = physics.StaticBodies;
                bodies[0] = Body(manager.CreateEntity(), obstacle, origin + math.forward() * 5f);
                physics.CollisionWorld.BuildBroadphase(ref physics, .02f, float3.zero);
                manager.CreateSingleton(new PhysicsWorldSingleton { PhysicsWorld = physics });
            }

            var root = new GameObject("Boss punch player");
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            var bridge = root.AddComponent<PlayerEcsBridge>();
            try
            {
                PlayerBridgeRegistry.Register(bridge);
                int resolved = 0, impacts = 0, sounds = 0;
                bridge.PunchResolved += (_, hit, body) =>
                {
                    resolved++;
                    Assert.That(hit, Is.EqualTo(!behindCover));
                    Assert.That(body, Is.EqualTo(!behindCover));
                    Assert.That(bridge.ArmorBlockOnly, Is.EqualTo(!behindCover));
                };
                bridge.ImpactReceived += impact =>
                {
                    impacts++;
                    Assert.That(impact.Kind, Is.EqualTo(CombatImpactKind.PunchBlocked));
                    Assert.That(impact.Position.z, Is.EqualTo(9.5f).Within(.02f));
                };
                bridge.GameplaySfxReceived += (cue, _) =>
                {
                    sounds++;
                    Assert.That(cue, Is.EqualTo(GameplaySfxCue.ArmorBlock));
                };
                Entity player = manager.CreateEntity(typeof(PlayerSnapshot), typeof(PunchRequest));
                Punch(world, player, origin);
                var presentation = world.GetOrCreateSystem<PresentationBridgeSystem>();
                presentation.Update(world.Unmanaged);
                presentation.Update(world.Unmanaged);
                Assert.That(resolved, Is.EqualTo(1));
                Assert.That(impacts, Is.EqualTo(behindCover ? 0 : 1));
                Assert.That(sounds, Is.EqualTo(behindCover ? 0 : 1));
                Assert.That(manager.GetComponentData<Health>(boss).Current, Is.EqualTo(100f));
                if (bossType == typeof(FinaleBoss))
                    Assert.That(manager.GetComponentData<FinaleBoss>(boss).Health, Is.EqualTo(100f));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(root);
            }
        }

        private static PunchRequest Punch(World world, Entity player, float3 origin)
        {
            var manager = world.EntityManager;
            manager.SetComponentData(player, new PunchRequest
            {
                Origin = origin, Direction = math.forward(), Range = 10f, Radius = 1.15f, Damage = 10f, Strength = 90f,
                HasContactPose = true
            });
            manager.SetComponentEnabled<PunchRequest>(player, true);
            world.GetOrCreateSystem<PunchDetectionSystem>().Update(world.Unmanaged);
            return manager.GetComponentData<PunchRequest>(player);
        }

        private static Entity CreateEnemy(EntityManager manager, BlobAssetReference<Unity.Physics.Collider> collider, float3 position)
        {
            Entity enemy = manager.CreateEntity(typeof(Enemy), typeof(EnemyTier), typeof(EnemyLaunchState),
                typeof(Health), typeof(LocalTransform), typeof(PhysicsCollider), typeof(ExternalImpulse), typeof(DamageRequest),
                typeof(PunchAimAssistTarget));
            manager.SetComponentData(enemy, LocalTransform.FromPosition(position));
            manager.SetComponentData(enemy, new Health { Current = 5f, Max = 5f });
            manager.SetComponentData(enemy, new PhysicsCollider { Value = collider });
            manager.SetComponentEnabled<ExternalImpulse>(enemy, false);
            manager.SetComponentEnabled<DamageRequest>(enemy, false);
            return enemy;
        }

        private static RigidBody Body(Entity entity, BlobAssetReference<Unity.Physics.Collider> collider, float3 position)
            => new RigidBody
            {
                Entity = entity, Collider = collider, WorldFromBody = new RigidTransform(quaternion.identity, position),
                Scale = 1f
            };
    }
}
