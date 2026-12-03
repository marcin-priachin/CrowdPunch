using System;
using System.IO;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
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
        private static Level[] ChapterFourDesigns() => new[]
        {
            new Level { Name="Purple Warning", Outline=Clipped(58,60,5), Spacing=new Vector2(52,54), Entry=new Vector2(0,-18), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="Purple Warning",B=7,Wizard=1,Batch=4,Interval=5,ReplenishWhileBossLives=false,Ranges=new[]{Range(0,-2,18,14)}},
                W("Garden Crossfire",15,new[]{Range(-15,8,16,18),Range(14,12,16,18)},r:5,x:4,next:4,batch:6,interval:4,replenishWhileBossLives:false),
                W("Changing Lines",19,new[]{Range(-16,-4,16,18),Range(13,13,16,16)},x:6,d:5,mushroom:4,delay:0,next:4,batch:8,interval:4,replenishWhileBossLives:false),
                new Wave {Name="Garden of Warnings",B=21,R=8,X=5,D=4,Wizard=4,Delay=0,Batch=9,Interval=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(16,-8,16,18),Range(-13,15,16,16)}} } },
            new Level { Name="Quiet Delivery", Outline=Clipped(34,38,3), Spacing=new Vector2(28,32), Entry=new Vector2(0,-14), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Quiet Delivery",10,new[]{Range(-10,0,4,22),Range(10,0,4,22)},batch:4,interval:5) } },
            new Level { Name="Leave a Trail", Outline=Clipped(60,60,18), Spacing=new Vector2(54,54), Entry=new Vector2(0,-18), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="First Trail",B=7,Trail=1,Batch=4,Interval=5,ReplenishWhileBossLives=false,Ranges=new[]{Range(0,-2,18,14)}},
                new Wave {Name="Crossing Trails",B=16,R=5,Trail=5,Batch=6,Interval=4,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-15,4,16,16),Range(13,12,16,14)}},
                new Wave {Name="Trailmakers",B=18,X=4,D=6,Trail=6,Delay=0,Batch=8,Interval=4,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-14,-9,16,14),Range(9,15,16,14)}},
                new Wave {Name="Across the Gallery",B=22,R=7,D=4,Trail=8,Mushroom=3,Delay=0,Batch=9,Interval=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(15,-9,16,14),Range(-10,14,16,16)}} } },
            new Level { Name="Break the Detour", Outline=Clipped(32,44,4), Spacing=new Vector2(26,38), Entry=new Vector2(0,-17), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Detour Traffic",12,new[]{Range(-11,-4,3,22),Range(11,-4,3,22)},x:2,batch:4,interval:5) } },
            new Level { Name="Moving Perimeter", Outline=Clipped(60,60,7), Spacing=new Vector2(54,54), Entry=new Vector2(0,-18), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="Moving Perimeter",ReplenishWhileBossLives=false,B=17,R=8,Trail=5,Batch=7,Interval=5,NextAfter=4,Ranges=new[]{Range(-19,7,9,24)}},
                new Wave {Name="East Sweeps",ReplenishWhileBossLives=false,B=20,R=7,Mushroom=6,D=5,Delay=0,Batch=8,Interval=5,NextAfter=4,Ranges=new[]{Range(19,5,9,24)}},
                new Wave {Name="Three Bays",ReplenishWhileBossLives=false,B=24,D=8,Trail=8,Mushroom=6,Delay=0,Batch=8,Interval=5,Ranges=new[]{Range(-17,18,11,10),Range(17,16,11,10)}} } },
            new Level { Name="Distant Defense", Outline=Rectangle(32,96), Spacing=new Vector2(30,94), Entry=new Vector2(0,-36), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Distant Fire",10,new[]{Range(0,41,24,8)},r:3,x:1,next:6,batch:4,interval:4),
                W("Closing Charge",11,new[]{Range(0,41,24,8)},d:4,x:3,delay:0,next:6,batch:4,interval:4),
                new Wave {Name="Caster Advance",B=12,R=4,D=3,Wizard=1,Delay=0,Batch=4,Interval=4,Ranges=new[]{Range(0,41,24,8)}} } },
            new Level { Name="Between the Wings", Outline=new[]{new Vector2(-23.33f,-31),new Vector2(23.33f,-31),new Vector2(30,-18.24f),new Vector2(25,0),new Vector2(30,18.24f),new Vector2(23.33f,31),new Vector2(-23.33f,31),new Vector2(-30,18.24f),new Vector2(-25,0),new Vector2(-30,-18.24f)},
                Spacing=new Vector2(54,56), Entry=new Vector2(0,-19), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Shelter Ammunition",18,new[]{Range(-18,1,8,21),Range(7,19,14,9)},r:4,x:8,next:4,batch:7,interval:5,replenishWhileBossLives:false),
                W("East Advance",22,new[]{Range(18,3,8,23)},r:8,d:8,delay:0,next:4,batch:8,interval:5,replenishWhileBossLives:false),
                new Wave {Name="Far Casters",ReplenishWhileBossLives=false,B=26,D=10,R=8,Wizard=4,Delay=0,Batch=8,Interval=5,Ranges=new[]{Range(-17,17,10,12),Range(17,-4,9,20)}} } },
            new Level { Name="The Crowd Moves", Outline=Rectangle(100,100), Spacing=new Vector2(96,96), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="West Casters",B=24,R=12,A=6,Mushroom=6,Batch=8,Interval=6,NextAfter=6,Ranges=new[]{Range(-28,0,16,38)}},
                new Wave {Name="East Trails",B=28,D=12,A=6,Mushroom=8,E=2,Batch=8,Interval=6,Delay=0,Ranges=new[]{Range(28,0,16,38)}},
                W("North Command",36,new[]{Range(0,30,40,16)},x:18,d:12,alienSpike:6,next:6,batch:8,interval:6),
                new Wave {Name="Moving Crowd",B=44,R=16,X=10,D=10,Wizard=3,Trail=5,Batch=8,Interval=6,Delay=0,
                    Ranges=new[]{Range(-28,0,16,42),Range(28,0,16,42)}} } },
            new Level { Name="Last Alignment", Outline=Clipped(34,42,4), Spacing=new Vector2(28,36), Entry=new Vector2(0,-15), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Last Alignment",10,new[]{Range(-10,0,4,24),Range(10,0,4,24)},batch:4,interval:5) } }
        };

        private static Wave GatekeeperCrowd(EnemyWaveSettings.SpawnRectangle[] ranges)
            => W("Gatekeeper", 10, ranges, batch:4, interval:6);

        [MenuItem("Crowd Punch/Campaign/Apply Chapter Four Encounter Revision")]
        public static void ApplyChapterFourEncounterRevision()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Stop Play mode and baking before authoring.");
            for (int i=0; i<SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before authoring.");
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            if (catalog == null || catalog.Count < 40 || Enumerable.Range(30, 10).Any(i => !catalog.Get(i).Available))
                throw new InvalidOperationException("An installed Chapter Four is required.");

            var recipes = ChapterFourDesigns().Select(level => level.Waves)
                .Append(new[] { GatekeeperCrowd(Array.Empty<EnemyWaveSettings.SpawnRectangle>()) }).ToArray();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var roomWavePaths = Array.Empty<string>();
            try
            {
                for (int level=31; level<=40; level++)
                {
                    var scene = EditorSceneManager.OpenScene(CampaignSub(level), OpenSceneMode.Single);
                    var crowds = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EnemyWaveSequenceAuthoring>()).ToArray();
                    if (level == 34)
                    {
                        roomWavePaths = crowds.Select(c => AssetDatabase.GetAssetPath(c.Waves.Single())).ToArray();
                        if (roomWavePaths.Length != 3 || roomWavePaths.Distinct().Count() != 3
                            || roomWavePaths.Any(path => !path.StartsWith(CampaignData + "Waves/CP34_", StringComparison.Ordinal)))
                            throw new InvalidOperationException("Unexpected barricade room wiring in level 34.");
                        continue;
                    }
                    var waves = recipes[level-31];
                    if (crowds.Length != 1 || crowds[0].Waves.Count != waves.Length)
                        throw new InvalidOperationException($"Unexpected wave wiring in level {level}.");
                    for (int phase=0; phase<waves.Length; phase++)
                    {
                        var existing = crowds[0].Waves[phase];
                        string name = ChapterTwoWaveName(level, phase, waves[phase]);
                        if (existing == null || AssetDatabase.GetAssetPath(existing) != CampaignData + "Waves/" + name + ".asset")
                            throw new InvalidOperationException($"Missing or unexpected wave asset {name}.");
                        waves[phase].Ranges = existing.SpawnRectangles.ToArray();
                    }
                }
                var profiles = LoadCampaignProfiles();
                foreach (int i in new[] { 0,1,2,3,4,5,6,7,12,13 })
                    if (profiles[i].EnemyPrefab == null) throw new InvalidOperationException("Missing prefab for " + profiles[i].name);

                foreach (string path in roomWavePaths)
                {
                    var data = new SerializedObject(AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(path));
                    data.FindProperty("batchSize").intValue = 4;
                    data.FindProperty("batchInterval").floatValue = 5;
                    data.FindProperty("spawnMode").intValue = (int)EnemyWaveSpawnMode.Batched;
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                for (int level=31; level<=40; level++)
                {
                    if (level == 34) continue;
                    var waves = recipes[level-31];
                    for (int phase=0; phase<waves.Length; phase++)
                    {
                        var recipe = waves[phase];
                        var asset = WaveAsset(ChapterTwoWaveName(level, phase, recipe), recipe, profiles, CampaignData+"Waves/");
                        if (level == 36) ConfigureFiniteDefenseWave(asset);
                    }
                }
                foreach (int level in new[] { 35,36,38 })
                {
                    var scene = EditorSceneManager.OpenScene(CampaignSub(level), OpenSceneMode.Single);
                    AuthorChapterFourPressureHazards(scene, level, UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>());
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("LOOP-011: Chapter Four revised in place. Timed defense at 36; mixed arena at 38; pressure hazards at 35/36/38.");
        }

        private static void ConfigureFiniteDefenseWave(EnemyWaveSettings wave)
        {
            // PROTECT-003/004: resolve finite attackers without replenishment or zone waits.
            var finite = new SerializedObject(wave);
            finite.FindProperty("replenishWhileBossLives").boolValue = false;
            finite.FindProperty("armoredAmmunitionProfile").objectReferenceValue = null;
            finite.FindProperty("wizardAmmunitionProfile").objectReferenceValue = null;
            finite.FindProperty("waitForPersistentHazards").boolValue = false;
            finite.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorChapterFourPressureHazards(Scene scene, int level, EnemyWaveSequenceAuthoring encounter)
        {
            void Patch(string name, float x, float z, float offset, float depth=8, float radius=0)
            {
                var patch = scene.GetRootGameObjects().SingleOrDefault(g => g.name == name)?.GetComponent<GroundHazardAuthoring>();
                if (patch == null) patch = CampaignGround(encounter, level, name, new Vector2(x,z), true, offset);
                patch.transform.position = new Vector3(x,-.965f,z);
                patch.sequence = encounter;
                patch.shape = radius > 0 ? GroundHazardShape.Circle : GroundHazardShape.Rectangle;
                if (radius > 0) patch.radius = radius;
                patch.depth = depth;
                patch.cycleOffset = offset;
            }

            switch (level)
            {
                case 35:
                    Patch("North warning pocket",0,15,0,radius:2.5f);
                    Patch("Southwest warning pocket",-13,-16,4,radius:2.5f);
                    break;
                case 36:
                    Patch("North approach warning",5,29,0,depth:6);
                    Patch("South approach warning",-5,-18,4,depth:6);
                    break;
                case 38:
                    Patch("Northwest warning strip",-10,8,0);
                    Patch("East warning strip",10,-7,2);
                    Patch("Southwest warning strip",-10,-22,4);
                    Patch("Southeast warning strip",10,-34,6);
                    break;
                default: return;
            }
            ChapterFourObservatoryHazards.Apply(scene);
        }

        [MenuItem("Crowd Punch/Campaign/Create Chapter Four")]
        public static void BuildChapterFour()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
            var catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            if(catalog==null || catalog.Count!=80 || !catalog.Get(29).Available) throw new InvalidOperationException("Chapters One through Three are required.");
            for(int n=31;n<=40;n++)
                if(catalog.Get(n-1).Available || File.Exists($"{CampaignScenes}Campaign_{n:00}.unity"))
                    throw new InvalidOperationException("Chapter Four content already exists. Edit its saved assets; this recipe never overwrites encounters.");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before authoring.");
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var designs=ChapterFourDesigns();
                for(int i=0;i<designs.Length;i++)
                {
                    BuildLevel(i+30,designs[i],LoadCampaignProfiles(),AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/Ground.mat"),
                        MaterialAsset("GauntletWalls",Color.gray),MaterialAsset("GauntletLanes",Color.gray),MaterialAsset("GauntletBackdrop",Color.gray),CampaignData);
                    AuthorChapterFourInterior(i+31);
                    GauntletNatureEnvironment.ApplyCampaignLevel(i+31);
                    PositionCampaignTrackEntry(i+31);
                }
                CopyCampaignGatekeeper();
                catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
                for(int n=31;n<=40;n++) catalog.Get(n-1).scenePath=$"{CampaignScenes}Campaign_{n:00}.unity";
                EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); CampaignBuildRegistration.Apply();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("Chapter Four authored: levels 31-40, Wizard/Trail introductions, timed defense, 264-enemy arena and preserved Gatekeeper arena.");
        }

        private static void AuthorChapterFourInterior(int number)
        {
            var sub=EditorSceneManager.OpenScene(CampaignSub(number),OpenSceneMode.Single);
            var arena=UnityEngine.Object.FindFirstObjectByType<ArenaAuthoring>();
            var navigation=arena.gameObject.AddComponent<NavigationArenaAuthoring>();
            navigation.settings=AssetDatabase.LoadAssetAtPath<NavigationSettings>(Root+"Data/Settings/NavigationSettings.asset");
            navigation.overrideParticipationAnchor=true;
            navigation.participationAnchor=number switch
            {
                31 or 33 => new Vector2(0,-18),
                34 => new Vector2(3,-12),
                36 => new Vector2(0,-32),
                38 => new Vector2(0,-16),
                _ => new Vector2(0,-10)
            };
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            var data=new SerializedObject(encounter);
            data.FindProperty("minimumPlayerDistance").floatValue = number switch { 31 or 33 or 35 or 37 => 6, 38 => 10, _ => 3 };
            data.FindProperty("placementAttemptsPerEnemy").intValue=48; data.ApplyModifiedPropertiesWithoutUndo();
            switch(number)
            {
                case 32:
                    CopyCampaignObjective(sub,arena,encounter,number,true,Vector3.zero);
                    RotateCampaignRail(sub,encounter.barricade.GetComponent<TrackObjectAuthoring>(),-25); break;
                case 34:
                    CampaignRock(arena,new Vector2(-5,-10),new Vector2Int(7,3));
                    CampaignRock(arena,new Vector2(5,2),new Vector2Int(7,3));
                    CampaignBarricade(number,encounter);
                    encounter.barricade.settings.requiredHits=4; EditorUtility.SetDirty(encounter.barricade.settings);
                    CampaignGround(encounter,number,"Inner warning shortcut",new Vector2(0,-3),true); break;
                case 35:
                    CampaignRock(arena,new Vector2(-9,2),new Vector2Int(4,15));
                    CampaignRock(arena,new Vector2(9,-3),new Vector2Int(4,15)); break;
                case 36:
                    CampaignRock(arena,new Vector2(-9,16),new Vector2Int(4,10));
                    CampaignRock(arena,new Vector2(9,-4),new Vector2Int(4,10));
                    var defense=encounter.gameObject.AddComponent<ProtectedPointAuthoring>();
                    defense.settings=CampaignSettings<ProtectedPointSettings>("ProtectedPointSettings","L36_Defense");
                    defense.settings.breachThreshold=1; defense.settings.maximumPlayerAttackers=3; EditorUtility.SetDirty(defense.settings);
                    foreach(var wave in encounter.Waves) ConfigureFiniteDefenseWave(wave);
                    Box("Protected Zone 8 x 4",encounter.transform,new Vector3(0,-.97f,-46),new Vector3(8,.035f,4),MaterialAsset("ProtectedPointZone",new Color(.15f,.75f,.68f)),false); break;
                case 37:
                    CampaignRock(arena,new Vector2(-9,5),new Vector2Int(8,5));
                    CampaignRock(arena,new Vector2(10,-1),new Vector2Int(8,5));
                    CampaignGround(encounter,number,"Hot outer corner",new Vector2(-24,-14)); break;
                case 38:
                    // LOOP-008: four shallow bays leave broad diagonal routes through the full footprint.
                    CampaignRock(arena,new Vector2(-44,-24),new Vector2Int(4,10));
                    CampaignRock(arena,new Vector2(44,24),new Vector2Int(4,10));
                    CampaignRock(arena,new Vector2(-24,44),new Vector2Int(10,4));
                    CampaignRock(arena,new Vector2(24,-44),new Vector2Int(10,4)); break;
                case 39:
                    CopyCampaignObjective(sub,arena,encounter,number,true,Vector3.zero);
                    CampaignRock(arena,new Vector2(-14,8),new Vector2Int(2,6));
                    CampaignRock(arena,new Vector2(14,-8),new Vector2Int(2,6)); break;
            }
            AuthorChapterFourPressureHazards(sub, number, encounter);
            int trackIndex = Array.IndexOf(CampaignTrackLevels, number);
            if (trackIndex > 0) AuthorProgressiveTrackRoute(sub, number, trackIndex + 1);
            int gateIndex = Array.IndexOf(CampaignBarricadeLevels, number);
            if (gateIndex > 0) AuthorBarricadeRooms(sub, number, gateIndex);
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub); AssetDatabase.SaveAssets();
        }

        private static void RotateCampaignRail(Scene scene,TrackObjectAuthoring track,float degrees)
        {
            var rotation=Quaternion.Euler(0,degrees,0);
            // Rotate cross-root references and their visuals together about the court centre.
            var parts=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                .Where(t=>t==track.transform || t==track.destination || t.name=="Track rail" || t.name=="Direction arrow").ToArray();
            foreach(var part in parts)
                part.SetPositionAndRotation(rotation*part.position,rotation*part.rotation);
        }

        private static void CopyCampaignGatekeeper()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CampaignSub(40))); AssetDatabase.Refresh();
            if(!AssetDatabase.CopyAsset(BossGauntletBuilder.SubPath,CampaignSub(40))
                || !AssetDatabase.CopyAsset(BossGauntletBuilder.ScenePath,CampaignScenes+"Campaign_40.unity"))
                throw new InvalidOperationException("Could not copy the authored Gatekeeper arena.");
            var tuning=CampaignSettings<BossEncounterSettings>("BossEncounterSettings","L40_Gatekeeper");
            var td=new SerializedObject(tuning);
            td.FindProperty("health").floatValue=300; td.FindProperty("openingDuration").floatValue=1.5f;
            td.FindProperty("slam").FindPropertyRelative("Anticipation").floatValue=.8f;
            td.FindProperty("lunge").FindPropertyRelative("Anticipation").floatValue=.8f;
            td.FindProperty("sweep").FindPropertyRelative("Anticipation").floatValue=1;
            td.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(tuning);
            var sub=EditorSceneManager.OpenScene(CampaignSub(40),OpenSceneMode.Single);
            tuning=AssetDatabase.LoadAssetAtPath<BossEncounterSettings>(CampaignData+"Settings/L40_Gatekeeper.asset");
            UnityEngine.Object.FindFirstObjectByType<BossEncounterAuthoring>().settings=tuning;
            var wave=WaveAsset("CP40_01_Gatekeeper",GatekeeperCrowd(new[]{Range(0,0,22,22)}),LoadCampaignProfiles(),CampaignData+"Waves/");
            var wd=new SerializedObject(wave); wd.FindProperty("bossReplenishDelay").floatValue=4; wd.ApplyModifiedPropertiesWithoutUndo();
            var crowd=new SerializedObject(UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>());
            crowd.FindProperty("waves").arraySize=1; crowd.FindProperty("waves").GetArrayElementAtIndex(0).objectReferenceValue=wave; crowd.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub);
            var main=EditorSceneManager.OpenScene(CampaignScenes+"Campaign_40.unity",OpenSceneMode.Single);
            UnityEngine.Object.FindFirstObjectByType<SubScene>().SceneAsset=AssetDatabase.LoadAssetAtPath<SceneAsset>(CampaignSub(40));
            EditorSceneManager.MarkSceneDirty(main); EditorSceneManager.SaveScene(main);
        }
    }
}
