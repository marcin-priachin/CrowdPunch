using System.Reflection;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.InputBridge;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEditor;
using UnityEngine;
using BoxCollider = Unity.Physics.BoxCollider;
using SphereCollider = Unity.Physics.SphereCollider;

namespace CrowdPunch.Tests
{
    public sealed class PlayerPunchApproachTests
    {
        [Test]
        public void Loop006_LevelUnloadDropsPendingInputAndGatesHybridCollision()
        {
            using var physics = new PhysicsWorld(0, 0, 0);
            using var world = new World("Level unload recovery");
            world.EntityManager.CreateSingleton(new PhysicsWorldSingleton { PhysicsWorld = physics });
            var prePhysics = world.GetOrCreateSystemManaged<GamePrePhysicsGroup>();
            var movement = world.GetOrCreateSystem<PlayerObstacleCollisionSystem>();
            var previousWorld = World.DefaultGameObjectInjectionWorld;
            PlayerBridgeRegistry.TryGetBridge(out var previousBridge);
            var root = new GameObject("Level unload player");
            var bridge = root.AddComponent<PlayerEcsBridge>();
            var clock = root.AddComponent<FeedbackTimeController>();
            float previousTimeScale = Time.timeScale;
            const BindingFlags privateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                World.DefaultGameObjectInjectionWorld = world;
                PlayerBridgeRegistry.Register(bridge);
                typeof(FeedbackTimeController).GetMethod("Awake", privateInstance).Invoke(clock, null);
                bridge.PublishMovement(float3.zero, new float3(1f, 0f, 0f), .5f, .02f);
                bridge.PublishPunch(Vector3.zero, Vector3.forward, 1f, 6f, 1f, 0f, 1f, 0f);
                Assert.That(prePhysics.CanQueryPhysicsWorld, Is.True);

                typeof(GauntletSequence).GetMethod("PrepareForLevelUnload", BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, null);
                Assert.That(bridge.HasPendingMovement, Is.False);
                Assert.That(bridge.HasPendingPunch, Is.False);
                Assert.That(prePhysics.CanQueryPhysicsWorld, Is.False);

                FeedbackTimeController.SetMenuPreview(true);
                prePhysics.Update(); // The first physics tick would rebuild even in the preview.
                var end = new float3(1f, 0f, 0f);
                bridge.PublishMovement(float3.zero, end, .5f, .02f);
                movement.Update(world.Unmanaged);
                Assert.That(bridge.HasPendingMovement, Is.True, "The preview must not read the collision world.");

                FeedbackTimeController.SetMenuPreview(false);
                movement.Update(world.Unmanaged);
                Assert.That(bridge.HasPendingMovement, Is.False);
                Assert.That(bridge.Position, Is.EqualTo(end));
            }
            finally
            {
                typeof(FeedbackTimeController).GetMethod("OnDisable", privateInstance).Invoke(clock, null);
                Time.timeScale = previousTimeScale;
                PlayerBridgeRegistry.Unregister(bridge);
                if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
                World.DefaultGameObjectInjectionWorld = previousWorld;
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(4f, 2.4f)]
        [TestCase(1.6f, 0f)]
        [TestCase(.9f, 0f)]
        [TestCase(.3f, 0f)]
        public void Player012_OnlyClosesMissingDistanceToEnemySurface(float enemyDistance, float expected)
        {
            using var collider = SphereCollider.Create(new SphereGeometry { Radius = .5f });
            var body = new RigidBody
            {
                Collider = collider,
                WorldFromBody = new RigidTransform(quaternion.identity, new float3(0, .5f, enemyDistance)),
                Scale = 1f
            };

            float3 move = PunchDetectionSystem.ContactApproach(body, float3.zero, new float3(0, 2f, 1f));
            Assert.That(move.x, Is.Zero);
            Assert.That(move.y, Is.Zero);
            Assert.That(move.z, Is.EqualTo(expected).Within(.0001f));
        }

        [TestCase(false, 4f)]
        [TestCase(true, 1.23f)]
        public void Player005_Player012_DashPunchApproachesWithoutSpendingDashTravel(bool blocked, float expectedApproach)
        {
            using var collider = BoxCollider.Create(new BoxGeometry
            {
                Orientation = quaternion.identity,
                Size = new float3(20f, 2f, .5f)
            });
            using var physicsOwner = new PhysicsWorld(blocked ? 1 : 0, 0, 0);
            var physics = physicsOwner;
            if (blocked)
            {
                var bodies = physics.StaticBodies;
                bodies[0] = new RigidBody
                {
                    Collider = collider,
                    WorldFromBody = new RigidTransform(quaternion.identity, new float3(0, 1f, 2f)),
                    Scale = 1f
                };
                physics.CollisionWorld.BuildBroadphase(ref physics, .02f, float3.zero);
            }

            using var world = new World("Dash punch approach");
            var manager = world.EntityManager;
            var player = manager.CreateEntity(typeof(PlayerSnapshot), typeof(PlayerHealthSnapshot), typeof(PunchRequest));
            manager.CreateSingleton(new PhysicsWorldSingleton { PhysicsWorld = physics });
            var movement = world.GetOrCreateSystem<PlayerObstacleCollisionSystem>();

            PlayerBridgeRegistry.TryGetBridge(out var previous);
            var root = new GameObject("Dash punch player");
            var settings = ScriptableObject.CreateInstance<PlayerMovementSettings>();
            try
            {
                using var serialized = new SerializedObject(settings);
                serialized.FindProperty("playerRadius").floatValue = .5f;
                serialized.FindProperty("dashDuration").floatValue = 1f;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var controller = root.AddComponent<PlayerController>();
                var bridge = root.GetComponent<PlayerEcsBridge>();
                PlayerBridgeRegistry.Register(bridge);
                ControllerField("settings").SetValue(controller, settings);
                Tick(controller, "Awake");
                Tick(controller, "OnEnable");
                Tick(controller, "Start");
                ControllerField("dashActive").SetValue(controller, true);
                ControllerField("dashDirection").SetValue(controller, Vector3.right);
                var dashTime = ControllerField("dashTimeRemaining");
                dashTime.SetValue(controller, settings.DashDuration);
                Tick(controller, "Update");
                movement.Update(world.Unmanaged);
                float3 dashPosition = bridge.Position;
                float budget = (float)dashTime.GetValue(controller);
                Assert.That(controller.IsDashing, Is.True);

                bridge.PublishPunch(root.transform.position, Vector3.forward, 1f, 6f, 1f, 0f, 1f, 0f);
                bridge.SetPunchContactPose(root.transform.position + Vector3.forward);
                world.GetOrCreateSystem<PlayerBridgeSystem>().Update(world.Unmanaged);
                var request = manager.GetComponentData<PunchRequest>(player);
                Assert.That(request.HasContactPose, Is.True);

                request.IsResolved = true;
                request.ApproachDisplacement = new float3(0f, 0f, 4f);
                manager.SetComponentData(player, request);
                world.GetOrCreateSystem<PlayerPunchApproachSystem>().Update(world.Unmanaged);
                Tick(controller, "LateUpdate");

                float3 corrected = bridge.Position;
                Assert.That(corrected.x, Is.EqualTo(dashPosition.x));
                Assert.That(corrected.y, Is.EqualTo(dashPosition.y));
                Assert.That(corrected.z, Is.EqualTo(expectedApproach).Within(.002f));
                Assert.That((float3)root.transform.position, Is.EqualTo(corrected));
                Assert.That(manager.GetComponentData<PlayerSnapshot>(player).Position, Is.EqualTo(corrected));
                Assert.That(controller.IsDashing, Is.True);
                Assert.That(controller.DashDirection, Is.EqualTo(Vector3.right));
                Assert.That(dashTime.GetValue(controller), Is.EqualTo(budget));

                float expectedStep = Mathf.Min(Time.deltaTime, budget) * settings.DashDistance / settings.DashDuration;
                Tick(controller, "Update");
                Assert.That(bridge.MovementStart, Is.EqualTo(corrected));
                Assert.That(bridge.MovementEnd.x, Is.EqualTo(corrected.x + expectedStep).Within(.0001f));
                Assert.That(bridge.MovementEnd.z, Is.EqualTo(corrected.z));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(root.GetComponent<PlayerEcsBridge>());
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(settings);
            }
        }

        private static FieldInfo ControllerField(string name) => typeof(PlayerController)
            .GetField(name, BindingFlags.NonPublic | BindingFlags.Instance);

        private static void Tick(PlayerController controller, string method) => typeof(PlayerController)
            .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(controller, null);
    }
}
