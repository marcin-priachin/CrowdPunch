using System;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor
{
    public static partial class GauntletProgressionBuilder
    {
        private const string HeartLevel = "Gauntlet_35";
        private const string HeartSource = "Assets/Love Heart Cute Series/";
        private const string HeartModel = HeartSource + "FBX/Love Heart";

        [MenuItem("Crowd Punch/Levels/Build Love Heart Gauntlet 35")]
        public static void BuildLoveHeart()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save open scenes first.");
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var profiles = ProfileNames.Select(name =>
                    AssetDatabase.LoadAssetAtPath<EnemySpawnSettings>(Root + "Data/Settings/Enemies/" + name + ".asset")).ToArray();
                var design = new Level
                {
                    Name = "Love Heart", Outline = Rectangle(80, 80), Spacing = new Vector2(80, 80),
                    Entry = new Vector2(0, -16), Lanes = Array.Empty<Vector4>(),
                    Waves = new[]
                    {
                        W("Heart Chase", 24, new[] { Range(0, -3, 18, 8), Range(-15, 2, 8, 24),
                            Range(15, 2, 8, 24), Range(0, 15, 22, 8) }, delay: .5f, replenishWhileBossLives: false)
                    }
                };
                BuildLevel(34, design, profiles, AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/Ground.mat"),
                    MaterialAsset("GauntletWalls", new Color(.13f, .19f, .24f)),
                    MaterialAsset("GauntletLanes", new Color(.43f, .48f, .4f)),
                    MaterialAsset("GauntletBackdrop", new Color(.08f, .105f, .13f)));

                var sub = EditorSceneManager.OpenScene(Scenes + HeartLevel + "/" + HeartLevel + " Sub Scene.unity");
                var arena = UnityEngine.Object.FindAnyObjectByType<ArenaAuthoring>();
                arena.gameObject.AddComponent<NavigationArenaAuthoring>().settings =
                    AssetDatabase.LoadAssetAtPath<NavigationSettings>(Root + "Data/Settings/NavigationSettings.asset");
                var heart = new GameObject("Love Heart").AddComponent<LoveHeartAuthoring>();
                heart.transform.SetPositionAndRotation(new Vector3(0, 1.5f, 6), Quaternion.Euler(0, 90, 0));
                EditorSceneManager.SaveScene(sub);

                var main = EditorSceneManager.OpenScene(Scenes + HeartLevel + ".unity");
                CreateHeartView();
                EditorSceneManager.SaveScene(main);

                var bootstrap = EditorSceneManager.OpenScene(CampaignBuildRegistration.BootstrapPath);
                using var data = new SerializedObject(UnityEngine.Object.FindAnyObjectByType<GauntletSequence>());
                var names = data.FindProperty("levelSceneNames");
                var titles = data.FindProperty("levelDisplayNames");
                if (names.arraySize == 34)
                {
                    names.arraySize++;
                    titles.arraySize = names.arraySize;
                    names.GetArrayElementAtIndex(34).stringValue = HeartLevel;
                    titles.GetArrayElementAtIndex(34).stringValue = "35 Love Heart";
                    data.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(bootstrap);
                    EditorSceneManager.SaveScene(bootstrap);
                }
                AssetDatabase.SaveAssets();
            }
            finally { EditorSceneManager.RestoreSceneManagerSetup(previous); }
        }

        private static void CreateHeartView()
        {
            var view = new GameObject("Love Heart Presentation").AddComponent<LoveHeartView>();
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HeartModel + ".FBX"));
            model.transform.SetParent(view.transform, false);
            model.transform.localScale = Vector3.one * 3.25f;
            model.transform.localPosition = Vector3.down * 3.38f;
            view.model = model.GetComponent<Animator>();
            view.model.applyRootMotion = false;
            const string controllerPath = Root + "Animation/LoveHeart.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                var machine = controller.layers[0].stateMachine;
                machine.AddState("Fly").motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(HeartModel + "@Fly Forward In Place.FBX");
                machine.AddState("Spawn").motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(HeartModel + "@Spawn.FBX");
            }
            view.model.runtimeAnimatorController = controller;
            PrefabUtility.RecordPrefabInstancePropertyModifications(view.model);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);

            const string bodyPath = Root + "Materials/LoveHeart.mat";
            var body = AssetDatabase.LoadAssetAtPath<Material>(bodyPath);
            if (body == null)
            {
                body = new Material(Shader.Find("CrowdPunch/Cel/Enemy"));
                body.SetTexture("_ColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(HeartSource + "Textures/Love Heart.psd"));
                body.SetFloat("_DarkAmount", 0);
                body.SetFloat("_PlainEnemy", 1);
                body.EnableKeyword("_PLAIN_ENEMY");
                AssetDatabase.CreateAsset(body, bodyPath);
            }
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterial = body;
            skin.updateWhenOffscreen = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(skin);

            const string fxPath = Root + "Materials/Feedback/LoveHeart.mat";
            view.heartParticles = AssetDatabase.LoadAssetAtPath<Material>(fxPath);
            if (view.heartParticles == null)
            {
                view.heartParticles = new Material(AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/Feedback/CombatParticles.mat"));
                view.heartParticles.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(HeartSource + "Textures/FX Heart.psd"));
                AssetDatabase.CreateAsset(view.heartParticles, fxPath);
            }
        }
    }
}
