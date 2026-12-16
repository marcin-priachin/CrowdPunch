using System.Reflection;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using NUnit.Framework;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class PlayerInputTests
    {
        [Test]
        public void Player010_PausePrecedesBothActionsAndResumeConsumesTheSubmitFrame()
        {
            int Order(System.Type type) => type.GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0;
            Assert.That(Order(typeof(PauseMenu)), Is.LessThan(Order(typeof(PlayerController))));
            Assert.That(Order(typeof(PauseMenu)), Is.LessThan(Order(typeof(PlayerPunch))));

            var go = new GameObject("Pause input test");
            float scale = Time.timeScale;
            var time = go.AddComponent<FeedbackTimeController>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            try
            {
                typeof(FeedbackTimeController).GetMethod("Awake", flags).Invoke(time, null);
                Assert.That(FeedbackTimeController.BlocksGameplayInput, Is.False);
                FeedbackTimeController.SetPaused(true);
                Assert.That(FeedbackTimeController.BlocksGameplayInput, Is.True);
                FeedbackTimeController.SetPaused(false);
                Assert.That(FeedbackTimeController.IsSuspended, Is.False);
                Assert.That(FeedbackTimeController.BlocksGameplayInput, Is.True);
                typeof(FeedbackTimeController).GetField("resumedFrame", flags)
                    .SetValue(time, Time.frameCount - 1);
                Assert.That(FeedbackTimeController.BlocksGameplayInput, Is.False);
            }
            finally
            {
                typeof(FeedbackTimeController).GetMethod("OnDisable", flags).Invoke(time, null);
                Object.DestroyImmediate(go);
                Time.timeScale = scale;
            }
        }

        [Test]
        public void Player002_DashKeepsThePressDirectionAndAcceptsSimultaneousMovementInEitherOrder()
        {
            Vector3 Resolve(Vector2 press, Vector2 current) =>
                PlayerController.ResolveDashDirection(press, current, Vector3.back, Vector3.right);
            Assert.That(Resolve(Vector2.left, Vector2.zero), Is.EqualTo(Vector3.forward));
            Assert.That(Resolve(Vector2.left, Vector2.right), Is.EqualTo(Vector3.forward));
            Assert.That(Resolve(Vector2.zero, Vector2.right), Is.EqualTo(Vector3.back));
            Assert.That(Resolve(Vector2.zero, Vector2.zero), Is.EqualTo(Vector3.right));
            Assert.That(Resolve(Vector2.left * .0188f, Vector2.zero), Is.EqualTo(Vector3.forward));
            Assert.That(Vector3.Angle(Resolve(Vector2.one, Vector2.zero), Vector3.back + Vector3.right),
                Is.LessThan(.05f));
        }

        [TestCase(.016f, .016f, .001f, .016f)]
        [TestCase(.108f, .108f, .001f, 1f / 30f)]
        [TestCase(.108f, .108f, .042f, .042f)]
        [TestCase(.108f, .108f, .108f, .05f)]
        [TestCase(.054f, .108f, .108f, .025f)]
        [TestCase(0f, .108f, .108f, 0f)]
        public void Player002_FirstDashStepRespectsHitStopAndBoundsStalls(float scaled, float real, float age, float expected)
        {
            Assert.That(PlayerController.FirstDashStep(scaled, real, age), Is.EqualTo(expected).Within(.00001f));
        }

        [TestCase(true, false, false, false)] // Lone trigger keeps action hysteresis.
        [TestCase(false, false, true, false)] // Holding both never repeats.
        [TestCase(true, false, true, true)]   // A stronger press took ownership.
        [TestCase(false, true, true, true)]   // A short tap on a secondary button.
        [TestCase(true, true, true, true)]    // Multiple presses coalesce.
        public void Player010_AlternatePunchEdgesSurviveAHeldBindingWithoutRepeating(
            bool activeEdge, bool otherEdge, bool otherHeldOrReleased, bool expected)
        {
            var bindings = new PlayerPunch.PunchBindings();
            bindings.Observe(false, otherEdge, otherHeldOrReleased);
            bindings.Observe(true, activeEdge, true);
            bindings.Observe(false, false, false);
            Assert.That(bindings.AlternatePressed, Is.EqualTo(expected));
        }
    }
}
