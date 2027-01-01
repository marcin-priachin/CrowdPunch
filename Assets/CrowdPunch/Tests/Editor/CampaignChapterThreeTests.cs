using System;
using System.IO;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using EnemyArchetype = CrowdPunch.Configuration.EnemyArchetype;
using CrowdPunch.Mono.Levels;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class CampaignChapterThreeTests
    {
        private const string Data="Assets/CrowdPunch/Data/Campaign/";
        private const string Scenes="Assets/CrowdPunch/Scenes/Campaign/";

        [Test] public void Loop007_ChapterTwoSaveContinuesThroughThreeAndUnlocksFour()
        {
            string path=Path.GetFullPath("Temp/CampaignTests/"+Guid.NewGuid()+".json");
            try
            {
                var catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(Data+"Campaign.asset");
                var progress=new CampaignProgress(path);
                for(int i=0;i<20;i++) progress.Complete(catalog.Get(i).id);
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog),Is.EqualTo(20));
                Assert.That(catalog.Get(20).Available && progress.IsUnlocked(catalog,20),Is.True);
                for(int i=20;i<30;i++) progress.Complete(catalog.Get(i).id);
                progress=new CampaignProgress(path);
                Assert.That(progress.NextUnfinished(catalog),Is.EqualTo(30));
                Assert.That(progress.IsUnlocked(catalog,30),Is.True);
                Assert.That(catalog.Get(30).Available,Is.True);
            }
            finally { foreach(var suffix in new[]{"",".bak",".tmp"}) if(File.Exists(path+suffix)) File.Delete(path+suffix); }
        }

        [Test] public void Loop008_AuthoredLargeCrowdIncludesArmorSupplyAndAdditionalElites()
        {
            var waves=AssetDatabase.FindAssets("t:EnemyWaveSettings",new[]{Data+"Waves"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(w=>w.name.StartsWith("CP28_")).OrderBy(w=>w.name).ToArray();
            Assert.That(waves.Select(w=>w.TotalEnemyCount),Is.EqualTo(new[]{42,48,46,61}));
            Assert.That(waves.Select(w=>w.EliteEnemies.Sum(e=>e.Count)),Is.EqualTo(new[]{0,1,0,2}));
            Assert.That(waves.Sum(w=>w.TotalEnemyCount+w.EliteEnemies.Sum(e=>e.Count)),Is.EqualTo(200));
            Assert.That(waves[2].Enemies.Select(e => (e.Settings.Archetype, e.MinimumCount)), Is.EquivalentTo(new[]
            {
                (EnemyArchetype.Baseline, 25), (EnemyArchetype.Explosive, 9),
                (EnemyArchetype.Dasher, 8), (EnemyArchetype.AlienSpike, 4)
            }));
            Assert.That(waves[3].Enemies.Select(e => (e.Settings.Archetype, e.MinimumCount)), Is.EquivalentTo(new[]
            {
                (EnemyArchetype.Baseline, 34), (EnemyArchetype.Ranged, 9), (EnemyArchetype.Dasher, 7),
                (EnemyArchetype.Armored, 4), (EnemyArchetype.MushroomShooter, 7)
            }));
            for (int phase=0; phase<waves.Length; phase++)
            {
                bool timed = phase % 2 == 0;
                Assert.That(waves[phase].ActivationMode, Is.EqualTo(timed ? EnemyWaveActivationMode.DurationElapsed
                    : EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated));
                Assert.That(waves[phase].Duration, Is.EqualTo(phase switch { 0 => 6f, 2 => 12f, _ => 0f }));
                Assert.That(waves[phase].DelayBeforeWave, Is.EqualTo(timed ? 3f : 0f));
            }
            Assert.That(new[]{waves[0], waves[1], waves[3]}.All(w=>w.ArmoredAmmunitionProfile!=null),Is.True);
            var floor=AssetDatabase.LoadAssetAtPath<Mesh>(Data+"Layouts/Campaign_28_Floor.asset");
            Assert.That(floor.bounds.size.x,Is.EqualTo(100)); Assert.That(floor.bounds.size.z,Is.EqualTo(100));
        }

        [Test] public void Loop002_ChapterThreeScenesHaveSafeNavigationObjectivesAndHazardSpawnBanks()
        {
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                for(int n=21;n<=30;n++)
                {
                    EditorSceneManager.OpenScene($"{Scenes}Campaign_{n:00}.unity");
                    var sub=UnityEngine.Object.FindFirstObjectByType<Unity.Scenes.SubScene>();
                    Assert.That(AssetDatabase.GetAssetPath(sub.SceneAsset),Is.EqualTo($"{Scenes}Campaign_{n:00}/Campaign_{n:00} Sub Scene.unity"));
                    EditorSceneManager.OpenScene(AssetDatabase.GetAssetPath(sub.SceneAsset));
                    var crowd=CampaignBarricadeRoomTests.FirstCrowd();
                    Assert.That(crowd.Waves.All(w=>AssetDatabase.GetAssetPath(w).StartsWith(Data)),Is.True);
                    CampaignChapterTwoTests.AssertNavigationClearance(UnityEngine.Object.FindFirstObjectByType<NavigationArenaAuthoring>(),n);
                    if (n is 21 or 23)
                    {
                        var floor = GameObject.Find("Continuous Convex Floor").GetComponent<MeshCollider>();
                        Assert.That(floor.bounds.size.x, Is.EqualTo(54).Within(.001f));
                        Assert.That(floor.bounds.size.z, Is.EqualTo(n == 21 ? 54 : 56).Within(.001f));
                        Assert.That(crowd.barricade, Is.Null);
                        var totals = crowd.Waves.Select(w => w.TotalEnemyCount + w.EliteEnemies.Sum(e => e.Count));
                        Assert.That(totals, Is.EqualTo(n == 21 ? new[] { 8, 22, 28, 34 } : new[] { 10, 24, 28, 34 }));
                        var rocks = UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None);
                        if (n == 21)
                        {
                            Assert.That(crowd.Waves.All(w => w.ArmoredAmmunitionProfile != null), Is.True);
                            Assert.That(rocks.Single().transform.position.z, Is.EqualTo(21).Within(.001f));
                        }
                        else
                        {
                            Assert.That(rocks, Is.Empty, "The Elite introduction needs an open diagonal.");
                            Assert.That(crowd.Waves.Select(w => w.EliteEnemies.Sum(e => e.Count)), Is.EqualTo(new[] { 1, 0, 0, 1 }));
                        }
                    }
                    if(n==22) CampaignBarricadeRoomTests.AssertRooms(n);
                    if(n==24)
                    {
                        var point=crowd.GetComponent<ProtectedPointAuthoring>();
                        Assert.That(point.zoneSize,Is.EqualTo(new Vector2(8,4)));
                        Assert.That(point.zoneCenter,Is.EqualTo(new Vector2(0,-46)));
                        Assert.That(point.settings.breachThreshold,Is.EqualTo(1));
                        Assert.That(AssetDatabase.GetAssetPath(point.settings),Does.StartWith(Data));
                        Assert.That(crowd.Waves.Select(w=>w.TotalEnemyCount),Is.EqualTo(new[]{12,16,20}));
                        foreach(var w in crowd.Waves)
                        {
                            Assert.That(w.BatchSize,Is.EqualTo(4)); Assert.That(w.BatchInterval,Is.EqualTo(4));
                            Assert.That(w.ArmoredAmmunitionProfile,Is.Null); Assert.That(w.ReplenishWhileBossLives,Is.False);
                        }
                        Assert.That(crowd.Waves.Skip(1).All(w=>w.DelayBeforeWave==5),Is.True);
                    }
                    if(n==26)
                    {
                        var track=crowd.barricade.GetComponent<TrackObjectAuthoring>();
                        CampaignTrackRouteTests.AssertProgressiveTrack(track,n);
                    }
                    var patches=UnityEngine.Object.FindObjectsByType<GroundHazardAuthoring>(FindObjectsSortMode.None);
                    Assert.That(patches.Length,Is.EqualTo(n==28?3:n==25||n==26||n==27?1:0));
                    if (n is 25 or 27)
                    {
                        var floor = GameObject.Find("Continuous Convex Floor").GetComponent<MeshCollider>();
                        var patch = patches.Single();
                        Assert.That(floor.bounds.size.x, Is.EqualTo(56).Within(.001f));
                        Assert.That(floor.bounds.size.z, Is.EqualTo(n == 25 ? 56 : 60).Within(.001f));
                        var counts = n == 25 ? new[] { 24, 32, 44 } : new[] { 24, 34, 46 };
                        Assert.That(crowd.Waves.Select(w => w.TotalEnemyCount), Is.EqualTo(counts));
                        Assert.That(crowd.barricade, Is.Null);
                        if (n == 25)
                        {
                            Assert.That(patch.operation, Is.EqualTo(GroundHazardOperation.AlwaysActive));
                            Assert.That(patch.shape, Is.EqualTo(GroundHazardShape.Circle));
                            Assert.That(patch.radius, Is.EqualTo(6));
                            Assert.That(patch.transform.position.x + patch.radius, Is.LessThan(0));
                        }
                        else
                        {
                            var island = UnityEngine.Object.FindObjectsByType<SolidObstacleAuthoring>(FindObjectsSortMode.None).Single();
                            Assert.That(island.Size, Is.EqualTo(new Vector2(6,20)));
                            Assert.That(patch.operation, Is.EqualTo(GroundHazardOperation.Periodic));
                            Assert.That(patch.shape, Is.EqualTo(GroundHazardShape.Rectangle));
                            Assert.That(patch.depth, Is.EqualTo(6));
                            Assert.That(patch.transform.position.x - patch.width * .5f, Is.LessThan(island.transform.position.x + island.Size.x * .5f));
                            Assert.That(patch.transform.position.x + patch.width * .5f, Is.EqualTo(floor.bounds.max.x).Within(.001f));
                        }
                    }
                    foreach(var patch in patches)
                    {
                        Assert.That(patch.sequence,Is.EqualTo(crowd)); Assert.That(patch.firstWave,Is.Zero);
                        Assert.That(patch.damage,Is.EqualTo(12)); Assert.That(patch.damageInterval,Is.EqualTo(.75f));
                        var half=patch.shape==GroundHazardShape.Circle?Vector2.one*patch.radius:new Vector2(patch.width,patch.depth)*.5f;
                        if(patch.operation==GroundHazardOperation.Periodic)
                        {
                            Assert.That(patch.inactiveDuration,Is.EqualTo(4)); Assert.That(patch.warningDuration,Is.EqualTo(1.5f));
                            Assert.That(patch.activeDuration,Is.EqualTo(2.5f));
                        }
                        foreach(var range in crowd.Waves.SelectMany(w=>w.SpawnRectangles))
                        {
                            var separation=new Vector2(Mathf.Abs(range.Center.x-patch.transform.position.x),Mathf.Abs(range.Center.z-patch.transform.position.z));
                            Assert.That(separation.x>range.Width*.5f+half.x+.5f || separation.y>range.Depth*.5f+half.y+.5f,Is.True,$"Level {n} spawn bank intersects a hazard footprint.");
                        }
                    }
                    if(n==29) { Assert.That(crowd.barricade.cover.settings.openingDegrees,Is.EqualTo(100)); Assert.That(crowd.barricade.cover.settings.degreesPerSecond,Is.EqualTo(20)); }
                    if (n==30)
                    {
                        var chicken = UnityEngine.Object.FindFirstObjectByType<ChickenBossAuthoring>();
                        Assert.That(crowd.chickenBoss,Is.EqualTo(chicken));
                        Assert.That(chicken.projectilePrefab,Is.Not.Null);
                        Assert.That(AssetDatabase.GetAssetPath(chicken.settings),Does.StartWith(Data));
                        Assert.That(chicken.settings.projectileLaunchFrame,Is.EqualTo(12));
                        Assert.That(chicken.settings.firingAnimationLastFrame,Is.EqualTo(30));
                        Assert.That(crowd.Waves.Single().TotalEnemyCount,Is.EqualTo(6));
                        Assert.That(crowd.Waves.Single().BossReplenishDelay,Is.EqualTo(4));
                    }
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
