using System.Reflection;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class PlayerPunchCooldownTests
    {
        private GameObject root;
        private PlayerPunch punch;
        private PlayerEcsBridge bridge;
        private PlayerPunchSettings settings;
        private PlayerPunchAnimation animation;
        private Animator animator;
        private PlayerPunchCooldownFeedback feedback;
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [SetUp]
        public void Setup()
        {
            feedback = null;
            root = new GameObject("PLAYER-008/009 cooldown test");
            punch = root.AddComponent<PlayerPunch>();
            bridge = root.GetComponent<PlayerEcsBridge>();
            settings = ScriptableObject.CreateInstance<PlayerPunchSettings>();
            Set(settings, "cooldown", 1.25f);
            Set(settings, "missCooldown", .25f);
            Set(punch, "settings", settings);
            Set(punch, "ecsBridge", bridge);
            // EditMode does not run the MonoBehaviour lifecycle; bind the real bridge event explicitly.
            Call(punch, "OnEnable");
        }

        [TearDown]
        public void Cleanup()
        {
            if (animation != null) Call(animation, "OnDisable");
            Call(punch, "OnDisable");
            if (feedback != null)
            {
                feedback.Hide();
                foreach (var particles in feedback.GetComponentsInChildren<ParticleSystem>(true))
                    Object.DestroyImmediate(particles.gameObject);
            }
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(settings);
        }

        [TestCase(true, true)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void Player009_OnlyHiddenDottedForecastCanBeSkippedBeforeTheLastFrame(bool hit, bool dotted)
        {
            bridge.PublishPunchPreview(Vector3.zero, Vector3.forward, 2, 4, 1, 0, 0, 0, useDottedTrajectory: dotted);
            punch.RequestPunch();
            bridge.ReceivePunchResult(bridge.PunchSequence, hit, hit);
            bridge.ClearPunch();
            float ready = bridge.PunchReadyAt;
            Assert.That(ready, Is.EqualTo(Get<float>(punch, "nextPunchTime")));
            Assert.That(bridge.CanSkipDottedForecast(Time.time, .5f), Is.EqualTo(hit && dotted));
            Assert.IsTrue(bridge.IsPunchPreviewAvailable, "Aim selection stays live.");
            Assert.IsFalse(bridge.CanSkipDottedForecast(ready - .125f, .125f));
            Assert.IsFalse(bridge.CanSkipDottedForecast(ready, .125f));
            punch.ResetPunchState();
            Assert.IsFalse(bridge.CanSkipDottedForecast(Time.time, .125f));
            Assert.IsTrue(punch.CanPunch());
        }

        [Test]
        public void Player008_CampaignFistGrowsToASustainedReadyPose()
        {
            var campaign = AssetDatabase.LoadAssetAtPath<PlayerPunchSettings>(
                "Assets/CrowdPunch/Data/Settings/PlayerPunchSettings.asset");
            Assert.That(campaign.ReadyHandScale, Is.GreaterThan(campaign.CooldownHandScale));
            Assert.That(campaign.ReadyPopDuration, Is.Positive);
            Assert.That(campaign.ReadyPopScale.Evaluate(.25f), Is.GreaterThan(1f));
            Assert.That(campaign.ReadyPopScale.Evaluate(1), Is.EqualTo(1f).Within(.001f));
        }

        [TestCase(0f)]
        [TestCase(.5f)]
        [TestCase(1f)]
        public void Player004_DirectionOnlyPublishesPlayerFacingForPreviewAndPunch(float positionWeight)
        {
            Set(settings, "usePlayerDirectionOnly", true);
            Set(settings, "directionPositionWeight", positionWeight);
            Set(settings, "aimAssistRange", 22f);
            root.transform.rotation = Quaternion.Euler(0, 37, 0);
            var origin = new GameObject("Offset punch origin").transform;
            origin.SetParent(root.transform, false);
            origin.localPosition = new Vector3(1, 2, 0);
            origin.localRotation = Quaternion.Euler(25, 70, 0);
            Set(punch, "punchOrigin", origin);
            var preview = root.AddComponent<PunchTrajectoryPreview>(); preview.Initialize(settings);
            Set(punch, "trajectoryPreview", preview);
            Call(punch, "PublishPunchPreview");
            punch.RequestPunch();
            var facing = (Unity.Mathematics.float3)root.transform.forward;
            Assert.That(Unity.Mathematics.math.distance(bridge.PunchPreviewDirection, facing), Is.LessThan(.00001f));
            Assert.That(Unity.Mathematics.math.distance(bridge.PunchDirection, facing), Is.LessThan(.00001f));
            Assert.That(bridge.PunchPreviewPositionWeight, Is.Zero);
            Assert.That(bridge.PunchPushDirectionPositionWeight, Is.Zero);
            Assert.That(bridge.PunchPreviewAimAssistRange, Is.Zero);
            Set(settings, "usePlayerDirectionOnly", false);
            Assert.That(settings.DirectionPositionWeight, Is.EqualTo(positionWeight), "Toggling restores authored tuning.");
            Assert.That(settings.AimAssistRange, Is.EqualTo(22));
        }

        [Test]
        public void Player004_PreviewPublishesAuthoredStickyAndDeliberateSwitchSettings()
        {
            Set(settings, "aimAssistSwitchScoreMargin", .3f);
            Set(settings, "aimAssistIntentAngleDegrees", 5f);
            Set(settings, "aimAssistIntentMinimumTurnDegrees", 2f);
            Set(settings, "aimAssistIntentMemorySeconds", .15f);
            Set(settings, "aimAssistIntentSwitchDelay", .02f);
            var preview = root.AddComponent<PunchTrajectoryPreview>(); preview.Initialize(settings);
            Set(punch, "trajectoryPreview", preview);
            Call(punch, "PublishPunchPreview");
            Assert.That(bridge.PunchPreviewSwitchScoreMargin, Is.EqualTo(.3f));
            Assert.That(bridge.PunchPreviewIntentAngleDegrees, Is.EqualTo(5f));
            Assert.That(bridge.PunchPreviewIntentMinimumTurnDegrees, Is.EqualTo(2f));
            Assert.That(bridge.PunchPreviewIntentMemorySeconds, Is.EqualTo(.15f));
            Assert.That(bridge.PunchPreviewIntentSwitchDelay, Is.EqualTo(.02f));
        }

        [Test]
        public void Player008_ReadyPopFiresOnceSettlesAndDoesNotAccumulateBoneScale()
        {
            Transform hand = CreateHandFeedback();
            Vector3 authoredScale = hand.localScale;
            feedback.SetCooldownState(0f, true);
            feedback.SetCooldownState(1f, false);
            float peakTime = Time.time - settings.ReadyPopDuration * .2f;
            Set(feedback, "readyPopStartedAt", peakTime);
            feedback.SetCooldownState(1f, false);
            Assert.That(Get<float>(feedback, "readyPopStartedAt"), Is.EqualTo(peakTime), "Ready frames must not retrigger the pop");
            Call(feedback, "LateUpdate");
            Vector3 peakScale = hand.localScale;
            Assert.That(peakScale.x, Is.EqualTo(authoredScale.x * settings.ReadyHandScale * 1.35f).Within(.001f));
            Call(feedback, "LateUpdate");
            Assert.That(Vector3.Distance(hand.localScale, peakScale), Is.LessThan(.001f), "Repeated presentation must not compound scale");
            Set(feedback, "readyPopStartedAt", Time.time - settings.ReadyPopDuration - .01f);
            Call(feedback, "LateUpdate");
            Assert.That(Vector3.Distance(hand.localScale, authoredScale * settings.ReadyHandScale), Is.LessThan(.001f));
            feedback.Hide();
            Assert.That(hand.localScale, Is.EqualTo(authoredScale));
        }

        [Test]
        public void Player008_AcceptedPunchAndResetCancelReadyAccentImmediately()
        {
            CreateHandFeedback();
            feedback.SetCooldownState(0f, true);
            feedback.SetCooldownState(1f, false);
            punch.RequestPunch();
            Assert.That(Get<float>(feedback, "readyPopStartedAt"), Is.EqualTo(float.NegativeInfinity));
            feedback.SetCooldownState(0f, true);
            feedback.SetCooldownState(1f, false);
            punch.ResetPunchState();
            Assert.That(Get<float>(feedback, "readyPopStartedAt"), Is.EqualTo(float.NegativeInfinity));
            Assert.That(feedback.transform.Find("hand_r/Punch Ready Flash").GetComponent<ParticleSystem>().particleCount, Is.Zero);
        }

        [TestCase(true, true, 1.25f)]
        [TestCase(true, false, 1.25f)]
        [TestCase(false, false, .25f)]
        public void Player008_OnlyEnemyContactAddsHeatAndSmoke(bool hitForCooldown, bool hitEnemyBody, float duration)
        {
            var renderer = root.AddComponent<SkinnedMeshRenderer>();
            var authored = AssetDatabase.LoadAssetAtPath<PlayerPunchSettings>("Assets/CrowdPunch/Data/Settings/PlayerPunchSettings.asset");
            Set(settings, "enemyContactSmokeMaterial", authored.EnemyContactSmokeMaterial);
            CreateHandFeedback();
            var smoke = Get<ParticleSystem>(feedback, "contactSmoke");
            Assert.That(smoke, Is.Not.Null);

            punch.RequestPunch();
            uint sequence = bridge.PunchSequence;
            bridge.ReceivePunchResult(sequence + 1, true, true);
            Call(feedback, "LateUpdate");
            Assert.That(ReadHeat(), Is.Zero, "A stale hit cannot start the effect.");
            bridge.ReceivePunchResult(sequence, hitForCooldown, hitEnemyBody);
            Call(feedback, "LateUpdate");
            Assert.That(Get<float>(punch, "activeCooldownDuration"), Is.EqualTo(duration));
            float initialHeat = ReadHeat();
            Assert.That(initialHeat > 0f, Is.EqualTo(hitEnemyBody));
            Assert.That(smoke.particleCount > 0, Is.EqualTo(hitEnemyBody));
            float initialSmokeRate = smoke.emission.rateOverTime.constant;
            float initialSmokeAlpha = smoke.main.startColor.color.a;
            foreach (float timeLeft in new[] { .5f, .01f })
            {
                Set(punch, "nextPunchTime", Time.time + duration * timeLeft);
                Call(punch, "UpdateCooldownFeedback");
                Call(feedback, "LateUpdate");
                Assert.That(ReadHeat(), Is.EqualTo(initialHeat));
                Assert.That(smoke.isPlaying, Is.EqualTo(hitEnemyBody));
                Assert.That(smoke.emission.rateOverTime.constant, Is.EqualTo(initialSmokeRate));
                Assert.That(smoke.main.startColor.color.a, Is.EqualTo(initialSmokeAlpha));
            }
            Set(punch, "nextPunchTime", Time.time - .01f);
            Call(punch, "UpdateCooldownFeedback");
            Assert.That(ReadHeat(), Is.Zero);
            Assert.That(smoke.isStopped, Is.True);
            Assert.That(smoke.particleCount, Is.Zero);

            punch.RequestPunch();
            bridge.ReceivePunchResult(bridge.PunchSequence, true, true);
            Call(feedback, "LateUpdate");
            Assert.That(smoke.particleCount, Is.Positive);
            punch.ResetPunchState();
            Assert.That(ReadHeat(), Is.Zero);
            Assert.That(smoke.particleCount, Is.Zero);

            float ReadHeat()
            {
                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties);
                return properties.GetFloat("_PunchFistHeat");
            }
        }

        private Transform CreateHandFeedback()
        {
            Transform hand = new GameObject("hand_r").transform;
            hand.SetParent(root.transform, false);
            hand.localScale = new Vector3(.8f, 1.1f, .9f);
            feedback = root.AddComponent<PlayerPunchCooldownFeedback>();
            feedback.Initialize(settings);
            feedback.ShowReady();
            Set(punch, "cooldownFeedback", feedback);
            return hand;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Player008_DotsAndAccentsHiddenUntilReadyFrame(bool hit)
        {
            var preview = root.AddComponent<PunchTrajectoryPreview>();
            preview.Initialize(settings);
            Call(preview, "Awake");
            var draw = typeof(PunchTrajectoryPreview).GetMethod("DrawDottedTrajectories", PrivateInstance);
            var mesh = Get<Mesh>(preview, "dottedMesh");
            bridge.BeginTrajectoryPreview(-1);
            bridge.AddDottedTrajectory(Vector3.zero, Vector3.forward * 10, true);
            bridge.AddTrajectoryImpact(Vector3.forward * 10, Vector3.forward);
            void Draw() => draw.Invoke(preview, new object[] { bridge.TrajectoryPreviewSegments });
            try
            {
                Draw();
                int ready = mesh.vertexCount;
                Assert.That(ready, Is.Positive);
                float alpha = mesh.colors[0].a;
                punch.RequestPunch();
                Draw();
                Assert.That(mesh.vertexCount, Is.Zero, "Pending result");
                bridge.ReceivePunchResult(bridge.PunchSequence, hit, false);
                Draw();
                Assert.That(mesh.vertexCount, Is.Zero, "Cooldown");
                Set(punch, "nextPunchTime", Time.time);
                Draw();
                Assert.That(mesh.vertexCount, Is.EqualTo(ready));
                Assert.That(mesh.colors[0].a, Is.EqualTo(alpha));
            }
            finally
            {
                foreach (string field in new[] { "lineMaterial", "arrowMesh", "collisionArrowMesh", "dottedMesh" })
                {
                    Object.DestroyImmediate(Get<Object>(preview, field));
                    Set(preview, field, null);
                }
            }
        }

        [TestCase(true, 1.25f)]
        [TestCase(false, .25f)]
        public void Player009_OutcomeSelectsCooldownAndBlocksUntilExpiry(bool hit, float duration)
        {
            punch.RequestPunch();
            uint sequence = bridge.PunchSequence;
            punch.RequestPunch();
            Assert.That(bridge.PunchSequence, Is.EqualTo(sequence), "Still awaiting the first result");
            bridge.ReceivePunchResult(sequence, hit);
            Assert.That(punch.IsCoolingDown, Is.True);
            Assert.That(punch.CooldownProgress, Is.EqualTo(0f).Within(.001f));
            punch.RequestPunch();
            Assert.That(bridge.PunchSequence, Is.EqualTo(sequence), "Cooldown rejects another punch");
            Set(punch, "nextPunchTime", Time.time + duration * .5f);
            Assert.That(punch.CooldownProgress, Is.EqualTo(.5f).Within(.001f), "Feedback uses the selected duration");
            Set(punch, "nextPunchTime", Time.time - .01f);
            punch.RequestPunch();
            Assert.That(bridge.PunchSequence, Is.EqualTo(sequence + 1));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Player009_ZeroDurationAllowsRetryAfterAcknowledgement(bool hit)
        {
            Set(settings, hit ? "cooldown" : "missCooldown", 0f);
            punch.RequestPunch();
            uint sequence = bridge.PunchSequence;
            bridge.ReceivePunchResult(sequence, hit);
            Assert.That(punch.IsCoolingDown, Is.False);
            Assert.That(punch.CooldownProgress, Is.EqualTo(1f));
            punch.RequestPunch();
            Assert.That(bridge.PunchSequence, Is.EqualTo(sequence + 1));
        }

        [Test]
        public void Player009_DuplicateAndStaleResultsCannotRestartOrChangeCooldown()
        {
            int starts = 0;
            punch.CooldownStarted += () => starts++;
            punch.RequestPunch();
            uint old = bridge.PunchSequence;
            bridge.ReceivePunchResult(old + 100, true);
            Assert.That(punch.IsCoolingDown, Is.False);
            bridge.ReceivePunchResult(old, false);
            Set(punch, "nextPunchTime", Time.time + .125f);
            bridge.ReceivePunchResult(old, true);
            Assert.That(punch.CooldownProgress, Is.EqualTo(.5f).Within(.001f));
            Assert.That(starts, Is.EqualTo(1));
            punch.ResetPunchState();
            Assert.That(punch.IsCoolingDown, Is.False);
            Assert.That(punch.CooldownProgress, Is.EqualTo(1f));
            punch.RequestPunch();
            bridge.ReceivePunchResult(old, true);
            Assert.That(punch.IsCoolingDown, Is.False, "Old result cannot resolve the new pending request");
            bridge.ReceivePunchResult(bridge.PunchSequence, true);
            Assert.That(punch.IsCoolingDown, Is.True);
            Assert.That(starts, Is.EqualTo(2));
        }

        [Test]
        public void Player009_DisableCancelsPendingAcknowledgement()
        {
            punch.RequestPunch();
            uint sequence = bridge.PunchSequence;
            Call(punch, "OnDisable");
            bridge.ReceivePunchResult(sequence, false);
            Assert.That(punch.IsCoolingDown, Is.False);
        }

        [TestCase(true, 1.25f, true)]
        [TestCase(false, .25f, true)]
        [TestCase(true, 1.25f, false)]
        [TestCase(false, .25f, false)]
        public void Player008_PunchSkipsToContactThenCooldownPlaysEndAndOpening(bool hit, float duration, bool snapOnHit)
        {
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CrowdPunch/Prefabs/Models/PlayerModel.prefab"), root.transform);
            animation = model.GetComponent<PlayerPunchAnimation>();
            animator = model.GetComponent<Animator>();
            Set(animation, "playerPunch", punch);
            Set(animation, "readyFrame", 2f);
            Set(animation, "contactFrame", 8f);
            Set(animation, "snapToContactOnHit", snapOnHit);
            Call(animation, "Awake");
            Call(animation, "OnEnable");
            animator.Rebind();
            var clip = (AnimationClip)typeof(PlayerPunchAnimation).GetField("punchClip", PrivateInstance).GetValue(animation);
            float normalizedFrame = 1f / clip.frameRate / clip.length;
            float ready = 2f * normalizedFrame;
            float contact = 8f * normalizedFrame;
            float lastFrame = clip.length * clip.frameRate;
            float recoveryFrames = lastFrame - 8f + 2f;
            Assert.That(lastFrame, Is.GreaterThan(8f), "The configured contact frame is inside the current trimmed clip");
            punch.ResetPunchState();
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(ready).Within(.001f), "Wait at Ready Frame before input");
            punch.RequestPunch();
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(contact).Within(.001f),
                "Accepted input must skip to Contact Frame before any hit/miss acknowledgement");
            bridge.ReceivePunchResult(bridge.PunchSequence, hit);
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(contact).Within(.001f));
            animation.ConfirmContactPose();
            Set(punch, "nextPunchTime", Time.time + duration * .5f);
            Call(animation, "Update");
            float halfwayFrame = (8f + lastFrame + 2f) * .5f;
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(halfwayFrame * normalizedFrame).Within(.001f),
                "Halfway through recovery must still be playing forward after contact");
            punch.RequestPunch();
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(halfwayFrame * normalizedFrame).Within(.001f),
                "Cooldown-rejected input must not jump back to Contact Frame");
            Set(punch, "nextPunchTime", Time.time + duration * 2f / recoveryFrames);
            Call(animation, "Update");
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(1f).Within(.001f), "Reach the clip's final frame before wrapping");
            Set(punch, "nextPunchTime", Time.time + duration / recoveryFrames);
            Call(animation, "Update");
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(normalizedFrame).Within(.001f),
                "After wrapping, play the opening frames toward ready");
            Set(punch, "nextPunchTime", Time.time - .01f);
            Call(animation, "Update");
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(ready).Within(.001f));
            punch.ResetPunchState();
            Assert.That(animator.GetFloat("PunchTime"), Is.EqualTo(ready).Within(.001f));
        }

        private static void Set(object target, string field, object value)
            => target.GetType().GetField(field, PrivateInstance).SetValue(target, value);

        private static T Get<T>(object target, string field)
            => (T)target.GetType().GetField(field, PrivateInstance).GetValue(target);

        private static void Call(object target, string method)
            => target.GetType().GetMethod(method, PrivateInstance).Invoke(target, null);
    }
}
