using System.Reflection;
using CrowdPunch.Mono.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class PlayerMovementBlendTests
    {
        [Test]
        public void Player002_OnlySolidStopsSuppressVoluntaryTravel()
        {
            Vector3 walk = Vector3.forward * 8f;
            Vector3 slide = Vector3.right * 5f;
            Assert.That(PlayerController.TravelWeight(walk, walk, Vector3.zero), Is.Zero);
            Assert.That(PlayerController.TravelWeight(walk, walk, walk * .15f), Is.EqualTo(.5f).Within(.001f));
            Assert.That(PlayerController.TravelWeight(walk, walk, walk), Is.EqualTo(1f));
            Assert.That(PlayerController.TravelWeight(walk + slide, walk + slide, slide), Is.EqualTo(1f));
            Assert.That(PlayerController.TravelWeight(walk, walk + slide, walk), Is.EqualTo(1f));
            Assert.That(PlayerController.TravelWeight(walk, walk + slide, slide), Is.Zero);
            Assert.That(PlayerController.TravelWeight(walk, Vector3.zero, Vector3.zero), Is.EqualTo(1f));
        }

        [Test]
        public void Player012ArcadeEntryStrideGivesTheSameFistAfterDifferentRevealDurations()
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/CrowdPunch/Prefabs/Models/PlayerModel.prefab"));
            try
            {
                foreach (var b in model.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
                var animator = model.GetComponent<Animator>();
                var movement = model.GetComponent<PlayerMovementAnimation>();
                typeof(PlayerMovementAnimation).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(movement, null);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Vector3 Sample(int revealFrames)
                {
                    animator.Rebind();
                    movement.ResetLocomotion();
                    animator.Update(0f);
                    for (int i = 0; i < revealFrames; i++)
                    {
                        Assert.IsTrue(movement.HoldEntryStride(true));
                        animator.Update(1f / 60f);
                    }
                    Assert.IsFalse(movement.HoldEntryStride(false));
                    animator.SetFloat("MoveZ", 1f);
                    for (int i = 0; i < 10; i++) animator.Update(1f / 60f);
                    float phase = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                    Assert.Greater(phase, 0f);
                    Assert.IsFalse(movement.HoldEntryStride(true));
                    animator.Update(0f);
                    Assert.AreEqual(phase, animator.GetCurrentAnimatorStateInfo(0).normalizedTime, .0001f);
                    return animator.GetBoneTransform(HumanBodyBones.RightHand).position;
                }
                var quick = Sample(2);
                var slow = Sample(37);
                Assert.Less(Vector3.Distance(quick, slow), .0001f);
            }
            finally { Object.DestroyImmediate(model); }
        }

        [TestCase(90f)]
        [TestCase(180f)]
        [TestCase(-90f)]
        public void Player002_ChangingWalkingDirectionKeepsIdleOutOfTheBlend(float angle)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/CrowdPunch/Prefabs/Models/PlayerModel.prefab"));
            try
            {
                foreach (var b in model.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
                var animator = model.GetComponent<Animator>();
                var movement = model.GetComponent<PlayerMovementAnimation>();
                typeof(PlayerMovementAnimation).GetMethod("Awake", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(movement, null);
                animator.Rebind();
                var blend = typeof(PlayerMovementAnimation).GetMethod("SetLocomotionBlend", BindingFlags.NonPublic | BindingFlags.Instance);
                for (int i = 0; i < 100; i++) blend.Invoke(movement, new object[] { Vector3.forward, .02f });
                var target = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                for (int i = 0; i < 60; i++)
                {
                    blend.Invoke(movement, new object[] { target, .02f });
                    animator.Play("Base Layer.Locomotion", 0, i / 60f);
                    animator.Update(0f);
                    var move = new Vector2(animator.GetFloat("MoveX"), animator.GetFloat("MoveZ"));
                    Assert.That(move.magnitude, Is.EqualTo(1f).Within(.001f), "Turning must preserve blend speed");
                    if (i == 0 && angle == 180f)
                        Assert.That(move.y, Is.LessThan(-.99f), "A reversal must skip unrelated side steps");
                    if (i == 0 && Mathf.Abs(angle) == 90f)
                        Assert.That(move.y, Is.InRange(.1f, .999f), "Ordinary turns retain angular smoothing");
                    foreach (var clip in animator.GetCurrentAnimatorClipInfo(0))
                        if (clip.clip.name == "Idle") Assert.That(clip.weight, Is.LessThan(.001f), "Idle must not pull the pelvis into a walking turn");
                }
                // Actual stopping still blends back to the planted idle stance.
                for (int i = 0; i < 100; i++) blend.Invoke(movement, new object[] { Vector3.zero, .02f });
                Assert.That(Mathf.Abs(animator.GetFloat("MoveX")) + Mathf.Abs(animator.GetFloat("MoveZ")), Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(model); }
        }
    }
}
