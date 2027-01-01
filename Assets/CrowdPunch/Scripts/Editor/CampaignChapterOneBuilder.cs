using System;
using System.IO;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Utilities;
using Unity.Scenes;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor
{
    public static partial class GauntletProgressionBuilder
    {
        private const string CampaignData = Root + "Data/Campaign/";
        private const string CampaignScenes = Root + "Scenes/Campaign/";
        private static string CampaignSub(int number) => $"{CampaignScenes}Campaign_{number:00}/Campaign_{number:00} Sub Scene.unity";
        private static Level[] ChapterOneDesigns()
        {
            var levels = new[]
            {
            new Level { Name="First Line", Outline=Clipped(24,30,3), Spacing=new Vector2(18,24), Entry=new Vector2(0,-10), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("First Line",3,new[]{Range(0,1,8,8)}), W("Two Banks",6,new[]{Range(-5,5,5,8),Range(5,5,5,8)}), W("First Chains",8,new[]{Range(0,4,14,12)}) } },
            new Level { Name="Choose the Angle", Outline=new[]{new Vector2(-14,-16),new Vector2(14,-16),new Vector2(11,16),new Vector2(-11,16)}, Spacing=new Vector2(20,26), Entry=new Vector2(0,-11), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("West Bank",8,new[]{Range(-6,6,5,8)}), W("East Bank",12,new[]{Range(6,6,5,8)}) } },
            new Level { Name="Across the Court", Outline=Clipped(30,36,5), Spacing=new Vector2(22,28), Entry=new Vector2(0,-12), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("First Shooter",6,new[]{Range(0,7,16,8)},r:1), W("East Shooters",10,new[]{Range(7,4,5,16)},r:2) } },
            new Level { Name="Break Through", Outline=new[]{new Vector2(-12,-19),new Vector2(12,-19),new Vector2(9,19),new Vector2(-9,19)}, Spacing=new Vector2(16,30), Entry=new Vector2(0,-13), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Gate Ammunition",8,new[]{Range(-5,-2,4,16),Range(5,-2,4,16)}) } },
            new Level { Name="Crossfire", Outline=Clipped(34,32,7), Spacing=new Vector2(24,22), Entry=new Vector2(0,-9), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("West Fire",6,new[]{Range(-8,3,5,12)},mushroom:1), W("East Fire",5,new[]{Range(8,3,5,12)},r:2,mushroom:1) } },
            new Level { Name="Push the Block", Outline=Clipped(32,38,3), Spacing=new Vector2(26,32), Entry=new Vector2(0,-13), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Lane Ammunition",8,new[]{Range(-9,0,5,24),Range(9,0,5,24)}) } },
            new Level { Name="Through the Opening", Outline=Clipped(34,34,5), Spacing=new Vector2(28,28), Entry=new Vector2(0,-11), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Opening Ammunition",8,new[]{Range(-10,0,4,18),Range(0,-10,16,4)}) } },
            new Level { Name="Changing Sides", Outline=Rectangle(88,88), Spacing=new Vector2(84,84), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("North Crowd",19,new[]{Range(0,15.84f,56.32f,21.12f)},r:6,mushroom:3),
                W("West Crowd",25,new[]{Range(-22,0,21.12f,56.32f)},r:7,mushroom:3),
                W("East Crowd",29,new[]{Range(22,0,21.12f,56.32f)},r:9,mushroom:4),
                W("Last Crowd",39,new[]{Range(13.42f,21.12f,56.32f,21.12f)},r:12,mushroom:5) } },
            new Level { Name="One Good Shot", Outline=new[]{new Vector2(-15,-25),new Vector2(15,-25),new Vector2(25,40f/3),new Vector2(50f/3,25),new Vector2(-50f/3,25),new Vector2(-25,40f/3)}, Spacing=new Vector2(38,44), Entry=new Vector2(0,-16), Lanes=Array.Empty<Vector4>(), Waves=new[]{
                W("Clear Line",16,new[]{Range(-9,6,8,12),Range(9,6,8,12)},r:6),
                W("Distant Threat",17,new[]{Range(11,12,14,12)},r:5,mushroom:4),
                W("Crossing Crowd",21,new[]{Range(-12,-11,7,10),Range(-13,13,9,12)},r:7,mushroom:4) } }
            };
            // LOOP-011: introductions retain a clear checkpoint; practice uses a
            // finite timed schedule and a final cumulative survivor clear.
            for (int i = 0; i < levels.Length; i++)
                for (int w = 0; w < levels[i].Waves.Length; w++)
                {
                    var wave = levels[i].Waves[w];
                    wave.Batch = 4;
                    wave.Interval = i == 5 ? 5 : 6;
                    if (i != 1 && i != 8) continue;
                    wave.Delay = w == 0 ? 3 : 0;
                    wave.NextAfter = w < levels[i].Waves.Length - 1 ? 6 : -1;
                }

            ConfigureFourPhaseEndurance(levels[7].Waves);
            var bankWaves = levels[1].Waves;
            bankWaves[0].Interval = bankWaves[1].Interval = 4.5f;
            bankWaves[0].NextAfter = 0;

            var crossingWaves = levels[8].Waves;
            crossingWaves[0].Batch = 6;
            crossingWaves[0].NextAfter = 3;
            crossingWaves[1].Batch = crossingWaves[2].Batch = 8;
            crossingWaves[1].NextAfter = 0;
            foreach (var wave in crossingWaves) wave.Interval = 4.5f;
            return levels;
        }

        // LOOP-008/011: levels 8 and 18 carry survivors across all four phases.
        private static void ConfigureFourPhaseEndurance(Wave[] waves)
        {
            for (int i = 0; i < waves.Length; i++)
            {
                waves[i].Batch = i == waves.Length - 1 ? 8 : 7;
                waves[i].Interval = 5;
                waves[i].Delay = i == 0 ? 3 : 0;
                waves[i].NextAfter = i == waves.Length - 1 ? -1 : 4;
            }
        }

        [MenuItem("Crowd Punch/Campaign/Create Chapter One")]
        public static void BuildChapterOne()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
            if (AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath) != null)
                throw new InvalidOperationException("Chapter One already exists. Edit its saved scenes and settings directly; this creation recipe does not overwrite campaign tuning.");
            for (int i=0;i<SceneManager.sceneCount;i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes before authoring.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            Directory.CreateDirectory(CampaignData + "Waves");
            Directory.CreateDirectory(CampaignData + "Layouts");
            Directory.CreateDirectory(CampaignData + "Settings");
            Directory.CreateDirectory(CampaignScenes);
            AssetDatabase.Refresh();
            var profiles = ProfileNames.Select(n => AssetDatabase.LoadAssetAtPath<EnemySpawnSettings>(Root+"Data/Settings/Enemies/"+n+".asset")).ToArray();
            var designs = ChapterOneDesigns();
            try
            {
                for (int i=0;i<designs.Length;i++)
                {
                    // Single-scene loads can unload assets even while managed wrappers remain cached.
                    profiles = ProfileNames.Select(n => AssetDatabase.LoadAssetAtPath<EnemySpawnSettings>(Root+"Data/Settings/Enemies/"+n+".asset")).ToArray();
                    BuildLevel(i,designs[i],profiles,AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/Ground.mat"),
                        MaterialAsset("GauntletWalls",Color.gray),MaterialAsset("GauntletLanes",Color.gray),MaterialAsset("GauntletBackdrop",Color.gray),CampaignData);
                    AuthorCampaignInterior(i+1, designs[i]);
                    GauntletNatureEnvironment.ApplyCampaignLevel(i+1);
                }
                CopyCampaignDino();
                var catalog = ScriptableObject.CreateInstance<CampaignCatalog>();
                catalog.chapterNames = new[]{"First Impact","Moving Ammunition","Pressure and Space","Living Hazards","Better Angles","Deliberate Reactions","Control the Ground","Crowd Mastery"};
                var rows = File.ReadAllLines("Docs/Design/Campaign80Proposal.md")
                    .Where(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"^\| \d{2} \|")).ToArray();
                if (rows.Length != 80) throw new InvalidOperationException("Approved campaign table must contain 80 rows.");
                catalog.levels = rows.Select((line,index) => new CampaignCatalog.Level {
                    id=$"cp-{index+1:000}", title=line.Split('|')[2].Split('/')[0].Trim(),
                    scenePath=index<10 ? $"{CampaignScenes}Campaign_{index+1:00}.unity" : string.Empty }).ToArray();
                AssetDatabase.CreateAsset(catalog,CampaignBuildRegistration.CatalogPath);
                var bootstrap = EditorSceneManager.OpenScene(CampaignBuildRegistration.BootstrapPath,OpenSceneMode.Single);
                catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>(CampaignBuildRegistration.CatalogPath);
                var sequence = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<GauntletSequence>());
                sequence.FindProperty("campaign").objectReferenceValue=catalog;
                sequence.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(bootstrap); EditorSceneManager.SaveScene(bootstrap);
                AssetDatabase.SaveAssets();
                CampaignBuildRegistration.Apply();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(setup); }
            Debug.Log("Campaign Chapter One authored with campaign-owned tuning and a 161-enemy large arena.");
        }

        private static void AuthorCampaignInterior(int number, Level design)
        {
            var sub=EditorSceneManager.OpenScene(CampaignSub(number),OpenSceneMode.Single);
            var arena=UnityEngine.Object.FindFirstObjectByType<ArenaAuthoring>();
            var navigation=arena.gameObject.AddComponent<NavigationArenaAuthoring>();
            navigation.settings=AssetDatabase.LoadAssetAtPath<NavigationSettings>(Root+"Data/Settings/NavigationSettings.asset");
            navigation.overrideParticipationAnchor=true; navigation.participationAnchor=design.Entry;
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            var ed=new SerializedObject(encounter); ed.FindProperty("minimumPlayerDistance").floatValue=number==8?10:3;
            ed.FindProperty("placementAttemptsPerEnemy").intValue=48; ed.ApplyModifiedPropertiesWithoutUndo();
            switch(number)
            {
                case 2: CampaignRock(arena,new Vector2(-2,1),new Vector2Int(4,5)); break;
                case 3: CampaignRock(arena,new Vector2(-10,-2),new Vector2Int(3,4)); CampaignRock(arena,new Vector2(10,-4),new Vector2Int(3,4)); break;
                case 5: CampaignRock(arena,new Vector2(-4,2),new Vector2Int(3,4)); CampaignRock(arena,new Vector2(4,-3),new Vector2Int(3,4)); break;
                case 6:
                    // A moving cart must not inherit the village arena's static baking flags.
                    GameObjectUtility.SetStaticEditorFlags(arena.gameObject, 0);
                    CopyCampaignObjective(sub,arena,encounter,number,true,Vector3.zero);
                    break;
                case 8: CampaignRock(arena,new Vector2(-10.56f,5.28f),new Vector2Int(8,12)); CampaignRock(arena,new Vector2(10.56f,-7.04f),new Vector2Int(8,12)); break;
                case 9: CampaignRock(arena,new Vector2(-11,-2),new Vector2Int(3,5)); break;
            }
            if(number==4) CampaignBarricade(number,encounter);
            if(number==6) navigation.participationAnchor=new Vector2(0,-10);
            if(number==7) CampaignCover(arena,encounter);
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub);
        }

        private static SolidObstacleAuthoring CampaignRock(ArenaAuthoring arena,Vector2 position,Vector2Int footprint)
        {
            var obstacle=new GameObject("Rock island").AddComponent<SolidObstacleAuthoring>();
            obstacle.transform.SetParent(arena.transform); obstacle.transform.position=new Vector3(position.x,-1,position.y);
            obstacle.footprint=footprint; obstacle.height=2.4f;
            var mesh=GauntletNatureEnvironment.TileModel("rock_largeA",1,1,out string[] slots);
            string path=CampaignData+$"Layouts/Rock_{footprint.x}_{footprint.y}.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved==null) { AssetDatabase.CreateAsset(mesh,path); saved=mesh; } else UnityEngine.Object.DestroyImmediate(mesh);
            var visual=new GameObject("Nature rock",typeof(MeshFilter),typeof(MeshRenderer));
            visual.transform.SetParent(obstacle.transform,false); visual.transform.localPosition=Vector3.up*1.2f;
            visual.transform.localScale=new Vector3(footprint.x,2.4f,footprint.y);
            visual.GetComponent<MeshFilter>().sharedMesh=saved;
            var materials=GauntletNatureEnvironment.CreateMaterials();
            visual.GetComponent<MeshRenderer>().sharedMaterials=slots.Select(n=>materials[n]).ToArray();
            return obstacle;
        }

        private static T CampaignSettings<T>(string source,string name) where T : ScriptableObject
        {
            string destination=CampaignData+"Settings/"+name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<T>(destination);
            if(existing!=null) return existing;
            if(!AssetDatabase.CopyAsset(Root+"Data/Settings/"+source+".asset",destination))
                throw new InvalidOperationException("Could not copy "+source);
            return AssetDatabase.LoadAssetAtPath<T>(destination);
        }

        private static void CampaignBarricade(int number,EnemyWaveSequenceAuthoring encounter)
        {
            var tuning=CampaignSettings<BarricadeSettings>("BarricadeSettings",$"L{number:00}_Barricade");
            tuning.requiredHits=3; tuning.replenishDelay=4; EditorUtility.SetDirty(tuning);
            // BARRICADE-006: later gates use a narrow shot and a sealed exit approach.
            float width = number >= 13
                ? 2
                : number == 4 ? 22 : 28;
            var target=new GameObject("Barricade").AddComponent<BarricadeAuthoring>();
            target.settings=tuning; target.size=new Vector3(width,4,1.2f); target.transform.position=new Vector3(0,1,11);
            var exit=new GameObject("Exit").transform; exit.position=new Vector3(0,.5f,16); target.exit=exit;
            encounter.barricade=target;
            if(number>=13) CampaignGateTerrain(UnityEngine.Object.FindFirstObjectByType<ArenaAuthoring>(),target);
            var metal=MaterialAsset("BarricadeMetal",new Color(.22f,.34f,.39f));
            var crack=MaterialAsset("BarricadeCracks",new Color(.025f,.035f,.04f));
            BarricadePiece(target,"Solid plate",Vector3.zero,target.size,metal,0,new Vector3(0,-3,2));
            for(int stage=1;stage<=2;stage++)
            {
                if(number>=13)
                    BarricadePiece(target,"Damage crack",new Vector3(0,stage-.9f,-.65f),new Vector3(width*.7f,.18f,.08f),crack,stage,Vector3.down);
                else
                for(int i=-2;i<=2;i++) BarricadePiece(target,"Damage crack",new Vector3(i*3,stage-.9f,-.65f),new Vector3(2,.18f,.08f),crack,stage,Vector3.down);
            }
            var green=MaterialAsset("BarricadeExit",new Color(.2f,.95f,.55f));
            if(number==4 || number==6) ChapterOneGateVisuals.Build(target);
            Box("Exit landing",exit,new Vector3(0,-.97f,16),new Vector3(5,.06f,3),green,false);
            Box("Exit post left",exit,new Vector3(-2.5f,.5f,17),new Vector3(.3f,3,.3f),green,false);
            Box("Exit post right",exit,new Vector3(2.5f,.5f,17),new Vector3(.3f,3,.3f),green,false);
            if(number==4 || number==6) ChapterOneExitVisuals.Build(target);
        }

        private static void CampaignGateTerrain(ArenaAuthoring arena,BarricadeAuthoring gate)
        {
            // Extend beyond the perimeter and overlap the gate's rear half. Keeping
            // the square walls behind its front face lets edge shots hit the gate first.
            int span = Mathf.CeilToInt(arena.DefeatSize.x*.5f);
            float halfGap = gate.size.x*.5f;
            for(int side=-1;side<=1;side+=2)
            {
                var rock=CampaignRock(arena,new Vector2(gate.transform.position.x+side*(halfGap+span*.5f),gate.transform.position.z+1.2f),new Vector2Int(span,3));
                rock.name=side<0 ? "Gate terrain left" : "Gate terrain right";
                rock.height=gate.size.y;
                var visual=rock.transform.GetChild(0);
                visual.localPosition=Vector3.up*rock.height*.5f;
                visual.localScale=new Vector3(span,rock.height,3);
                CampaignGateSideTerrain.SquareSurface(rock);
            }
        }

        private static void CampaignCover(ArenaAuthoring arena,EnemyWaveSequenceAuthoring encounter,
            int number = 7, float opening = 100, float speed = 20)
        {
            var targetSettings=CampaignSettings<BarricadeSettings>("RotatingTargetSettings",$"L{number:00}_Target");
            targetSettings.requiredHits=3; targetSettings.replenishDelay=4; EditorUtility.SetDirty(targetSettings);
            var tuning=CampaignSettings<RotatingCoverSettings>("RotatingCoverSettings",$"L{number:00}_Cover");
            tuning.openingDegrees=opening; tuning.degreesPerSecond=speed; tuning.rotationMode=0; tuning.hitResponse=0;
            tuning.reflectionSpeedMultiplier=1; EditorUtility.SetDirty(tuning);
            var target=new GameObject("Central Target").AddComponent<BarricadeAuthoring>();
            target.settings=targetSettings; target.size=new Vector3(2.4f,4,2.4f); target.transform.position=new Vector3(0,1,0);
            target.completeOnDestruction=true; encounter.barricade=target;
            var cover=new GameObject("Rotating Cover").AddComponent<RotatingCoverAuthoring>();
            cover.transform.SetParent(arena.transform); cover.transform.position=new Vector3(0,1,0);
            cover.settings=tuning; cover.target=target; target.cover=cover;
            var metal=MaterialAsset("RotatingCoverMetal",new Color(.15f,.29f,.36f));
            var edge=MaterialAsset("RotatingCoverEdge",new Color(1,.56f,.12f));
            for(int i=0;i<CoverGeometry.PanelCount;i++)
            {
                var panel=Box("Cover panel "+i,cover.transform,cover.transform.position,Vector3.one,
                    i==0||i==CoverGeometry.PanelCount-1?edge:metal,false).AddComponent<CoverPanelAuthoring>();
                panel.cover=cover; panel.index=i;
            }
            var core=MaterialAsset("RotatingTargetCore",new Color(.28f,.85f,.65f));
            BarricadePiece(target,"Target core",Vector3.zero,target.size,core,0,Vector3.down);
            var crack=MaterialAsset("BarricadeCracks",Color.black);
            for(int stage=1;stage<=2;stage++)
                for(int face=0;face<4;face++)
                {
                    var rotation=Quaternion.Euler(0,face*90,0);
                    var piece=BarricadePiece(target,"Damage band",rotation*new Vector3(0,stage-1.5f,-1.24f),new Vector3(2.3f,.18f,.07f),crack,stage,Vector3.down);
                    piece.transform.localRotation=rotation;
                }
            var plinth=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plinth.name="Central enclosure plinth"; plinth.transform.position=new Vector3(0,-.75f,0);
            plinth.transform.localScale=new Vector3((tuning.radius-tuning.thickness)*2,.25f,(tuning.radius-tuning.thickness)*2);
            UnityEngine.Object.DestroyImmediate(plinth.GetComponent<Collider>()); plinth.GetComponent<Renderer>().sharedMaterial=metal;
            var previewSurface=plinth.AddComponent<TrajectoryPreviewSurfaceAuthoring>();
            previewSurface.radius=.5f; previewSurface.heightOffset=1f;
            if(number==7) ChapterOneRotatingTargetVisuals.Build(cover);
        }

        private static Wave DinoPillarCrowd(EnemyWaveSettings.SpawnRectangle[] ranges)
            => W("Pillar Crowd", 8, ranges, batch:4, interval:5);

        private static void CopyCampaignDino()
        {
            // PILLAR-006/LOOP-002: keep the boss model, arena and all three pillar transforms.
            Directory.CreateDirectory(Path.GetDirectoryName(CampaignSub(10))); AssetDatabase.Refresh();
            if(!AssetDatabase.CopyAsset(Scenes+"Gauntlet_22/Gauntlet_22 Sub Scene.unity",CampaignSub(10))
                || !AssetDatabase.CopyAsset(Scenes+"Gauntlet_22.unity",CampaignScenes+"Campaign_10.unity"))
                throw new InvalidOperationException("Could not copy the authored Dino arena.");
            var sub=EditorSceneManager.OpenScene(CampaignSub(10),OpenSceneMode.Single);
            var boss=UnityEngine.Object.FindFirstObjectByType<DinoBossAuthoring>();
            boss.settings=CampaignSettings<DinoBossSettings>("DinoBossSettings","L10_Dino");
            boss.settings.warningDuration=.4f;
            EditorUtility.SetDirty(boss.settings);
            var encounter=UnityEngine.Object.FindFirstObjectByType<EnemyWaveSequenceAuthoring>();
            // Preserve the legacy safe spawn banks around the pillars.
            var wave=WaveAsset("CP10_01_Pillar_Crowd",DinoPillarCrowd(encounter.Waves[0].SpawnRectangles.ToArray()),LoadCampaignProfiles(),CampaignData+"Waves/");
            var wd=new SerializedObject(wave); wd.FindProperty("replenishWhileBossLives").boolValue=true;
            wd.FindProperty("bossReplenishDelay").floatValue=4; wd.ApplyModifiedPropertiesWithoutUndo();
            encounter.dinoBoss=boss;
            var data=new SerializedObject(encounter); data.FindProperty("waves").arraySize=1;
            data.FindProperty("waves").GetArrayElementAtIndex(0).objectReferenceValue=wave; data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(sub); EditorSceneManager.SaveScene(sub); AssetDatabase.SaveAssets();
            var main=EditorSceneManager.OpenScene(CampaignScenes+"Campaign_10.unity",OpenSceneMode.Single);
            UnityEngine.Object.FindFirstObjectByType<SubScene>().SceneAsset=AssetDatabase.LoadAssetAtPath<SceneAsset>(CampaignSub(10));
            EditorSceneManager.MarkSceneDirty(main); EditorSceneManager.SaveScene(main);
        }
    }
}
