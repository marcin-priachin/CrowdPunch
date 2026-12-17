using System;
using System.IO;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class CampaignChapterEightTests
    {
        private const string Data="Assets/CrowdPunch/Data/Campaign/";
        private const string Scenes="Assets/CrowdPunch/Scenes/Campaign/";

        [Test] public void Loop007_ChapterSevenSaveReachesFinaleAndKeepsReplayUnlocked()
        {
            string path=Path.GetFullPath("Temp/CampaignTests/"+Guid.NewGuid()+".json");
            try
            {
                var catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(Data+"Campaign.asset");
                var progress=new CampaignProgress(path);
                for(int i=0;i<70;i++) progress.Complete(catalog.Get(i).id);
                Assert.That(new CampaignProgress(path).NextUnfinished(catalog),Is.EqualTo(70));
                for(int i=70;i<80;i++) { Assert.That(catalog.Get(i).Available,Is.True); progress.Complete(catalog.Get(i).id); }
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog),Is.EqualTo(80));
                Assert.That(progress.IsUnlocked(catalog,80),Is.True);
                Assert.That(progress.IsUnlocked(catalog,79),Is.True);
                progress.Complete(catalog.Get(70).id);
                Assert.That(new CampaignProgress(path).NextUnfinished(catalog),Is.EqualTo(80));
                Assert.That(EditorBuildSettings.scenes.Count(s=>s.enabled),Is.EqualTo(82));
            }
            finally { foreach(var suffix in new[]{"",".bak",".tmp"}) if(File.Exists(path+suffix)) File.Delete(path+suffix); }
        }

        [Test] public void Barricade009_OpenTheLastGateWeightsEastThenAddsAnExploder()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene(Scenes + "Campaign_74/Campaign_74 Sub Scene.unity");
                var rooms = UnityEngine.Object.FindObjectsByType<EnemyWaveSequenceAuthoring>(FindObjectsSortMode.None)
                    .OrderBy(c => c.barricade.transform.position.z).Select(c => c.Waves.Single()).ToArray();
                Assert.That(rooms.Select(w => w.TotalEnemyCount), Is.EqualTo(new[] { 8, 9, 11, 13, 14, 16, 18 }));
                var banks = rooms[2].SpawnRectangles.OrderBy(b => b.Center.x).ToArray();
                Assert.That(banks.Length, Is.EqualTo(2));
                Assert.That(banks[0].Center.x, Is.LessThan(0));
                Assert.That(banks[1].Center.x, Is.GreaterThan(0));
                Assert.That(banks[1].Width * banks[1].Depth, Is.EqualTo(2 * banks[0].Width * banks[0].Depth));
                Assert.That(rooms[4].Enemies.Single(e => e.Settings.Archetype == Configuration.EnemyArchetype.Explosive).MinimumCount, Is.EqualTo(2));
                Assert.That(rooms[4].Enemies.Single(e => e.Settings.Archetype == Configuration.EnemyArchetype.Baseline).MinimumCount, Is.EqualTo(10));
                Assert.That(rooms.All(w => w.DelayBeforeWave == 3 && w.ReplenishWhileBossLives), Is.True);
            }
            finally
            {
                Restore(setup);
            }
        }

        [Test] public void Loop008And011_ClaimTheGroundHasSixBatchedPhasesAndAllArchetypes()
        {
            var waves=AssetDatabase.FindAssets("t:EnemyWaveSettings",new[]{Data+"Waves"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w=>w.name.StartsWith("CP78_")).OrderBy(w=>w.name).ToArray();
            Assert.That(waves.Select(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(new[]{40,48,56,56,76,78}));
            Assert.That(waves.Select(w=>w.EliteEnemies.Sum(e=>e.Count)),Is.EqualTo(new[]{0,0,2,0,0,0}));
            Assert.That(waves.Sum(w=>w.TotalEnemyCount+w.LinkedPairCount*2+w.EliteEnemies.Sum(e=>e.Count)),Is.EqualTo(336));
            Assert.That(waves.Sum(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(354));
            Assert.That(waves.Sum(w=>w.Enemies.Where(e=>e.Settings.name=="EnemySpawnSettings").Sum(e=>e.MinimumCount)),Is.EqualTo(129));
            var profiles=waves.SelectMany(w=>w.Enemies.Select(e=>e.Settings)
                .Concat(w.EliteEnemies.Select(e=>e.Settings)).Append(w.LinkedPairProfile));
            Assert.That(profiles.Where(p=>p!=null).Distinct().Count(),Is.EqualTo(15));
            Assert.That(waves[2].ArmoredAmmunitionProfile,Is.Not.Null); Assert.That(waves[5].ArmoredAmmunitionProfile,Is.Not.Null);
            Assert.That(waves[5].WizardAmmunitionProfile,Is.Not.Null); Assert.That(waves[5].WaitForPersistentHazards,Is.True);
            Assert.That(waves.Take(5).All(w=>!w.WaitForPersistentHazards),Is.True);
            var floor=AssetDatabase.LoadAssetAtPath<Mesh>(Data+"Layouts/Campaign_78_Floor.asset");
            Assert.That(floor.bounds.size.x,Is.EqualTo(100)); Assert.That(floor.bounds.size.z,Is.EqualTo(100));
        }

        [TestCase(71), TestCase(72), TestCase(73), TestCase(74), TestCase(75)]
        [TestCase(76), TestCase(77), TestCase(78), TestCase(79), TestCase(80)]
        public void Loop002_ChapterEightWiresNavigationObjectivesAndSafeHazards(int n)
        {
            int[][] populations={new[]{8,48,60,68},new[]{16},new[]{40,44,58,66},new[]{8},new[]{18,20,24},new[]{18},new[]{20,22,24},new[]{40,48,56,56,76,78},new[]{44,48,54,62},new[]{13}};
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene($"{Scenes}Campaign_{n:00}.unity");
                var sub=UnityEngine.Object.FindFirstObjectByType<Unity.Scenes.SubScene>();
                Assert.That(AssetDatabase.GetAssetPath(sub.SceneAsset),Is.EqualTo($"{Scenes}Campaign_{n:00}/Campaign_{n:00} Sub Scene.unity"));
                EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(sub.SceneAsset));
                var crowd=CampaignBarricadeRoomTests.FirstCrowd();
                Assert.That(crowd.Waves.All(w=>AssetDatabase.GetAssetPath(w).StartsWith(Data)),Is.True);
                Assert.That(crowd.Waves.Select(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(populations[n-71]),$"Level {n}");
                Assert.That(crowd.Waves.All(w=>w.Enemies.Sum(e=>e.MinimumCount)==w.TotalEnemyCount && w.Enemies.All(e=>e.Weight==0)),Is.True);
                CampaignChapterTwoTests.AssertNavigationClearance(UnityEngine.Object.FindFirstObjectByType<NavigationArenaAuthoring>(),n);
                if(n is 71 or 73 or 79)
                {
                    var floor=UnityEngine.Object.FindObjectsByType<MeshFilter>().Single(f=>f.name=="Continuous Convex Floor");
                    Assert.That(floor.sharedMesh.bounds.size.x,Is.EqualTo(n switch { 71=>72, 73=>74, _=>76 }));
                    Assert.That(floor.sharedMesh.bounds.size.z,Is.EqualTo(n switch { 71=>74, 73=>76, _=>80 }));
                    var materials=floor.GetComponent<MeshRenderer>().sharedMaterials;
                    Assert.That(materials.Length,Is.EqualTo(floor.sharedMesh.subMeshCount));
                    Assert.That(materials[0].GetTexture("_BaseMap"),Is.Not.Null);
                    Assert.That(crowd.barricade,Is.Null);
                }
                if(n==73)
                {
                    var islands=UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>().OrderBy(o=>o.transform.position.x).ToArray();
                    Assert.That(islands.Length,Is.EqualTo(2));
                    Assert.That(islands.All(i=>i.transform.rotation==Quaternion.identity),Is.True);
                    Assert.That(Quaternion.Angle(islands[0].transform.Find("Nature rock").rotation,Quaternion.Euler(0,22,0)),Is.LessThan(.05f));
                    Assert.That(Quaternion.Angle(islands[1].transform.Find("Nature rock").rotation,Quaternion.Euler(0,-22,0)),Is.LessThan(.05f));
                }
                if(n==72)
                {
                    var support=crowd.Waves.Single();
                    Assert.That(support.Enemies.Single(e=>e.Settings.name=="MushroomShooterSpawnSettings").MinimumCount,Is.EqualTo(1));
                    Assert.That(support.ReplenishWhileBossLives,Is.True);
                    Assert.That(support.BatchSize,Is.EqualTo(4)); Assert.That(support.BatchInterval,Is.EqualTo(1.5f));
                    Assert.That(crowd.barricade.settings.requiredHits,Is.EqualTo(4));
                    var cover=crowd.barricade.cover.settings;
                    Assert.That(cover.openingDegrees,Is.EqualTo(100)); Assert.That(cover.degreesPerSecond,Is.EqualTo(42));
                    Assert.That(cover.rotationMode,Is.EqualTo(CoverRotationMode.ReversePeriodically));
                    Assert.That(cover.reverseSeconds,Is.EqualTo(5)); Assert.That(cover.hitResponse,Is.EqualTo(CoverHitResponse.None));
                    Assert.That(UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Length,Is.EqualTo(4));
                }
                if(n==74) CampaignBarricadeRoomTests.AssertRooms(n);
                if(n==75 || n==77)
                {
                    var point=crowd.GetComponent<ProtectedPointAuthoring>();
                    Assert.That(point.zoneSize,Is.EqualTo(new Vector2(8,4))); Assert.That(point.zoneCenter,Is.EqualTo(new Vector2(0,-46)));
                    Assert.That(point.settings.breachThreshold,Is.EqualTo(1)); Assert.That(point.settings.maximumPlayerAttackers,Is.EqualTo(3));
                    for(int i=0;i<crowd.Waves.Count;i++)
                    {
                        var w=crowd.Waves[i];
                        Assert.That(w.EliteEnemies.Sum(e=>e.Count),Is.Zero);
                        if(n==77)
                        {
                            // PROTECT-001: west then east bias, with full placement space in every phase.
                            var banks=w.SpawnRectangles;
                            Assert.That(banks.Count,Is.EqualTo(i<2?2:1));
                            Assert.That(banks.All(b=>b.Center.z==41 && b.Depth==8),Is.True);
                            Assert.That(banks.Any(b=>b.Center.x==0 && b.Width==28),Is.True);
                            if(i<2) Assert.That(banks.Any(b=>b.Center.x==(i==0?-7:7) && b.Width==14),Is.True);
                        }
                        Assert.That(w.BatchSize,Is.EqualTo(4)); Assert.That(w.BatchInterval,Is.EqualTo(4));
                        Assert.That(w.ReplenishWhileBossLives || w.WaitForPersistentHazards,Is.False);
                        Assert.That(w.WizardAmmunitionProfile,Is.Null);
                        Assert.That(w.ArmoredAmmunitionProfile!=null,Is.EqualTo(i>=(n==75?1:0)));
                        if(i>0) Assert.That(w.DelayBeforeWave,Is.Zero);
                    }
                }
                if(n==76)
                {
                    var shell=crowd.barricade.GetComponent<ShellTargetAuthoring>().settings;
                    Assert.That(shell.requiredExplosions,Is.EqualTo(3)); Assert.That(shell.exploderReplacementDelay,Is.EqualTo(4));
                    Assert.That(shell.coreMaxHealth,Is.GreaterThan(0));
                    var support=crowd.Waves.Single();
                    Assert.That(support.Enemies.Select(e=>e.Settings.name+":"+e.MinimumCount),
                        Is.EquivalentTo(new[]{"EnemySpawnSettings:11", "ExplosiveEnemySpawnSettings:2", "EnemyDasherSpawnSettings:2", "TrailEnemySpawnSettings:2", "MushroomShooterSpawnSettings:1"}));
                    Assert.That(support.ReplenishWhileBossLives,Is.True);
                    Assert.That(support.BatchSize,Is.EqualTo(4)); Assert.That(support.BatchInterval,Is.EqualTo(1.5f));
                    Assert.That(UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Length,Is.EqualTo(4));
                }
                var patches=UnityEngine.Object.FindObjectsByType<GroundHazardAuthoring>(FindObjectsSortMode.None);
                bool revised=n is 73 or 75 or 77 or 78;
                Assert.That(patches.Length,Is.EqualTo(n==74?5:n==78?7:revised?4:n==80?2:0));
                foreach(var patch in patches)
                {
                    Assert.That(UnityEngine.Object.FindObjectsByType<EnemyWaveSequenceAuthoring>(FindObjectsSortMode.None).Contains(patch.sequence),Is.True); Assert.That(patch.shape,Is.EqualTo(GroundHazardShape.Rectangle));
                    bool easier=n==74 && patch.sequence.barricade.exit==null;
                    if(easier){Assert.That(patch.width,Is.GreaterThan(0).And.LessThan(3)); Assert.That(patch.depth,Is.GreaterThan(0).And.LessThan(6));}
                    else {Assert.That(patch.width,Is.EqualTo(3)); Assert.That(patch.depth,Is.EqualTo(n==73?4:n==74||revised?6:8));}
                    Assert.That(patch.operation,Is.EqualTo(n==74&&!easier?GroundHazardOperation.AlwaysActive:GroundHazardOperation.Periodic));
                    Assert.That(patch.inactiveDuration,Is.EqualTo(easier?5:4)); Assert.That(patch.warningDuration,Is.EqualTo(1.5f)); Assert.That(patch.activeDuration,Is.EqualTo(easier?2:2.5f));
                    if(revised) AssertHazardClearance(n,patch);
                    foreach(var range in patch.sequence.Waves.SelectMany(w=>w.SpawnRectangles))
                    {
                        var d=new Vector2(Mathf.Abs(range.Center.x-patch.transform.position.x),Mathf.Abs(range.Center.z-patch.transform.position.z));
                        Assert.That(d.x>range.Width*.5f+patch.width*.5f+.5f || d.y>range.Depth*.5f+patch.depth*.5f+.5f,Is.True,$"Level {n} spawn bank overlaps hazard.");
                    }
                }
                if(patches.Length==2 && n!=74) Assert.That(patches.Select(p=>p.cycleOffset).OrderBy(x=>x),Is.EqualTo(new[]{0f,4f}));
                if(revised)
                {
                    var offsets=n==78?Enumerable.Range(0,7).Select(i=>i*8f/7).ToArray():new[]{0f,2f,4f,6f};
                    Assert.That(patches.Select(p=>p.cycleOffset).OrderBy(x=>x),Is.EqualTo(offsets));
                }
                if(n==78)
                {
                    var centers=patches.Select(p=>p.transform.position).ToArray();
                    var sectors=centers.Where(p=>Mathf.Abs(p.x)>=6 && Mathf.Abs(p.z)>=10)
                        .Select(p=>(East:p.x>0,North:p.z>0)).Distinct();
                    Assert.That(sectors.Count(),Is.EqualTo(4),"Cover all four arena sectors.");
                    Assert.That(centers.Min(p=>p.x),Is.LessThanOrEqualTo(-30),"Cover the outer west approach.");
                    Assert.That(centers.Max(p=>p.x),Is.GreaterThanOrEqualTo(30),"Cover the outer east approach.");
                    Assert.That(centers.Count(p=>Mathf.Abs(p.x)<6 && Mathf.Abs(p.z)<10),Is.EqualTo(1),"Leave one warning strip in the central crossing.");
                }
                if(n==80)
                {
                    var boss=UnityEngine.Object.FindFirstObjectByType<BossEncounterAuthoring>();
                    Assert.That(AssetDatabase.GetAssetPath(boss.settings),Does.StartWith(Data));
                    var tuning=boss.settings.Bake();
                    Assert.That(tuning.Health,Is.EqualTo(360));
                    Assert.That(new[]{tuning.Slam.Anticipation,tuning.Lunge.Anticipation,tuning.Sweep.Anticipation},Is.EqualTo(new[]{.65f,.65f,.85f}));
                    Assert.That(new[]{tuning.Slam.Recovery,tuning.Lunge.Recovery,tuning.Sweep.Recovery},Is.EqualTo(new[]{2.8f,2.8f,3f}));
                    Assert.That(crowd.Waves.Single().ReplenishWhileBossLives,Is.True);
                    Assert.That(crowd.Waves.Single().BossReplenishDelay,Is.EqualTo(4));
                    Assert.That(patches.Select(p=>p.cycleOffset).OrderBy(x=>x),Is.EqualTo(new[]{0f,4f}));
                }
            }
            finally { Restore(setup); }
        }

        private static void AssertHazardClearance(int level, GroundHazardAuthoring patch)
        {
            Assert.That(patch.GetComponent<GroundHazardAppearanceAuthoring>().style,Is.EqualTo(GroundHazardStyle.Citadel));
            foreach(var rock in UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Where(o=>o.name=="Rock island"))
            {
                Vector3 d=patch.transform.position-rock.transform.position;
                var gap=new Vector2(
                    Mathf.Max(0,Mathf.Abs(d.x)-(patch.width+rock.footprint.x)*.5f),
                    Mathf.Max(0,Mathf.Abs(d.z)-(patch.depth+rock.footprint.y)*.5f));
                Assert.That(gap.magnitude,Is.GreaterThanOrEqualTo(4),$"Level {level}: {patch.name} is too close to the island at {rock.transform.position}.");
            }
            float x=patch.transform.position.x, halfWidth=patch.width*.5f;
            if(level is 75 or 77)
                Assert.That(Mathf.Abs(x)-halfWidth,Is.GreaterThan(4),"Keep the central route to the protected zone clear.");
            if(level==78)
                Assert.That(x+halfWidth<=1 || x-halfWidth>=5,Is.True,"Keep an open route through the central crossing.");
        }

        [Test] public void Loop002_NotchedFloorsHaveUpwardFacesAndExactPolygonArea()
        {
            for(int level=71;level<=79;level++)
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>($"{Data}Layouts/Campaign_{level}_Floor.asset");
                var vertices=mesh.vertices; int n=vertices.Length/2;
                float polygonArea=0,triangleArea=0; int faces=0;
                for(int i=0;i<n;i++)
                {
                    var a=vertices[i]; var b=vertices[(i+1)%n];
                    polygonArea+=a.x*b.z-b.x*a.z;
                }
                var indices=mesh.triangles;
                for(int i=0;i<indices.Length;i+=3)
                {
                    var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                    if(a.y!=mesh.bounds.max.y || b.y!=a.y || c.y!=a.y) continue;
                    float normal=Vector3.Cross(b-a,c-a).y;
                    Assert.That(normal,Is.GreaterThan(0),$"Level {level} reversed or degenerate floor triangle.");
                    triangleArea+=normal*.5f; faces++;
                }
                Assert.That(faces,Is.EqualTo(n-2));
                Assert.That(triangleArea,Is.EqualTo(Mathf.Abs(polygonArea)*.5f).Within(.001f),$"Level {level} floor overlaps the notches.");
            }
        }

        [Test] public void Boss002_RematchWarningOverridePreservesLegacyFloor()
        {
            var legacy=AssetDatabase.LoadAssetAtPath<BossEncounterSettings>("Assets/CrowdPunch/Data/Settings/BossEncounterSettings.asset");
            Assert.That(legacy.Bake().Slam.Anticipation,Is.EqualTo(Mathf.Max(.8f,legacy.slam.Anticipation)));
            var intro=AssetDatabase.LoadAssetAtPath<BossEncounterSettings>(Data+"Settings/L40_Gatekeeper.asset");
            Assert.That(intro.Bake().Slam.Anticipation,Is.EqualTo(.8f));
        }


        private static void Restore(SceneSetup[] setup)
        {
            if(setup.Any(s=>s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }
    }
}
