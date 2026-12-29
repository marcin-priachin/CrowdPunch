using System;
using System.Collections.Generic;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.InputBridge;
using CrowdPunch.Systems.AI;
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
using Object = UnityEngine.Object;

namespace CrowdPunch.Tests
{
    public sealed class ObstacleGeometryTests
    {
        private static IEnumerable<string> Scenes() => AssetDatabase.FindAssets("t:Scene", new[] { "Assets/CrowdPunch/Scenes" })
            .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p);

        [TestCase(4)]
        public void Barricade006_WideGateFitsTaperedBorders(int level)
        {
            var scene = EditorSceneManager.OpenPreviewScene(
                $"Assets/CrowdPunch/Scenes/Campaign/Campaign_{level:00}/Campaign_{level:00} Sub Scene.unity");
            var origin = new GameObject("Gate jamb validation origin");
            try
            {
                var roots = scene.GetRootGameObjects();
                var gate = roots.SelectMany(r => r.GetComponentsInChildren<BarricadeAuthoring>()).Single();
                var jambs = roots.SelectMany(r => r.GetComponentsInChildren<SolidObstacleAuthoring>())
                    .Where(s => s.name.StartsWith("Gate terrain ")).Select(s => s.GetComponentInChildren<MeshFilter>())
                    .OrderBy(s => s.transform.position.x).ToArray();
                var bounds = new Bounds(gate.transform.position, gate.size);
                Assert.That(jambs.Length, Is.EqualTo(2));
                Assert.That(jambs[0].GetComponent<MeshRenderer>().bounds.max.x, Is.EqualTo(bounds.min.x).Within(.001f));
                Assert.That(jambs[1].GetComponent<MeshRenderer>().bounds.min.x, Is.EqualTo(bounds.max.x).Within(.001f));
                foreach (var piece in gate.GetComponentsInChildren<VillageGatePieceAuthoring>().Where(p => p.kind <= 1))
                {
                    var artwork = piece.GetComponent<MeshRenderer>().bounds;
                    Assert.That(artwork.min.x, Is.GreaterThanOrEqualTo(bounds.min.x - .001f), piece.name);
                    Assert.That(artwork.max.x, Is.LessThanOrEqualTo(bounds.max.x + .001f), piece.name);
                }
                using var terrain = SolidObstacleGeometry.CreateCollider(origin.transform, jambs);
                foreach (int side in new[] { -1, 1 })
                {
                    var start = new float3(bounds.center.x + side * (bounds.extents.x + .02f), bounds.center.y, bounds.min.z - .5f);
                    Assert.True(terrain.Value.CastRay(new RaycastInput
                        { Start = start, End = start + new float3(0, 0, 2.5f), Filter = CollisionFilter.Default }, out Unity.Physics.RaycastHit _));
                }
                using var player = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f });
                var opening = new float3(bounds.center.x, bounds.min.y + .52f, bounds.min.z - 1);
                Assert.False(terrain.Value.CastCollider(new ColliderCastInput(player, opening, opening + new float3(0, 0, 3.5f)), out ColliderCastHit _));
            }
            finally { Object.DestroyImmediate(origin); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(13, 1)]
        [TestCase(22, 2)]
        [TestCase(34, 3)]
        [TestCase(42, 4)]
        [TestCase(56, 5)]
        [TestCase(62, 6)]
        [TestCase(74, 7)]
        public void Barricade006_EveryRoomSealsGateSidesAndOpensAfterDestruction(int level, int gateCount)
        {
            var scene = EditorSceneManager.OpenPreviewScene(
                $"Assets/CrowdPunch/Scenes/Campaign/Campaign_{level:00}/Campaign_{level:00} Sub Scene.unity");
            var origin = new GameObject("Gate terrain validation origin");
            try
            {
                var roots = scene.GetRootGameObjects();
                var arena = roots.SelectMany(r => r.GetComponentsInChildren<ArenaAuthoring>()).Single();
                var floor = roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>())
                    .Single(r => r.name == "Continuous Convex Floor").bounds;
                var gates = roots.SelectMany(r => r.GetComponentsInChildren<BarricadeAuthoring>()).ToArray();
                var sides = roots.SelectMany(r => r.GetComponentsInChildren<SolidObstacleAuthoring>())
                    .Where(s => s.name.StartsWith("Gate terrain")).ToArray();
                Assert.That(gates.Length, Is.EqualTo(gateCount));
                Assert.That(sides.Length, Is.EqualTo(gateCount * 2));
                using var terrain = SolidObstacleGeometry.CreateCollider(origin.transform,
                    sides.SelectMany(s => s.GetComponentsInChildren<MeshFilter>()).ToArray());
                using var player = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f });
                foreach (var gate in gates)
                {
                    Assert.That(gate.size.x, Is.EqualTo(2));
                    float3 position = gate.transform.position;
                    using var intact = Unity.Physics.BoxCollider.Create(new BoxGeometry
                        { Size = gate.size, Orientation = quaternion.identity, BevelRadius = .02f });
                    // Scan the entire room, including the wall/perimeter joins. This uses
                    // the visible meshes through the same collision construction as baking.
                    for (float x = floor.min.x + .5f; x <= floor.max.x - .5f; x += .2f)
                    {
                        float3 start = new float3(x, arena.GroundSurfaceHeight + .52f, position.z - 4);
                        float3 end = start + new float3(0, 0, 9);
                        bool blocked = terrain.Value.CastCollider(new ColliderCastInput(player, start, end), out ColliderCastHit _)
                            || intact.Value.CastCollider(new ColliderCastInput(player, start - position, end - position), out ColliderCastHit _);
                        Assert.True(blocked, $"Level {level}, {gate.name}: bypass at x={x}");
                    }
                    // The square inner ends meet the gate, even for a zero-radius ray
                    // next to either jamb and across several player-height samples.
                    foreach (int side in new[] { -1, 1 })
                    foreach (float height in new[] { .05f, .52f, 1.5f })
                    {
                        float3 start = new float3(position.x + side * (gate.size.x * .5f + .01f),
                            arena.GroundSurfaceHeight + height, position.z - 4);
                        Assert.True(terrain.Value.CastRay(new RaycastInput
                            { Start = start, End = start + new float3(0, 0, 9), Filter = CollisionFilter.Default }, out Unity.Physics.RaycastHit _),
                            $"Level {level}, {gate.name}: open jamb on side {side} at height {height}");
                    }
                    float3 opening = new float3(position.x, arena.GroundSurfaceHeight + .52f, position.z - 4);
                    Assert.False(terrain.Value.CastCollider(new ColliderCastInput(player, opening, opening + new float3(0, 0, 9)), out ColliderCastHit _),
                        $"Level {level}, {gate.name}: terrain blocks the destroyed gate's opening");
                }
            }
            finally { Object.DestroyImmediate(origin); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void Vision004_NavigationCoversLowProtrusionsWithoutBlockingOnOverheadCanopy()
        {
            var low = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                low.transform.position = new Vector3(2, .5f, 0); low.transform.localScale = new Vector3(2, 1, 2);
                canopy.transform.position = new Vector3(0, 6, 0); canopy.transform.localScale = new Vector3(20, 2, 20);
                var footprint = new NavigationRectangle { Minimum = new float2(-1), Maximum = new float2(1) };
                footprint = SolidObstacleGeometry.ExpandNavigationFootprint(footprint, low.GetComponent<MeshFilter>(), 0, 2);
                footprint = SolidObstacleGeometry.ExpandNavigationFootprint(footprint, canopy.GetComponent<MeshFilter>(), 0, 2);
                Assert.That(footprint.Minimum, Is.EqualTo(new float2(-1)));
                Assert.That(footprint.Maximum, Is.EqualTo(new float2(3, 1)));
            }
            finally { Object.DestroyImmediate(low); Object.DestroyImmediate(canopy); }
        }

        [Test]
        public void Vision004_LevelEightRockCutoutHasAPhysicalNavigationExit()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/CrowdPunch/Scenes/Campaign/Campaign_08/Campaign_08 Sub Scene.unity");
            try
            {
                var solid = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SolidObstacleAuthoring>())
                    .Single(o => o.transform.position.x < 0);
                using var rock = SolidObstacleGeometry.CreateCollider(solid.transform, solid.GetComponentsInChildren<MeshFilter>());
                using var body = Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry
                    { Radius = .5f, Vertex0 = new float3(0, -.5f, 0), Vertex1 = new float3(0, .5f, 0) });
                float3 center = solid.transform.position;
                float2 halfSize = (float2)solid.Size * .5f;
                using var rectangles = new Unity.Collections.NativeArray<NavigationRectangle>(new[] { new NavigationRectangle
                    { Minimum = center.xz - halfSize, Maximum = center.xz + halfSize } }, Unity.Collections.Allocator.Temp);
                using var grid = NavigationGridConstruction.Build(new float2(-44), new float2(44), 1,
                    new float3(.62f, .97f, 1.62f), rectangles, Unity.Collections.Allocator.Persistent);
                using var physicsOwner = new PhysicsWorld(1, 0, 0); var physics = physicsOwner;
                var bodies = physics.StaticBodies;
                bodies[0] = new RigidBody { Collider = rock,
                    WorldFromBody = new RigidTransform(quaternion.identity, solid.transform.position), Scale = 1 };
                physics.CollisionWorld.BuildBroadphase(ref physics, .02f, float3.zero, true);
                using var world = new World("Level eight physical cutout");
                var enemy = world.EntityManager.CreateEntity(typeof(Enemy));
                var system = world.GetOrCreateSystem<EnemyNavigationSystem>();
                var enemies = world.Unmanaged.ResolveSystemStateRef(system).GetComponentLookup<Enemy>(true);
                var pose = LocalTransform.FromPosition(new float3(center.x - 3, 0, center.z - 4));
                Assert.That(NavigationGeometry.Anchor(ref grid.Value, pose.Position.xz, 0), Is.LessThan(0));
                Assert.False(NavigationGeometry.TryEscape(ref grid.Value, pose.Position.xz, .5f, 0, out _));
                Assert.True(NavigationPhysicalEscape.TryFind(ref grid.Value, physics.CollisionWorld, enemy, pose,
                    new PhysicsCollider { Value = body }, enemies, 0, out float2 exit));
                Assert.That(NavigationGeometry.Anchor(ref grid.Value, exit, 0), Is.GreaterThanOrEqualTo(0));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCaseSource(nameof(Scenes))]
        public void Vision004_SavedObstacleSurfacesAndPerimeterContainment(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            var origin = new GameObject("Obstacle validation origin");
            try
            {
                var roots = scene.GetRootGameObjects();
                foreach (var solid in roots.SelectMany(r => r.GetComponentsInChildren<SolidObstacleAuthoring>()))
                {
                    var surfaces = solid.GetComponentsInChildren<MeshFilter>().Where(f => Visible(f)).ToArray();
                    Assert.That(surfaces.Length, Is.GreaterThan(0), solid.name);
                    using var collider = SolidObstacleGeometry.CreateCollider(solid.transform, surfaces);
                    var vertices = new List<float3>(); var triangles = new List<int3>();
                    foreach (var surface in surfaces)
                    {
                        int offset = vertices.Count;
                        vertices.AddRange(surface.sharedMesh.vertices.Select(v => (float3)solid.transform.InverseTransformPoint(surface.transform.TransformPoint(v))));
                        var indices = surface.sharedMesh.triangles;
                        for (int i = 0; i < indices.Length; i += 3) triangles.Add(new int3(indices[i], indices[i + 1], indices[i + 2]) + offset);
                    }
                    float3 min = vertices.Aggregate(new float3(float.PositiveInfinity), math.min);
                    float3 max = vertices.Aggregate(new float3(float.NegativeInfinity), math.max);
                    for (int axis = 0; axis < 2; axis++)
                    for (int height = 0; height < 3; height++)
                    for (int sample = 0; sample < 11; sample++)
                    {
                        int travel = axis == 0 ? 0 : 2, across = axis == 0 ? 2 : 0;
                        float3 start = (min + max) * .5f;
                        start.y = math.lerp(min.y, max.y, (height + .37f) / 3);
                        start[travel] = min[travel] - 1;
                        start[across] = math.lerp(min[across], max[across], (sample + .23f) / 11);
                        float3 end = start; end[travel] = max[travel] + 1;
                        float expected = float.PositiveInfinity;
                        foreach (var triangle in triangles)
                            expected = math.min(expected, TriangleHit(start, end - start, vertices[triangle.x], vertices[triangle.y], vertices[triangle.z]));
                        bool hit = collider.Value.CastRay(new RaycastInput { Start = start, End = end, Filter = CollisionFilter.Default }, out Unity.Physics.RaycastHit actual);
                        Assert.That(hit, Is.EqualTo(!float.IsPositiveInfinity(expected)), $"{solid.name}: ray {start} to {end}");
                        if (hit) Assert.That(actual.Fraction, Is.EqualTo(expected).Within(.0002f), solid.name);
                    }
                }

                var perimeters = roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>())
                    .Where(r => r.name.StartsWith("Perimeter ")).ToArray();
                if (path.Contains("/Campaign/") && path.EndsWith(" Sub Scene.unity"))
                    Assert.IsNotEmpty(perimeters, path);
                if (perimeters.Length == 0) return;
                using var boundary = PerimeterMesh(perimeters);
                using var capsule = Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry
                    { Radius = .5f, Vertex0 = -.5f * math.up(), Vertex1 = .5f * math.up() }, CollisionFilter.Default);
                using var sphere = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, CollisionFilter.Default);
                var aabb = boundary.Value.CalculateAabb();
                var arena = roots.SelectMany(r => r.GetComponentsInChildren<ArenaAuthoring>()).Single();
                float3 center = aabb.Center; center.y = arena.GroundSurfaceHeight + .52f;
                float length = math.length(aabb.Extents) * 2 + 5;
                for (int i = 0; i < 96; i++)
                {
                    float angle = (i + .31f) * math.PI * 2 / 96;
                    var end = center + new float3(math.cos(angle), 0, math.sin(angle)) * length;
                    RequireBoundary(boundary, sphere, center, end, angle);
                    RequireBoundary(boundary, capsule, center + .48f * math.up(), end + .48f * math.up(), angle);
                }
            }
            finally { Object.DestroyImmediate(origin); EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void RequireBoundary(BlobAssetReference<Unity.Physics.Collider> boundary,
            BlobAssetReference<Unity.Physics.Collider> body, float3 start, float3 end, float angle)
        {
            Assert.IsTrue(boundary.Value.CastCollider(new ColliderCastInput(body, start, end), out ColliderCastHit _),
                $"Open perimeter at angle {angle} for {body.Value.Type}");
        }

        private static BlobAssetReference<Unity.Physics.Collider> PerimeterMesh(MeshRenderer[] pieces)
        {
            using var vertices = new NativeList<float3>(Allocator.Temp);
            using var triangles = new NativeList<int3>(Allocator.Temp);
            foreach (var renderer in pieces)
            {
                var collider = renderer.GetComponent<UnityEngine.MeshCollider>();
                Assert.NotNull(collider, renderer.name);
                Assert.NotNull(collider.sharedMesh, renderer.name);
                Assert.IsTrue(collider.enabled && !collider.isTrigger, renderer.name);
                Assert.IsFalse(collider.convex, "A convex hull can fill a cutout.");
                Assert.AreEqual(1, renderer.GetComponents<UnityEngine.Collider>().Length, renderer.name);
                var mesh = collider.sharedMesh;
                var visual = renderer.GetComponent<MeshFilter>().sharedMesh;
                Assert.NotNull(visual, renderer.name);
                var matrix = collider.transform.localToWorldMatrix;
                var points = mesh.vertices.Select(v => (float3)matrix.MultiplyPoint3x4(v)).ToArray();
                var drawn = visual.vertices.Select(v => (float3)matrix.MultiplyPoint3x4(v)).ToArray();
                // CampaignBorderGeometry extends each joint by up to 12 cm to seal seams.
                foreach (var p in points) Assert.IsTrue(drawn.Any(v => math.distancesq(p, v) <= .121f * .121f), renderer.name);
                foreach (var v in drawn) Assert.IsTrue(points.Any(p => math.distancesq(p, v) <= .121f * .121f), renderer.name);
                int offset = vertices.Length;
                foreach (var point in points) vertices.Add(point);
                int[] indices = mesh.triangles;
                bool mirrored = matrix.determinant < 0;
                for (int j = 0; j < indices.Length; j += 3)
                    triangles.Add(new int3(indices[j], indices[j + (mirrored ? 2 : 1)],
                        indices[j + (mirrored ? 1 : 2)]) + offset);
            }
            return Unity.Physics.MeshCollider.Create(vertices.AsArray(), triangles.AsArray(), CollisionFilter.Default);
        }

        [TestCase("missing"), TestCase("convex"), TestCase("seam")]
        public void MediumAudit_Vision004_InvalidWallFailsContainment(string defect)
        {
            var wall = new GameObject("Perimeter test");
            var mesh = new Mesh { vertices = new[] { Vector3.zero, Vector3.up * 3, Vector3.right * 2 },
                triangles = new[] { 0, 1, 2 } };
            try
            {
                wall.AddComponent<MeshFilter>().sharedMesh = mesh;
                var pieces = new[] { wall.AddComponent<MeshRenderer>() };
                if (defect != "missing")
                {
                    var collider = wall.AddComponent<UnityEngine.MeshCollider>();
                    collider.sharedMesh = mesh;
                    collider.convex = defect == "convex";
                }
                if (defect != "seam")
                {
                    Assert.Throws<AssertionException>(() => { using var invalid = PerimeterMesh(pieces); });
                    return;
                }
                using var boundary = PerimeterMesh(pieces);
                using var sphere = Unity.Physics.SphereCollider.Create(new SphereGeometry { Radius = .5f }, CollisionFilter.Default);
                Assert.Throws<AssertionException>(() => RequireBoundary(boundary, sphere,
                    new float3(-1, .52f, -2), new float3(-1, .52f, 2), 0));
            }
            finally { Object.DestroyImmediate(wall); Object.DestroyImmediate(mesh); }
        }

        private static bool Visible(MeshFilter f)
        {
            var r = f.GetComponent<MeshRenderer>();
            return f.sharedMesh != null && r != null && r.enabled && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        }

        private static float TriangleHit(float3 start, float3 direction, float3 a, float3 b, float3 c)
        {
            float3 e1 = b - a, e2 = c - a, p = math.cross(direction, e2);
            float determinant = math.dot(e1, p);
            if (math.abs(determinant) < 1e-7f) return float.PositiveInfinity;
            float inverse = 1 / determinant;
            float3 t = start - a;
            float u = math.dot(t, p) * inverse;
            float3 q = math.cross(t, e1);
            float v = math.dot(direction, q) * inverse;
            float fraction = math.dot(e2, q) * inverse;
            return u >= 0 && v >= 0 && u + v <= 1 && fraction >= 0 && fraction <= 1 ? fraction : float.PositiveInfinity;
        }

        [TestCase(1f)] [TestCase(-1f)]
        public void Vision004_SeparatedTransformedMeshesKeepVisibleGap(float mirror)
        {
            var root = new GameObject("Two part obstacle");
            try
            {
                root.transform.position = new Vector3(11, -2, 7);
                foreach (float x in new[] { -2f, 2f })
                {
                    var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    part.transform.SetParent(root.transform, false);
                    part.transform.localPosition = new Vector3(x, 1, 0);
                    part.transform.localRotation = Quaternion.Euler(0, 23, 0);
                    part.transform.localScale = new Vector3(mirror, 2, .6f);
                }
                using var collider = SolidObstacleGeometry.CreateCollider(root.transform, root.GetComponentsInChildren<MeshFilter>());
                var ray = new RaycastInput { Start = new float3(0, 1, -3), End = new float3(0, 1, 3), Filter = CollisionFilter.Default };
                Assert.That(collider.Value.CastRay(ray), Is.False, "No bounding hull across the visible gap.");
                ray.Start = new float3(2, 1, -3); ray.End = new float3(2, 1, 3);
                Assert.That(collider.Value.CastRay(ray), Is.True, "Scaled/rotated/mirrored child remains solid.");
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(.5f)] [TestCase(7f)]
        public void Vision004_PlayerSweepUsesFloorAndPreservesVisualRootHeight(float rootHeight)
        {
            using var wall = Unity.Physics.BoxCollider.Create(new BoxGeometry
                { Center = new float3(0, -.25f, 0), Size = new float3(1, 1.5f, 10), Orientation = quaternion.identity });
            WithPlayerCollisionWorld(-1f, (world, bridge) =>
            {
                var system = world.GetOrCreateSystem<PlayerObstacleCollisionSystem>();
                bridge.PublishMovement(new Vector3(-3, rootHeight, 0), new Vector3(3, rootHeight, 0), .5f, .02f);
                system.Update(world.Unmanaged);
                Assert.That(bridge.ResolvedMovementPosition.x, Is.LessThan(-.98f));
                Assert.That(bridge.ResolvedMovementPosition.y, Is.EqualTo(rootHeight));
            }, Body(wall));
        }

        [Test]
        public void Player002_SlideKeepsTangentialSpeedAndStopsAtTheNextWall()
        {
            using var sideWall = Unity.Physics.BoxCollider.Create(new BoxGeometry
                { Center = new float3(0, 1, 0), Size = new float3(1, 2, 12), Orientation = quaternion.identity });
            using var endWall = Unity.Physics.BoxCollider.Create(new BoxGeometry
                { Center = new float3(-3, 1, 2.5f), Size = new float3(6, 2, 1), Orientation = quaternion.identity });
            WithPlayerCollisionWorld(0f, (world, bridge) =>
            {
                var system = world.GetOrCreateSystem<PlayerObstacleCollisionSystem>();
                var position = new Vector3(-1f, .5f, -3f);
                for (int step = 0; step < 20; step++)
                {
                    Vector3 target = position + new Vector3(.06f, 0f, .12f);
                    bridge.PublishMovement(position, target, .5f, .01f);
                    system.Update(world.Unmanaged);
                    position = bridge.ResolvedMovementPosition;
                    Assert.That(position.x, Is.EqualTo(-1f).Within(.022f));
                    Assert.That(position.z, Is.EqualTo(target.z).Within(.001f));
                }

                // Start within the first wall's cast tolerance so its tangent hit arrives first.
                position.x = -1.0005f;
                bridge.PublishMovement(position, position + Vector3.forward * 5f, .5f, .02f);
                system.Update(world.Unmanaged);
                position = bridge.ResolvedMovementPosition;
                Assert.That(position.z, Is.EqualTo(1.48f).Within(.005f));

                Vector3 escape = position + new Vector3(-1f, 0f, -1f);
                bridge.PublishMovement(position, escape, .5f, .02f);
                system.Update(world.Unmanaged);
                Assert.That(math.distance(bridge.ResolvedMovementPosition, escape), Is.LessThan(.001f));
            }, Body(sideWall), Body(endWall));
        }

        [Test]
        public void Player002_CommittedDashStopsAtBevelWithoutReversingOrBlockingEscape()
        {
            using var side = Unity.Physics.BoxCollider.Create(new BoxGeometry
            { Center = new float3(.5f, 1, 0), Size = new float3(1, 2, 12), Orientation = quaternion.identity });
            using var bevel = Unity.Physics.BoxCollider.Create(new BoxGeometry
            {
                Center = new float3(.353553f, 1, -.353553f), Size = new float3(1, 2, 12),
                Orientation = quaternion.RotateY(math.radians(45f))
            });
            WithPlayerCollisionWorld(0f, (world, bridge) =>
            {
                var system = world.GetOrCreateSystem<PlayerObstacleCollisionSystem>();
                var position = new Vector3(-2f, .5f, -1f);
                Vector3 step = Quaternion.Euler(0, 15, 0) * Vector3.right * (10f / 18f);
                for (int i = 0; i < 18; i++)
                {
                    bridge.PublishMovement(position, position + step, .5f, 1f / 60f);
                    system.Update(world.Unmanaged);
                    Vector3 resolved = bridge.ResolvedMovementPosition;
                    if (i >= 10) Assert.That(Vector3.Distance(position, resolved), Is.LessThan(.002f));
                    position = resolved;
                }
                Assert.That(position.x, Is.EqualTo(-.52f).Within(.01f));
                Assert.That(position.z, Is.EqualTo(.215f).Within(.01f));
                Vector3 escape = position + Vector3.left;
                bridge.PublishMovement(position, escape, .5f, 1f / 60f);
                system.Update(world.Unmanaged);
                Assert.That(math.distance(bridge.ResolvedMovementPosition, escape), Is.LessThan(.001f));
            }, Body(side), Body(bevel));
        }

        [Test]
        public void Player002_ResolvesMovementOnAFrameWithoutAFixedStep()
        {
            using var wall = Unity.Physics.BoxCollider.Create(new BoxGeometry
                { Center = new float3(0, 1, 0), Size = new float3(1, 2, 10), Orientation = quaternion.identity });
            WithPlayerCollisionWorld(0f, (world, bridge) =>
            {
                DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(world, typeof(FixedStepSimulationSystemGroup),
                    typeof(GamePrePhysicsGroup), typeof(PlayerObstacleCollisionSystem));
                var simulation = world.GetExistingSystemManaged<SimulationSystemGroup>();
                simulation.Update();

                float frameDuration = 1f / 144f;
                world.SetTime(new TimeData(frameDuration, frameDuration));
                uint sequence = bridge.PublishMovement(new Vector3(-1.1f, .5f, 0), new Vector3(-.9f, .5f, .1f), .5f, frameDuration);
                simulation.Update();

                Assert.That(bridge.ResolvedMovementSequence, Is.EqualTo(sequence));
                Assert.That(bridge.ResolvedMovementPosition.x, Is.EqualTo(-1.02f).Within(.005f));
                Assert.That(bridge.ResolvedMovementPosition.z, Is.EqualTo(.1f).Within(.001f));
            }, Body(wall));
        }

        private static RigidBody Body(BlobAssetReference<Unity.Physics.Collider> collider) => new RigidBody
        {
            Collider = collider,
            WorldFromBody = RigidTransform.identity,
            Scale = 1f
        };

        private static void WithPlayerCollisionWorld(float groundHeight, Action<World, PlayerEcsBridge> check, params RigidBody[] staticBodies)
        {
            var go = new GameObject("Player obstacle test");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            try
            {
                using var world = new World("Grounded player collision");
                using var physicsOwner = new PhysicsWorld(staticBodies.Length, 0, 0);
                var physics = physicsOwner;
                var bodies = physics.StaticBodies;
                for (int i = 0; i < staticBodies.Length; i++) bodies[i] = staticBodies[i];
                physics.CollisionWorld.BuildBroadphase(ref physics, .02f, float3.zero, true);
                var em = world.EntityManager;
                em.AddComponentData(em.CreateEntity(), new PhysicsWorldSingleton { PhysicsWorld = physics });
                em.AddComponentData(em.CreateEntity(), new ArenaGroundPlane { SurfaceHeight = groundHeight });
                bridge.PublishPlayerSnapshot(Vector3.zero, Vector3.forward, .5f);
                check(world, bridge);
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(go);
            }
        }
    }
}
