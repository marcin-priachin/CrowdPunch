using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using static CrowdPunch.Editor.SceneryFootprints;

namespace CrowdPunch.Tests
{
    public sealed class CampaignSceneryClearanceTests
    {
        private SceneSetup[] setup;

        [SetUp]
        public void SaveSetup() => setup = EditorSceneManager.GetSceneManagerSetup();

        [TearDown]
        public void RestoreSetup()
        {
            if (setup.Any(s => s.isActive && s.isLoaded)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.OpenScene("Assets/CrowdPunch/Scenes/Bootstrap.unity");
        }

        private static Transform Open(int stage)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}.unity");
            return scene.GetRootGameObjects().Single(g => g.name.StartsWith("Chapter ") && g.GetComponentInChildren<MeshRenderer>() != null).transform;
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4), TestCase(5)]
        [TestCase(6), TestCase(7), TestCase(8), TestCase(9), TestCase(10)]
        public void Vision006_VillageChimneysMeetTheTiledRoof(int stage)
        {
            var houses = Open(stage).GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == "Terracotta village house").ToArray();
            Assert.That(houses, Is.Not.Empty);
            foreach (var house in houses)
            {
                var chimney = house.Find("Prop_Chimney").GetComponentInChildren<MeshFilter>();
                var roof = house.Find("Roof_RoundTiles_8x8").GetComponentsInChildren<MeshFilter>()
                    .Single(f => f.name != "Clean roof shadow");
                var points = chimney.sharedMesh.vertices.Select(chimney.transform.TransformPoint).ToArray();
                // The four foot corners span two elevations. The cap starts above mid-height.
                var foot = points.Where(p => p.y < chimney.GetComponent<Renderer>().bounds.center.y).Distinct().ToArray();
                Assert.That(foot.Length, Is.EqualTo(4));
                var tiles = roof.gameObject.AddComponent<MeshCollider>();
                try
                {
                    tiles.sharedMesh = roof.sharedMesh;
                    foreach (var p in foot)
                    {
                        var ray = new Ray(p + Vector3.up * 3, Vector3.down);
                        Assert.That(tiles.Raycast(ray, out var hit, 3), Is.True,
                            $"Chimney corner {p} is above the roof at {house.position}");
                        Assert.That(hit.point.y, Is.LessThan(chimney.GetComponent<Renderer>().bounds.max.y));
                    }
                }
                finally { Object.DestroyImmediate(tiles); }
            }
        }

        [TestCase(6), TestCase(8)]
        public void Vision006_WindmillBoundsCoverEveryRotatedSail(int stage)
        {
            var root = Open(stage);
            Vector2 hub = root.Find("Windmill axle").position;
            var blades = root.Cast<Transform>().Where(t => t.name is "Windmill timber sail" or "Cream windmill sail").ToArray();
            Assert.That(blades.Length, Is.EqualTo(8));
            var offsets = new System.Collections.Generic.List<Vector4>();
            foreach (var t in blades)
            {
                var flags = UnityEditor.GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                Assert.That(flags.HasFlag(UnityEditor.StaticEditorFlags.BatchingStatic), Is.False);
                var mesh = t.GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices;
                mesh.GetUVs(7, offsets);
                Assert.That(offsets.Count, Is.EqualTo(vertices.Length));
                float radius = 0;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector2 relative = (Vector2)t.TransformPoint(vertices[i]) - hub;
                    Assert.That(offsets[i].w, Is.EqualTo(68));
                    Assert.That(Vector2.Distance(relative, offsets[i]), Is.LessThan(.001f));
                    radius = Mathf.Max(radius, relative.magnitude);
                }
                var bounds = t.GetComponent<MeshRenderer>().bounds;
                Assert.That(Mathf.Max(Mathf.Abs(bounds.center.x - hub.x), Mathf.Abs(bounds.center.y - hub.y)),
                    Is.LessThan(.001f));
                Assert.That(Mathf.Min(bounds.extents.x, bounds.extents.y), Is.GreaterThanOrEqualTo(radius - .001f));
            }
        }

        [TestCase(11), TestCase(12), TestCase(13), TestCase(14), TestCase(15)]
        [TestCase(16), TestCase(17), TestCase(18), TestCase(19), TestCase(20)]
        public void Vision005_FoundryPavingMeetsAtBothEndsOfTheStreet(int stage)
        {
            var root = Open(stage);
            var side = root.Cast<Transform>().Where(t => t.name == "Side service paving").Select(BoundsOf).ToArray();
            var aprons = root.Cast<Transform>().Where(t => t.name == "Delivery loading apron").Select(BoundsOf).ToArray();
            var street = BoundsOf(root.Find("Delivery street paving"));
            var rear = BoundsOf(root.Find("Rear loading concourse"));
            Assert.That(side.Length, Is.EqualTo(2));
            Assert.That(aprons.Length, Is.EqualTo(2));
            foreach (var slab in side)
            {
                var apron = aprons.Single(a => a.center.x * slab.center.x > 0);
                Assert.That(slab.max.z, Is.EqualTo(rear.min.z).Within(.002f));
                Assert.That(slab.min.z, Is.EqualTo(apron.max.z).Within(.002f));
                Assert.That(apron.max.z, Is.EqualTo(street.max.z).Within(.002f));
                Assert.That(apron.min.z, Is.EqualTo(street.min.z).Within(.002f));
                Assert.That(Mathf.Abs(apron.center.x - street.center.x),
                    Is.EqualTo(apron.extents.x + street.extents.x).Within(.002f));
                foreach (var part in new[] { slab, apron, rear })
                    Assert.That(part.max.y, Is.EqualTo(street.max.y).Within(.002f));
            }
            var bays = root.Cast<Transform>().Where(t => t.name == "Factory structural bay" && t.position.z < street.max.z);
            Assert.That(bays.Count(), Is.GreaterThanOrEqualTo(4));
        }

        [Test]
        public void Vision006_QuarryKilnsAreSeatedOnTheGravel()
        {
            var root = Open(27);
            float surface = BoundsOf(root.Find("Continuous quarry gravel")).max.y;
            var kilns = root.Cast<Transform>().Where(t => t.name == "Lime kiln body").ToArray();
            Assert.That(kilns.Length, Is.EqualTo(3));
            foreach (var kiln in kilns)
                Assert.That(BoundsOf(kiln).min.y, Is.EqualTo(surface).Within(.002f));
        }

        [Test]
        public void Vision006_AqueductPiersHaveAnOpenFrontage()
        {
            var root = Open(29);
            Assert.That(root.Find("Aqueduct arcade/Aqueduct pier"), Is.Not.Null);
            Assert.That(root.Find("Rotunda abutment"), Is.Null);
        }

        [TestCase(51), TestCase(52), TestCase(53), TestCase(54), TestCase(55)]
        [TestCase(56), TestCase(57), TestCase(58), TestCase(59), TestCase(60)]
        [TestCase(79), TestCase(80)]
        public void Vision006_SkylineRingsHaveNoOpenEdgesAboveGround(int stage)
        {
            var rings = Open(stage).Cast<Transform>().Where(t => t.name == "Continuous canyon mesa rim" ||
                t.name.StartsWith("Closed volcanic skyline ")).ToArray();
            Assert.That(rings.Length, Is.EqualTo(stage < 70 ? 1 : 2));
            foreach (var ring in rings)
            {
                var mesh = ring.GetComponent<MeshFilter>().sharedMesh;
                var vertices = mesh.vertices;
                var indices = mesh.triangles;
                var open = new System.Collections.Generic.HashSet<(Vector3, Vector3)>();
                for (int i = 0; i < indices.Length; i += 3)
                for (int j = 0; j < 3; j++)
                {
                    var a = vertices[indices[i + j]];
                    var b = vertices[indices[i + (j + 1) % 3]];
                    if (Mathf.Max(a.y, b.y) <= mesh.bounds.min.y + .001f) continue;
                    if (!open.Remove((b, a))) open.Add((a, b));
                }
                Assert.That(open, Is.Empty, ring.name);
            }
        }

        [TestCase(79), TestCase(80)]
        public void Vision006_ThroneArmsMeetTheBackWithoutSharingSideFaces(int stage)
        {
            var throne = Open(stage).Find("Distant crown throne");
            var back = BoundsOf(throne.Find("Throne tall back"));
            var arms = throne.Cast<Transform>().Where(t => t.name == "Throne arm").ToArray();
            Assert.That(arms.Length, Is.EqualTo(2));
            foreach (var arm in arms)
                Assert.That(BoundsOf(arm).max.z, Is.EqualTo(back.min.z).Within(.002f));
        }

        [TestCase(1), TestCase(2), TestCase(3), TestCase(4), TestCase(5)]
        [TestCase(6), TestCase(7), TestCase(8), TestCase(9), TestCase(10)]
        public void Vision006_VillagePropsClearMasonryAndStepsMeetDoors(int stage)
        {
            var root = Open(stage);
            var details = root.Find("Planted verges and village life").Cast<Transform>().ToArray();
            var buildings = root.Cast<Transform>().Where(t => t.name is "Terracotta village house" or
                "tower-square-base" or "Mill annex passage" or "wall").ToArray();
            var props = details.Concat(root.Cast<Transform>()).Where(t => t.gameObject.activeInHierarchy && t.GetComponentInChildren<MeshRenderer>() != null &&
                (t.name is "Barrel" or "Bench" or "Prop_Crate" or "FarmCrate_Apple" or
                "FarmCrate_Carrot" or "Stall_Cart_Empty" or "Raised garden stone bed")).ToArray();
            var steps = details.Where(t => t.name == "Limestone doorstep").Select(BoundsOf).ToArray();
            Assert.That(props.Count(t => t.name == "Barrel"), Is.GreaterThanOrEqualTo(steps.Length));
            Assert.That(root.GetComponentsInChildren<Collider>(true), Is.Empty);
            foreach (var building in buildings)
            {
                var footing = building.Find("Stone footing");
                var bounds = BoundsOf(footing ? footing : building);
                bounds.Expand(new Vector3(.1f, 4, .1f));
                foreach (var prop in props)
                    Assert.That(bounds.Intersects(BoundsOf(prop)), Is.False,
                        $"{prop.name} at {prop.position} intersects {building.name} at {building.position}");
                if (!footing) continue;
                var door = BoundsOf(building.Find("Door_2_Round"));
                var step = steps.OrderBy(s => (s.center - door.center).sqrMagnitude).First();
                var local = building.InverseTransformPoint(step.center) - building.InverseTransformPoint(door.center);
                Assert.That(Mathf.Abs(local.x), Is.LessThan(.05f));
                Assert.That(local.z, Is.InRange(-.8f, -.55f));
                Assert.That(Mathf.Abs(step.max.y - door.min.y), Is.LessThan(.07f));
            }
        }

        [TestCase(3), TestCase(5), TestCase(8)]
        public void Vision006_MarketProduceHasASupportingCartOrSitsOnTheGround(int stage)
        {
            var root = Open(stage);
            var carts = root.Cast<Transform>().Where(t => t.name == "Stall_Cart_Empty" && t.gameObject.activeInHierarchy && t.GetComponentInChildren<MeshRenderer>() != null).ToArray();
            var terrain = new CrowdPunch.Editor.ChapterOneVillageGrounding(root);
            foreach (var crate in root.Cast<Transform>().Where(t => t.name == "FarmCrate_Carrot" && t.gameObject.activeInHierarchy && t.GetComponentInChildren<MeshRenderer>() != null))
            {
                if (terrain.Gap(crate) < .05f) continue;
                var bounds = BoundsOf(crate);
                Assert.That(carts.Any(cart => Vector3.Distance(cart.position,
                    new Vector3(bounds.center.x, cart.position.y, bounds.center.z)) < .05f &&
                    Mathf.Abs(bounds.min.y - BoundsOf(cart).min.y - 1.09f) < .03f), Is.True, crate.position.ToString());
            }
        }

        [TestCase(24), TestCase(25), TestCase(27), TestCase(30)]
        public void Vision006_QuarryRockDoesNotBuryShedsKilnsOrStoredStone(int stage)
        {
            var items = Open(stage).Cast<Transform>().ToArray();
            var rocks = items.Where(t => t.name.StartsWith("rock_") && t.GetComponentInChildren<MeshRenderer>() != null).Select(BoundsOf).ToArray();
            foreach (var t in items.Where(t => t.name is "Quarry supply shelter" or "Cut stone stock" or "Lime kiln body"))
                Assert.That(rocks.Any(b => b.Intersects(BoundsOf(t))), Is.False, t.name);
        }

        [TestCase(44), TestCase(48), TestCase(50)]
        public void Vision006_BelfryOrnamentsRestOnMasonry(int stage)
        {
            foreach (var tower in Open(stage).Cast<Transform>().Where(t => t.name == "Necropolis bell tower"))
                Assert.That(BoundsOf(tower.Find("detail-chalice")).min.y,
                    Is.EqualTo(BoundsOf(tower.Find("Bell tower masonry")).max.y).Within(.01f));
        }

        [TestCase(72), TestCase(74), TestCase(76), TestCase(78)]
        public void Vision006_CitadelCrownsSitAboveTheBattlements(int stage)
        {
            var root = Open(stage);
            var crown = root.Find("Ceremonial brass crown");
            var gate = root.Cast<Transform>().Where(t => t.name == "Complete ceremonial gatehouse")
                .OrderBy(t => Vector3.Distance(t.position, crown.position)).First();
            Assert.That(BoundsOf(crown).min.y, Is.EqualTo(BoundsOf(gate).max.y).Within(.01f));
        }

        [Test]
        public void Vision006_CitadelWatchtowersClearTheOuterRow()
        {
            var towers = Open(77).Cast<Transform>().Where(t => t.name == "tower-square").Select(BoundsOf).ToArray();
            Assert.That(towers.Length, Is.GreaterThanOrEqualTo(12));
            for (int i = 0; i < towers.Length; i++)
            for (int j = 0; j < i; j++)
                Assert.That(towers[i].Intersects(towers[j]), Is.False);
        }

        [TestCase(61), TestCase(62), TestCase(71), TestCase(74), TestCase(81)]
        public void Vision006_ImportedGalleryWallsKeepTheirShadowDensity(int stage)
        {
            var output = stage switch
            {
                81 => "ChapterNineCrown",
                >= 71 => "ChapterEightCitadel",
                _ => "ChapterSevenVault"
            };
            var folder = "Assets/CrowdPunch/Data/" + output + "/BakedShadows";
            var wall = Open(stage).GetComponentsInChildren<MeshRenderer>().First(r =>
                r.name is "Gallery rear wall" or "Continuous fortress curtain" or "Connected vault side gallery");
            Assert.That(UnityEditor.AssetDatabase.GetAssetPath(wall.GetComponent<MeshFilter>().sharedMesh),
                Does.StartWith(folder + "/Meshes/MetricBoxes/"));
            bool matched = stage switch
            {
                81 => CrowdPunch.Editor.ChapterNineCrownShadows.Applies(wall, folder),
                >= 71 => CrowdPunch.Editor.ChapterEightCitadelShadows.Applies(wall, folder),
                _ => CrowdPunch.Editor.ChapterSevenVaultShadows.Applies(wall, folder)
            };
            Assert.That(matched, Is.True, wall.name);
            using var serialized = new UnityEditor.SerializedObject(wall);
            Assert.That(serialized.FindProperty("m_ScaleInLightmap").floatValue, Is.EqualTo(stage == 81 ? 1.5f : 4f));
        }

        [TestCase(51), TestCase(52), TestCase(53), TestCase(54), TestCase(55)]
        [TestCase(56), TestCase(57), TestCase(58), TestCase(59), TestCase(60)]
        public void Vision006_CanyonLandmarksClearOtherBuildingsAndRocks(int stage)
        {
            var root = Open(stage);
            var items = root.Cast<Transform>().Where(t => t.name is "Caravan service store" or "Wind-eroded outpost"
                or "Clifftop signal tower" or "Sandstone water cistern" or "rock_largeC").ToArray();
            foreach (var building in items.Where(t => t.name != "rock_largeC"))
            {
                var solid = building.Cast<Transform>().First(t => t.name is "Sandstone foundation" or
                    "Signal tower footing" or "Cistern stone basin");
                // A combined store bound includes empty space below the projecting awning.
                var footing = BoundsOf(solid);
                foreach (var other in items.Where(t => t != building))
                foreach (var part in other.GetComponentsInChildren<MeshRenderer>())
                    Assert.That(footing.Intersects(part.bounds), Is.False,
                        $"{building.name} at {building.position} and {other.name}/{part.name} at {other.position}");
            }
        }

        [TestCase(61), TestCase(62), TestCase(63), TestCase(64), TestCase(65)]
        [TestCase(66), TestCase(67), TestCase(68), TestCase(69), TestCase(70)]
        public void Vision006_VaultsClearIceWaterwaysAndNeighbouringTowers(int stage)
        {
            var root = Open(stage);
            var obstacles = root.Cast<Transform>().Where(t => t.name is "tower-square" or "Margin ice crystal"
                or "Meltwater stone bank" or "Complete frozen vault entrance").ToArray();
            foreach (var vault in obstacles.Where(t => t.name == "Complete frozen vault entrance"))
            foreach (var other in obstacles.Where(t => t != vault))
                Assert.That(BoundsOf(vault).Intersects(BoundsOf(other)), Is.False,
                    $"Vault at {vault.position} intersects {other.name} at {other.position}");
        }
    }
}
