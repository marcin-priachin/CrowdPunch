using CrowdPunch.Authoring;
using CrowdPunch.Components;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HandPose = CrowdPunch.Systems.Presentation.LinkedPairPresentationSystem.HandPose;

namespace CrowdPunch.Tests
{
    public sealed class LinkedPairGoblinPresentationTests
    {
        [Test]
        public void Link006PrefabRetainsAuthoredScalePaletteAndGroundSpawn()
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CrowdPunch/Prefabs/Enemies/Goblin Trooper Linked Variant.prefab");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CrowdPunch/Prefabs/EnemyLinkedPair.prefab");
            var animator = prefab.GetComponentInChildren<Animator>(true);
            foreach (var transform in source.GetComponentsInChildren<Transform>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(transform, source.transform);
                var target = string.IsNullOrEmpty(path) ? animator.transform : animator.transform.Find(path);
                Assert.NotNull(target, path);
                Assert.AreEqual(transform.localScale, target.localScale, path);
            }
            Assert.NotNull(prefab.GetComponent<LinkedPairAuthoring>().settings);
            Assert.NotNull(animator.GetBoneTransform(HumanBodyBones.LeftHand).Find("+ L Hand"));
            Assert.NotNull(animator.GetBoneTransform(HumanBodyBones.RightHand).Find("+ R Hand"));
            bool foundTetherRig = false;
            foreach (var part in prefab.GetComponentsInChildren<EnemyAnimationAuthoring>(true))
            {
                Assert.AreEqual(EnemyAnimationProfile.Goblin, part.Profile);
                Assert.AreEqual(7, part.SpawnMotion);
                Assert.NotNull(part.Samples);
                Assert.NotNull(part.JogSamples);
                var renderer = part.GetComponent<SkinnedMeshRenderer>();
                if (System.Array.IndexOf(renderer.bones, animator.GetBoneTransform(HumanBodyBones.LeftHand)) >= 0
                    && System.Array.IndexOf(renderer.bones, animator.GetBoneTransform(HumanBodyBones.RightHand)) >= 0)
                {
                    Assert.Contains(animator.GetBoneTransform(HumanBodyBones.Spine), renderer.bones);
                    foundTetherRig = true;
                }
                foreach (var material in renderer.sharedMaterials)
                {
                    Assert.AreEqual("CrowdPunch/Cel/Enemy", material.shader.name);
                    var texture = material.GetTexture("_ColorMap");
                    Assert.NotNull(texture);
                    CrowdPunch.Editor.EnemyAppearanceMaterials.Configure(material);
                    Assert.AreSame(texture, material.GetTexture("_ColorMap"));
                }
            }
            Assert.IsTrue(foundTetherRig);
            var settings = AssetDatabase.LoadAssetAtPath<CrowdPunch.Configuration.EnemySpawnSettings>(
                "Assets/CrowdPunch/Data/Settings/Enemies/LinkedPairEnemySpawnSettings.asset");
            Assert.IsTrue(new SerializedObject(settings).FindProperty("spawnFromGround").boolValue);
            var controller = (AnimatorController)animator.runtimeAnimatorController;
            var states = controller.layers[0].stateMachine.states;
            foreach (int slot in new[] { 1, 2 })
                StringAssert.Contains("Goblin Giant Modular Pack Cute Series/Animations/", AssetDatabase.GetAssetPath(states[slot].state.motion));
            StringAssert.EndsWith("Char@Spawn.FBX", AssetDatabase.GetAssetPath(states[7].state.motion));
        }

        [Test]
        public void Link006TetherStartsOnTheFacingHands()
        {
            Assert.AreEqual((false, true),
                LinkedPairPresentationSystem.ResolveHands(PoseAt(0, 0), PoseAt(-5, 0), null));
            Assert.AreEqual((true, false),
                LinkedPairPresentationSystem.ResolveHands(PoseAt(0, 0), PoseAt(5, 0), null));
        }

        [Test]
        public void Link006TetherKeepsBothHandsAsTheNearerSideChanges()
        {
            var a = PoseAt(0, 0);
            var hands = LinkedPairPresentationSystem.ResolveHands(a, PoseAt(-.2f, 4), null);
            Assert.AreEqual((false, true), hands);
            foreach (float x in new[] { .2f, -.2f, .2f, -.2f, .2f })
            {
                hands = LinkedPairPresentationSystem.ResolveHands(a, PoseAt(x, 4), hands);
                Assert.AreEqual((false, true), hands);
            }
        }

        [Test]
        public void Link006TetherSwitchesOnlyTheObstructedHolder()
        {
            var a = PoseAt(0, 0);
            var hands = LinkedPairPresentationSystem.ResolveHands(a, PoseAt(5, 0), (false, false));
            Assert.AreEqual((true, false), hands);
            Assert.AreEqual(hands, LinkedPairPresentationSystem.ResolveHands(a, PoseAt(-.2f, 4), hands));
        }

        [Test]
        public void Link006TetherCanSwitchBothAfterCrossing()
        {
            var a = PoseAt(0, 0);
            var hands = LinkedPairPresentationSystem.ResolveHands(a, PoseAt(-5, 0), null);
            Assert.AreEqual((true, false), LinkedPairPresentationSystem.ResolveHands(a, PoseAt(5, 0), hands));
        }

        [Test]
        public void Link006TetherKeepsItsHandWhenBothRoutesCrossTheTorso()
        {
            var a = new HandPose(new float3(-.8f, 0, -.1f), new float3(-.8f, 0, .1f), float3.zero);
            Assert.AreEqual((false, false),
                LinkedPairPresentationSystem.ResolveHands(a, PoseAt(5, 0), (false, false)));
        }

        [Test]
        public void Link006TetherWaitsForClearanceAtTheTorsoEdge()
        {
            var b = PoseAt(5, 0);
            var tight = new HandPose(new float3(-.8f, 0, 0), new float3(-.8f, 0, .55f), float3.zero);
            var clear = new HandPose(tight.Left, new float3(-.8f, 0, .7f), tight.Torso);
            var hands = LinkedPairPresentationSystem.ResolveHands(tight, b, (false, false));
            Assert.AreEqual((false, false), hands);
            hands = LinkedPairPresentationSystem.ResolveHands(clear, b, hands);
            Assert.AreEqual((true, false), hands);
            Assert.AreEqual(hands, LinkedPairPresentationSystem.ResolveHands(tight, b, hands));
        }

        [Test]
        public void Link006TetherCanPassAboveTheTorso()
        {
            var a = new HandPose(new float3(-.8f, 1, 0), new float3(.8f, 1, 0), float3.zero);
            Assert.AreEqual((false, false),
                LinkedPairPresentationSystem.ResolveHands(a, PoseAt(5, 0, 1), (false, false)));
        }

        private static HandPose PoseAt(float x, float z, float y = 0)
        {
            var center = new float3(x, y, z);
            var offset = new float3(.8f, 0, 0);
            return new HandPose(center - offset, center + offset, center);
        }
    }
}
