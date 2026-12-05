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
    public sealed class CampaignChapterSixTests
    {
        private const string Data="Assets/CrowdPunch/Data/Campaign/";
        private const string Scenes="Assets/CrowdPunch/Scenes/Campaign/";

        [Test] public void Loop007_ChapterFiveSaveContinuesThroughSixAndUnlocksSeven()
        {
            string path=Path.GetFullPath("Temp/CampaignTests/"+Guid.NewGuid()+".json");
            try
            {
                var catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(Data+"Campaign.asset");
                var progress=new CampaignProgress(path);
                for(int i=0;i<50;i++) progress.Complete(catalog.Get(i).id);
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog),Is.EqualTo(50));
                Assert.That(catalog.Get(50).Available && progress.IsUnlocked(catalog,50),Is.True);
                for(int i=50;i<60;i++) progress.Complete(catalog.Get(i).id);
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog),Is.EqualTo(60));
                Assert.That(progress.IsUnlocked(catalog,60),Is.True);
                Assert.That(catalog.Get(60).Available,Is.True);
            }
            finally { foreach(var suffix in new[]{"",".bak",".tmp"}) if(File.Exists(path+suffix)) File.Delete(path+suffix); }
        }

        [Test] public void Loop008And011_MovingBatteriesHasFiveBatchedPhasesAndExistingSafeguards()
        {
            var waves=AssetDatabase.FindAssets("t:EnemyWaveSettings",new[]{Data+"Waves"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w=>w.name.StartsWith("CP58_")).OrderBy(w=>w.name).ToArray();
            Assert.That(waves.Select(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(new[]{48,56,64,72,88}));
            Assert.That(waves.Select(w=>w.EliteEnemies.Sum(e=>e.Count)),Is.EqualTo(new[]{0,0,2,0,0}));
            Assert.That(waves.Sum(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(328));
            Assert.That(waves.Sum(w=>w.Enemies.Where(e=>e.Settings.name=="EnemySpawnSettings").Sum(e=>e.MinimumCount)),Is.EqualTo(146));
            Assert.That(waves[2].ArmoredAmmunitionProfile,Is.Not.Null);
            Assert.That(waves[4].WizardAmmunitionProfile,Is.Not.Null);
            Assert.That(waves[4].WaitForPersistentHazards,Is.True);
            Assert.That(waves.Take(4).All(w=>!w.WaitForPersistentHazards),Is.True);
            var floor=AssetDatabase.LoadAssetAtPath<Mesh>(Data+"Layouts/Campaign_58_Floor.asset");
            Assert.That(floor.bounds.size.x,Is.EqualTo(100)); Assert.That(floor.bounds.size.z,Is.EqualTo(100));
        }

        [TestCase(51), TestCase(52), TestCase(53), TestCase(54), TestCase(55)]
        [TestCase(56), TestCase(57), TestCase(58), TestCase(59), TestCase(60)]
        public void Loop002_ChapterSixWiresSafeLayoutsExactWavesAndObjectiveSettings(int n)
        {
            int[][] populations={new[]{12},new[]{8,32,44,60},new[]{16},new[]{16},new[]{36,52,64},new[]{8},new[]{16,20,22},new[]{48,56,64,72,88},new[]{40,52,68},new[]{10}};
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.OpenScene($"{Scenes}Campaign_{n:00}.unity");
                var sub=UnityEngine.Object.FindFirstObjectByType<Unity.Scenes.SubScene>();
                Assert.That(AssetDatabase.GetAssetPath(sub.SceneAsset),Is.EqualTo($"{Scenes}Campaign_{n:00}/Campaign_{n:00} Sub Scene.unity"));
                EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(sub.SceneAsset));
                var crowd=CampaignBarricadeRoomTests.FirstCrowd();
                Assert.That(crowd.Waves.All(w=>AssetDatabase.GetAssetPath(w).StartsWith(Data)),Is.True);
                Assert.That(crowd.Waves.Select(CampaignEnemyRevisionTests.PhysicalPopulation),Is.EqualTo(populations[n-51]),$"Level {n}");
                Assert.That(crowd.Waves.All(w=>w.Enemies.Sum(e=>e.MinimumCount)==w.TotalEnemyCount && w.Enemies.All(e=>e.Weight==0)),Is.True);
                CampaignChapterTwoTests.AssertNavigationClearance(UnityEngine.Object.FindFirstObjectByType<NavigationArenaAuthoring>(),n);
                if(n is 53 or 54)
                {
                    var support=crowd.Waves.Single();
                    string shooter=n==53?"MushroomShooterSpawnSettings":"SporellaSpawnSettings";
                    Assert.That(support.Enemies.ToDictionary(e=>e.Settings.name,e=>e.MinimumCount),Is.EquivalentTo(
                        new System.Collections.Generic.Dictionary<string,int> {
                            {"EnemySpawnSettings",13},{"ExplosiveEnemySpawnSettings",2},{shooter,1}
                        }));
                    Assert.That(support.ReplenishWhileBossLives,Is.True);
                    Assert.That(support.BossReplenishDelay,Is.EqualTo(4));
                    Assert.That(support.BatchSize,Is.EqualTo(4)); Assert.That(support.BatchInterval,Is.EqualTo(1.5f));
                }
                if(n==51)
                {
                    var shell=crowd.barricade.GetComponent<ShellTargetAuthoring>().settings;
                    Assert.That(shell.requiredExplosions,Is.EqualTo(3)); Assert.That(shell.exploderReplacementDelay,Is.EqualTo(4));
                    Assert.That(shell.coreMaxHealth,Is.GreaterThan(0));
                    var support=crowd.Waves.Single();
                    Assert.That(support.Enemies.Select(e=>e.Settings.name+":"+e.MinimumCount),
                        Is.EquivalentTo(new[]{"EnemySpawnSettings:8", "RangedEnemySpawnSettings:2", "ExplosiveEnemySpawnSettings:2"}));
                    Assert.That(support.ReplenishWhileBossLives,Is.True);
                    Assert.That(support.BatchSize,Is.EqualTo(4)); Assert.That(support.BatchInterval,Is.EqualTo(1.5f));
                    Assert.That(UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Length,Is.EqualTo(2));
                }
                if(n==52)
                {
                    var floor=AssetDatabase.LoadAssetAtPath<Mesh>(Data+"Layouts/Campaign_52_Floor.asset");
                    Assert.That(floor.bounds.size.x,Is.EqualTo(64));
                    Assert.That(floor.bounds.size.z,Is.EqualTo(66));
                    Assert.That(UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Length,Is.EqualTo(2));
                    Assert.That(crowd.Waves.All(w=>!w.WaitForPersistentHazards && w.WizardAmmunitionProfile==null),Is.True);
                }
                if(n==53)
                {
                    Assert.That(crowd.barricade.settings.requiredHits,Is.EqualTo(4));
                    var cover=crowd.barricade.cover.settings;
                    Assert.That(cover.openingDegrees,Is.EqualTo(90)); Assert.That(cover.degreesPerSecond,Is.EqualTo(34));
                    Assert.That(cover.rotationMode,Is.EqualTo(CoverRotationMode.ReversePeriodically));
                    Assert.That(cover.reverseSeconds,Is.EqualTo(5)); Assert.That(cover.hitResponse,Is.EqualTo(CoverHitResponse.None));
                    Assert.That(UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Length,Is.EqualTo(2));
                }
                if(n==54)
                {
                    var track=crowd.barricade.GetComponent<TrackObjectAuthoring>();
                    CampaignTrackRouteTests.AssertProgressiveTrack(track,n);
                    Assert.That(track.destination.GetComponentsInChildren<TrackSocketVisualAuthoring>().All(v=>v.trackObject==track),Is.True);
                    var marks=UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r=>r.name=="Track rail" || r.name=="Direction arrow").ToArray();
                    Assert.That(marks.Length,Is.EqualTo(18*(Array.IndexOf(CrowdPunch.Editor.GauntletProgressionBuilder.CampaignTrackLevels,n)+1))); Assert.That(marks.All(r=>r.bounds.max.y>-.99f),Is.True);
                }
                if(n==55)
                {
                    Assert.That(crowd.Waves.Take(2).All(w=>w.WizardAmmunitionProfile==null && !w.WaitForPersistentHazards),Is.True);
                    Assert.That(crowd.Waves[2].WizardAmmunitionProfile!=null && crowd.Waves[2].WaitForPersistentHazards,Is.True);
                    Assert.That(crowd.Waves[2].ArmoredAmmunitionProfile,Is.Not.Null);
                }
                if(n is 55 or 59)
                {
                    var floor=UnityEngine.Object.FindObjectsByType<MeshFilter>().Single(f=>f.name=="Continuous Convex Floor");
                    Assert.That(floor.sharedMesh.bounds.size.x,Is.EqualTo(n==55?66:68));
                    Assert.That(floor.sharedMesh.bounds.size.z,Is.EqualTo(68));
                    var materials=floor.GetComponent<MeshRenderer>().sharedMaterials;
                    Assert.That(materials.Length,Is.EqualTo(floor.sharedMesh.subMeshCount));
                    Assert.That(materials[0].GetTexture("_BaseMap"),Is.Not.Null);
                    Assert.That(crowd.barricade,Is.Null);
                }
                if(n==56) CampaignBarricadeRoomTests.AssertRooms(n);
                if(n==57)
                {
                    var point=crowd.GetComponent<ProtectedPointAuthoring>();
                    Assert.That(point.zoneSize,Is.EqualTo(new Vector2(8,4))); Assert.That(point.zoneCenter,Is.EqualTo(new Vector2(0,-46)));
                    Assert.That(point.settings.breachThreshold,Is.EqualTo(1)); Assert.That(point.settings.maximumPlayerAttackers,Is.EqualTo(3));
                    foreach(var w in crowd.Waves)
                    {
                        Assert.That(w.EliteEnemies.Sum(e=>e.Count),Is.Zero);
                        Assert.That(w.BatchSize,Is.EqualTo(4)); Assert.That(w.BatchInterval,Is.EqualTo(4));
                        Assert.That(w.ReplenishWhileBossLives || w.WaitForPersistentHazards,Is.False);
                        Assert.That(w.WizardAmmunitionProfile,Is.Null); Assert.That(w.ArmoredAmmunitionProfile,Is.Null);
                    }
                    Assert.That(crowd.Waves.Skip(1).All(w=>w.DelayBeforeWave==0),Is.True);
                }
                var patches=UnityEngine.Object.FindObjectsByType<GroundHazardAuthoring>(FindObjectsSortMode.None);
                Assert.That(patches.Length,Is.EqualTo(n==58?5:n is 54 or 55 or 57?3:n==60?2:0));
                foreach(var patch in patches)
                {
                    Assert.That(patch.sequence,Is.EqualTo(crowd)); Assert.That(patch.shape,Is.EqualTo(GroundHazardShape.Rectangle));
                    Assert.That(patch.width,Is.EqualTo(3));
                    Assert.That(patch.depth,Is.EqualTo(n==54?4:n is 55 or 57?6:8));
                    Assert.That(patch.operation,Is.EqualTo(GroundHazardOperation.Periodic));
                    Assert.That(patch.inactiveDuration,Is.EqualTo(4)); Assert.That(patch.warningDuration,Is.EqualTo(1.5f)); Assert.That(patch.activeDuration,Is.EqualTo(2.5f));
                    if(n is 54 or 55 or 57 or 58)
                    {
                        Assert.That(patch.GetComponent<GroundHazardAppearanceAuthoring>().style,Is.EqualTo(GroundHazardStyle.Canyon));
                        AssertHazardClearance(n,patch);
                    }
                    foreach(var range in crowd.Waves.SelectMany(w=>w.SpawnRectangles))
                    {
                        var d=new Vector2(Mathf.Abs(range.Center.x-patch.transform.position.x),Mathf.Abs(range.Center.z-patch.transform.position.z));
                        Assert.That(d.x>range.Width*.5f+patch.width*.5f+.5f || d.y>range.Depth*.5f+patch.depth*.5f+.5f,Is.True,$"Level {n} spawn bank overlaps hazard.");
                    }
                }
                if(patches.Length>0)
                {
                    float[] offsets=n switch {54=>new[]{0f,2f,4f},55 or 57=>new[]{0f,8f/3f,16f/3f},58=>new[]{0f,1.6f,3.2f,4.8f,6.4f},_=>new[]{0f,4f}};
                    Assert.That(patches.Select(p=>p.cycleOffset).OrderBy(x=>x),Is.EqualTo(offsets));
                }
                if(n==60)
                {
                    Assert.That(crowd.rollingBoss,Is.Not.Null);
                    Assert.That(AssetDatabase.GetAssetPath(crowd.rollingBoss.settings),Does.StartWith(Data));
                    var tuning=crowd.rollingBoss.settings.Bake();
                    Assert.That(tuning.Health,Is.EqualTo(600)); Assert.That(tuning.Aim,Is.EqualTo(RollingAim.Reflect));
                    Assert.That(tuning.PauseDurations,Is.EqualTo(new Unity.Mathematics.float3(2.5f,1.8f,1.2f)));
                    var original=AssetDatabase.LoadAssetAtPath<RollingBossSettings>(Data+"Settings/L20_Rolling.asset").Bake();
                    Assert.That(tuning.RollSpeeds,Is.EqualTo(original.RollSpeeds));
                    Assert.That(crowd.Waves.Single().ReplenishWhileBossLives,Is.True); Assert.That(crowd.Waves.Single().BossReplenishDelay,Is.EqualTo(4));
                }
            }
            finally { Restore(setup); }
        }

        private static void AssertHazardClearance(int level, GroundHazardAuthoring patch)
        {
            Vector2 center=new(patch.transform.position.x,patch.transform.position.z);
            Vector2 halfSize=new(patch.width*.5f,patch.depth*.5f);
            void Check(Vector2 min, Vector2 max, string obstacle, float clearance=4)
            {
                Vector2 gap=Vector2.Max(Vector2.zero,Vector2.Max(min-center-halfSize,center-halfSize-max));
                Assert.That(gap.magnitude,Is.GreaterThanOrEqualTo(clearance),$"Level {level}: {patch.name} is too close to {obstacle}.");
            }
            foreach(var rock in UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Where(o=>o.name=="Rock island" || level==54))
            {
                Vector2 position=new(rock.transform.position.x,rock.transform.position.z);
                Vector2 extent=(Vector2)rock.footprint*.5f;
                Check(position-extent,position+extent,$"rock at {position}");
            }
            if(level==54)
            {
                var track=UnityEngine.Object.FindFirstObjectByType<TrackObjectAuthoring>();
                var route=new[]{track.transform}.Concat(track.corners).Append(track.destination)
                    .Select(t=>new Vector2(t.position.x,t.position.z)).ToArray();
                Vector3 size=track.GetComponent<BarricadeAuthoring>().size;
                Vector2 carrierHalfSize=new(size.x*.5f,size.z*.5f);
                for(int i=1;i<route.Length;i++)
                {
                    Vector2 start=route[i-1], end=route[i];
                    Check(Vector2.Min(start,end)-carrierHalfSize,Vector2.Max(start,end)+carrierHalfSize,$"carrier sweep on leg {i}",1.25f);
                }

                bool Covers(Vector2 point) => Mathf.Abs(point.x-center.x)<=halfSize.x &&
                    Mathf.Abs(point.y-center.y)<=halfSize.y;
                if(patch.name=="East pressure crossing")
                    Assert.That(Covers(new Vector2(11,-5)),Is.True,"The direct east shortcut crosses the warning strip.");
                for(int z=-11;z<=3;z++)
                    Assert.That(Covers(new Vector2(16,z)),Is.False,"The cool east bypass stays open.");
                for(int x=11;x<=16;x++)
                {
                    Assert.That(Covers(new Vector2(x,-11)),Is.False,"The bypass has a clear entrance.");
                    Assert.That(Covers(new Vector2(x,3)),Is.False,"The bypass has a clear exit.");
                }
            }
            if(level==57)
                Assert.That(Mathf.Abs(center.x)-halfSize.x,Is.GreaterThan(4),"Leave a clear centre lane to the protected zone.");
        }

        [Test] public void Roll006_IntroductionKeepsTheOriginalRollingRules()
        {
            var intro=AssetDatabase.LoadAssetAtPath<RollingBossSettings>(Data+"Settings/L20_Rolling.asset").Bake();
            Assert.That(intro.Health,Is.EqualTo(500));
            Assert.That(intro.Aim,Is.EqualTo(RollingAim.ReaimOnCollision));
        }

        private static void Restore(SceneSetup[] setup)
        {
            if(setup.Any(s=>s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }
    }
}
