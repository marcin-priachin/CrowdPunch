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
        private static Level[] ChapterFiveDesigns() => new[]
        {
            new Level { Name="Back to Bodies", Outline=new[]{new Vector2(-30,-31),new Vector2(30,-31),new Vector2(30,17),new Vector2(0,31),new Vector2(-30,17)}, Spacing=new Vector2(54,56), Entry=new Vector2(0,-18), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="First Tether",B=6,LinkedPairs=1,Batch=4,Interval=5,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(-6.5f,-1,12,12)}},
                new Wave {Name="Explosive Return",B=14,R=2,X=4,LinkedPairs=2,Batch=6,Interval=4,NextAfter=4,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(15,1,16,16),Range(-14,12,14,14)}},
                new Wave {Name="Around the Crescent",B=18,R=5,D=2,X=5,LinkedPairs=3,Batch=8,Interval=4,Delay=0,NextAfter=4,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(-13,-16,16,12),Range(14,10,16,14)}},
                new Wave {Name="Crossed Lines",B=24,R=8,D=5,X=3,LinkedPairs=4,Batch=9,Interval=4,Delay=0,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(-12,12,16,14),Range(16,-8,16,16)}} } },
            new Level { Name="Outer Route", Outline=new[]{new Vector2(-17,-22),new Vector2(17,-22),new Vector2(17,-5),new Vector2(13,10),new Vector2(11,22),new Vector2(-11,22),new Vector2(-13,10),new Vector2(-17,-5)}, Spacing=new Vector2(28,38), Entry=new Vector2(0,-17), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Outer Ammunition",14,new[]{Range(-12,-4,3,20),Range(12,-4,3,20)},x:2) } },
            new Level { Name="Turn the Shot", Outline=Clipped(62,62,5), Spacing=new Vector2(56,56), Entry=new Vector2(0,-18), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="West Command",B=7,Sporella=1,Batch=4,Interval=5,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(-20.5f,-3,9,14)}},
                new Wave {Name="East Command",B=13,R=9,Sporella=4,Batch=6,Interval=4,NextAfter=4,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(21,1,10,18),Range(-13,19,16,12)}},
                new Wave {Name="Return Sweep",B=19,D=6,X=7,Sporella=6,Batch=8,Interval=4,Delay=0,NextAfter=4,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(-21,-2,10,16),Range(12,21,16,10)}},
                new Wave {Name="Through the Islands",B=23,R=8,D=6,Mushroom=5,Sporella=6,Batch=9,Interval=4,Delay=0,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(20,-10,12,16),Range(-13,18,16,14)}} } },
            new Level { Name="Blast Shelter", Outline=new[]{new Vector2(-14,-17),new Vector2(14,-17),new Vector2(18,-10),new Vector2(15,0),new Vector2(18,10),new Vector2(14,17),new Vector2(-14,17),new Vector2(-18,10),new Vector2(-15,0),new Vector2(-18,-10)}, Spacing=new Vector2(28,28), Entry=new Vector2(0,-12), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Measured Opening",12,new[]{Range(-7.625f,-2.875f,11.25f,20.75f),Range(7.625f,-1.25f,11.25f,24)},x:2,batch:4,interval:5,replenishWhileBossLives:true) } },
            new Level { Name="Armor in Motion", Outline=Clipped(62,64,6), Spacing=new Vector2(56,58), Entry=new Vector2(0,-19), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="North Armor",B=14,A=5,X=4,R=3,LinkedPairs=1,Sporella=2,Batch=8,Interval=4,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-5,21,24,10),Range(19,15,12,10)}},
                new Wave {Name="East Armor",B=20,A=3,D=5,R=5,LinkedPairs=2,Sporella=7,Batch=9,Interval=4,Delay=0,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(21,3,12,18),Range(-20,10,10,14)}},
                new Wave {Name="West Command",B=26,A=7,R=6,D=6,X=4,E=1,LinkedPairs=2,Sporella=4,Batch=10,Interval=4,Delay=0,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-16,21,16,12),Range(21,-15,12,16)}} } },
            new Level { Name="Measured Push", Outline=Clipped(36,40,4), Spacing=new Vector2(30,34), Entry=new Vector2(0,-15), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Measured Push",10,new[]{Range(-12,0,4,24),Range(12,0,4,24)},x:2) } },
            new Level { Name="Divided Approach", Outline=Rectangle(32,96), Spacing=new Vector2(30,94), Entry=new Vector2(0,-36), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Split Shooters",10,new[]{Range(0,41,24,8)},r:4,x:2,next:6,batch:4,interval:4),
                W("Split Dashers",12,new[]{Range(0,41,24,8)},d:5,x:3,delay:0,next:6,batch:4,interval:4),
                W("Divided Command",13,new[]{Range(0,41,24,8)},r:4,d:3,x:2,delay:0,batch:4,interval:4) } },
            new Level { Name="Firebreak", Outline=Rectangle(100,100), Spacing=new Vector2(96,96), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="North Explosives",B=22,X=14,AlienSpike=6,D=2,LinkedPairs=2,Batch=8,Interval=6,NextAfter=6,Ranges=new[]{Range(0,30,48,16)}},
                new Wave {Name="West Trails",B=25,R=12,Mushroom=8,D=5,LinkedPairs=3,Batch=8,Interval=6,Delay=0,NextAfter=6,Ranges=new[]{Range(-30,0,16,40)}},
                new Wave {Name="East Armor",B=29,A=8,Sporella=5,X=8,D=4,R=2,E=2,LinkedPairs=3,Batch=8,Interval=6,Delay=0,Ranges=new[]{Range(30,0,16,40)}},
                new Wave {Name="Split Casters",B=32,D=12,X=12,Sporella=6,AlienSpike=4,LinkedPairs=3,Batch=8,Interval=6,NextAfter=6,Ranges=new[]{Range(-25,30,22,16),Range(25,30,22,16)}},
                new Wave {Name="Firebreak",B=36,R=12,Mushroom=8,X=8,Trail=4,Sporella=4,Wizard=2,LinkedPairs=3,Batch=8,Interval=6,Delay=0,Ranges=new[]{Range(-30,0,16,40),Range(30,0,16,40)}} } },
            new Level { Name="Make Room", Outline=new[]{
                new Vector2(-19.809523f,-33),new Vector2(19.809523f,-33),new Vector2(32,12),
                new Vector2(25.904762f,33),new Vector2(-25.904762f,33),new Vector2(-32,12)},
                Spacing=new Vector2(58,60), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                new Wave {Name="Make Room",B=18,R=9,X=8,Wizard=1,Batch=8,Interval=4,NextAfter=3,
                    WaitForPersistentHazards=false,Ranges=new[]{Range(4,21,16,10),Range(20,5,12,16)}},
                new Wave {Name="Far Shooters",B=22,R=8,D=10,X=8,Batch=10,Interval=4,Delay=0,NextAfter=2,
                    Ranges=new[]{Range(-20,10,10,18),Range(18,-8,8,14)}},
                new Wave {Name="West Flank",B=28,R=10,D=12,Mushroom=10,Batch=10,Interval=4,Delay=0,
                    WaitForPersistentHazards=true,Ranges=new[]{Range(-16,20,14,12),Range(18,-9,8,14)}} } }
        };

        private static void BuildMemorialScreen(ArenaAuthoring arena)
        {
            var screen = new GameObject("Angled memorial screen").AddComponent<SolidObstacleAuthoring>();
            screen.transform.SetParent(arena.transform, false);
            screen.transform.position = new Vector3(-2, -1, -3);
            screen.footprint = new Vector2Int(9, 5);
            screen.height = 2.55f;
            var masonry = new GameObject("Angled limestone masonry").transform;
            masonry.SetParent(screen.transform, false);
            masonry.localRotation = Quaternion.Euler(0, 22, 0);
            AddCourse("Slate screen footing", -.015f, new Vector3(8.15f, .25f, 1.75f), "Slate");
            AddCourse("Limestone screen", .22f, new Vector3(7.85f, 2.1f, 1.25f), "Limestone");
            AddCourse("Ivory screen coping", 2.3f, new Vector3(8.15f, .22f, 1.55f), "Limestone");

            void AddCourse(string name, float bottom, Vector3 size, string stone)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = name;
                UnityEngine.Object.DestroyImmediate(block.GetComponent<Collider>());
                block.transform.SetParent(masonry, false);
                block.transform.localPosition = Vector3.up * (bottom + size.y * .5f);
                block.transform.localScale = size;
                block.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                    $"Assets/CrowdPunch/Data/ChapterFiveNecropolis/Materials/{stone}.mat");
            }
        }

        [MenuItem("Crowd Punch/Campaign/Apply Chapter Five Encounter Revision")]
        public static void ApplyChapterFiveEncounterRevision()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Stop Play mode and baking before revising encounters.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes before revising encounters.");

            var designs = ChapterFiveDesigns();
            int[] levels = { 43, 45, 47, 48, 49 };
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                // LOOP-011: keep wave GUIDs, safe authored spawn banks and objectives.
                foreach (int level in levels)
                {
                    var scene = EditorSceneManager.OpenScene(CampaignSub(level), OpenSceneMode.Single);
                    var encounter = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EnemyWaveSequenceAuthoring>()).Single();
                    var waves = designs[level - 41].Waves;
                    if (encounter.Waves.Count != waves.Length)
                        throw new InvalidOperationException($"Unexpected wave count in level {level}.");
                    for (int phase = 0; phase < waves.Length; phase++)
                    {
                        var existing = encounter.Waves[phase];
                        string name = ChapterTwoWaveName(level, phase, waves[phase]);
                        if (existing == null || AssetDatabase.GetAssetPath(existing) != CampaignData + "Waves/" + name + ".asset")
                            throw new InvalidOperationException($"Missing or unexpected wave asset {name}.");
                        waves[phase].Ranges = existing.SpawnRectangles.ToArray();
                    }
                }
                var profiles = LoadCampaignProfiles();
                foreach (int i in new[] { 0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14 })
                    if (profiles[i].EnemyPrefab == null)
                        throw new InvalidOperationException($"Missing prefab for {profiles[i].name}.");

                foreach (int level in levels)
                {
                    var waves = designs[level - 41].Waves;
                    for (int phase = 0; phase < waves.Length; phase++)
                    {
                        var recipe = waves[phase];
                        var asset = WaveAsset(ChapterTwoWaveName(level, phase, recipe), recipe, profiles, CampaignData + "Waves/");
                        if (level == 47) ConfigureFiniteDefenseWave(asset);
                        else if (asset.ReplenishWhileBossLives)
                        {
                            var data = new SerializedObject(asset);
                            data.FindProperty("replenishWhileBossLives").boolValue = false;
                            data.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                }
                foreach (int level in new[] { 45, 47, 48 })
                {
                    var scene = EditorSceneManager.OpenScene(CampaignSub(level), OpenSceneMode.Single);
                    var encounter = UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
                    AuthorChapterFivePressureHazards(scene, level, encounter);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("LOOP-011: Chapter Five revised in place. Sporella at 43, timed defense at 47, 320 enemies at Firebreak.");
        }

        private static void AuthorChapterFivePressureHazards(Scene scene, int level, EnemyWaveSequenceAuthoring encounter)
        {
            void Strip(string name, float x, float z, float depth, float offset)
            {
                var patch = scene.GetRootGameObjects().SingleOrDefault(g => g.name == name)?.GetComponent<GroundHazardAuthoring>();
                if (patch == null) patch = CampaignGround(encounter, level, name, new Vector2(x, z), true, offset);
                patch.transform.position = new Vector3(x, -.965f, z);
                patch.depth = depth;
                patch.cycleOffset = offset;
            }

            switch (level)
            {
                case 45:
                    Strip("Side warning crossing", -18, -7, 8, 0);
                    Strip("Southeast warning crossing", 8, -16, 6, 4);
                    break;
                case 47:
                    Strip("East approach warning", 7, -13, 6, 0);
                    Strip("West approach warning", -7, -28, 6, 4);
                    break;
                case 48:
                    Strip("Northwest warning strip", -10, 7, 8, 0);
                    Strip("East warning strip", 10, -5, 8, 8f / 3f);
                    Strip("South warning strip", 0, -30, 8, 16f / 3f);
                    break;
            }
            ChapterFiveNecropolisHazards.Apply(scene);
        }

        [MenuItem("Crowd Punch/Campaign/Create Chapter Five")]
        public static void BuildChapterFive()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
            var catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            if(catalog==null || catalog.Count!=80 || !catalog.Get(39).Available) throw new InvalidOperationException("Chapters One through Four are required.");
            for(int n=41;n<=50;n++)
                if(catalog.Get(n-1).Available || File.Exists($"{CampaignScenes}Campaign_{n:00}.unity"))
                    throw new InvalidOperationException("Chapter Five content already exists. Edit its saved assets; this recipe never overwrites encounters.");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before authoring.");
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var designs=ChapterFiveDesigns();
                for(int i=0;i<designs.Length;i++)
                {
                    BuildLevel(i+40,designs[i],LoadCampaignProfiles(),AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/Ground.mat"),
                        MaterialAsset("GauntletWalls",Color.gray),MaterialAsset("GauntletLanes",Color.gray),MaterialAsset("GauntletBackdrop",Color.gray),CampaignData);
                    AuthorChapterFiveInterior(i+41);
                    GauntletNatureEnvironment.ApplyCampaignLevel(i+41);
                    PositionCampaignTrackEntry(i+41);
                }
                CopyCampaignDinoRematch();
                catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
                for(int n=41;n<=50;n++) catalog.Get(n-1).scenePath=$"{CampaignScenes}Campaign_{n:00}.unity";
                EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); CampaignBuildRegistration.Apply();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("Chapter Five authored: levels 41-50, finite defense without Elites, 320-enemy Firebreak and Dino rematch.");
        }

        private static void AuthorChapterFiveInterior(int number)
        {
            var sub=EditorSceneManager.OpenScene(CampaignSub(number),OpenSceneMode.Single);
            var arena=UnityEngine.Object.FindFirstObjectByType<ArenaAuthoring>();
            var navigation=arena.gameObject.AddComponent<NavigationArenaAuthoring>();
            navigation.settings=AssetDatabase.LoadAssetAtPath<NavigationSettings>(Root+"Data/Settings/NavigationSettings.asset");
            navigation.overrideParticipationAnchor=true;
            navigation.participationAnchor = number switch
            {
                41 or 43 => new Vector2(0,-18),
                45 => new Vector2(0,-19),
                47 => new Vector2(0,-32),
                48 or 49 => new Vector2(0,-16),
                _ => new Vector2(0,-10)
            };
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            var data=new SerializedObject(encounter);
            data.FindProperty("minimumPlayerDistance").floatValue = number switch { 48 => 10, 41 or 43 or 45 or 49 => 6, _ => 3 };
            data.FindProperty("placementAttemptsPerEnemy").intValue=48; data.ApplyModifiedPropertiesWithoutUndo();
            switch(number)
            {
                case 41:
                    var layout = sub.GetRootGameObjects().Single(root => root.name == "Layout - Back to Bodies").transform;
                    navigation.perimeterColliders = new[]
                    {
                        layout.Find("Perimeter 03").GetComponent<MeshCollider>(),
                        layout.Find("Perimeter 04").GetComponent<MeshCollider>()
                    };
                    CampaignRock(arena,new Vector2(-19,-1),new Vector2Int(3,7));
                    CampaignRock(arena,new Vector2(-17,-6),new Vector2Int(5,3)); break;
                case 42:
                    CampaignRock(arena,new Vector2(0,-2),new Vector2Int(7,12));
                    CampaignBarricade(number,encounter);
                    encounter.barricade.settings.requiredHits=4; EditorUtility.SetDirty(encounter.barricade.settings);
                    CampaignGroundRectangle(encounter,number,"West hot inner pocket",new Vector2(-6,-1));
                    CampaignGroundRectangle(encounter,number,"East hot inner pocket",new Vector2(6,3)); break;
                case 43:
                    CampaignRock(arena,new Vector2(-12,-7),new Vector2Int(3,4));
                    CampaignRock(arena,new Vector2(11,10),new Vector2Int(3,4));
                    CampaignRock(arena,new Vector2(8,-8),new Vector2Int(3,4)); break;
                case 44:
                    CopyCampaignObjective(sub,arena,encounter,number,false,new Vector3(0,0,7));
                    var wing=CampaignRock(arena,new Vector2(0,-3),new Vector2Int(9,4));
                    wing.name="Angled relic wing";
                    wing.transform.rotation=Quaternion.Euler(0,25,0);
                    var shoulder=CampaignRock(arena,new Vector2(-5,11.5f),new Vector2Int(4,3));
                    shoulder.name="Relic alcove shoulder";
                    break;
                case 45:
                    CampaignRock(arena,new Vector2(-11,8),new Vector2Int(3,6));
                    CampaignRock(arena,new Vector2(11,-5),new Vector2Int(3,6));
                    AuthorChapterFivePressureHazards(sub,number,encounter); break;
                case 46:
                    CopyCampaignObjective(sub,arena,encounter,number,true,Vector3.zero);
                    RotateCampaignRail(sub,encounter.barricade.GetComponent<TrackObjectAuthoring>(),30);
                    CampaignRock(arena,new Vector2(-9,12),new Vector2Int(5,3));
                    CampaignRock(arena,new Vector2(9,-12),new Vector2Int(5,3)); break;
                case 47:
                    CampaignRock(arena,new Vector2(0,15),new Vector2Int(5,32));
                    var defense=encounter.gameObject.AddComponent<ProtectedPointAuthoring>();
                    defense.settings=CampaignSettings<ProtectedPointSettings>("ProtectedPointSettings","L47_Defense");
                    defense.settings.breachThreshold=1; defense.settings.maximumPlayerAttackers=3; EditorUtility.SetDirty(defense.settings);
                    foreach(var wave in encounter.Waves)
                        ConfigureFiniteDefenseWave(wave);
                    AuthorChapterFivePressureHazards(sub,number,encounter);
                    Box("Protected Zone 8 x 4",encounter.transform,new Vector3(0,-.97f,-46),new Vector3(8,.035f,4),MaterialAsset("ProtectedPointZone",new Color(.15f,.75f,.68f)),false); break;
                case 48:
                    // LOOP-008: side basins connect across a broad, unobstructed centre.
                    CampaignRock(arena,new Vector2(-15,-26),new Vector2Int(5,18));
                    CampaignRock(arena,new Vector2(15,-26),new Vector2Int(5,18));
                    CampaignGroundRectangle(encounter,number,"West hot outer pocket",new Vector2(-43,-32));
                    CampaignGroundRectangle(encounter,number,"East hot outer pocket",new Vector2(43,32));
                    AuthorChapterFivePressureHazards(sub,number,encounter); break;
                case 49:
                    CampaignRock(arena,new Vector2(-18.45238f,-4.29545f),new Vector2Int(3,4));
                    BuildMemorialScreen(arena); break;
            }
            int trackIndex = Array.IndexOf(CampaignTrackLevels, number);
            if (trackIndex > 0) AuthorProgressiveTrackRoute(sub, number, trackIndex + 1);
            int gateIndex = Array.IndexOf(CampaignBarricadeLevels, number);
            if (gateIndex > 0) AuthorBarricadeRooms(sub, number, gateIndex);
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub); AssetDatabase.SaveAssets();
        }

        private static void CampaignGroundRectangle(EnemyWaveSequenceAuthoring encounter,int number,string name,Vector2 position)
        {
            CampaignGround(encounter,number,name,position);
            var patch=GameObject.Find(name).GetComponent<GroundHazardAuthoring>();
            patch.shape=GroundHazardShape.Rectangle; patch.width=3; patch.depth=6;
        }

        private static void CopyCampaignDinoRematch()
        {
            // LOOP-002/PILLAR-006: retain the complete arena and all three pillar positions.
            Directory.CreateDirectory(Path.GetDirectoryName(CampaignSub(50))); AssetDatabase.Refresh();
            if(!AssetDatabase.CopyAsset(Scenes+"Gauntlet_22/Gauntlet_22 Sub Scene.unity",CampaignSub(50))
                || !AssetDatabase.CopyAsset(Scenes+"Gauntlet_22.unity",CampaignScenes+"Campaign_50.unity"))
                throw new InvalidOperationException("Could not copy the authored Dino arena.");
            var sub=EditorSceneManager.OpenScene(CampaignSub(50),OpenSceneMode.Single);
            var boss=UnityEngine.Object.FindFirstObjectByType<DinoBossAuthoring>();
            boss.settings=CampaignSettings<DinoBossSettings>("DinoBossSettings","L50_Dino");
            boss.settings.requiredSuccessfulHits=3; boss.settings.enemiesPerPillar=2;
            boss.settings.chaseDurations=new Vector3(6,4.5f,3.5f); boss.settings.warningDuration=.4f;
            boss.settings.fallDirection=PillarFallDirection.TowardBoss; EditorUtility.SetDirty(boss.settings);
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            var wave=WaveAsset("CP50_01_Giants_Fall_Again",W("Giants Fall Again",10,encounter.Waves[0].SpawnRectangles.ToArray(),r:1,d:1),LoadCampaignProfiles(),CampaignData+"Waves/");
            var wd=new SerializedObject(wave); wd.FindProperty("replenishWhileBossLives").boolValue=true;
            wd.FindProperty("bossReplenishDelay").floatValue=4; wd.ApplyModifiedPropertiesWithoutUndo();
            encounter.dinoBoss=boss;
            var data=new SerializedObject(encounter); data.FindProperty("waves").arraySize=1;
            data.FindProperty("waves").GetArrayElementAtIndex(0).objectReferenceValue=wave; data.ApplyModifiedPropertiesWithoutUndo();
            CampaignGround(encounter,50,"West outer approach",new Vector2(-28,0),true);
            CampaignGround(encounter,50,"East outer approach",new Vector2(28,0),true,4);
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub); AssetDatabase.SaveAssets();
            var main=EditorSceneManager.OpenScene(CampaignScenes+"Campaign_50.unity",OpenSceneMode.Single);
            UnityEngine.Object.FindFirstObjectByType<SubScene>().SceneAsset=AssetDatabase.LoadAssetAtPath<SceneAsset>(CampaignSub(50));
            EditorSceneManager.MarkSceneDirty(main); EditorSceneManager.SaveScene(main);
        }
    }
}
