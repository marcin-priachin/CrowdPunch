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
    public sealed class CampaignChapterFiveTests
    {
        private const string Data="Assets/CrowdPunch/Data/Campaign/";
        private const string Scenes="Assets/CrowdPunch/Scenes/Campaign/";

        [Test] public void Loop007_ChapterFourSaveContinuesThroughFiveAndUnlocksSix()
        {
            string path=Path.GetFullPath("Temp/CampaignTests/"+Guid.NewGuid()+".json");
            try
            {
                var catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(Data+"Campaign.asset");
                var progress=new CampaignProgress(path);
                for(int i=0;i<40;i++) progress.Complete(catalog.Get(i).id);
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog),Is.EqualTo(40));
                Assert.That(catalog.Get(40).Available && progress.IsUnlocked(catalog,40),Is.True);
                for(int i=40;i<50;i++) progress.Complete(catalog.Get(i).id);
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog),Is.EqualTo(50));
                Assert.That(progress.IsUnlocked(catalog,50),Is.True);
                Assert.That(catalog.Get(50).Available,Is.True);
            }
            finally { foreach(var suffix in new[]{"",".bak",".tmp"}) if(File.Exists(path+suffix)) File.Delete(path+suffix); }
        }

        [Test] public void Loop008And011_FirebreakHasFiveBatchedPhasesAndExistingSafeguards()
        {
            var waves=AssetDatabase.FindAssets("t:EnemyWaveSettings",new[]{Data+"Waves"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w=>w.name.StartsWith("CP48_")).OrderBy(w=>w.name).ToArray();
            Assert.That(waves.Select(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(new[]{48,56,64,72,80}));
            Assert.That(waves.Select(w=>w.EliteEnemies.Sum(e=>e.Count)),Is.EqualTo(new[]{0,0,2,0,0}));
            Assert.That(waves.Sum(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(320));
            Assert.That(waves.Sum(w=>w.Enemies.Where(e=>e.Settings.name=="EnemySpawnSettings").Sum(e=>e.MinimumCount)),Is.EqualTo(144));
            Assert.That(waves[2].ArmoredAmmunitionProfile,Is.Not.Null);
            Assert.That(waves[4].WizardAmmunitionProfile,Is.Not.Null);
            Assert.That(waves[4].WaitForPersistentHazards,Is.True);
            Assert.That(waves.Take(4).All(w=>!w.WaitForPersistentHazards),Is.True);
            var floor=AssetDatabase.LoadAssetAtPath<Mesh>(Data+"Layouts/Campaign_48_Floor.asset");
            Assert.That(floor.bounds.size.x,Is.EqualTo(100)); Assert.That(floor.bounds.size.z,Is.EqualTo(100));
        }

        [TestCase(41), TestCase(42), TestCase(43), TestCase(44), TestCase(45)]
        [TestCase(46), TestCase(47), TestCase(48), TestCase(49), TestCase(50)]
        public void Loop002_ChapterFiveHasSafeNavigationExactWavesAndWiredObjectives(int n)
        {
            int[][] populations={new[]{8,24,36,48},new[]{8},new[]{8,26,38,48},new[]{14},new[]{30,44,58},new[]{12},new[]{16,20,22},new[]{48,56,64,72,80},new[]{36,48,60},new[]{12}};
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene($"{Scenes}Campaign_{n:00}.unity");
                var sub=UnityEngine.Object.FindFirstObjectByType<Unity.Scenes.SubScene>();
                Assert.That(AssetDatabase.GetAssetPath(sub.SceneAsset),Is.EqualTo($"{Scenes}Campaign_{n:00}/Campaign_{n:00} Sub Scene.unity"));
                EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(sub.SceneAsset));
                var crowd=CampaignBarricadeRoomTests.FirstCrowd();
                Assert.That(crowd.Waves.All(w=>AssetDatabase.GetAssetPath(w).StartsWith(Data)),Is.True);
                Assert.That(crowd.Waves.Select(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(populations[n-41]),$"Level {n}");
                Assert.That(crowd.Waves.All(w=>w.Enemies.Sum(e=>e.MinimumCount)==w.TotalEnemyCount && w.Enemies.All(e=>e.Weight==0)),Is.True);
                var navigation=UnityEngine.Object.FindFirstObjectByType<NavigationArenaAuthoring>();
                CampaignChapterTwoTests.AssertNavigationClearance(navigation,n);
                if(n is 41 or 43)
                {
                    var floor=AssetDatabase.LoadAssetAtPath<Mesh>(Data+$"Layouts/Campaign_{n:00}_Floor.asset");
                    Assert.That(floor.bounds.size.x,Is.EqualTo(n==41?60:62));
                    Assert.That(floor.bounds.size.z,Is.EqualTo(62));
                    Assert.That(navigation.participationAnchor,Is.EqualTo(new Vector2(0,-18)));
                    Assert.That(UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Length,
                        Is.EqualTo(n==41?2:3));
                    if(n==41) Assert.That(navigation.perimeterColliders.Length,Is.EqualTo(2));
                    Assert.That(crowd.barricade,Is.Null);
                    Assert.That(UnityEngine.Object.FindObjectsByType<GroundHazardAuthoring>(FindObjectsSortMode.None),Is.Empty);
                }
                if(n==42) CampaignBarricadeRoomTests.AssertRooms(n);
                if(n==44)
                {
                    var shell = crowd.barricade.GetComponent<ShellTargetAuthoring>();
                    Assert.That(shell.settings.requiredExplosions, Is.EqualTo(3));
                    Assert.That(crowd.barricade.completeOnDestruction, Is.True);
                    Assert.That(crowd.Waves.Single().Enemies.Single(e => e.Settings.Archetype
                        == Configuration.EnemyArchetype.Explosive).MinimumCount, Is.EqualTo(2));
                    Assert.That(UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None)
                        .Any(o => o.name == "Angled relic wing"), Is.True);
                }
                if(n==45)
                {
                    var floor=AssetDatabase.LoadAssetAtPath<Mesh>(Data+"Layouts/Campaign_45_Floor.asset");
                    Assert.That(floor.bounds.size.x,Is.EqualTo(62));
                    Assert.That(floor.bounds.size.z,Is.EqualTo(64));
                    Assert.That(navigation.participationAnchor,Is.EqualTo(new Vector2(0,-19)));
                    Assert.That(crowd.Waves.All(w=>w.ArmoredAmmunitionProfile!=null),Is.True);
                }
                if(n==46)
                {
                    var track=crowd.barricade.GetComponent<TrackObjectAuthoring>();
                    CampaignTrackRouteTests.AssertProgressiveTrack(track,n);
                    Assert.That(track.destination.GetComponentsInChildren<TrackSocketVisualAuthoring>().All(v=>v.trackObject==track),Is.True);
                    var marks=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="Track rail" || r.name=="Direction arrow").ToArray();
                    Assert.That(marks.Length,Is.EqualTo(18*(Array.IndexOf(CrowdPunch.Editor.GauntletProgressionBuilder.CampaignTrackLevels,n)+1))); Assert.That(marks.All(r=>r.bounds.max.y>-.99f),Is.True);
                }
                if(n==47)
                {
                    var point=crowd.GetComponent<ProtectedPointAuthoring>();
                    Assert.That(point.zoneSize,Is.EqualTo(new Vector2(8,4))); Assert.That(point.zoneCenter,Is.EqualTo(new Vector2(0,-46)));
                    Assert.That(point.settings.breachThreshold,Is.EqualTo(1)); Assert.That(point.settings.maximumPlayerAttackers,Is.EqualTo(3));
                    foreach(var w in crowd.Waves)
                    {
                        Assert.That(w.BatchSize,Is.EqualTo(4)); Assert.That(w.BatchInterval,Is.EqualTo(4));
                        Assert.That(w.ReplenishWhileBossLives || w.WaitForPersistentHazards,Is.False);
                        Assert.That(w.WizardAmmunitionProfile,Is.Null); Assert.That(w.ArmoredAmmunitionProfile,Is.Null);
                    }
                    Assert.That(crowd.Waves.Skip(1).All(w=>w.DelayBeforeWave==0),Is.True);
                }
                if (n == 49)
                {
                    var floor = GameObject.Find("Continuous Convex Floor");
                    var mesh = floor.GetComponent<MeshFilter>().sharedMesh;
                    Assert.That(floor.GetComponent<MeshCollider>().bounds.size.x, Is.EqualTo(64).Within(.001f));
                    Assert.That(floor.GetComponent<MeshCollider>().bounds.size.z, Is.EqualTo(66).Within(.001f));
                    Assert.That(mesh.subMeshCount, Is.EqualTo(floor.GetComponent<MeshRenderer>().sharedMaterials.Length).And.EqualTo(2));
                    Assert.That(mesh.GetSubMesh(0).bounds.size.y, Is.Zero, "Paving covers the flat top only.");
                    Assert.That(crowd.barricade, Is.Null);
                    Assert.That(crowd.Waves.All(w => w.SpawnRectangles.Count == 2), Is.True);
                    Assert.That(crowd.Waves[0].WizardAmmunitionProfile, Is.Not.Null);
                    var screen = UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None)
                        .Single(o => o.name == "Angled memorial screen");
                    Assert.That(screen.transform.position, Is.EqualTo(new Vector3(-2,-1,-3)));
                    Assert.That(screen.footprint, Is.EqualTo(new Vector2Int(9,5)));
                }
                var patches=UnityEngine.Object.FindObjectsByType<GroundHazardAuthoring>(FindObjectsSortMode.None);
                Assert.That(patches.Length,Is.EqualTo(n==42?3:n==48?5:n is 45 or 47 or 50?2:0));
                foreach(var patch in patches)
                {
                    Assert.That(UnityEngine.Object.FindObjectsByType<EnemyWaveSequenceAuthoring>(FindObjectsSortMode.None).Contains(patch.sequence),Is.True); Assert.That(patch.shape,Is.EqualTo(GroundHazardShape.Rectangle));
                    if(n==42 && patch.sequence.barricade.exit==null)
                    {
                        Assert.That(patch.width,Is.GreaterThan(0).And.LessThan(3)); Assert.That(patch.depth,Is.GreaterThan(0).And.LessThan(6));
                        Assert.That(patch.operation,Is.EqualTo(GroundHazardOperation.Periodic));
                    }
                    else
                    {
                        bool permanent=n==42 || n==48 && patch.name.EndsWith("outer pocket");
                        bool shortStrip=n==47 || n==45 && patch.name=="Southeast warning crossing";
                        Assert.That(patch.width,Is.EqualTo(3)); Assert.That(patch.depth,Is.EqualTo(permanent||shortStrip?6:8));
                        Assert.That(patch.operation,Is.EqualTo(permanent?GroundHazardOperation.AlwaysActive:GroundHazardOperation.Periodic));
                    }
                    if(n==50) foreach(var pillar in UnityEngine.Object.FindObjectsByType<FallingPillarAuthoring>(FindObjectsSortMode.None))
                    {
                        var d=new Vector2(Mathf.Max(0,Mathf.Abs(pillar.transform.position.x-patch.transform.position.x)-patch.width*.5f),Mathf.Max(0,Mathf.Abs(pillar.transform.position.z-patch.transform.position.z)-patch.depth*.5f));
                        Assert.That(d.magnitude,Is.GreaterThanOrEqualTo(crowd.dinoBoss.settings.pillarCrowdRadius+1));
                        Assert.That(pillar.boss,Is.EqualTo(crowd.dinoBoss));
                    }
                    if(n is 45 or 47 or 48)
                    {
                        Assert.That(patch.GetComponent<GroundHazardAppearanceAuthoring>().style,Is.EqualTo(GroundHazardStyle.Necropolis));
                        foreach(var rock in UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Where(o=>o.name=="Rock island"))
                        {
                            Vector3 d=patch.transform.position-rock.transform.position;
                            var gap=new Vector2(
                                Mathf.Max(0,Mathf.Abs(d.x)-(patch.width+rock.footprint.x)*.5f),
                                Mathf.Max(0,Mathf.Abs(d.z)-(patch.depth+rock.footprint.y)*.5f));
                            Assert.That(gap.magnitude,Is.GreaterThanOrEqualTo(4),$"Level {n}, {patch.name} is too close to {rock.name} at {rock.transform.position}.");
                        }
                    }
                    foreach(var range in patch.sequence.Waves.SelectMany(w=>w.SpawnRectangles))
                    {
                        var d=new Vector2(Mathf.Abs(range.Center.x-patch.transform.position.x),Mathf.Abs(range.Center.z-patch.transform.position.z));
                        Assert.That(d.x>range.Width*.5f+patch.width*.5f+.5f || d.y>range.Depth*.5f+patch.depth*.5f+.5f,Is.True,$"Level {n} spawn bank overlaps hazard.");
                    }
                }
                if(n is 45 or 47 or 48)
                {
                    float[] offsets=n==48?new[]{0f,8f/3f,16f/3f}:new[]{0f,4f};
                    Assert.That(patches.Where(p=>p.operation==GroundHazardOperation.Periodic).Select(p=>p.cycleOffset).OrderBy(x=>x),Is.EqualTo(offsets));
                }
                if(n==50)
                {
                    Assert.That(crowd.dinoBoss,Is.Not.Null);
                    var tuning=crowd.dinoBoss.settings.BakeBoss();
                    Assert.That(tuning.RequiredHits,Is.EqualTo(3)); Assert.That(tuning.EnemiesPerPillar,Is.EqualTo(2));
                    Assert.That(tuning.ChaseDurations,Is.EqualTo(new Unity.Mathematics.float3(6,4.5f,3.5f)));
                    Assert.That(tuning.WarningDuration,Is.EqualTo(1));
                    Assert.That(crowd.dinoBoss.settings.fallDirection,Is.EqualTo(PillarFallDirection.TowardBoss));
                    Assert.That(crowd.Waves.Single().ReplenishWhileBossLives,Is.True); Assert.That(crowd.Waves.Single().BossReplenishDelay,Is.EqualTo(4));
                }
            }
            finally { Restore(setup); }
        }


        private static void Restore(SceneSetup[] setup)
        {
            if(setup.Any(s=>s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }
    }
}
