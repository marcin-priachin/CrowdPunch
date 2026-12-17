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
        [MenuItem("Crowd Punch/Campaign/Apply Chapter Eight Encounter Revision")]
        public static void ApplyChapterEightEncounterRevision()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
                throw new InvalidOperationException("Stop Play mode and baking before revising encounters.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Save open scenes before revising encounters.");

            int[] levels = { 72, 73, 75, 77, 78, 79 };
            var designs = ChapterEightDesigns();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                // LOOP-011: preserve wave GUIDs, spawn banks and objective ownership.
                foreach (int level in levels)
                {
                    var scene = EditorSceneManager.OpenScene(CampaignSub(level), OpenSceneMode.Single);
                    var encounter = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EnemyWaveSequenceAuthoring>()).Single();
                    var waves = designs[level - 71].Waves;
                    if (encounter.Waves.Count != waves.Length)
                        throw new InvalidOperationException($"Unexpected wave count in level {level}.");
                    for (int phase = 0; phase < waves.Length; phase++)
                    {
                        var existing = encounter.Waves[phase];
                        string name = ChapterTwoWaveName(level, phase, waves[phase]);
                        if (existing == null || AssetDatabase.GetAssetPath(existing) != CampaignData + "Waves/" + name + ".asset")
                            throw new InvalidOperationException($"Missing or unexpected wave asset {name}.");
                        // Final Stand authors its own alternating approach bias.
                        if (level != 77) waves[phase].Ranges = existing.SpawnRectangles.ToArray();
                    }
                }
                var profiles = LoadCampaignProfiles();
                foreach (var profile in profiles)
                    if (profile.EnemyPrefab == null)
                        throw new InvalidOperationException($"Missing prefab for {profile.name}.");

                foreach (int level in levels)
                {
                    var waves = designs[level - 71].Waves;
                    var armorAmmunition = default(EnemySpawnSettings);
                    for (int phase = 0; phase < waves.Length; phase++)
                    {
                        var recipe = waves[phase];
                        var asset = WaveAsset(ChapterTwoWaveName(level, phase, recipe), recipe, profiles, CampaignData + "Waves/");
                        if (level is 75 or 77)
                        {
                            armorAmmunition = asset.ArmoredAmmunitionProfile ?? armorAmmunition;
                            ConfigureChapterEightDefenseWave(asset, armorAmmunition);
                        }
                        else if (level == 79 && asset.ReplenishWhileBossLives)
                        {
                            var finite = new SerializedObject(asset);
                            finite.FindProperty("replenishWhileBossLives").boolValue = false;
                            finite.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                }
                foreach (int level in new[] { 73, 75, 77, 78 })
                {
                    var scene = EditorSceneManager.OpenScene(CampaignSub(level), OpenSceneMode.Single);
                    var encounter = UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
                    AuthorChapterEightPressureHazards(scene, level, encounter);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("LOOP-011: Chapter Eight revised in place. Timed defenses at 75/77 and 336 enemies at Claim the Ground.");
        }

        private static void AuthorChapterEightPressureHazards(Scene scene, int level, EnemyWaveSequenceAuthoring encounter)
        {
            void Strip(string name, float x, float z, float offset, float depth=6, string previousName=null)
            {
                var patch = scene.GetRootGameObjects().SingleOrDefault(g => g.name == name || g.name == previousName)
                    ?.GetComponent<GroundHazardAuthoring>();
                if (patch == null) patch = CampaignGround(encounter, level, name, new Vector2(x, z), true, offset);
                patch.gameObject.name = name;
                patch.transform.position = new Vector3(x, -.965f, z);
                patch.depth = depth;
                patch.cycleOffset = offset;
            }

            switch (level)
            {
                case 73:
                    Strip("West optional crossing", -14, -10, 0, 4);
                    Strip("Southwest approach warning", -20, -24, 2, 4);
                    Strip("East optional crossing", 8, -22, 4, 4);
                    Strip("East approach warning", 23, 9, 6, 4);
                    break;
                case 75:
                    Strip("West switchback warning", -8, 12, 0);
                    Strip("East switchback warning", 8, 1, 2);
                    Strip("Southeast approach warning", 8, -24, 4);
                    Strip("Southwest approach warning", -8, -33, 6);
                    break;
                case 77:
                    Strip("Northeast approach warning", 8, 23, 0);
                    Strip("West crossing warning", -8, -1, 2);
                    Strip("Southeast approach warning", 8, -29, 4);
                    Strip("Southwest approach warning", -8, -36, 6);
                    break;
                case 78:
                    Strip("Northwest approach warning", -8, 16, 0);
                    Strip("Northeast approach warning", 43, 32, 8f / 7, previousName:"East outer lane");
                    Strip("East crossing warning", 19, 12, 16f / 7);
                    Strip("Southeast approach warning", 20, -26, 24f / 7);
                    Strip("Southwest approach warning", -38, -34, 32f / 7, previousName:"West outer lane");
                    Strip("Middle crossing warning", -1, -7, 40f / 7);
                    Strip("West crossing warning", -20, -13, 48f / 7);
                    break;
                default: return;
            }
            ChapterEightCitadelHazards.Apply(scene);
        }

        private static Level[] ChapterEightDesigns() => new[]
        {
            new Level{Name="Find Your Feet",Outline=new[]{new Vector2(-26,-37),new Vector2(26,-37),new Vector2(36,-21),new Vector2(34,22),new Vector2(24,37),new Vector2(-24,37),new Vector2(-34,22),new Vector2(-36,-21)},
                Spacing=new Vector2(66,68),Entry=new Vector2(0,-22),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                new Wave {Name="North Shooters",B=7,Ninja=1,Batch=4,Interval=5,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(0,1,16,12)}},
                new Wave {Name="West Fuses",B=27,Ninja=2,X=7,R=6,D=6,Batch=9,Interval=4,NextAfter=4,ReplenishWhileBossLives=false,
                    Ranges=new[]{Range(-21,9,14,18),Range(21,22,10,12)}},
                new Wave {Name="From the Flanks",B=31,Ninja=3,R=9,D=8,X=5,Mushroom=4,Batch=11,Interval=4,Delay=0,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-16,25,14,14),Range(23,-11,14,16)}},
                new Wave {Name="Watch Your Back",B=33,Ninja=4,R=10,D=10,X=7,Mushroom=4,Batch=12,Interval=4,Delay=0,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-21,-10,14,16),Range(16,26,16,12)}}}},
            new Level{Name="Thread the Crowd",Outline=new[]{new Vector2(-16,-20),new Vector2(17,-20),new Vector2(21,-12),new Vector2(21,10),new Vector2(12,20),new Vector2(-15,20),new Vector2(-21,12),new Vector2(-21,-13)},
                Spacing=new Vector2(36,34),Entry=new Vector2(0,-15),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                new Wave{Name="Living Ammunition",B=13,Wizard=1,Trail=1,Mushroom=1,Batch=4,Interval=1.5f,Ranges=new[]{Range(-15,0,4,24),Range(15,0,4,24)}}}},
            new Level{Name="Committed Lines",Outline=new[]{new Vector2(-37,-26),new Vector2(-27,-38),new Vector2(23,-38),new Vector2(37,-19),new Vector2(34,30),new Vector2(23,38),new Vector2(-23,38),new Vector2(-34,19)},
                Spacing=new Vector2(68,70),Entry=new Vector2(0,-23),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                new Wave {Name="East Commitments",B=16,Ninja=3,Sporella=6,LinkedPairs=2,R=7,D=4,Batch=9,Interval=4,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(25,-5,12,16),Range(18,27,12,12)}},
                new Wave {Name="West Armor",B=18,A=5,AlienSpike=5,X=8,D=6,R=2,Batch=10,Interval=4,Delay=0,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-24,1,12,16),Range(-16,25,16,12)}},
                new Wave {Name="North Trails",B=22,A=5,Snake=1,Dragon=2,Ninja=2,LinkedPairs=2,Trail=8,R=8,Batch=11,Interval=4,Delay=0,NextAfter=4,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-12,27,16,10),Range(11,27,16,10)}},
                new Wave {Name="Crossed Commitments",B=24,A=5,Snake=1,Dragon=2,Ninja=3,LinkedPairs=2,Trail=7,D=8,R=6,Batch=12,Interval=4,Delay=0,
                    ReplenishWhileBossLives=false,Ranges=new[]{Range(-17,25,14,12),Range(21.5f,-23,9,14)}}}},
            new Level{Name="Open the Last Gate",Outline=new[]{new Vector2(-19,-23),new Vector2(19,-23),new Vector2(19,-8),new Vector2(16,0),new Vector2(19,9),new Vector2(15,23),new Vector2(-15,23),new Vector2(-19,9),new Vector2(-16,0),new Vector2(-19,-8)},
                Spacing=new Vector2(32,40),Entry=new Vector2(0,-18),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                W("Last Gate Ammunition",16,new[]{Range(-14,2,3,16),Range(14,2,3,16)},x:2)}},
            new Level{Name="Guard the Approach",Outline=Rectangle(32,96),Spacing=new Vector2(30,94),Entry=new Vector2(0,-43),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                W("Three Approaches",10,new[]{Range(0,41,24,8)},r:4,x:4,next:6,batch:4,interval:4),
                new Wave{Name="Armored Approach",B=12,A=2,D=6,Delay=0,Batch=4,Interval=4,NextAfter=6,Ranges=new[]{Range(0,41,24,8)}},
                new Wave{Name="Casting Approach",B=13,R=4,X=4,Trail=3,Delay=0,Batch=4,Interval=4,Ranges=new[]{Range(0,41,24,8)}}}},
            new Level{Name="A Clear Purpose",Outline=Clipped(36,38,5),Spacing=new Vector2(30,32),Entry=new Vector2(0,-14),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                new Wave{Name="Clear Fuses",B=11,X=2,D=2,Mushroom=1,Trail=2,Batch=4,Interval=1.5f,ReplenishWhileBossLives=true,
                    Ranges=new[]{Range(-11.5f,4,5,12),Range(11.5f,-4,5,12)}}}},
            new Level{Name="Final Stand",Outline=Rectangle(32,96),Spacing=new Vector2(30,94),Entry=new Vector2(0,-43),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                // PROTECT-001: double the selected half's sampling weight without excluding the opposite side.
                new Wave{Name="Final Armor",B=10,A=2,X=4,D=4,Batch=4,Interval=4,NextAfter=6,Ranges=new[]{Range(-7,41,14,8),Range(0,41,28,8)}},
                W("Final Fuses",11,new[]{Range(7,41,14,8),Range(0,41,28,8)},x:5,d:5,r:1,delay:0,next:6,batch:4,interval:4),
                new Wave{Name="Final Casters",B=12,R=6,D=4,Wizard=2,Delay=0,Batch=4,Interval=4,Ranges=new[]{Range(0,41,28,8)}}}},
            new Level{Name="Claim the Ground",Outline=Rectangle(100,100),Spacing=new Vector2(96,96),Entry=new Vector2(0,-16),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                new Wave {Name="North Claim",B=15,Ninja=2,Mushroom=6,R=7,D=6,LinkedPairs=2,Batch=8,Interval=6,NextAfter=6,Ranges=new[]{Range(0,33,58,14)}},
                new Wave {Name="West Reaction",B=18,Dragon=2,AlienSpike=6,X=13,D=5,LinkedPairs=2,Batch=8,Interval=6,Delay=0,NextAfter=6,Ranges=new[]{Range(-36,0,12,44)}},
                new Wave {Name="East Battery",B=22,A=8,E=2,R=9,X=9,LinkedPairs=3,Batch=8,Interval=6,Delay=0,Ranges=new[]{Range(36,0,12,44)}},
                new Wave {Name="Split North Casters",B=20,Ninja=3,Sporella=5,Mushroom=7,Dragon=1,D=8,X=6,LinkedPairs=3,Batch=8,Interval=6,NextAfter=6,Ranges=new[]{Range(-20,33,20,16),Range(20,33,20,16)}},
                new Wave {Name="Split Side Charges",B=27,Snake=2,Sporella=5,Trail=6,R=6,D=8,X=4,LinkedPairs=3,Batch=8,Interval=6,Delay=0,NextAfter=6,Ranges=new[]{Range(-36,0,12,40),Range(36,0,12,40)}},
                new Wave {Name="Last Claim",B=27,Snake=1,Dragon=2,AlienSpike=4,A=6,Wizard=2,R=8,X=10,D=6,LinkedPairs=3,Batch=8,Interval=6,Delay=0,Ranges=new[]{Range(-20,34,26,16),Range(20,34,26,16)}}}},
            new Level{Name="Room to Breathe",Outline=new[]{new Vector2(-29,-40),new Vector2(29,-40),new Vector2(38,-23),new Vector2(35,25),new Vector2(27,40),new Vector2(-27,40),new Vector2(-35,25),new Vector2(-38,-23)},
                Spacing=new Vector2(70,74),Entry=new Vector2(0,-24),Lanes=Array.Empty<Vector4>(),Waves=new[]{
                W("Room for Fuses",26,new[]{Range(-20,24,16,14),Range(18,19,14,14)},x:10,d:8,next:5,batch:9,interval:5,replenishWhileBossLives:false),
                W("Clean Last Launches",27,new[]{Range(-25,0,14,18),Range(22,25,12,14)},r:12,d:9,delay:0,next:5,batch:10,interval:5,replenishWhileBossLives:false),
                W("Open Flanks",29,new[]{Range(24,-8,14,18),Range(-19,23,14,14)},x:10,r:8,d:7,delay:0,next:5,batch:11,interval:5,replenishWhileBossLives:false),
                W("Last Crosscourt",33,new[]{Range(-24,-10,14,18),Range(18,25,14,14)},r:14,d:9,x:6,delay:0,batch:12,interval:5,replenishWhileBossLives:false)}}
        };

        [MenuItem("Crowd Punch/Campaign/Create Chapter Eight")]
        public static void BuildChapterEight()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
            var catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
            if(catalog==null || catalog.Count!=80 || !catalog.Get(69).Available) throw new InvalidOperationException("Chapters One through Seven are required.");
            for(int n=71;n<=80;n++)
                if(catalog.Get(n-1).Available || File.Exists($"{CampaignScenes}Campaign_{n:00}.unity"))
                    throw new InvalidOperationException("Chapter Eight content already exists. Edit its saved assets; this recipe never overwrites encounters.");
            for(int i=0;i<SceneManager.sceneCount;i++)
                if(SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before authoring.");
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var designs=ChapterEightDesigns();
                for(int i=0;i<designs.Length;i++)
                {
                    BuildLevel(i+70,designs[i],LoadCampaignProfiles(),AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/Ground.mat"),
                        MaterialAsset("GauntletWalls",Color.gray),MaterialAsset("GauntletLanes",Color.gray),MaterialAsset("GauntletBackdrop",Color.gray),CampaignData);
                    AuthorChapterEightInterior(i+71);
                    GauntletNatureEnvironment.ApplyCampaignLevel(i+71);
                }
                CopyCampaignGatekeeperRematch();
                catalog=AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
                for(int n=71;n<=80;n++) catalog.Get(n-1).scenePath=$"{CampaignScenes}Campaign_{n:00}.unity";
                EditorUtility.SetDirty(catalog); AssetDatabase.SaveAssets(); CampaignBuildRegistration.Apply();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("Chapter Eight authored: levels 71-80, timed defenses, 336-enemy arena and Gatekeeper rematch.");
        }

        private static void AuthorChapterEightInterior(int number)
        {
            var sub=EditorSceneManager.OpenScene(CampaignSub(number),OpenSceneMode.Single);
            var arena=UnityEngine.Object.FindFirstObjectByType<ArenaAuthoring>();
            var navigation=arena.gameObject.AddComponent<NavigationArenaAuthoring>();
            navigation.settings=AssetDatabase.LoadAssetAtPath<NavigationSettings>(Root+"Data/Settings/NavigationSettings.asset");
            navigation.overrideParticipationAnchor=true;
            navigation.participationAnchor=new Vector2(0,number switch { 71 => -22, 73 => -23, 75 or 77 => -32, 78 => -16, 79 => -24, _ => -11 });
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            var data=new SerializedObject(encounter); data.FindProperty("minimumPlayerDistance").floatValue=number switch { 78 => 10, 71 or 73 or 79 => 6, _ => 3 };
            data.FindProperty("placementAttemptsPerEnemy").intValue=48; data.ApplyModifiedPropertiesWithoutUndo();
            switch(number)
            {
                case 71: CampaignRock(arena,new Vector2(12,16),new Vector2Int(5,5)); break;
                case 72:
                    CampaignRock(arena,new Vector2(-8,11),new Vector2Int(4,3));
                    CampaignRock(arena,new Vector2(9,-8),new Vector2Int(4,4));
                    CampaignCover(arena,encounter,number,100);
                    encounter.barricade.settings.requiredHits=4; EditorUtility.SetDirty(encounter.barricade.settings);
                    AuthorLateCoverLayout(arena,encounter.barricade.cover.settings,number); break;
                case 73:
                    CampaignRock(arena,new Vector2(-11,10),new Vector2Int(4,12)).transform.Find("Nature rock").localRotation=Quaternion.Euler(0,22,0);
                    CampaignRock(arena,new Vector2(11,-8),new Vector2Int(4,12)).transform.Find("Nature rock").localRotation=Quaternion.Euler(0,-22,0); break;
                case 74:
                    CampaignRock(arena,new Vector2(-5,-8),new Vector2Int(4,6));
                    CampaignRock(arena,new Vector2(5,2),new Vector2Int(4,6));
                    CampaignBarricade(number,encounter);
                    encounter.barricade.settings.requiredHits=4; EditorUtility.SetDirty(encounter.barricade.settings);
                    CampaignGroundRectangle(encounter,number,"West bend pocket",new Vector2(-10,-1));
                    CampaignGroundRectangle(encounter,number,"East bend pocket",new Vector2(10,-9)); break;
                case 75:
                    CampaignRock(arena,new Vector2(-7,23),new Vector2Int(4,7));
                    CampaignRock(arena,new Vector2(7,12),new Vector2Int(4,7));
                    CampaignRock(arena,new Vector2(-7,1),new Vector2Int(4,7));
                    CampaignRock(arena,new Vector2(7,-10),new Vector2Int(4,7));
                    ChapterEightDefense(number,encounter); break;
                case 76:
                    AuthorLateShellShelves(arena,number);
                    CampaignRock(arena,new Vector2(0,16),new Vector2Int(8,2));
                    CopyCampaignObjective(sub,arena,encounter,number,false,Vector3.zero); break;
                case 77:
                    CampaignRock(arena,new Vector2(-6,18),new Vector2Int(4,18));
                    CampaignRock(arena,new Vector2(6,-7),new Vector2Int(4,18));
                    ChapterEightDefense(number,encounter); break;
                case 78:
                    CampaignRock(arena,new Vector2(-18,15),new Vector2Int(8,6));
                    CampaignRock(arena,new Vector2(-23,7),new Vector2Int(5,8));
                    CampaignRock(arena,new Vector2(-18,-1),new Vector2Int(8,6));
                    CampaignRock(arena,new Vector2(18,-15),new Vector2Int(8,6));
                    CampaignRock(arena,new Vector2(23,-7),new Vector2Int(5,8));
                    CampaignRock(arena,new Vector2(18,1),new Vector2Int(8,6)); break;
                case 79: CampaignRock(arena,new Vector2(0,29),new Vector2Int(6,4)); break;
            }
            int gateIndex = Array.IndexOf(CampaignBarricadeLevels, number);
            if (gateIndex > 0) AuthorBarricadeRooms(sub, number, gateIndex);
            AuthorChapterEightPressureHazards(sub, number, encounter);
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub); AssetDatabase.SaveAssets();
        }

        private static void ChapterEightDefense(int number,EnemyWaveSequenceAuthoring encounter)
        {
            var defense=encounter.gameObject.AddComponent<ProtectedPointAuthoring>();
            defense.settings=CampaignSettings<ProtectedPointSettings>("ProtectedPointSettings",$"L{number}_Defense");
            defense.settings.breachThreshold=1; defense.settings.maximumPlayerAttackers=3; EditorUtility.SetDirty(defense.settings);
            var armorAmmunition = default(EnemySpawnSettings);
            foreach(var wave in encounter.Waves)
            {
                armorAmmunition = wave.ArmoredAmmunitionProfile ?? armorAmmunition;
                ConfigureChapterEightDefenseWave(wave, armorAmmunition);
            }
            Box("Protected Zone 8 x 4",encounter.transform,new Vector3(0,-.97f,-46),new Vector3(8,.035f,4),MaterialAsset("ProtectedPointZone",new Color(.15f,.75f,.68f)),false);
        }

        private static void ConfigureChapterEightDefenseWave(EnemyWaveSettings wave, EnemySpawnSettings armorAmmunition)
        {
            // PROTECT-001/004: the existing armor fallback also covers surviving armor from timed phases.
            var finite = new SerializedObject(wave);
            finite.FindProperty("replenishWhileBossLives").boolValue = false;
            finite.FindProperty("armoredAmmunitionProfile").objectReferenceValue = armorAmmunition;
            finite.FindProperty("wizardAmmunitionProfile").objectReferenceValue = null;
            finite.FindProperty("waitForPersistentHazards").boolValue = false;
            finite.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CopyCampaignGatekeeperRematch()
        {
            // LOOP-002: copy the original boss geometry; only crowd, timing and side hazards change.
            Directory.CreateDirectory(Path.GetDirectoryName(CampaignSub(80))); AssetDatabase.Refresh();
            if(!AssetDatabase.CopyAsset(BossGauntletBuilder.SubPath,CampaignSub(80))
                || !AssetDatabase.CopyAsset(BossGauntletBuilder.ScenePath,CampaignScenes+"Campaign_80.unity"))
                throw new InvalidOperationException("Could not copy the authored Gatekeeper arena.");
            var sub=EditorSceneManager.OpenScene(CampaignSub(80),OpenSceneMode.Single);
            var navigation=UnityEngine.Object.FindFirstObjectByType<ArenaAuthoring>().gameObject.AddComponent<NavigationArenaAuthoring>();
            navigation.settings=AssetDatabase.LoadAssetAtPath<NavigationSettings>(Root+"Data/Settings/NavigationSettings.asset");
            var boss=UnityEngine.Object.FindFirstObjectByType<BossEncounterAuthoring>();
            boss.settings=CampaignSettings<BossEncounterSettings>("BossEncounterSettings","L80_Gatekeeper");
            var tuning=boss.settings;
            tuning.health=360; tuning.openingDuration=1.5f; tuning.minimumAnticipation=.65f;
            tuning.slam.Anticipation=.65f; tuning.lunge.Anticipation=.65f; tuning.sweep.Anticipation=.85f;
            EditorUtility.SetDirty(tuning);
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            var wave=WaveAsset("CP80_01_Gatekeeper_Returns",W("Gatekeeper Returns",12,new[]{Range(0,0,20,18)},r:1,batch:5,interval:1.5f),LoadCampaignProfiles(),CampaignData+"Waves/");
            var wd=new SerializedObject(wave); wd.FindProperty("replenishWhileBossLives").boolValue=true;
            wd.FindProperty("bossReplenishDelay").floatValue=4; wd.ApplyModifiedPropertiesWithoutUndo();
            var data=new SerializedObject(encounter); data.FindProperty("waves").arraySize=1;
            data.FindProperty("waves").GetArrayElementAtIndex(0).objectReferenceValue=wave; data.ApplyModifiedPropertiesWithoutUndo();
            CampaignGround(encounter,80,"West side warning",new Vector2(-15,0),true);
            CampaignGround(encounter,80,"East side warning",new Vector2(15,0),true,4);
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub); AssetDatabase.SaveAssets();
            var main=EditorSceneManager.OpenScene(CampaignScenes+"Campaign_80.unity",OpenSceneMode.Single);
            UnityEngine.Object.FindFirstObjectByType<SubScene>().SceneAsset=AssetDatabase.LoadAssetAtPath<SceneAsset>(CampaignSub(80));
            EditorSceneManager.MarkSceneDirty(main); EditorSceneManager.SaveScene(main);
        }
    }
}
