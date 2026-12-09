using CrowdPunch.Bakers;
using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class EnemyPerimeterContainmentTests
    {
        [TestCase(EnemyLaunchPhase.Active, false, false)]
        [TestCase(EnemyLaunchPhase.Launched, false, false)]
        [TestCase(EnemyLaunchPhase.Recovering, false, false)]
        [TestCase(EnemyLaunchPhase.Defeated, true, false)]
        [TestCase(EnemyLaunchPhase.Defeated, true, true)]
        public void Combat017FixedStepKeepsVisibleBodiesInsideEvenAboveTheWall(EnemyLaunchPhase phase, bool pendingRespawn, bool pooled)
        {
            using var geometry = ArenaPerimeterBaker.CreateGeometry(new Vector2[]
            {
                new(-10, -10), new(10, -10), new(10, 10), new(-10, 10)
            });
            using var world = new World("Arena perimeter");
            var em = world.EntityManager;
            em.AddComponentData(em.CreateEntity(), new ArenaPerimeter { Geometry = geometry });
            var enemy = em.CreateEntity(typeof(Enemy), typeof(EnemyLaunchState), typeof(EnemyPerimeterStep),
                typeof(LocalTransform), typeof(PhysicsVelocity), typeof(NavigationAgent), typeof(RespawnRequest));
            em.SetComponentData(enemy, new RespawnRequest { IsPooled = (byte)(pooled ? 1 : 0) });
            em.SetComponentEnabled<RespawnRequest>(enemy, pendingRespawn);
            em.SetComponentData(enemy, new EnemyLaunchState { Phase = phase });
            em.SetComponentData(enemy, new NavigationAgent { Radius = .5f });
            em.SetComponentData(enemy, LocalTransform.FromPosition(new float3(8, 6, 0)));
            world.GetOrCreateSystem<EnemyPerimeterCaptureSystem>().Update(world.Unmanaged);

            em.SetComponentData(enemy, LocalTransform.FromPosition(new float3(13, 5, 2)));
            em.SetComponentData(enemy, new PhysicsVelocity { Linear = new float3(250, -3, 100) });
            world.GetOrCreateSystem<EnemyPerimeterContainmentSystem>().Update(world.Unmanaged);

            var position = em.GetComponentData<LocalTransform>(enemy).Position;
            Assert.That(position.x, Is.EqualTo(pooled ? 13f : 9.475f).Within(.001f));
            Assert.That(position.y, Is.EqualTo(5f));
            Assert.That(em.GetComponentData<PhysicsVelocity>(enemy).Linear, Is.EqualTo(new float3(pooled ? 250 : 0, -3, 100)));
            Assert.That(em.GetComponentData<EnemyLaunchState>(enemy).Phase, Is.EqualTo(phase));
        }

        [Test]
        public void Combat017ConcaveWallStopsAnInsideToInsideCrossing()
        {
            using var geometry = ArenaPerimeterBaker.CreateGeometry(new Vector2[]
            {
                new(-5, -5), new(5, -5), new(5, 5), new(1, 5), new(1, 0), new(-1, 0), new(-1, 5), new(-5, 5)
            });
            float2 start = new(-3, 3);
            float2 end = new(3, 3);
            Assert.That(EnemyPerimeterContainmentSystem.TryContain(ref geometry.Value.Edges, start, ref end, .5f, out var normal), Is.True);
            Assert.That(end.x, Is.EqualTo(-1.525f).Within(.001f));
            Assert.That(normal, Is.EqualTo(new float2(1, 0)));

            end = new float2(-3, 4);
            Assert.That(EnemyPerimeterContainmentSystem.TryContain(ref geometry.Value.Edges, start, ref end, .5f, out _), Is.False);
        }

        [Test]
        public void Combat017AnEnemyAlreadyOutsideAClippedCornerReturnsInside()
        {
            using var geometry = ArenaPerimeterBaker.CreateGeometry(new Vector2[]
            {
                new(-5, -5), new(5, -5), new(5, 2), new(2, 5), new(-5, 5)
            });
            float2 end = new(8, 8);
            Assert.That(EnemyPerimeterContainmentSystem.TryContain(ref geometry.Value.Edges, end, ref end, .5f, out _), Is.True);
            Assert.That(end.x + end.y, Is.LessThan(7f));
            Assert.That(EnemyPerimeterContainmentSystem.TryContain(ref geometry.Value.Edges, end, ref end, .5f, out _), Is.False);
        }

        [Test]
        public void Combat017PresentationSystemsSortForWorldStartup()
        {
            using var world = new World("Arena perimeter presentation startup");
            DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world,
                typeof(GamePresentationGroup), typeof(EnemyAnimationSystem), typeof(EnemyAnimationGroundingSystem),
                typeof(EnemyArmorVisualSystem), typeof(EnemyTrailBoundsSystem), typeof(CharacterGroundShadowSystem),
                typeof(CombatFeedbackBridgeSystem), typeof(EnemyImpactVisualSystem), typeof(EnemyPerimeterVisualSystem));
            var group = world.GetExistingSystemManaged<GamePresentationGroup>();
            group.SortSystems();
            using var handles = group.GetAllSystems();
            var ordered = handles.AsArray().ToArray();
            int impact = System.Array.IndexOf(ordered, world.GetExistingSystem<EnemyImpactVisualSystem>());
            int perimeter = System.Array.IndexOf(ordered, world.GetExistingSystem<EnemyPerimeterVisualSystem>());
            Assert.That(impact, Is.GreaterThanOrEqualTo(0));
            Assert.That(perimeter, Is.GreaterThan(impact));
        }

        [Test]
        public void Combat017DefeatPoseCannotReachThroughTheWallWhileThePhysicsCenterIsInside()
        {
            using var geometry = ArenaPerimeterBaker.CreateGeometry(new Vector2[]
            {
                new(-27, -24), new(-23, -28), new(23, -28), new(27, -24),
                new(27, 24), new(23, 28), new(-23, 28), new(-27, 24)
            });
            float2 minimum = new(-29.184f, -17.3f);
            float2 maximum = new(-26.1f, -16.2f);
            float2 offset = EnemyPerimeterVisualGeometry.InsideOffset(ref geometry.Value, minimum, maximum);
            Assert.That(minimum.x + offset.x, Is.EqualTo(-26.984f).Within(.002f));
            Assert.That(offset.y, Is.Zero.Within(.0001f));
            Assert.That(EnemyPerimeterVisualGeometry.InsideOffset(ref geometry.Value, minimum + offset, maximum + offset),
                Is.EqualTo(float2.zero));
        }

        [Test]
        public void Combat017VisualEnvelopeClearsBothWallsAtACorner()
        {
            using var geometry = ArenaPerimeterBaker.CreateGeometry(new Vector2[]
            {
                new(-10, -10), new(10, -10), new(10, 10), new(-10, 10)
            });
            float2 minimum = new(8f, 9f), maximum = new(10.5f, 11.5f);
            float2 offset = EnemyPerimeterVisualGeometry.InsideOffset(ref geometry.Value, minimum, maximum);
            Assert.That(maximum.x + offset.x, Is.LessThan(10f));
            Assert.That(maximum.y + offset.y, Is.LessThan(10f));
            Assert.That(EnemyPerimeterVisualGeometry.InsideOffset(ref geometry.Value, minimum + offset, maximum + offset),
                Is.EqualTo(float2.zero));
        }

        [Test]
        public void Combat017VisualEnvelopeCannotSpanAConcaveNotch()
        {
            using var geometry = ArenaPerimeterBaker.CreateGeometry(new Vector2[]
            {
                new(-5, -5), new(5, -5), new(5, 5), new(1, 5), new(1, 0), new(-1, 0), new(-1, 5), new(-5, 5)
            });
            float2 minimum = new(-3, .5f), maximum = new(4, 1.5f);
            float2 offset = EnemyPerimeterVisualGeometry.InsideOffset(ref geometry.Value, minimum, maximum);
            Assert.That(maximum.y + offset.y, Is.LessThan(0f));
            Assert.That(EnemyPerimeterVisualGeometry.InsideOffset(ref geometry.Value, minimum + offset, maximum + offset),
                Is.EqualTo(float2.zero));
            Assert.That(EnemyPerimeterVisualGeometry.InsideOffset(ref geometry.Value, new float2(-3, -3), new float2(3, -2)),
                Is.EqualTo(float2.zero));
        }
    }
}
