using System;
using System.IO;
using System.Linq;
using CrowdPunch.Authoring;
using CrowdPunch.Components;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Editor
{
    public static class GoblinJogSampling
    {
        public const string ControllerPath = "Assets/CrowdPunch/Animation/EnemyMovement.controller";
        private const int FrameCount = 32;

        [MenuItem("Crowd Punch/Animation/Fix Elite And Ironclad Jog Pelvis")]
        public static void ApplyEliteAndDinoPelvis()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Sample jogs outside Play Mode.");
            var root = PrefabUtility.LoadPrefabContents("Assets/CrowdPunch/Prefabs/EliteEnemy.prefab");
            try { Configure(root, "EnemyElite"); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            // Existing sample references/stride settings remain valid. Only shared blob assets change.
            var scene = EditorSceneManager.OpenPreviewScene("Assets/CrowdPunch/Scenes/Campaign/Campaign_10/Campaign_10 Sub Scene.unity");
            try
            {
                var boss = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<DinoBossAuthoring>()).Single();
                Configure(boss.gameObject, "DinoBoss");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [MenuItem("Crowd Punch/Animation/Apply Goblin Jog Legs")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Sample Goblin jogs outside Play Mode.");
            foreach (string kind in new[] { "Baseline", "Ranged", "Elite", "Armored", "LinkedPair" })
            {
                string path = kind == "Elite" || kind == "Armored" ? $"Assets/CrowdPunch/Prefabs/{kind}Enemy.prefab"
                    : $"Assets/CrowdPunch/Prefabs/Enemy{kind}.prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Configure(root, "Enemy" + kind);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        public static void Configure(GameObject root, string samplePrefix)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) throw new InvalidOperationException("Missing directional jog controller.");
            var preview = EditorSceneManager.NewPreviewScene();
            var clone = UnityEngine.Object.Instantiate(root);
            SceneManager.MoveGameObjectToScene(clone, preview);
            try
            {
                var animator = clone.GetComponentInChildren<Animator>();
                if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
                    throw new InvalidOperationException("Goblin jogs require the supplied Humanoid avatar.");
                var dinoController = samplePrefix == "DinoBoss" ? animator.runtimeAnimatorController : null;
                var elite = samplePrefix == "EnemyElite" ? new EliteJogRetargeting(animator) : null;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Rebind();
                foreach (var source in root.GetComponentsInChildren<EnemyAnimationAuthoring>(true))
                {
                    if (source.Profile != EnemyAnimationProfile.Goblin && source.Profile != EnemyAnimationProfile.GoblinArmored) continue;
                    var renderer = source.GetComponent<SkinnedMeshRenderer>();
                    string hierarchy = AnimationUtility.CalculateTransformPath(source.transform, root.transform);
                    var sampled = clone.transform.Find(hierarchy).GetComponent<SkinnedMeshRenderer>();
                    Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                    Transform right = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                    int[] legs = Enumerable.Range(0, sampled.bones.Length)
                        .Where(i => sampled.bones[i].IsChildOf(left) || sampled.bones[i].IsChildOf(right)).ToArray();
                    if (legs.Length == 0) continue; // Hand/head equipment keeps the original animation only.
                    Transform hip = animator.GetBoneTransform(HumanBodyBones.Hips);
                    int hipIndex = Array.IndexOf(sampled.bones, hip);
                    if (hipIndex < 0) throw new InvalidOperationException("Goblin body must include its pelvis bone.");
                    string path = $"Assets/CrowdPunch/Animation/{samplePrefix}JogLegs.bytes";
                    Sample(path, source, renderer, sampled, animator, hip, hipIndex, legs,
                        samplePrefix == "EnemyElite" || samplePrefix == "DinoBoss", dinoController, elite);
                    source.JogSamples = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
                    EditorUtility.SetDirty(source);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(clone);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static void Sample(string path, EnemyAnimationAuthoring source, SkinnedMeshRenderer renderer,
            SkinnedMeshRenderer sampled, Animator animator, Transform hip, int hipIndex, int[] legs, bool samplePelvis,
            RuntimeAnimatorController dinoController, EliteJogRetargeting elite)
        {
            var matrices = new Matrix4x4[EnemyJogSamples.DirectionCount * FrameCount * legs.Length];
            var hips = samplePelvis ? new Matrix4x4[EnemyJogSamples.DirectionCount * FrameCount] : Array.Empty<Matrix4x4>();
            var durations = new float[EnemyJogSamples.DirectionCount];
            var bindposes = sampled.sharedMesh.bindposes;
            var vertices = sampled.sharedMesh.vertices;
            var weights = sampled.sharedMesh.boneWeights;
            var legMask = new bool[sampled.bones.Length];
            foreach (int leg in legs) legMask[leg] = true;
            var pose = new Matrix4x4[sampled.bones.Length];
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            using var wideRig = samplePelvis && elite == null ? new HumanPoseHandler(animator.avatar, animator.transform) : null;
            var widePose = new HumanPose();
            int leftSide = Array.IndexOf(HumanTrait.MuscleName, "Left Upper Leg In-Out");
            int rightSide = Array.IndexOf(HumanTrait.MuscleName, "Right Upper Leg In-Out");
            source.JogCycleDistances = new float[EnemyJogSamples.DirectionCount];
            float radius = 0;
            var jogController = animator.runtimeAnimatorController;
            for (int direction = 0; direction < EnemyJogSamples.DirectionCount; direction++)
            {
                float angle = direction * Mathf.PI / 4;
                bool giantRun = dinoController != null && direction == 0;
                var directionController = giantRun ? dinoController : jogController;
                if (animator.runtimeAnimatorController != directionController)
                    animator.runtimeAnimatorController = directionController;
                if (!giantRun)
                {
                    animator.SetFloat("MoveX", Mathf.Sin(angle));
                    animator.SetFloat("MoveZ", Mathf.Cos(angle));
                }
                Vector2 minimumFootTravel = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 maximumFootTravel = new Vector2(float.MinValue, float.MinValue);
                Vector3 travelDirection = animator.transform.TransformDirection(new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)));
                float contact = elite?.MeasureStride(animator, travelDirection, FrameCount) ?? 0f;
                for (int frame = 0; frame < FrameCount; frame++)
                {
                    float phase = frame / (float)FrameCount;
                    // The Giant's left boot peaks at frame 28; the adjacent diagonal jogs peak at 8 and 11.
                    if (giantRun) phase = Mathf.Repeat(phase + 18f / 32f, 1f);
                    animator.Play(giantRun ? "Base Layer.Motion1" : "Base Layer.Locomotion", 0, Mathf.Repeat(phase + contact, 1f));
                    animator.Update(0);
                    elite?.PlantFeet(phase, travelDirection);
                    if (wideRig != null)
                    {
                        // Human jog adduction puts this wide Giant's boots under the
                        // opposite thigh. Keep neutral/outward hip swing while retaining
                        // forward/back stride, knee motion and the rig's bone lengths.
                        wideRig.GetHumanPose(ref widePose);
                        widePose.muscles[leftSide] = Mathf.Max(0, widePose.muscles[leftSide]);
                        widePose.muscles[rightSide] = Mathf.Max(0, widePose.muscles[rightSide]);
                        wideRig.SetHumanPose(ref widePose);
                    }
                    // Each planted foot travels along the step for half a cycle.
                    // Measure every direction at the supplied rig's authored scale.
                    Vector2 travel = new Vector2(Vector3.Dot(leftFoot.position - hip.position, travelDirection),
                        Vector3.Dot(rightFoot.position - hip.position, travelDirection));
                    minimumFootTravel = Vector2.Min(minimumFootTravel, travel);
                    maximumFootTravel = Vector2.Max(maximumFootTravel, travel);
                    durations[direction] = animator.GetCurrentAnimatorStateInfo(0).length;
                    if (durations[direction] <= 0) throw new InvalidOperationException("Jog controller did not evaluate.");
                    Matrix4x4 inverseHip = hip.worldToLocalMatrix;
                    if (samplePelvis) hips[direction * FrameCount + frame] = animator.transform.worldToLocalMatrix * hip.localToWorldMatrix;
                    for (int bone = 0; bone < pose.Length; bone++)
                        pose[bone] = inverseHip * sampled.bones[bone].localToWorldMatrix * bindposes[bone];
                    for (int leg = 0; leg < legs.Length; leg++)
                        matrices[(direction * FrameCount + frame) * legs.Length + leg] = pose[legs[leg]];
                    for (int vertex = 0; vertex < vertices.Length; vertex++)
                    {
                        var w = weights[vertex];
                        if (!(legMask[w.boneIndex0] && w.weight0 > 0 || legMask[w.boneIndex1] && w.weight1 > 0
                            || legMask[w.boneIndex2] && w.weight2 > 0 || legMask[w.boneIndex3] && w.weight3 > 0)) continue;
                        var v = vertices[vertex];
                        Vector3 p = pose[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                            + pose[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                            + pose[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                            + pose[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
                        radius = Mathf.Max(radius, p.magnitude);
                    }
                }
                Vector2 stride = maximumFootTravel - minimumFootTravel;
                source.JogCycleDistances[direction] = Mathf.Max(.01f, stride.x + stride.y);
            }
            string hash = AssetDatabase.GetAssetDependencyHash(ControllerPath).ToString()
                + AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(renderer.sharedMesh))
                + AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(animator.avatar));
            if (dinoController != null)
                hash += AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(dinoController)).ToString();
            using (var writer = new BinaryWriter(File.Create(path)))
            {
                writer.Write(samplePelvis ? 0x43504A32 : 0x43504A31);
                writer.Write(hash);
                writer.Write(sampled.bones.Length);
                writer.Write(FrameCount);
                writer.Write(hipIndex);
                writer.Write(legs.Length);
                Matrix4x4 inverseBind = bindposes[hipIndex].inverse;
                for (int column = 0; column < 4; column++)
                    for (int row = 0; row < 4; row++) writer.Write(inverseBind[row, column]);
                foreach (int leg in legs) writer.Write(leg);
                foreach (float duration in durations) writer.Write(duration);
                foreach (var matrix in matrices)
                    for (int column = 0; column < 4; column++)
                        for (int row = 0; row < 3; row++) writer.Write(matrix[row, column]);
                foreach (var hipPose in hips)
                    for (int column = 0; column < 4; column++)
                        for (int row = 0; row < 3; row++) writer.Write(hipPose[row, column]);
                if (samplePelvis) foreach (float stride in source.JogCycleDistances) writer.Write(stride);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            ExpandBounds(source, renderer, bindposes[hipIndex].inverse, hipIndex, radius);
            Debug.Log($"{Path.GetFileNameWithoutExtension(path)}: sampled eight directional jogs, {legs.Length} leg bones; original upper body retained.");
        }

        private static void ExpandBounds(EnemyAnimationAuthoring source, SkinnedMeshRenderer renderer,
            Matrix4x4 hipBindInverse, int hipIndex, float radius)
        {
            using var reader = new BinaryReader(new MemoryStream(source.Samples.bytes));
            reader.ReadInt32(); reader.ReadString();
            int bones = reader.ReadInt32(), frames = reader.ReadInt32();
            for (int bone = 0; bone < bones; bone++) reader.ReadString();
            for (int motion = 0; motion < EnemyAnimationSamples.MotionCount; motion++) reader.ReadSingle();
            long start = reader.BaseStream.Position;
            Bounds bounds = renderer.localBounds;
            for (int frame = 0; frame < frames * EnemyAnimationSamples.MotionCount; frame++)
            {
                reader.BaseStream.Position = start + (frame * bones + hipIndex) * 48L;
                var skin = Matrix4x4.identity;
                for (int column = 0; column < 4; column++)
                    for (int row = 0; row < 3; row++) skin[row, column] = reader.ReadSingle();
                Vector3 position = (skin * hipBindInverse).GetColumn(3);
                bounds.Encapsulate(position + Vector3.one * radius);
                bounds.Encapsulate(position - Vector3.one * radius);
            }
            renderer.localBounds = bounds;
            EditorUtility.SetDirty(renderer);
        }
    }
}
