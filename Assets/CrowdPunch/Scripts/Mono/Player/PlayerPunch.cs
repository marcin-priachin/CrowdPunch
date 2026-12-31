using System;
using CrowdPunch.Configuration;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace CrowdPunch.Mono.Player
{
    /// <summary>
    /// Traditional GameObject punch input and timing component.
    /// </summary>
    [RequireComponent(typeof(PlayerEcsBridge))]
    public sealed class PlayerPunch : MonoBehaviour
    {
        [SerializeField] private PlayerEcsBridge ecsBridge;
        [SerializeField] private Transform punchOrigin;
        [SerializeField] private PlayerPunchSettings settings;

        private PunchTrajectoryPreview trajectoryPreview;
        private PlayerPunchCooldownFeedback cooldownFeedback;
        private InputAction attackAction;
        private float nextPunchTime;
        private float activeCooldownDuration;
        private bool awaitingPunchResult;
        private bool enemyContactCooldown;
        private uint pendingPunchSequence;

        public float PunchRadius => settings == null ? 0f : settings.Radius;
        internal InputAction PunchAction => settings == null ? null : settings.FindAttackAction();
        internal bool CommittingDisplayedAim => trajectoryPreview != null && trajectoryPreview.DisplayedLastFrame
            && CanPunch() && PressedThisFrame(attackAction);
        public event Action PunchStarted;
        public event Action CooldownStarted;
        public event Action PunchStateReset;
        public bool IsCoolingDown => Time.time < nextPunchTime;
        public float CooldownProgress => activeCooldownDuration <= 0f
            ? 1f
            : 1f - Mathf.Clamp01((nextPunchTime - Time.time) / activeCooldownDuration);

        private void Reset()
        {
            ecsBridge = GetComponent<PlayerEcsBridge>();
        }

        private void Awake()
        {
            if (settings == null)
            {
                Debug.LogError($"{nameof(PlayerPunch)} requires {nameof(PlayerPunchSettings)}.", this);
                enabled = false;
                return;
            }

            if (ecsBridge == null)
            {
                ecsBridge = GetComponent<PlayerEcsBridge>();
            }

            attackAction = settings.FindAttackAction();

            trajectoryPreview = GetComponent<PunchTrajectoryPreview>();
            if (trajectoryPreview == null)
            {
                trajectoryPreview = gameObject.AddComponent<PunchTrajectoryPreview>();
            }
            trajectoryPreview.Initialize(settings);

            cooldownFeedback = GetComponent<PlayerPunchCooldownFeedback>();
            if (cooldownFeedback == null)
            {
                cooldownFeedback = gameObject.AddComponent<PlayerPunchCooldownFeedback>();
            }
            cooldownFeedback.Initialize(settings);
        }

        private void OnEnable()
        {
            if (ecsBridge != null)
            {
                ecsBridge.PunchReadyAt = nextPunchTime;
                ecsBridge.PunchResolved += OnPunchResolved;
            }
            attackAction?.Enable();
            cooldownFeedback?.ShowReady();
        }

        private void OnDisable()
        {
            if (ecsBridge != null)
                ecsBridge.PunchResolved -= OnPunchResolved;
            awaitingPunchResult = false;
            ecsBridge?.ClearPunch();
            attackAction?.Disable();
            cooldownFeedback?.Hide();
            ecsBridge?.ClearPunchPreview();
            PunchStateReset?.Invoke();
        }

        private void Update()
        {
            if (ecsBridge != null && ecsBridge.PlayerDefeated)
            {
                cooldownFeedback?.Hide();
                ecsBridge.ClearPunchPreview();
                return;
            }
            if (FeedbackTimeController.BlocksGameplayInput) { ecsBridge?.ClearPunchPreview(); return; }
            PublishPunchPreview();
            UpdateCooldownFeedback();

            if (PressedThisFrame(attackAction)) RequestPunch();
        }

        internal static bool PressedThisFrame(InputAction action)
        {
            if (action == null || !action.enabled) return false;
            bool pressed = action.WasPressedThisFrame();
            if (!action.IsPressed()) return pressed;
            // Read every binding even on the first press so Unity tracks short taps.
            var bindings = new PunchBindings();
            var active = action.activeControl;
            foreach (var control in action.controls)
                if (control is ButtonControl button)
                    bindings.Observe(control == active, button.wasPressedThisFrame,
                        button.isPressed || button.wasReleasedThisFrame);
            return pressed || bindings.AlternatePressed;
        }

        // Button actions merge all bindings into a single held state. A stronger
        // button can also take over from a partially held trigger.
        internal struct PunchBindings
        {
            private bool activePressed, otherPressed, otherHeldOrReleased;

            // Keep the action's normal release threshold for a lone analog trigger.
            public bool AlternatePressed => otherPressed || (activePressed && otherHeldOrReleased);

            public void Observe(bool active, bool pressed, bool heldOrReleased)
            {
                if (active) activePressed |= pressed;
                else
                {
                    otherPressed |= pressed;
                    otherHeldOrReleased |= heldOrReleased;
                }
            }
        }

        private void PublishPunchPreview()
        {
            ecsBridge.ConfigureCollisionPreview(settings.CollisionPreview);
            Transform originTransform = punchOrigin != null ? punchOrigin : transform;
            ecsBridge.PublishPunchPreview(
                originTransform.position,
                PunchDirection(originTransform),
                settings.Radius,
                settings.Range,
                trajectoryPreview.LineLength,
                settings.DirectionPositionWeight,
                settings.AimAssistRange,
                settings.AimAssistMaximumAngleDegrees,
                settings.CollisionArrowLength,
                settings.CollisionPredictionDistance,
                settings.Strength,
                settings.AimAssistReleaseAngleDegrees,
                settings.AimAssistSwitchDelay,
                settings.AimAssistDistanceWeight,
                settings.HitIndication == PunchHitIndication.DottedTrajectory,
                settings.TrajectoryMaximumSeconds,
                settings.TrajectorySteps,
                settings.Damage,
                settings.TrajectoryRenderToFirstContact,
                settings.AimAssistSwitchScoreMargin,
                settings.AimAssistIntentAngleDegrees,
                settings.AimAssistIntentMinimumTurnDegrees,
                settings.AimAssistIntentMemorySeconds,
                settings.AimAssistIntentSwitchDelay);
        }

        private void UpdateCooldownFeedback()
        {
            cooldownFeedback?.SetCooldownState(CooldownProgress, IsCoolingDown, enemyContactCooldown);
        }

        public void RequestPunch()
        {
            if (!CanPunch())
            {
                return;
            }

            PublishPunch();
        }

        public void ResetPunchState()
        {
            awaitingPunchResult = false;
            nextPunchTime = 0f;
            if (ecsBridge != null) ecsBridge.PunchReadyAt = 0f;
            activeCooldownDuration = 0f;
            enemyContactCooldown = false;
            cooldownFeedback?.ShowReady();
            ecsBridge?.ClearPunch();
            PunchStateReset?.Invoke();
        }

        internal bool CanPunch()
        {
            return isActiveAndEnabled && !FeedbackTimeController.BlocksGameplayInput && ecsBridge != null
                && !ecsBridge.PlayerDefeated && settings != null
                && !awaitingPunchResult && Time.time >= nextPunchTime;
        }

        private void PublishPunch()
        {
            Transform originTransform = punchOrigin != null ? punchOrigin : transform;
            Vector3 origin = originTransform.position;
            Vector3 direction = PunchDirection(originTransform);

            ecsBridge.PublishPunch(
                origin,
                direction,
                settings.Radius,
                settings.Range,
                settings.Strength,
                settings.EliteKnockbackMultiplier,
                settings.Damage,
                settings.DirectionPositionWeight);
            pendingPunchSequence = ecsBridge.PunchSequence;
            awaitingPunchResult = true;
            cooldownFeedback?.CancelReadyFeedback();
            PunchStarted?.Invoke();
        }

        private Vector3 PunchDirection(Transform originTransform)
        {
            return settings.UsePlayerDirectionOnly
                ? Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized
                : originTransform.forward;
        }

        private void OnPunchResolved(uint sequence, bool hitForCooldown, bool hitEnemyBody)
        {
            if (!awaitingPunchResult || sequence != pendingPunchSequence)
                return;

            awaitingPunchResult = false;
            // PLAYER-009: the acknowledged outcome selects one independently tuned cooldown.
            activeCooldownDuration = Mathf.Max(0f, hitForCooldown ? settings.Cooldown : settings.MissCooldown);
            enemyContactCooldown = hitForCooldown && hitEnemyBody;
            nextPunchTime = Time.time + activeCooldownDuration;
            ecsBridge.PunchReadyAt = nextPunchTime;
            UpdateCooldownFeedback();
            if (activeCooldownDuration > 0f)
                CooldownStarted?.Invoke();
        }
    }
}
