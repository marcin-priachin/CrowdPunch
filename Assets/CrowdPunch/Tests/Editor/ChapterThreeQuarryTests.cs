using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Bakers;
using CrowdPunch.Components;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.Levels;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Tests
{
    public sealed class ChapterThreeQuarryTests
    {
        private SceneSetup[] setup;
        [SetUp] public void SaveSetup()=>setup=EditorSceneManager.GetSceneManagerSetup();
        [TearDown] public void RestoreSetup()
        {
            if(setup.Any(s=>s.isLoaded && s.isActive && !string.IsNullOrEmpty(s.path)))EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }

        [TestCase(21)] [TestCase(22)] [TestCase(23)] [TestCase(24)] [TestCase(25)]
        [TestCase(26)] [TestCase(27)] [TestCase(28)] [TestCase(29)] [TestCase(30)]
        public void Vision005_JadeFallsTracksTheCourtAndReplacesEveryPine(int stage)
        {
            var main = EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}.unity");
            var lighting = main.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CelLevelLighting>()).Single();
            Assert.That(lighting.disableCameraSceneryTint, Is.True, "Camera movement must not recolor the quarry");
            var sub = EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}/Campaign_{stage:00} Sub Scene.unity", OpenSceneMode.Additive);
            var floor = sub.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshCollider>())
                .Single(c => c.name == "Continuous Convex Floor");
            using var geometry = ArenaPerimeterBaker.CreateGeometry(ArenaPerimeterGeometry.FloorOutline(floor));
            var court = new HarvestCourt();
            court.Set(new ArenaPerimeter { Geometry = geometry });
            var bounds = floor.GetComponent<MeshRenderer>().bounds;
            Assert.That(court.Count, Is.InRange(4, 12));
            Assert.That(Vector2.Distance(court.Center, new Vector2(bounds.center.x, bounds.center.z)), Is.LessThan(.001f));
            var layout = QuarryBanks.Read(main, court.Center, court.HalfSize);
            Assert.That(layout, Is.Not.Null);
            Assert.That(layout.Grass.Count, Is.EqualTo(6));
            Assert.That(main.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Any(t => t.name.StartsWith("tree_")), Is.False);
            Assert.That(layout.Left.x, Is.LessThan(layout.Right.x));
            Assert.That(layout.HasMiddle, Is.EqualTo(stage == 28));
            var scenery = main.GetRootGameObjects().Single(g => g.name == "Chapter Three - Highland Quarry and Aqueduct");
            var stone = scenery.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.enabled && r.name is not ("Continuous quarry gravel"
                    or "Continuous quarry escarpment" or "Distant highland ridge"))
                .Select(r => (r.name, r.bounds)).ToArray();
            var cliff = scenery.transform.Find("Continuous quarry escarpment").GetComponent<MeshFilter>();
            var cliffVertices = cliff.sharedMesh.vertices.Select(cliff.transform.TransformPoint).ToArray();
            var indices = cliff.sharedMesh.triangles;
            var innerFaces = Enumerable.Range(0, indices.Length / 3)
                .Select(i => new Plane(cliffVertices[indices[3 * i]], cliffVertices[indices[3 * i + 1]],
                    cliffVertices[indices[3 * i + 2]]))
                .Where(face => Mathf.Abs(face.normal.y) < .001f && face.GetDistanceToPoint(bounds.center) > 0)
                .ToArray();
            Assert.That(innerFaces.Length, Is.GreaterThan(0));

            foreach (bool water in new[] {true, false})
            {
                var mesh = QuarrySpillways.Build(layout, water);
                try
                {
                    var data = new System.Collections.Generic.List<Vector4>();
                    mesh.GetUVs(0, data);
                    if (!water)
                        Assert.That(data.All(vertex => vertex.x == 4), Is.True, "Grass-only scenery must contain only blades");
                    var points = mesh.vertices;
                    var outlets = new System.Collections.Generic.HashSet<float>();
                    var mouths = new System.Collections.Generic.HashSet<float>();
                    float clearance = float.MaxValue;
                    for (int i = 0; i < points.Length; i++)
                    {
                        var p = points[i];
                        float dx = Mathf.Abs(p.x - bounds.center.x) - bounds.extents.x;
                        float dz = Mathf.Abs(p.z - bounds.center.z) - bounds.extents.z;
                        clearance = Mathf.Min(clearance, Mathf.Max(dx,dz));
                        if (data[i].x != 2) continue;
                        if (p.y > layout.Left.y + 5.75f && p.z > layout.Left.z - 1) outlets.Add(data[i].w);
                        if (p.y < -.32f && p.z > bounds.max.z + 4.4f && p.z < bounds.max.z + 10.6f)
                            mouths.Add(data[i].w);
                    }
                    Assert.That(clearance, Is.GreaterThan(1.73f), "Allow for animated leaf tips");
                    Assert.That(outlets.Count, Is.EqualTo(water ? (layout.HasMiddle ? 3 : 2) : 0));
                    Assert.That(mouths, Is.EquivalentTo(outlets));
                    var blades = points.Where((_, i) => data[i].x == 4).ToArray();
                    const int verticesPerTuft = 12 * 5;
                    Assert.That(blades.Length % verticesPerTuft, Is.Zero);
                    Assert.That(blades.Length / verticesPerTuft, Is.GreaterThanOrEqualTo(12));
                    for (int first = 0; first < blades.Length; first += verticesPerTuft)
                    {
                        var swept = new Bounds(blades[first], Vector3.zero);
                        for (int i = first + 1; i < first + verticesPerTuft; i++)
                            swept.Encapsulate(blades[i]);
                        swept.Expand(new Vector3(.44f, 0, .188f));
                        foreach (var obstacle in stone)
                            Assert.That(swept.Intersects(obstacle.bounds), Is.False,
                                $"Level {stage} grass at {swept.center} clips into {obstacle.name}");
                        foreach (var face in innerFaces)
                        {
                            var nearestCorner = swept.center;
                            nearestCorner.x -= Mathf.Sign(face.normal.x) * swept.extents.x;
                            nearestCorner.z -= Mathf.Sign(face.normal.z) * swept.extents.z;
                            if (face.GetDistanceToPoint(nearestCorner) <= 0)
                                Assert.Fail($"Level {stage} grass at {swept.center} reaches the cliff");
                        }
                    }
                }
                finally { Object.DestroyImmediate(mesh); }
            }
        }

        [TestCase(21)] [TestCase(22)] [TestCase(23)] [TestCase(24)] [TestCase(25)]
        [TestCase(26)] [TestCase(27)] [TestCase(28)] [TestCase(29)] [TestCase(30)]
        public void Vision004_QuarrySurroundsAreNoncollidingAndGroundRemainsBelowEveryFloor(int stage)
        {
            var main=EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}.unity");
            var root=main.GetRootGameObjects().Single(g=>g.name=="Chapter Three - Highland Quarry and Aqueduct");
            Assert.That(root.GetComponentsInChildren<Collider>(true),Is.Empty);
            var ground=root.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Continuous quarry gravel");
            Assert.That(ground.sharedMaterial.GetFloat("_CameraCutaway"),Is.Zero);
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                Assert.That(float.IsNaN(r.bounds.extents.sqrMagnitude)||float.IsInfinity(r.bounds.extents.sqrMagnitude),Is.False,r.name);
                Assert.That(r.forceMeshLod,Is.Zero,r.name);
                Assert.That(r.sharedMaterial.shader.name,Is.EqualTo("CrowdPunch/Cel/Painted Foundry"));
                if(r!=ground)Assert.That(r.sharedMaterial.GetFloat("_CameraCutaway"),Is.EqualTo(1),r.name);
            }
            var sub=EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}/Campaign_{stage:00} Sub Scene.unity",OpenSceneMode.Additive);
            foreach(var r in sub.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>(true)))
            {
                if(r.name=="Continuous Convex Floor"||r.name=="Continuous Round Floor")
                    Assert.That(ground.bounds.max.y,Is.LessThanOrEqualTo(r.bounds.max.y-.119f));
                foreach(var m in r.sharedMaterials.Where(m=>m!=null && m.HasProperty("_CameraCutaway")))
                    Assert.That(m.GetFloat("_CameraCutaway"),Is.Zero,"Gameplay objects must remain visible: "+r.name);
            }
        }

        [TestCase(21)] [TestCase(22)] [TestCase(23)] [TestCase(24)] [TestCase(25)]
        [TestCase(26)] [TestCase(27)] [TestCase(28)] [TestCase(29)] [TestCase(30)]
        public void Vision006_SavedBakeHasMasksProbesAndExplicitEcsFloorReceivers(int stage)
        {
            var main=EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}.unity");
            var policy=main.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BakedShadowLighting>()).Single();
            Assert.That(policy.bakedProbes,Is.Not.Null);
            Assert.That(policy.bakedProbes.count,Is.GreaterThan(0));
            Assert.That(LightmapSettings.lightmaps.Length,Is.GreaterThan(0));
            foreach(var map in LightmapSettings.lightmaps)Assert.That(map.shadowMask,Is.Not.Null);
            var sub=EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}/Campaign_{stage:00} Sub Scene.unity",OpenSceneMode.Additive);
            foreach(var floor in sub.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>()).Where(r=>r.name=="Continuous Convex Floor"||r.name=="Continuous Round Floor"))
            {
                Assert.That(floor.sharedMaterial.GetFloat("_UseBakedShadowMask"),Is.EqualTo(1));
                Assert.That(floor.sharedMaterial.GetTexture("_BakedShadowMask"),Is.Not.Null);
                Assert.That(floor.GetComponent<MeshFilter>().sharedMesh.uv2.Length,Is.EqualTo(floor.GetComponent<MeshFilter>().sharedMesh.vertexCount));
                string source=floor.sharedMaterial.GetTag("CrowdPunchSourceMaterial",false,"");
                Assert.That(source,Is.EqualTo("Assets/CrowdPunch/Data/ChapterThreeQuarry/Materials/Court.mat"));
            }
            foreach(var cue in sub.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<VillageExitCueAuthoring>(true)))
                Assert.That(GameObjectUtility.GetStaticEditorFlags(cue.gameObject).HasFlag(StaticEditorFlags.ContributeGI),Is.False);
        }

        [TestCase(21)] [TestCase(22)] [TestCase(23)] [TestCase(24)] [TestCase(25)]
        [TestCase(26)] [TestCase(27)] [TestCase(28)] [TestCase(29)] [TestCase(30)]
        public void Vision005_CliffTrianglesCloseAllHorizonsFromCourtEdgesAndCorners(int stage)
        {
            var main=EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}.unity");
            var root=main.GetRootGameObjects().Single(g=>g.name=="Chapter Three - Highland Quarry and Aqueduct");
            var cliff=root.GetComponentsInChildren<MeshFilter>().Single(f=>f.name=="Continuous quarry escarpment");
            var vertices=cliff.sharedMesh.vertices.Select(cliff.transform.TransformPoint).ToArray();var indices=cliff.sharedMesh.triangles;
            var sub=EditorSceneManager.OpenScene($"Assets/CrowdPunch/Scenes/Campaign/Campaign_{stage:00}/Campaign_{stage:00} Sub Scene.unity",OpenSceneMode.Additive);
            var floors=sub.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MeshRenderer>()).Where(r=>r.name.Contains("Continuous")&&r.name.Contains("Floor")).ToArray();
            var court=floors[0].bounds;foreach(var f in floors.Skip(1))court.Encapsulate(f.bounds);
            foreach(float x in new[]{-.85f,0,.85f})foreach(float z in new[]{-.85f,0,.85f})foreach(float height in new[]{3f,8f})
            for(int angle=0;angle<360;angle+=10)
            {
                var origin=new Vector3(court.center.x+x*court.extents.x,court.max.y+height,court.center.z+z*court.extents.z);
                var direction=Quaternion.Euler(0,angle,0)*Vector3.forward;bool hit=false;
                for(int i=0;i<indices.Length && !hit;i+=3)
                {
                    var a=vertices[indices[i]];var edge1=vertices[indices[i+1]]-a;var edge2=vertices[indices[i+2]]-a;
                    var p=Vector3.Cross(direction,edge2);float determinant=Vector3.Dot(edge1,p);
                    if(determinant<.00001f)continue; // Back faces cannot close a rendered horizon.
                    var delta=origin-a;float u=Vector3.Dot(delta,p)/determinant;if(u<0||u>1)continue;
                    var q=Vector3.Cross(delta,edge1);float v=Vector3.Dot(direction,q)/determinant;if(v<0||u+v>1)continue;
                    float distance=Vector3.Dot(edge2,q)/determinant;hit=distance>0 && distance<250;
                }
                Assert.That(hit,Is.True,$"Uncovered quarry view: stage {stage}, {origin}, orbit {angle}");
            }
        }
    }
}
