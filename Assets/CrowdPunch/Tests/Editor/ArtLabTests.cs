using System.Linq;
using CrowdPunch.Editor.ArtLab;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class ArtLabTests
    {
        [TestCase("HarvestPrint")]
        [TestCase("Emberworks")]
        [TestCase("JadeFalls")]
        [TestCase("Starbloom")]
        [TestCase("Ghostlight")]
        [TestCase("HighNoon")]
        [TestCase("PolarLight")]
        [TestCase("EmberCrown")]
        [TestCase("Suncrest")]
        public void Vision006_SceneryHighlightsRequireHdrOutputAndRevertOnTheSameMaterial(string chapter)
        {
            var shader = Resources.Load<Shader>("Shaders/" + chapter);
            Assert.That(shader, Is.Not.Null);
            const string keyword = HarvestPrintPass.HdrSceneryKeyword;
            var variant = shader.keywordSpace.FindKeyword(keyword);
            Assert.That(variant.isValid && !variant.isOverridable, Is.True, chapter);
            var scenery = new Material(shader);
            var print = new Material(Resources.Load<Shader>("Shaders/HarvestPrint"));
            try
            {
                var pass = chapter == "HarvestPrint" ? new HarvestPrintPass(scenery)
                    : new HarvestPrintPass(print) { Background = scenery };
                Assert.That(scenery.IsKeywordEnabled(keyword), Is.False);
                pass.SetSceneryHighlights(true, true);
                Assert.That(scenery.IsKeywordEnabled(keyword), Is.True);
                Assert.That(print.IsKeywordEnabled(keyword), Is.False);
                pass.SetSceneryHighlights(false, true);
                Assert.That(scenery.IsKeywordEnabled(keyword), Is.False);
                pass.SetSceneryHighlights(true, true);
                pass.SetSceneryHighlights(true, false);
                Assert.That(scenery.IsKeywordEnabled(keyword), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(scenery);
                Object.DestroyImmediate(print);
            }
        }

        [TestCase(CombatImpactKind.Punch)]
        [TestCase(CombatImpactKind.EnemyCollision)]
        [TestCase(CombatImpactKind.Obstacle)]
        public void Vision006_HarvestReshapesTheSameTrianglesThenRestores(CombatImpactKind kind)
        {
            var root = new GameObject("Contact preview");
            var camera = root.AddComponent<UnityEngine.Camera>();
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.PunchFlashSize = 1f;
            settings.PunchFlashPadding = 0f;
            settings.CartoonExaggeration = 0;
            var pool = new ComicImpactPool(root.transform, settings, null);
            var preview = new HarvestImpacts();
            try
            {
                preview.Bind(pool);
                pool.Show(kind, Vector3.forward * 6, Vector3.right, 1, brightFlash: true);
                pool.Tick(.02f, camera);
                var mesh = pool.PreviewMesh;
                var positions = mesh.vertices;
                var colors = mesh.colors;
                int triangles = mesh.triangles.Length;
                Assert.That(triangles, Is.Positive);
                preview.Apply(1);
                Assert.That(mesh.vertices, Is.Not.EqualTo(positions));
                Assert.That(mesh.triangles.Length, Is.EqualTo(triangles));
                preview.Restore();
                Assert.That(mesh.vertices, Is.EqualTo(positions));
                Assert.That(mesh.colors, Is.EqualTo(colors));
                if (kind == CombatImpactKind.Punch)
                {
                    var fist = new Vector3(.4f, .8f, 3f);
                    preview.Apply(0f, camera, fist);
                    Vector3 center = camera.WorldToViewportPoint(mesh.vertices[0]);
                    Vector3 expected = camera.WorldToViewportPoint(fist);
                    Assert.That(center.x, Is.EqualTo(expected.x).Within(.0001f));
                    Assert.That(center.y, Is.EqualTo(expected.y).Within(.0001f));
                    preview.Restore();
                    Assert.That(mesh.vertices, Is.EqualTo(positions));
                    float baselineRadius = Vector2.Distance(camera.WorldToViewportPoint(positions[1]),
                        camera.WorldToViewportPoint(positions[0]));
                    preview.Apply(0f, camera, punchPadding: .35f, playerCanObscure: true);
                    var padded = mesh.vertices;
                    Vector3 paddedCenter = camera.WorldToViewportPoint(padded[0]);
                    Assert.That(paddedCenter.x, Is.EqualTo(camera.WorldToViewportPoint(positions[0]).x).Within(.0001f));
                    Assert.That(paddedCenter.y, Is.EqualTo(camera.WorldToViewportPoint(positions[0]).y).Within(.0001f));
                    Assert.That(paddedCenter.z, Is.EqualTo(6f).Within(.0001f));
                    Assert.That(Vector2.Distance(camera.WorldToViewportPoint(padded[1]), paddedCenter),
                        Is.GreaterThan(baselineRadius));
                    preview.Restore();
                    Assert.That(mesh.vertices, Is.EqualTo(positions));

                    preview.Apply(0f, camera, punchSize: .5f);
                    var scaled = mesh.vertices;
                    Assert.That(scaled[0], Is.EqualTo(positions[0]));
                    Assert.That(Vector3.Distance(scaled[0], scaled[1]),
                        Is.EqualTo(Vector3.Distance(positions[0], positions[1]) * .5f).Within(.0001f));
                    preview.Restore();
                    Assert.That(mesh.vertices, Is.EqualTo(positions));
                }
                Assert.That(pool.ActiveCount, Is.EqualTo(1));
                preview.Bind(null);
                Assert.That(pool.PreviewRanges, Is.Null);
            }
            finally
            {
                preview.Bind(null);
                pool.Dispose();
                Object.DestroyImmediate(settings);
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(.25f)]
        [TestCase(1f)]
        public void Player005_Player012_HarvestPreservesApproachDistanceAndTiming(float scale)
        {
            var settings = Resources.Load<CombatFeedbackSettings>("CombatFeedbackSettings");
            var root = new GameObject("Approach preview");
            var effects = new HarvestEffects();
            try
            {
                var pool = new ImpactParticlePool(root.transform, settings, null);
                Vector3 midpoint = new Vector3(3, .5f, 4);
                pool.Show(CombatImpactKind.DashMove, midpoint, Vector3.back, .55f, scale, .20f / .28f);
                var trail = pool.PreviewParticle(CombatImpactKind.DashMove, 0);
                var renderer = trail.GetComponent<ParticleSystemRenderer>();
                var before = trail.transform.localScale;
                float length = renderer.lengthScale;
                float speed = trail.main.simulationSpeed;
                effects.Stretch(trail, 0, pool.PreviewMovementWeight(0));
                Assert.That(renderer.lengthScale, Is.LessThan(length));
                Assert.That(trail.transform.localScale.x, Is.LessThan(before.x));
                Assert.That(trail.transform.position, Is.EqualTo(midpoint));
                Assert.That(trail.main.simulationSpeed, Is.EqualTo(speed));
                Assert.That(Vector3.Dot(trail.transform.forward, Vector3.back), Is.GreaterThan(.99f));
                effects.Release();
                Assert.That(trail.transform.localScale, Is.EqualTo(before));
                Assert.That(renderer.lengthScale, Is.EqualTo(length));
            }
            finally
            {
                effects.Release();
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Player005PreviewStrikeHoldsAtContactThenSettles()
        {
            float Strike(float age) => HarvestPose.Accent(age, 0, .055f, .19f);
            Assert.That(Strike(-.01f), Is.Zero);
            Assert.That(Strike(0), Is.EqualTo(1));
            Assert.That(Strike(.055f), Is.EqualTo(1));
            Assert.That(Strike(.10f), Is.InRange(.01f, .99f));
            Assert.That(Strike(.19f), Is.Zero);
            Assert.That(Strike(1), Is.Zero);
        }

        [Test]
        public void Vision006_PennantsHaveFoldedClothAndReuseTheCourtMesh()
        {
            var bunting = new HarvestBunting();
            try
            {
                var extent = new Vector2(44, 44);
                var mesh = bunting.ForCourt(extent);
                Assert.That(bunting.ForCourt(extent), Is.SameAs(mesh));
                var motion = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, motion);
                var points = mesh.vertices;
                bool pinned = false, folded = false;
                for (int i = 0; i < points.Length; i++)
                {
                    if (motion[i].z <= 0 || motion[i].w != 1) continue;
                    float offset = Mathf.Abs(points[i].z - 46.5f);
                    if (motion[i].x == 0)
                    {
                        Assert.That(offset, Is.LessThan(.001f));
                        pinned = true;
                    }
                    else if (offset > .1f) folded = true;
                }
                Assert.That(pinned, Is.True);
                Assert.That(folded, Is.True);
                int meshVertexCount = mesh.vertexCount;
                var small = bunting.ForCourt(new Vector2(12, 15));
                Assert.That(small.vertexCount, Is.LessThan(meshVertexCount));
                Assert.That(small.bounds.max.z, Is.LessThan(20));
            }
            finally { bunting.Release(); }
        }

        [Test]
        public void Vision006_FoundryStacksAndSteamHaveVolume()
        {
            var mesh = EmberworksStacks.Build(new Vector2(47, 47));
            try
            {
                var motion = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, motion);
                var vertices = mesh.vertices;
                var cloud = new Bounds();
                var pipe = new Bounds();
                bool hasCloud = false, hasPipe = false;
                for (int i = 0; i < vertices.Length; i++)
                {
                    if (vertices[i].z < 48 || vertices[i].x < 0 || vertices[i].x > 25) continue;
                    if (motion[i].w > 0)
                    {
                        if (!hasCloud) cloud.center = vertices[i];
                        cloud.Encapsulate(vertices[i]);
                        hasCloud = true;
                    }
                    else
                    {
                        if (!hasPipe) pipe.center = vertices[i];
                        pipe.Encapsulate(vertices[i]);
                        hasPipe = true;
                    }
                }
                Assert.That(pipe.size.z, Is.GreaterThan(1));
                Assert.That(pipe.size.x, Is.GreaterThan(1));
                Assert.That(cloud.size.z, Is.GreaterThan(1));
                Assert.That(cloud.size.x, Is.GreaterThan(1));
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void Vision006_SuncrestFramesTheFinaleAndLeavesAllAnchorsClear()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(80).scenePath, Is.EqualTo(FinalePreviewWindow.ScenePath));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsFinale(campaign, i), Is.EqualTo(i == 80), $"Level index {i}");
            var settings = Suncrest.Settings.Default;
            Assert.That(settings.CourtPaint, Is.EqualTo(Vector4.one));
            Assert.That(settings.Blend, Is.EqualTo(1f));
            Assert.That(settings.Sky && settings.Arches && settings.Motion, Is.True);
            var shader = Resources.Load<Shader>(Suncrest.ShaderResource);
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(2));
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(FinalePreviewWindow.ScenePath);
            var paint = new Material(shader);
            Mesh gallery = null;
            try
            {
                gallery = SuncrestGallery.Build(scene, paint);
                Assert.That(gallery, Is.Not.Null);
                var wraith = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    .Single(skin => skin.name == "Wraith").sharedMaterial;
                var rim = Resources.Load<Material>(Suncrest.WraithResource);
                Assert.That(rim, Is.Not.Null);
                Assert.That(rim.shader, Is.SameAs(wraith.shader));
                Assert.That(rim.GetTexture("_BaseMap"), Is.SameAs(wraith.GetTexture("_BaseMap")));
                Assert.That(rim.IsKeywordEnabled("_PLAYER_RIM"), Is.True);
                Assert.That(rim.GetInt("_CharacterMask"), Is.EqualTo(4));
                Assert.That(paint.GetInt("_SpireCount"), Is.EqualTo(12));
                var pivots = new System.Collections.Generic.HashSet<Vector3>();
                var motion = new System.Collections.Generic.List<Vector4>();
                gallery.GetUVs(0, motion);
                var vertices = gallery.vertices;
                float closest = float.MaxValue;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 p = vertices[i];
                    Vector3 pivot = motion[i];
                    if (motion[i].w > 0)
                    {
                        pivots.Add(pivot);
                        Assert.That(p.y, Is.LessThanOrEqualTo(pivot.y));
                    }
                    // FINALE-001. Include full swing clearance beyond the square court.
                    closest = Mathf.Min(closest, Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) - .65f);
                }
                Assert.That(pivots.Count, Is.EqualTo(20));
                Assert.That(closest, Is.GreaterThan(58f));
            }
            finally
            {
                Object.DestroyImmediate(gallery);
                Object.DestroyImmediate(paint);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Vision006_EmberCrownMatchesClaimTheGroundAndOnlyAppliesToTheCitadel()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(77).scenePath, Is.EqualTo(CitadelPreviewWindow.ScenePath));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsCitadel(campaign, i), Is.EqualTo(i >= 70 && i < 80), $"Level index {i}");
            var settings = EmberCrown.Settings.Default;
            Assert.That(settings.CourtPaint, Is.EqualTo(Vector4.one));
            Assert.That(settings.Sky && settings.Standards && settings.Motion, Is.True);
            Assert.That(settings.Blend, Is.EqualTo(1f));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(CitadelPreviewWindow.ShaderPath);
            Assert.That(Resources.Load<Shader>("Shaders/EmberCrown"), Is.SameAs(shader));
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(2));
        }

        [Test]
        public void Vision006_EmberCrownFitsTheCitadel([NUnit.Framework.Range(71, 80)] int level)
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(campaign.Get(level - 1).scenePath);
            var paint = new Material(Resources.Load<Shader>("Shaders/EmberCrown"));
            Mesh mesh = null;
            try
            {
                var parts = new System.Collections.Generic.List<Renderer>();
                mesh = CitadelStandards.Build(scene, paint, parts);
                Assert.That(mesh, Is.Not.Null);
                int gates = 0, towers = 0, fires = 0, banners = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var part in root.GetComponentsInChildren<Transform>())
                    {
                        if (part.name == "Recessed iron doors") gates++;
                        if (part.name == "tower-square") towers++;
                        if (part.name == "Brass pier cornice" && part.GetComponent<MeshRenderer>().bounds.max.y >= 5) fires++;
                        if (part.name == "Banner field") banners++;
                    }
                Assert.That(paint.GetVector("_Sites"), Is.EqualTo(new Vector4(gates, towers, fires, banners)));
                Assert.That(parts.Count, Is.EqualTo(banners * 2));
                Assert.That(paint.GetVector("_Throne").z, Is.EqualTo(level >= 79 ? 1f : 0f));
                EmberCrown.ApplyRockFootprints(paint, scene.name);
                var bounds = VerifyCitadelFloor(level, paint);
                var fort = paint.GetVector("_Fortress");
                Assert.That(fort.x, Is.EqualTo(bounds.extents.x).Within(.01f));
                Assert.That(fort.y, Is.EqualTo(bounds.extents.z).Within(.01f));
                var motion = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, motion);
                var points = mesh.vertices;
                var tops = new System.Collections.Generic.List<Vector3>();
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i];
                    var m = motion[i];
                    if (m.w > 0 && m.x == .5f && m.y == 0) tops.Add(p);
                    p.y = bounds.center.y;
                    nearest = Mathf.Min(nearest, Mathf.Sqrt(bounds.SqrDistance(p)) - Mathf.Max(1f, m.w * .34f));
                }
                Assert.That(nearest, Is.GreaterThan(6f));
                foreach (var part in parts)
                {
                    Assert.That(part.forceRenderingOff, Is.False);
                    if (part.name != "Banner field") continue;
                    var top = part.bounds.center + Vector3.up * part.bounds.extents.y;
                    // One fixed vertex on either side of the cloth at each original hanger.
                    Assert.That(tops.RemoveAll(p => Vector3.Distance(top, p) < .04f), Is.EqualTo(2));
                }
                Assert.That(tops, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(paint);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static Bounds VerifyCitadelFloor(int level, Material paint)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(
                $"Assets/CrowdPunch/Scenes/Campaign/Campaign_{level}/Campaign_{level} Sub Scene.unity");
            try
            {
                MeshCollider floor = null;
                var rocks = new System.Collections.Generic.List<Vector4>(paint.GetVectorArray("_Rocks"));
                var turn = paint.GetVector("_RockTurn");
                int count = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (part.name is "Continuous Convex Floor" or "Continuous Round Floor")
                            floor = part.GetComponent<MeshCollider>();
                        if (part.name != "Nature rock") continue;
                        var center = part.bounds.center;
                        var half = Vector3.Scale(part.localBounds.extents, part.transform.lossyScale);
                        var footprint = new Vector4(center.x, center.z, half.x, half.z);
                        int match = rocks.FindIndex(r => (r - footprint).sqrMagnitude < .0001f);
                        Assert.That(match, Is.Not.Negative, footprint.ToString());
                        rocks.RemoveAt(match);
                        var forward = new Vector3(-Mathf.Sign(center.x) * turn.y, 0, turn.x);
                        Assert.That(Vector3.Distance(part.transform.forward, forward), Is.LessThan(.001f));
                        count++;
                    }
                Assert.That(count, Is.EqualTo(paint.GetInt("_RockCount")));
                Assert.That(floor, Is.Not.Null);
                var outline = level == 80 ? CrowdPunch.Authoring.ArenaPerimeterGeometry.RoundCourtOutline(floor)
                    : CrowdPunch.Authoring.ArenaPerimeterGeometry.FloorOutline(floor);
                using var geometry = CrowdPunch.Bakers.ArenaPerimeterBaker.CreateGeometry(outline);
                var court = new HarvestCourt();
                court.Set(new ArenaPerimeter { Geometry = geometry });
                if (level == 80) Assert.That(court.RoundRadius, Is.EqualTo(19f));
                else Assert.That(court.Count, Is.EqualTo(outline.Length));
                return floor.GetComponent<MeshRenderer>().bounds;
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void Vision006_PolarLightMatchesShiftingFrontAndOnlyAppliesToTheVault()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(67).scenePath, Is.EqualTo(VaultPreviewWindow.ScenePath));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsVault(campaign, i), Is.EqualTo(i >= 60 && i < 70), $"Level index {i}");
            var settings = PolarLight.Settings.Default;
            Assert.That(settings.CourtPaint, Is.EqualTo(Vector4.one));
            Assert.That(settings.Sky && settings.Prisms && settings.Motion, Is.True);
            Assert.That(settings.Blend, Is.EqualTo(1f));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(VaultPreviewWindow.ShaderPath);
            Assert.That(Resources.Load<Shader>("Shaders/PolarLight"), Is.SameAs(shader));
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(2));
        }

        [Test]
        public void Vision006_PolarLightFitsTheVault([NUnit.Framework.Range(61, 70)] int level)
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            var path = campaign.Get(level - 1).scenePath;
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(path);
            var paint = new Material(Resources.Load<Shader>("Shaders/PolarLight"));
            Mesh mesh = null;
            try
            {
                mesh = VaultPrisms.Build(scene, paint);
                Assert.That(mesh, Is.Not.Null);
                int gates = 0, towers = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var part in root.GetComponentsInChildren<Transform>())
                    {
                        if (part.name == "Dark inset vault doors") gates++;
                        if (part.name == "tower-square") towers++;
                    }
                Assert.That(paint.GetVector("_Sites"), Is.EqualTo(new Vector4(gates, towers, level == 68 ? 2 : 0, 0)));
                PolarLight.ApplyRockFootprints(paint, scene.name);
                var bounds = VerifyVaultFloor(level, paint);
                var motion = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, motion);
                var anchors = new System.Collections.Generic.HashSet<Vector2>();
                var points = mesh.vertices;
                for (int i = 0; i < points.Length; i++)
                {
                    var m = motion[i];
                    var p = points[i];
                    if (m.w > 0 && m.x == 0 && m.y == 0) anchors.Add(new Vector2(p.x, p.z));
                    p.y = bounds.center.y;
                    Assert.That(bounds.SqrDistance(p), Is.GreaterThan(1f));
                }
                Assert.That(anchors.Count, Is.GreaterThanOrEqualTo(12));
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
                        if (part.name == "Buttress frost crown")
                            Assert.That(anchors.Remove(new Vector2(part.bounds.center.x, part.bounds.center.z)), Is.True);
                Assert.That(anchors, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(paint);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        private static Bounds VerifyVaultFloor(int level, Material paint)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(
                $"Assets/CrowdPunch/Scenes/Campaign/Campaign_{level}/Campaign_{level} Sub Scene.unity");
            try
            {
                MeshCollider floor = null;
                var rocks = new System.Collections.Generic.List<Vector4>(paint.GetVectorArray("_Rocks"));
                int count = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
                    {
                        if (part.name == "Continuous Convex Floor") floor = part.GetComponent<MeshCollider>();
                        if (part.name != "Nature rock") continue;
                        var b = part.bounds;
                        var footprint = new Vector4(b.center.x, b.center.z, b.extents.x, b.extents.z);
                        int match = rocks.FindIndex(r => (r - footprint).sqrMagnitude < .0001f);
                        Assert.That(match, Is.Not.Negative, footprint.ToString());
                        rocks.RemoveAt(match);
                        count++;
                    }
                Assert.That(count, Is.EqualTo(paint.GetInt("_RockCount")));
                Assert.That(floor, Is.Not.Null);
                var outline = CrowdPunch.Authoring.ArenaPerimeterGeometry.FloorOutline(floor);
                using var geometry = CrowdPunch.Bakers.ArenaPerimeterBaker.CreateGeometry(outline);
                var court = new HarvestCourt();
                court.Set(new ArenaPerimeter { Geometry = geometry });
                Assert.That(court.Count, Is.EqualTo(outline.Length));
                return floor.GetComponent<MeshRenderer>().bounds;
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void Vision006_HighNoonMatchesMovingBatteriesAndOnlyAppliesToTheCanyon()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(57).scenePath, Is.EqualTo(CanyonPreviewWindow.ScenePath));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsCanyon(campaign, i), Is.EqualTo(i >= 50 && i < 60), $"Level index {i}");
            var settings = HighNoon.Settings.Default;
            Assert.That(settings.CourtPaint, Is.EqualTo(Vector4.one));
            Assert.That(settings.Sky && settings.Windworks && settings.Motion, Is.True);
            Assert.That(settings.Blend, Is.EqualTo(1f));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(CanyonPreviewWindow.ShaderPath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(Resources.Load<Shader>("Shaders/HighNoon"), Is.SameAs(shader));
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(2));
        }

        [Test]
        public void Vision006_HighNoonFitsAllWindworksOutsideThePlayableCourt([NUnit.Framework.Range(51, 60)] int level)
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            var floor = AssetDatabase.LoadAssetAtPath<Mesh>(level == 60
                ? "Assets/CrowdPunch/Data/GauntletLayouts/Gauntlet_21_Floor.asset"
                : $"Assets/CrowdPunch/Data/Campaign/Layouts/Campaign_{level}_Floor.asset");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(campaign.Get(level - 1).scenePath);
            var paint = new Material(Resources.Load<Shader>("Shaders/HighNoon"));
            Mesh mesh = null;
            try
            {
                int towers = 0, stores = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var part in root.GetComponentsInChildren<Transform>())
                    {
                        if (part.name == "Signal tower masonry") towers++;
                        if (part.name == "Faded blue canvas awning") stores++;
                    }
                var stationary = new System.Collections.Generic.List<Renderer>();
                mesh = CanyonWindworks.Build(scene, paint, stationary);
                Assert.That(mesh, Is.Not.Null);
                Assert.That(paint.GetVector("_Sites"), Is.EqualTo(new Vector4(towers, stores, 0, 0)));
                Assert.That(stationary.Count, Is.EqualTo(level is 53 or 56 or 60 ? 7 : 0));
                var motion = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, motion);
                var points = mesh.vertices;
                var bounds = floor.bounds;
                var rotors = new System.Collections.Generic.List<Vector2>();
                bool cloth = false;
                float clearance = float.PositiveInfinity;
                for (int i = 0; i < points.Length; i++)
                {
                    var m = motion[i];
                    var p = points[i];
                    float reach = .25f;
                    if (m.w > 0)
                    {
                        p -= new Vector3(m.x * Mathf.Cos(m.z), m.y, -m.x * Mathf.Sin(m.z));
                        reach = new Vector2(m.x, m.y).magnitude;
                        // The sail pitch puts vertices on either side of the hub plane.
                        var hub = new Vector2(p.x, p.z);
                        if (!rotors.Exists(center => (center - hub).sqrMagnitude < 1)) rotors.Add(hub);
                        clearance = Mathf.Min(clearance, p.y - reach - bounds.max.y);
                    }
                    if (m.w < 0) cloth = true;
                    p.y = bounds.center.y;
                    clearance = Mathf.Min(clearance, Mathf.Sqrt(bounds.SqrDistance(p)) - reach);
                }
                Assert.That(clearance, Is.Positive);
                Assert.That(cloth, Is.True);
                Assert.That(rotors.Count, Is.EqualTo(towers));
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(paint);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Vision006_GhostlightDefaultsMatchFirebreakAndCoverOnlyTheNecropolis()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(47).scenePath, Is.EqualTo(NecropolisPreviewWindow.ScenePath));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsNecropolis(campaign, i), Is.EqualTo(i >= 40 && i < 50), $"Level index {i}");
            var settings = Ghostlight.Settings.Default;
            Assert.That(settings.Stone, Is.EqualTo(Vector4.one));
            Assert.That(settings.Sky && settings.Motion && settings.Lanterns, Is.True);
            Assert.That(settings.Blend, Is.EqualTo(1f));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(NecropolisPreviewWindow.ShaderPath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(Resources.Load<Shader>("Shaders/Ghostlight"), Is.SameAs(shader));
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(2));
            var floor = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/CrowdPunch/Data/Campaign/Layouts/Campaign_48_Floor.asset");
            Assert.That(floor.bounds.max, Is.EqualTo(new Vector3(50, -1, 50)));
        }

        [Test]
        public void Vision006_GhostlightFitsTheEnclosureAndKeepsFlamesOutsideTheArena([NUnit.Framework.Range(41, 50)] int level)
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(campaign.Get(level - 1).scenePath);
            Mesh mesh = null;
            var paint = new Material(Resources.Load<Shader>("Shaders/Ghostlight"));
            try
            {
                mesh = MemorialLights.Build(scene, paint);
                Assert.That(mesh, Is.Not.Null);
                Vector4 court = default;
                int crypts = 0, towers = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.GetComponentInChildren<Mono.Levels.CelLevelLighting>() is { } lighting)
                        court = lighting.hazeArenaBounds;
                    foreach (var part in root.GetComponentsInChildren<Transform>())
                    {
                        if (part.name == "Weathered stone chamber") crypts++;
                        if (part.name == "Bell tower masonry") towers++;
                    }
                }
                Assert.That(court.z, Is.Positive);
                Assert.That(paint.GetVector("_Buildings"), Is.EqualTo(new Vector4(crypts, towers, 6, 0)));
                var motion = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, motion);
                var tips = new System.Collections.Generic.HashSet<Vector3>();
                var points = mesh.vertices;
                float clearance = float.PositiveInfinity;
                for (int i = 0; i < points.Length; i++)
                {
                    if (motion[i].x == 1) tips.Add(points[i]);
                    var p = points[i];
                    float sway = .49f * motion[i].x * motion[i].x;
                    float outside = Mathf.Max(Mathf.Abs(p.x - court.x) - court.z, Mathf.Abs(p.z - court.y) - court.w);
                    clearance = Mathf.Min(clearance, outside - sway);
                }
                Assert.That(clearance, Is.GreaterThan(1.5f));
                var caps = paint.GetVectorArray("_Caps");
                int count = 0;
                foreach (var cap in caps)
                {
                    Assert.That(cap.w, Is.Positive);
                    for (int i = 0; i < cap.w; i++)
                    {
                        float offset = (i + .5f - .5f * cap.w) * Mathf.Abs(cap.z);
                        var center = new Vector3(cap.x + .22f, 4.45f, cap.y);
                        center += (cap.z < 0 ? Vector3.forward : Vector3.right) * offset;
                        Assert.That(tips.RemoveWhere(t => Vector3.Distance(t, center) < .01f), Is.EqualTo(1));
                        count++;
                    }
                }
                Assert.That(tips, Is.Empty);
                if (level == 48) Assert.That(count, Is.EqualTo(26));
            }
            finally
            {
                if (mesh != null) Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(paint);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Vision006_StarbloomDefaultsMatchCampaign38AndCoverOnlyTheObservatory()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(37).scenePath, Is.EqualTo(ObservatoryPreviewWindow.ScenePath));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsObservatory(campaign, i), Is.EqualTo(i >= 30 && i < 40), $"Level index {i}");
            var settings = Starbloom.Settings.Default;
            Assert.That(settings.Stone, Is.EqualTo(Vector4.one));
            Assert.That(settings.Sky && settings.Motion && settings.Instruments, Is.True);
            Assert.That(settings.Blend, Is.EqualTo(1f));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ObservatoryPreviewWindow.ShaderPath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(Resources.Load<Shader>("Shaders/Starbloom"), Is.SameAs(shader));
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(2));
            var floor = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/CrowdPunch/Data/Campaign/Layouts/Campaign_38_Floor.asset");
            Assert.That(floor.bounds.min, Is.EqualTo(new Vector3(-50, -2, -50)));
            Assert.That(floor.bounds.max, Is.EqualTo(new Vector3(50, -1, 50)));
        }

        [Test]
        public void Vision006_StarbloomFitsTheSavedSkylineAndKeepsOrbitsOutsideTheCourt([NUnit.Framework.Range(31, 40)] int level)
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(campaign.Get(level - 1).scenePath);
            Mesh mesh = null;
            var paint = new Material(Resources.Load<Shader>("Shaders/Starbloom"));
            try
            {
                mesh = ObservatoryOrreries.Build(scene, paint);
                Assert.That(mesh, Is.Not.Null);
                Vector4 court = default;
                int domes = 0, galleries = 0;
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (root.GetComponentInChildren<Mono.Levels.CelLevelLighting>() is { } lighting)
                        court = lighting.hazeArenaBounds;
                    foreach (var part in root.GetComponentsInChildren<Transform>())
                    {
                        if (part.name == "Gallery capping course") galleries++;
                        if (part.name == "Patinated closed observatory dome") domes++;
                    }
                }
                Assert.That(court.z, Is.Positive);
                Assert.That(paint.GetVector("_Landmarks"), Is.EqualTo(new Vector4(domes, galleries, 0, 0)));
                var motion = new System.Collections.Generic.List<Vector4>();
                mesh.GetUVs(0, motion);
                var pivots = new System.Collections.Generic.HashSet<Vector3>();
                var points = mesh.vertices;
                float clearance = float.PositiveInfinity;
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 center = motion[i].w == 0 ? points[i] : (Vector3)motion[i];
                    float radius = Vector3.Distance(center, points[i]);
                    float outside = Mathf.Max(Mathf.Abs(center.x - court.x) - court.z, Mathf.Abs(center.z - court.y) - court.w);
                    clearance = Mathf.Min(clearance, outside - radius);
                    if (motion[i].w != 0) pivots.Add(center);
                }
                Assert.That(clearance, Is.GreaterThan(1.5f));
                Assert.That(pivots.Count, Is.GreaterThanOrEqualTo(galleries));
                if (level == 38) Assert.That(pivots.Count, Is.EqualTo(8));
            }
            finally
            {
                if (mesh != null) Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(paint);
                UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void Vision006_JadeFallsDefaultsMatchCampaign28AndCoverTheQuarryChapter()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(27).scenePath, Is.EqualTo(QuarryPreviewWindow.ScenePath));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsQuarry(campaign, i), Is.EqualTo(i >= 20 && i < 30), $"Level index {i}");
            Assert.That(HarvestPrint.IsQuarry(null, 20), Is.False);
            var settings = JadeFalls.Settings.Default;
            Assert.That(settings.Stone, Is.EqualTo(Vector4.one));
            Assert.That(settings.Atmosphere && settings.Motion && settings.Banks, Is.True);
            Assert.That(settings.Blend, Is.EqualTo(1f));
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(QuarryPreviewWindow.ShaderPath);
            Assert.That(Resources.Load<Shader>("Shaders/JadeFalls"), Is.SameAs(shader));
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.passCount, Is.EqualTo(2));
            var floor = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/CrowdPunch/Data/Campaign/Layouts/Campaign_28_Floor.asset");
            Assert.That(floor.bounds.min, Is.EqualTo(new Vector3(-50, -2, -50)));
            Assert.That(floor.bounds.max, Is.EqualTo(new Vector3(50, -1, 50)));
        }

        [Test]
        public void Vision006_EmberworksPreviewMatchesTheFoundryCourt()
        {
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(EmberworksPreviewWindow.ScenePath);
            Assert.That(scene, Is.Not.Null);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(EmberworksPreviewWindow.ShaderPath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            var floor = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/CrowdPunch/Data/Campaign/Layouts/Campaign_18_Floor.asset");
            Assert.That(floor.bounds.min, Is.EqualTo(new Vector3(-47, -2, -47)));
            Assert.That(floor.bounds.max, Is.EqualTo(new Vector3(47, -1, 47)));
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            Assert.That(campaign.Get(17).scenePath, Is.EqualTo(EmberworksPreviewWindow.ScenePath));
            Assert.That(Resources.Load<Shader>("Shaders/Emberworks"), Is.SameAs(shader));
            Assert.That(shader.passCount, Is.EqualTo(2));
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsFoundry(campaign, i), Is.EqualTo(i >= 10 && i < 20), $"Level index {i}");
            Assert.That(HarvestPrint.IsFoundry(null, 10), Is.False);

            var settings = Emberworks.Settings.Default;
            Assert.That(settings.Yard, Is.EqualTo(Vector4.one));
            Assert.That(settings.Atmosphere && settings.Motion && settings.Vents, Is.True);
            Assert.That(settings.Blend, Is.EqualTo(1f));
        }

        [Test]
        public void Vision006_HarvestPreviewMatchesTheCampaignCourt()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(HarvestPreviewWindow.ScenePath), Is.Not.Null);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(HarvestPreviewWindow.ShaderPath);
            Assert.That(shader, Is.Not.Null);
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);

            Assert.That(Resources.Load<Shader>("Shaders/HarvestPrint"), Is.SameAs(shader));
            var campaign = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            for (int i = -1; i <= campaign.Count; i++)
                Assert.That(HarvestPrint.IsVillage(campaign, i), Is.EqualTo(i >= 0 && i < 10), $"Level index {i}");
            Assert.That(HarvestPrint.IsVillage(null, 0), Is.False);

            // The preview reconstructs the paving and the far wall from this world-space footprint.
            var floor = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/CrowdPunch/Data/Campaign/Layouts/Campaign_08_Floor.asset");
            Assert.That(floor.bounds.min, Is.EqualTo(new Vector3(-44, -2, -44)));
            Assert.That(floor.bounds.max, Is.EqualTo(new Vector3(44, -1, 44)));
        }

        [Test]
        public void Vision005_CharacterAndEnvironmentChannelsSwitchIndependently()
        {
            var environment=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var enemy=new Material(Shader.Find("CrowdPunch/EnemySkinning"));
            var player=new Material(Shader.Find("CrowdPunch/Cel/Player"));
            try
            {
                ArtLabPreview.Enabled=true;
                for(int style=1;style<=4;style++)
                {
                    ArtLabPreview.EnvironmentStyle=0;ArtLabPreview.CharacterStyle=style;
                    Assert.That(ArtLabPreview.Variant(environment),Is.SameAs(environment));
                    var enemyPreview=ArtLabPreview.Variant(enemy);
                    var playerPreview=ArtLabPreview.Variant(player);
                    Assert.That(enemyPreview.shader.name,Is.EqualTo("CrowdPunch/ArtLab/Enemy"));
                    Assert.That(playerPreview.shader.name,Is.EqualTo("CrowdPunch/ArtLab/Player"));
                    ArtLabPreview.EnvironmentStyle=style;ArtLabPreview.CharacterStyle=0;
                    Assert.That(ArtLabPreview.Variant(environment).shader.name,Is.EqualTo("CrowdPunch/ArtLab/Environment"));
                    Assert.That(ArtLabPreview.Variant(enemyPreview),Is.SameAs(enemy));
                    Assert.That(ArtLabPreview.Variant(playerPreview),Is.SameAs(player));
                }
                ArtLabPreview.Enabled=false;
                Assert.That(ArtLabPreview.Variant(environment),Is.SameAs(environment));
                Assert.That(enemy.shader.name,Is.EqualTo("CrowdPunch/EnemySkinning"));
                Assert.That(player.shader.name,Is.EqualTo("CrowdPunch/Cel/Player"));
            }
            finally
            {
                ArtLabPreview.Enabled=false;ArtLabPreview.DisposeMaterials();
                Object.DestroyImmediate(environment);Object.DestroyImmediate(enemy);Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void Vision005_PreviewPreservesMeshRangesColoursAndNewSpawnsThenRestores()
        {
            using var world=new World("Art Lab presentation test");
            var system=world.GetOrCreateSystemManaged<ArtLabMaterialSystem>();
            var material=new Material(Shader.Find("Universal Render Pipeline/Lit")) {color=Color.green};
            var mesh=new Mesh();
            try
            {
                var manager=world.EntityManager;
                var ranges=new[]{new MaterialMeshIndex{MaterialIndex=0,MeshIndex=0,SubMeshIndex=0}};
                var array=new RenderMeshArray(new[]{material},new[]{mesh},ranges);
                var entity=manager.CreateEntity(typeof(MaterialMeshInfo),typeof(URPMaterialPropertyBaseColor),typeof(Prefab));
                manager.AddSharedComponentManaged(entity,array);
                var info=MaterialMeshInfo.FromMaterialMeshIndexRange(0,1);manager.SetComponentData(entity,info);
                var colour=new float4(.2f,.4f,.6f,1);manager.SetComponentData(entity,new URPMaterialPropertyBaseColor{Value=colour});
                ArtLabPreview.Enabled=true;ArtLabPreview.EnvironmentStyle=2;ArtLabPreview.CharacterStyle=2;ArtLabPreview.Revision++;
                system.Update();
                var replaced=manager.GetSharedComponentManaged<RenderMeshArray>(entity);
                Assert.That(replaced.MaterialReferences[0].Value,Is.Not.SameAs(material));
                Assert.That(replaced.MaterialReferences[0].Value.shader.name,Is.EqualTo("CrowdPunch/ArtLab/Environment"));
                Assert.That(replaced.MeshReferences[0].Value,Is.SameAs(mesh));
                Assert.That(replaced.MaterialMeshIndices[0].SubMeshIndex,Is.EqualTo(0));
                Assert.That(manager.GetComponentData<MaterialMeshInfo>(entity).MaterialMeshIndexRange,Is.EqualTo(info.MaterialMeshIndexRange));
                Assert.That(manager.GetComponentData<URPMaterialPropertyBaseColor>(entity).Value,Is.EqualTo(colour));
                var spawned=manager.Instantiate(entity);
                Assert.That(manager.GetSharedComponentManaged<RenderMeshArray>(spawned),Is.EqualTo(replaced));
                ArtLabPreview.Enabled=false;system.Update();
                Assert.That(manager.GetSharedComponentManaged<RenderMeshArray>(spawned),Is.EqualTo(array));
                Assert.That(manager.GetSharedComponentManaged<RenderMeshArray>(entity),Is.EqualTo(array));
                Assert.That(material.color,Is.EqualTo(Color.green));
                Assert.That(material.shader.name,Is.EqualTo("Universal Render Pipeline/Lit"));
                Assert.That(system.ReplacedArrays,Is.Zero);
            }
            finally {ArtLabPreview.Enabled=false;system.Restore();ArtLabPreview.DisposeMaterials();Object.DestroyImmediate(material);Object.DestroyImmediate(mesh);}
        }
    }
}
