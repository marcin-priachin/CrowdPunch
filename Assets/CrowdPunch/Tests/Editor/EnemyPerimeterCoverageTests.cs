using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using CrowdPunch.Authoring;
using CrowdPunch.Bakers;
using CrowdPunch.Components;
using CrowdPunch.Systems.Physics;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Collections;
using Unity.Deformations;
using Unity.Entities;
using Unity.Entities.Hybrid.Baking;
using Unity.Mathematics;
using PhysicsVelocity = Unity.Physics.PhysicsVelocity;
using Unity.Rendering;
using Unity.Scenes;
using Unity.Transforms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class EnemyPerimeterCoverageTests
    {
        [TestCase("Campaign", 81)]
        [TestCase("Gauntlets", 34)]
        public void Combat017EveryAuthoredArenaEdgeContainsBodiesAndTheirVisibleEnvelope(string directory, int minimumCount)
        {
            var levelPaths = AssetDatabase.FindAssets("t:Scene", new[] { $"Assets/CrowdPunch/Scenes/{directory}" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => Regex.IsMatch(path, @"/(Campaign|Gauntlet)_\d+\.unity$"))
                .OrderBy(path => path).ToArray();
            Assert.That(levelPaths.Length, Is.GreaterThanOrEqualTo(minimumCount));
            foreach (string path in levelPaths)
            {
                var level = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    var layouts = level.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SubScene>())
                        .Where(subscene => subscene.AutoLoadScene && subscene.SceneAsset != null)
                        .Select(subscene => AssetDatabase.GetAssetPath(subscene.SceneAsset)).ToArray();
                    Assert.That(layouts, Has.Length.EqualTo(1), path);
                    AssertArena(layouts[0]);
                }
                finally { EditorSceneManager.ClosePreviewScene(level); }
            }
        }

        [Test]
        public void Combat017NavigationValidationArenaUsesItsWallAlignedRectangle()
        {
            var scene = EditorSceneManager.OpenPreviewScene("Assets/CrowdPunch/Scenes/NavigationValidation/NavigationValidationGeometry.unity");
            try
            {
                var arena = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ArenaAuthoring>()).Single();
                Assert.That(arena.UseSpacingAsPerimeter, Is.True);
                float2 center = ((float3)arena.transform.position + arena.SpacingCenterOffset).xz;
                float2 half = arena.SpacingSize.xz * .5f;
                AssertEdges(new Vector2[] { center - half, center + new float2(half.x, -half.y),
                    center + half, center + new float2(-half.x, half.y) }, "Navigation validation");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void Combat017BakedEnemyPrefabsKeepTheirLaunchAndDefeatPosesInside()
        {
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/CrowdPunch/Prefabs" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<GameObject>)
                .Where(prefab => prefab != null && prefab.GetComponent<EnemyAuthoring>() != null).ToArray();
            Assert.That(prefabs.Length, Is.GreaterThanOrEqualTo(17));
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                using var blobs = new BlobAssetStore(128);
                using var world = new World("Baked enemy perimeter coverage");
                BakePrefabs(world, blobs, prefabs.Select(prefab => (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene)).ToArray());
                var em = world.EntityManager;
                using var bodies = em.CreateEntityQuery(typeof(Enemy));
                using var bodyEntities = bodies.ToEntityArray(Allocator.Temp);
                Assert.That(bodyEntities.Length, Is.EqualTo(prefabs.Length));
                foreach (var body in bodyEntities)
                {
                    Assert.That(em.HasComponent<EnemyPerimeterStep>(body), Is.True, em.GetName(body));
                    Assert.That(em.HasComponent<EnemyPerimeterVisualOffset>(body), Is.True, em.GetName(body));
                }

                using var rendered = em.CreateEntityQuery(typeof(EnemyVisualOwner), typeof(MaterialMeshInfo));
                using var rendererEntities = rendered.ToEntityArray(Allocator.Temp);
                var parts = new List<RendererPart>();
                foreach (var entity in rendererEntities)
                {
                    var owner = em.GetComponentData<EnemyVisualOwner>(entity).Value;
                    string name = em.GetName(owner);
                    Assert.That(em.HasComponent<EnemyPerimeterRenderer>(entity), Is.True, name);
                    var animation = em.GetComponentData<EnemyPerimeterRenderer>(entity).Animation;
                    Assert.That(em.HasBuffer<SkinMatrix>(animation), Is.True, name);
                    Assert.That(em.GetComponentData<EnemyTrailVisual>(animation).Probes.Value.BoneBounds.Length, Is.Positive, name);
                    parts.Add(new RendererPart(entity, owner, animation, em.GetComponentData<LocalToWorld>(entity)));
                }
                Assert.That(parts.Select(part => part.Owner).Distinct().Count(), Is.EqualTo(prefabs.Length));

                var arena = em.CreateEntity(typeof(ArenaPerimeter));
                var capture = world.GetOrCreateSystem<EnemyPerimeterCaptureSystem>();
                var physics = world.GetOrCreateSystem<EnemyPerimeterContainmentSystem>();
                var presentation = world.GetOrCreateSystem<EnemyPerimeterVisualSystem>();
                // Authored defeat and flying samples are exercised through the real bake and presentation job.
                foreach (string layout in new[] { "Campaign_23", "Campaign_40", "Campaign_52" })
                {
                    string path = $"Assets/CrowdPunch/Scenes/Campaign/{layout}/{layout} Sub Scene.unity";
                    using var geometry = ArenaPerimeterBaker.CreateGeometry(ReadOutline(path));
                    em.SetComponentData(arena, new ArenaPerimeter { Geometry = geometry });
                    ref var data = ref geometry.Value;
                    foreach (int motion in new[] { EnemyAnimationSamples.FlyingMotion, EnemyAnimationSamples.ImpactMotion })
                    foreach (float rotation in new[] { 0f, math.PI * .5f })
                    {
                        int edgeIndex = motion == EnemyAnimationSamples.FlyingMotion ? 0 : data.Edges.Length / 2;
                        var edge = data.Edges[edgeIndex];
                        float2 normal = new(edge.Tangent.y, -edge.Tangent.x);
                        float2 middle = edge.Start + edge.Tangent * edge.Length * .5f;
                        float2 target = middle + normal * 1.5f;
                        var phase = motion == EnemyAnimationSamples.FlyingMotion ? EnemyLaunchPhase.Launched : EnemyLaunchPhase.Defeated;
                        foreach (var body in bodyEntities)
                        {
                            var position = em.GetComponentData<LocalTransform>(body);
                            position.Position = new float3(middle.x - normal.x, 6f, middle.y - normal.y);
                            em.SetComponentData(body, position);
                            em.SetComponentData(body, new EnemyLaunchState { Phase = phase });
                            em.SetComponentData(body, new RespawnRequest());
                            em.SetComponentEnabled<RespawnRequest>(body, phase == EnemyLaunchPhase.Defeated);
                        }
                        capture.Update(world.Unmanaged);
                        foreach (var body in bodyEntities)
                        {
                            var position = em.GetComponentData<LocalTransform>(body);
                            position.Position.xz = target;
                            em.SetComponentData(body, position);
                            em.SetComponentData(body, new PhysicsVelocity { Linear = new float3(normal.x * 250f, 0, normal.y * 250f) });
                        }
                        physics.Update(world.Unmanaged);
                        foreach (var body in bodyEntities)
                        {
                            var pose = em.GetComponentData<LocalTransform>(body);
                            Assert.That(math.dot(pose.Position.xz - middle, normal), Is.LessThan(0f), $"{layout}: {em.GetName(body)}");
                        }
                        float3x3 facing = new(quaternion.RotateY(rotation));
                        foreach (var part in parts)
                        {
                            var animation = em.GetComponentData<EnemyAnimation>(part.Animation);
                            ref var samples = ref animation.Samples.Value;
                            var skin = em.GetBuffer<SkinMatrix>(part.Animation);
                            skin.ResizeUninitialized(samples.BoneCount);
                            int start = ((motion + 1) * samples.FrameCount - 1) * samples.BoneCount;
                            for (int bone = 0; bone < skin.Length; bone++)
                                skin[bone] = new SkinMatrix { Value = samples.Matrices[start + bone] };
                            var matrix = math.mul(new float4x4(facing, new float3(target.x, 0, target.y)), part.Original.Value);
                            em.SetComponentData(part.Entity, new LocalToWorld { Value = matrix });
                            em.SetComponentData(part.Entity, new EnemyPerimeterRenderer { Animation = part.Animation });
                        }
                        presentation.Update(world.Unmanaged);
                        em.CompleteAllTrackedJobs();
                        AssertVisiblePoses(em, parts, ref data, layout);
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void AssertArena(string path) => AssertEdges(ReadOutline(path), path);

        private static Vector2[] ReadOutline(string path)
        {
            var layout = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var floor = layout.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshCollider>())
                    .Single(collider => collider.name is "Continuous Convex Floor" or "Continuous Round Floor");
                return floor.name == "Continuous Round Floor" ? ArenaPerimeterGeometry.RoundCourtOutline(floor)
                    : ArenaPerimeterGeometry.FloorOutline(floor);
            }
            finally { EditorSceneManager.ClosePreviewScene(layout); }
        }

        private static void AssertEdges(Vector2[] outline, string name)
        {
            using var geometry = ArenaPerimeterBaker.CreateGeometry(outline);
            ref var arena = ref geometry.Value;
            for (int i = 0; i < arena.Edges.Length; i++)
            {
                var edge = arena.Edges[i];
                float2 normal = new(edge.Tangent.y, -edge.Tangent.x);
                float2 middle = edge.Start + edge.Tangent * edge.Length * .5f;
                float2 end = middle + normal * 6f;
                string context = $"{name} perimeter edge {i + 1}";
                Assert.That(EnemyPerimeterContainmentSystem.TryContain(ref arena.Edges, middle - normal, ref end, .5f, out _), Is.True, context);
                Assert.That(math.dot(end - middle, normal), Is.LessThan(-.5f), context);

                float2 center = middle + normal * .5f;
                float2 half = new(2.5f, 1.5f);
                float2 offset = EnemyPerimeterVisualGeometry.InsideOffset(ref arena, center - half, center + half);
                Assert.That(EnemyPerimeterVisualGeometry.Fits(ref arena.Edges, center + offset, half), Is.True, context);
            }
        }

        private static void AssertVisiblePoses(EntityManager em, List<RendererPart> parts,
            ref ArenaPerimeterGeometryData arena, string layout)
        {
            var envelopes = new Dictionary<Entity, (float2 min, float2 max)>();
            foreach (var part in parts)
            {
                var matrix = em.GetComponentData<LocalToWorld>(part.Entity).Value;
                var skin = em.GetBuffer<SkinMatrix>(part.Animation, true);
                ref var probes = ref em.GetComponentData<EnemyTrailVisual>(part.Animation).Probes.Value.Vertices;
                if (!envelopes.TryGetValue(part.Owner, out var envelope))
                    envelope = (new float2(float.PositiveInfinity), new float2(float.NegativeInfinity));
                for (int i = 0; i < probes.Length; i++)
                {
                    var vertex = probes[i];
                    float4 point = new(vertex.Position, 1);
                    float3 posed = math.mul(skin[vertex.Bones.x].Value, point) * vertex.Weights.x
                        + math.mul(skin[vertex.Bones.y].Value, point) * vertex.Weights.y
                        + math.mul(skin[vertex.Bones.z].Value, point) * vertex.Weights.z
                        + math.mul(skin[vertex.Bones.w].Value, point) * vertex.Weights.w;
                    float2 position = math.transform(matrix, posed).xz;
                    envelope.min = math.min(envelope.min, position);
                    envelope.max = math.max(envelope.max, position);
                }
                envelopes[part.Owner] = envelope;
            }
            foreach (var pair in envelopes)
            {
                var (min, max) = pair.Value;
                Assert.That(EnemyPerimeterVisualGeometry.Fits(ref arena.Edges, (max + min) * .5f, (max - min) * .5f),
                    Is.True, $"{layout}: {em.GetName(pair.Key)}");
            }
        }

        private static void BakePrefabs(World world, BlobAssetStore blobs, GameObject[] objects)
        {
            // Entities exposes scene-streaming at runtime. Isolate its editor baker so the test audits the real prefab bake without opening Play Mode.
            var assembly = typeof(PostBakingSystemGroup).Assembly;
            var utility = assembly.GetType("Unity.Entities.BakingUtility", true);
            var settingsType = assembly.GetType("Unity.Entities.BakingSettings", true);
            var flags = utility.GetNestedType("BakingFlags", BindingFlags.NonPublic | BindingFlags.Public);
            var settings = Activator.CreateInstance(settingsType, Enum.ToObject(flags, 0), blobs);
            utility.GetMethod("BakeGameObjects", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { world, objects, settings });
        }

        private readonly struct RendererPart
        {
            public readonly Entity Entity, Owner, Animation;
            public readonly LocalToWorld Original;

            public RendererPart(Entity entity, Entity owner, Entity animation, LocalToWorld original)
            {
                Entity = entity;
                Owner = owner;
                Animation = animation;
                Original = original;
            }
        }
    }
}
