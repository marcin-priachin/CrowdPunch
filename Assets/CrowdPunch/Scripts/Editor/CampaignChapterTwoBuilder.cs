using System;
using System.IO;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Configuration;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor
{
    public static partial class GauntletProgressionBuilder
    {
        private static Level[] ChapterTwoLayoutRecipes() => new[]
        {
            new Level { Name="First Fuse", Outline=OvalCourt(50,52), Spacing=new Vector2(44,46), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("First Fuse",7,new[]{Range(0,-3,14,10)},x:1,batch:4,interval:5,replenishWhileBossLives:false),
                W("Fuse Chains",13,new[]{Range(-11,6,9,10),Range(11,6,9,10)},x:7,delay:2,next:3,batch:5,interval:4,replenishWhileBossLives:false),
                W("Loading Crossfire",15,new[]{Range(1,15,16,9),Range(-14,-2,8,12)},r:4,x:5,delay:0,next:3,batch:6,interval:4,replenishWhileBossLives:false),
                W("Final Ignition",16,new[]{Range(-12,10,10,10),Range(13,-5,9,13)},r:4,x:8,delay:0,batch:7,interval:4,replenishWhileBossLives:false) } },
            new Level { Name="Crack the Shell", Outline=Clipped(32,32,4), Spacing=new Vector2(26,26), Entry=new Vector2(0,-11), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Shell Ammunition",8,new[]{Range(-9,0,4,20),Range(9,0,4,20)},x:2) } },
            new Level { Name="Blast the Gate", Outline=Clipped(30,42,3), Spacing=new Vector2(24,36), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Blast Ammunition",10,new[]{Range(-8,-2,4,22),Range(8,-2,4,22)},x:2) } },
            new Level { Name="Committed Charge", Outline=Clipped(52,52,5), Spacing=new Vector2(46,46), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("First Charge",7,new[]{Range(0,-3,12,10)},d:1,batch:4,interval:5,replenishWhileBossLives:false),
                W("Paired Charge",17,new[]{Range(-13,6,12,16),Range(13,6,12,16)},d:5,next:3,batch:6,interval:4,replenishWhileBossLives:false),
                W("Crossing Charges",17,new[]{Range(-15,-3,12,16),Range(12,11,14,16)},x:3,d:4,delay:0,next:3,batch:7,interval:4,replenishWhileBossLives:false),
                W("Running Crossfire",20,new[]{Range(14,-8,14,16),Range(-12,14,14,16)},r:4,d:6,delay:0,batch:8,interval:4,replenishWhileBossLives:false) } },
            new Level { Name="Crossed Threats", Outline=new[]{new Vector2(-15,-27),new Vector2(15,-27),
                new Vector2(26,8),new Vector2(0,27),new Vector2(-26,8)},
                Spacing=new Vector2(46,48), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("West Threats",7,new[]{Range(-9,-6,8,8)},alienSpike:1,batch:4,interval:5,replenishWhileBossLives:false),
                W("East Threats",13,new[]{Range(-14,4,9,12),Range(12,8,9,10)},x:7,alienSpike:2,delay:2,next:3,batch:6,interval:4,replenishWhileBossLives:false),
                W("Forked Charge",14,new[]{Range(0,16,14,7),Range(13,-9,8,12)},x:6,d:3,alienSpike:3,delay:0,next:3,batch:7,interval:4,replenishWhileBossLives:false),
                W("Crossed Volleys",19,new[]{Range(-13,-9,8,12),Range(10,10,8,8)},x:9,alienSpike:4,delay:0,batch:8,interval:4,replenishWhileBossLives:false) } },
            new Level { Name="Fuse Lines", Outline=Clipped(53,54,5), Spacing=new Vector2(47,48), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Block Ammunition",15,new[]{Range(0,12,24,12)},x:6,alienSpike:3,next:4,batch:6,interval:5,replenishWhileBossLives:false),
                W("West Fuses",17,new[]{Range(-17,5,8,22)},r:4,x:5,alienSpike:4,delay:0,next:4,batch:7,interval:5,replenishWhileBossLives:false),
                W("Crossed Fuses",19,new[]{Range(17,7,8,20),Range(-11,18,12,8)},x:8,d:4,alienSpike:5,delay:0,batch:8,interval:5,replenishWhileBossLives:false) } },
            new Level { Name="Moving Window", Outline=Clipped(36,32,4), Spacing=new Vector2(30,26), Entry=new Vector2(0,-11), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Window Ammunition",9,new[]{Range(0,10,18,4),Range(0,-10,18,4)},x:2,alienSpike:1) } },
            new Level { Name="Crowd Reaction", Outline=Rectangle(94,94), Spacing=new Vector2(90,90), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("North Reaction",18,new[]{Range(0,21.62f,60.16f,22.56f)},x:10,alienSpike:4),
                W("West Charges",22,new[]{Range(-25.38f,0,22.56f,60.16f)},r:4,d:9,mushroom:5),
                W("East Fuses",26,new[]{Range(25.38f,0,22.56f,60.16f)},x:15,alienSpike:7),
                W("Split Reaction",31,new[]{Range(-14.335f,26.32f,60.16f,22.56f),Range(14.335f,26.32f,60.16f,22.56f)},r:8,d:10,mushroom:7) } },
            new Level { Name="Push from Behind", Outline=Clipped(30,42,4), Spacing=new Vector2(24,36), Entry=new Vector2(2,-15), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Behind the Block",8,new[]{Range(-9,-2,4,24),Range(11,0,3,24)},x:2) } }
        };

        private static Level[] ChapterTwoDesigns()
        {
            var levels = ChapterTwoLayoutRecipes();
            for (int index = 0; index < levels.Length; index++)
            {
                var waves = levels[index].Waves;
                bool largeArena = index + 11 == 18;
                for (int phase = 0; phase < waves.Length; phase++)
                {
                    var wave = waves[phase];
                    if (index + 11 is 11 or 14 or 15 or 16) continue;
                    wave.Batch = largeArena ? 8 : 4;
                    wave.Interval = largeArena ? 6 : 5;
                    if (!largeArena) continue;
                    wave.Delay = phase == 0 ? 3 : 0;
                    wave.NextAfter = phase < waves.Length - 1 ? 6 : -1;
                }
            }
            return levels;
        }

        private static Wave ChickenCrowd()
            => W("Chicken Crowd", 6, new[] { Range(0, 0, 28, 28) }, batch: 4, interval: 5);

        [MenuItem("Crowd Punch/Campaign/Apply Chapter Two Encounter Revision")]
        public static void ApplyChapterTwoEncounterRevision()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
            for (int index = 0; index < SceneManager.sceneCount; index++)
                if (SceneManager.GetSceneAt(index).isDirty)
                    throw new InvalidOperationException("Save open scenes before authoring.");

            var designs = ChapterTwoDesigns().Select(level => level.Waves)
                .Append(new[] { RollingCrowd() }).ToArray();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
                if (catalog == null || catalog.Count < 20 || Enumerable.Range(10, 10).Any(i => !catalog.Get(i).Available))
                    throw new InvalidOperationException("An installed Chapter Two is required.");

                // Read the wired spawn regions before touching any saved wave.
                for (int index = 0; index < designs.Length; index++)
                {
                    int level = index + 11;
                    EditorSceneManager.OpenScene(CampaignSub(level), OpenSceneMode.Single);
                    var encounter = UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
                    if (encounter == null || encounter.Waves.Count != designs[index].Length)
                        throw new InvalidOperationException($"Unexpected wave wiring in level {level}.");
                    for (int phase = 0; phase < encounter.Waves.Count; phase++)
                    {
                        var existing = encounter.Waves[phase];
                        var recipe = designs[index][phase];
                        string name = ChapterTwoWaveName(level, phase, recipe);
                        if (existing == null || AssetDatabase.GetAssetPath(existing) != CampaignData + "Waves/" + name + ".asset")
                            throw new InvalidOperationException($"Missing or unexpected wave asset {name}.");
                        recipe.Ranges = existing.SpawnRectangles.ToArray();
                    }
                }
                var profiles = LoadCampaignProfiles();
                foreach (int index in new[] { 0, 1, 2, 3, 12, 13 })
                    if (profiles[index].EnemyPrefab == null)
                        throw new InvalidOperationException("Missing prefab for " + profiles[index].name);
                for (int index = 0; index < designs.Length; index++)
                    for (int phase = 0; phase < designs[index].Length; phase++)
                    {
                        var recipe = designs[index][phase];
                        WaveAsset(ChapterTwoWaveName(index + 11, phase, recipe), recipe, profiles, CampaignData + "Waves/");
                    }
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("LOOP-011: Chapter Two revised in place. Alien Spike at 15/17/18; timed reinforcements and 176 enemies at 18.");
        }

        private static string ChapterTwoWaveName(int level, int phase, Wave recipe)
            => $"CP{level:00}_{phase + 1:00}_" + recipe.Name.Replace(' ', '_');

        private static Vector2[] OvalCourt(float width, float depth) => Enumerable.Range(0,12)
            .Select(i => new Vector2(Mathf.Cos(i*Mathf.PI/6)*width/2, Mathf.Sin(i*Mathf.PI/6)*depth/2)).ToArray();

        [MenuItem("Crowd Punch/Campaign/Create Chapter Two")]
        public static void BuildChapterTwo()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            if (catalog == null || catalog.Count != 80) throw new InvalidOperationException("Chapter One's 80-level catalog is required.");
            for (int number=11; number<=20; number++)
                if (catalog.Get(number-1).Available || File.Exists($"{CampaignScenes}Campaign_{number:00}.unity"))
                    throw new InvalidOperationException("Chapter Two content already exists. Edit its saved assets; this recipe never overwrites authored encounters.");
            for (int i=0; i<SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before authoring.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var designs = ChapterTwoDesigns();
                for (int i=0; i<designs.Length; i++)
                {
                    var profiles = LoadCampaignProfiles();
                    BuildLevel(i+10, designs[i], profiles, AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/Ground.mat"),
                        MaterialAsset("GauntletWalls",Color.gray), MaterialAsset("GauntletLanes",Color.gray),
                        MaterialAsset("GauntletBackdrop",Color.gray), CampaignData);
                    AuthorChapterTwoInterior(i+11, designs[i]);
                    GauntletNatureEnvironment.ApplyCampaignLevel(i+11);
                    PositionCampaignTrackEntry(i+11);
                }
                CopyCampaignRolling();
                // Single-scene loads can unload cached Unity asset wrappers.
                catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
                for (int number=11; number<=20; number++)
                    catalog.Get(number-1).scenePath = $"{CampaignScenes}Campaign_{number:00}.unity";
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
                CampaignBuildRegistration.Apply();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("Chapter Two authored: levels 11-20, shell/track objectives, 176-enemy large arena and preserved Rolling Blob arena.");
        }

        private static EnemySpawnSettings[] LoadCampaignProfiles() => ProfileNames.Select(n =>
            AssetDatabase.LoadAssetAtPath<EnemySpawnSettings>(Root+"Data/Settings/Enemies/"+n+".asset")
            ?? throw new InvalidOperationException("Missing enemy profile: "+n)).ToArray();

        private static void AuthorChapterTwoInterior(int number, Level design)
        {
            var sub = EditorSceneManager.OpenScene(CampaignSub(number),OpenSceneMode.Single);
            var arena = UnityEngine.Object.FindFirstObjectByType<ArenaAuthoring>();
            var navigation = arena.gameObject.AddComponent<NavigationArenaAuthoring>();
            navigation.settings = AssetDatabase.LoadAssetAtPath<NavigationSettings>(Root+"Data/Settings/NavigationSettings.asset");
            navigation.overrideParticipationAnchor = true;
            navigation.participationAnchor = ChapterTwoNavigationAnchor(number);
            var encounter = UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            var data = new SerializedObject(encounter);
            data.FindProperty("minimumPlayerDistance").floatValue = number switch { 11 or 14 or 15 or 16 => 6, 18 => 10, _ => 3 };
            data.FindProperty("placementAttemptsPerEnemy").intValue = 48;
            data.ApplyModifiedPropertiesWithoutUndo();
            switch (number)
            {
                case 12: CopyCampaignObjective(sub,arena,encounter,number,false,Vector3.zero); break;
                case 13:
                    CampaignRock(arena,new Vector2(0,-4),new Vector2Int(3,13));
                    CampaignBarricade(number,encounter); break;
                case 15:
                    CampaignRock(arena,new Vector2(-2,-1),new Vector2Int(3,4));
                    CampaignRock(arena,new Vector2(0,2),new Vector2Int(3,4)); break;
                case 16:
                    CampaignRock(arena,new Vector2(-13,-4),new Vector2Int(5,8));
                    CampaignRock(arena,new Vector2(13,5),new Vector2Int(5,8)); break;
                case 17:
                    CampaignRock(arena,new Vector2(-13,0),new Vector2Int(3,7));
                    CampaignRock(arena,new Vector2(13,0),new Vector2Int(3,7));
                    CampaignCover(arena,encounter,number,90,25);
                    ConfigureMovingWindowPause(encounter.barricade.cover.settings); break;
                case 18:
                    CampaignRock(arena,new Vector2(-11.28f,8.46f),new Vector2Int(6,8));
                    CampaignRock(arena,new Vector2(11.28f,-6.58f),new Vector2Int(6,8));
                    CampaignRock(arena,new Vector2(-9.4f,-25.38f),new Vector2Int(7,6)); break;
                case 19: CopyCampaignObjective(sub,arena,encounter,number,true,new Vector3(5,0,0)); break;
            }
            int trackIndex = Array.IndexOf(CampaignTrackLevels, number);
            if (trackIndex > 0) AuthorProgressiveTrackRoute(sub, number, trackIndex + 1);
            EditorSceneManager.MarkSceneDirty(sub);
            EditorSceneManager.SaveScene(sub);
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureMovingWindowPause(RotatingCoverSettings settings)
        {
            settings.rotationMode = CrowdPunch.Components.CoverRotationMode.RotateAndPause;
            settings.rotateSeconds = 3;
            settings.pauseSeconds = 1;
            EditorUtility.SetDirty(settings);
        }

        private static Vector2 ChapterTwoNavigationAnchor(int number) => number switch
        {
            13 => new Vector2(-7,-10),
            11 or 14 or 15 or 16 or 18 => new Vector2(0,-16),
            19 => new Vector2(2,-12),
            _ => new Vector2(0,-9)
        };

        // Reuse the complete authored objective visuals and remap cross-root references.
        // The legacy scenes are opened read-only; campaign tuning is always a separate asset.
        private static void CopyCampaignObjective(Scene scene, ArenaAuthoring arena,
            EnemyWaveSequenceAuthoring encounter, int number, bool isTrack, Vector3 offset)
        {
            int legacy = isTrack ? 16 : 15;
            var source = EditorSceneManager.OpenScene($"{Scenes}Gauntlet_{legacy:00}/Gauntlet_{legacy:00} Sub Scene.unity",OpenSceneMode.Additive);
            BarricadeAuthoring target;
            try
            {
                var original = source.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BarricadeAuthoring>(true)).Single();
                target = CloneObjectivePart(original.gameObject,scene,offset).GetComponent<BarricadeAuthoring>();
                target.transform.SetParent(arena.transform,true);
                if (isTrack)
                {
                    var track = target.GetComponent<TrackObjectAuthoring>();
                    var socket = CloneObjectivePart(original.GetComponent<TrackObjectAuthoring>().destination.gameObject,scene,offset);
                    track.destination = socket.transform;
                    foreach (var visual in socket.GetComponentsInChildren<TrackSocketVisualAuthoring>()) visual.trackObject = track;
                    foreach (var rail in source.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                        .Where(t=>t.name=="Track rail" || t.name=="Direction arrow"))
                        CloneObjectivePart(rail.gameObject,scene,offset).transform.SetParent(arena.transform,true);
                }
            }
            finally { EditorSceneManager.CloseScene(source,true); SceneManager.SetActiveScene(scene); }
            encounter.barricade = target;
            target.settings = CampaignSettings<BarricadeSettings>(isTrack?"TrackSolidSettings":"ShellSolidSettings",$"L{number:00}_Solid");
            target.settings.replenishDelay = 4;
            EditorUtility.SetDirty(target.settings);
            if (isTrack)
            {
                var tuning = CampaignSettings<TrackObjectSettings>("TrackObjectSettings",$"L{number:00}_Track");
                tuning.requiredNetHits = 5;
                target.GetComponent<TrackObjectAuthoring>().settings = tuning;
                EditorUtility.SetDirty(tuning);
            }
            else
            {
                var tuning = CampaignSettings<ShellTargetSettings>("ShellTargetSettings",$"L{number:00}_Shell");
                tuning.requiredExplosions = 3;
                tuning.exploderReplacementDelay = 4;
                tuning.coreMaxHealth = LoadCampaignProfiles()[0].Health.Max;
                target.GetComponent<ShellTargetAuthoring>().settings = tuning;
                EditorUtility.SetDirty(tuning);
            }
        }

        private static GameObject CloneObjectivePart(GameObject source, Scene scene, Vector3 offset)
        {
            var clone = UnityEngine.Object.Instantiate(source);
            clone.name = source.name;
            clone.transform.SetParent(null,true);
            // Instantiate without a parent can retain local coordinates from a parented source.
            clone.transform.SetPositionAndRotation(source.transform.position+offset,source.transform.rotation);
            clone.transform.localScale = source.transform.lossyScale;
            SceneManager.MoveGameObjectToScene(clone,scene);
            return clone;
        }

        private static void CopyCampaignRolling()
        {
            // ROLL-006/LOOP-002: preserve every boss arena transform and collider.
            Directory.CreateDirectory(Path.GetDirectoryName(CampaignSub(20))); AssetDatabase.Refresh();
            if(!AssetDatabase.CopyAsset(Scenes+"Gauntlet_21/Gauntlet_21 Sub Scene.unity",CampaignSub(20))
                || !AssetDatabase.CopyAsset(Scenes+"Gauntlet_21.unity",CampaignScenes+"Campaign_20.unity"))
                throw new InvalidOperationException("Could not copy the authored Rolling Blob arena.");
            var sub=EditorSceneManager.OpenScene(CampaignSub(20),OpenSceneMode.Single);
            var boss=UnityEngine.Object.FindFirstObjectByType<RollingBossAuthoring>();
            boss.settings=CampaignSettings<RollingBossSettings>("RollingBossSettings","L20_Rolling");
            var wave=WaveAsset("CP20_01_Rolling_Crowd",RollingCrowd(),LoadCampaignProfiles(),CampaignData+"Waves/");
            var wd=new SerializedObject(wave); wd.FindProperty("replenishWhileBossLives").boolValue=true;
            wd.FindProperty("bossReplenishDelay").floatValue=4; wd.ApplyModifiedPropertiesWithoutUndo();
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>(); encounter.rollingBoss=boss;
            var data=new SerializedObject(encounter); data.FindProperty("waves").arraySize=1;
            data.FindProperty("waves").GetArrayElementAtIndex(0).objectReferenceValue=wave; data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub); AssetDatabase.SaveAssets();
            var main=EditorSceneManager.OpenScene(CampaignScenes+"Campaign_20.unity",OpenSceneMode.Single);
            UnityEngine.Object.FindFirstObjectByType<SubScene>().SceneAsset=AssetDatabase.LoadAssetAtPath<SceneAsset>(CampaignSub(20));
            EditorSceneManager.MarkSceneDirty(main); EditorSceneManager.SaveScene(main);
        }
    }
}
