using System;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrowdPunch.Mono.Player
{
    /// <summary>
    /// Traditional GameObject player movement controller.
    /// </summary>
    [RequireComponent(typeof(PlayerEcsBridge))]
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] private PlayerEcsBridge ecsBridge;
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private Transform movementCamera;
        [SerializeField] private PlayerMovementSettings settings;
        private InputAction moveAction;
        private InputAction dashAction;
        private CameraFollow cameraFollow;
        private PlayerPunch playerPunch;
        private int dashPressFrame = -1;
        private Vector2 dashPressMovement;
        private double dashPressTime;
        private Vector3 dashDirection;
        private float dashTimeRemaining;
        private bool dashActive;
        private float nextDashTime;
        private Vector3 knockbackVelocity;
        private Vector3 submittedLocomotion, submittedVelocity;
        private float travelWeight = 1f;
        private Vector3 initialPosition;
        private Quaternion initialRotation;
        private uint submittedMovementSequence;
        private uint appliedMovementSequence;

        public event Action DashStarted;
        public event Action DashEnded;

        public bool IsDashing => dashActive;
        public Vector3 DashDirection => dashDirection;
        public PlayerMovementSettings MovementSettings => settings;
        /// <summary>Voluntary locomotion attenuated at solid stops, for presentation only.</summary>
        public Vector3 LocomotionVelocity { get; private set; }

        private void Reset()
        {
            ecsBridge = GetComponent<PlayerEcsBridge>();
            playerHealth = GetComponent<PlayerHealth>();
            movementCamera = UnityEngine.Camera.main == null ? null : UnityEngine.Camera.main.transform;
        }

        private void Awake()
        {
            if (settings == null)
            {
                Debug.LogError($"{nameof(PlayerController)} requires {nameof(PlayerMovementSettings)}.", this);
                enabled = false;
                return;
            }

            if (ecsBridge == null)
            {
                ecsBridge = GetComponent<PlayerEcsBridge>();
            }

            if (playerHealth == null)
            {
                playerHealth = GetComponent<PlayerHealth>();
            }

            if (movementCamera == null && UnityEngine.Camera.main != null)
            {
                movementCamera = UnityEngine.Camera.main.transform;
            }

            moveAction = settings.FindMoveAction();
            dashAction = settings.FindDashAction();
            if (movementCamera != null) cameraFollow = movementCamera.GetComponent<CameraFollow>();

            initialPosition = transform.position;
            initialRotation = transform.rotation;
        }

        private void Start()
        {
            playerPunch = GetComponent<PlayerPunch>();
            ecsBridge.ObstacleDisplacementReceived += ApplyObstacleDisplacement;
            if (playerHealth == null)
            {
                playerHealth = GetComponent<PlayerHealth>();
            }

            if (playerHealth != null)
            {
                playerHealth.DamageAccepted += ApplyKnockback;
            }
        }

        private void OnEnable()
        {
            moveAction?.Enable();
            if (dashAction != null)
            {
                dashAction.performed += CaptureDashPress;
                dashAction.Enable();
            }
            if (ecsBridge != null) ecsBridge.CanApplyPunchApproach = true;
        }

        private void OnDisable()
        {
            moveAction?.Disable();
            if (dashAction != null)
            {
                dashAction.performed -= CaptureDashPress;
                dashAction.Disable();
            }
            dashPressFrame = -1;
            EndDash();
            if (ecsBridge != null) ecsBridge.CanApplyPunchApproach = false;
            travelWeight = 1f;
            LocomotionVelocity = Vector3.zero;
        }

        private void OnDestroy()
        {
            if (ecsBridge != null) ecsBridge.ObstacleDisplacementReceived -= ApplyObstacleDisplacement;
            if (playerHealth != null)
            {
                playerHealth.DamageAccepted -= ApplyKnockback;
            }
        }

        private Vector2 ReadMovement() => moveAction == null ? Vector2.zero
            : PlayerPreferences.ReadStick(moveAction, moveAction.ReadValue<Vector2>(), out _);

        private void CaptureDashPress(InputAction.CallbackContext context)
        {
            // PLAYER-002: a direction can be released later in the same input update.
            if (dashPressFrame == Time.frameCount) return;
            dashPressMovement = ReadMovement();
            dashPressTime = context.time;
            dashPressFrame = Time.frameCount;
        }

        internal static Vector3 ResolveDashDirection(Vector2 atPress, Vector2 current, Vector3 right, Vector3 forward)
        {
            // Mouse and keyboard may report in either order in the same update.
            // Both samples already have the player's dead zone applied.
            Vector2 input = atPress.sqrMagnitude > 0f ? atPress : current;
            Vector3 direction = right * input.x + forward * input.y;
            float length = direction.magnitude;
            return length > 0f ? direction / length : forward;
        }

        internal static float FirstDashStep(float scaledDelta, float unscaledDelta, double pressAge)
        {
            // Keep normal frames responsive. A stall before the press is not dash travel.
            const float regularFrame = 1f / 30f;
            if (unscaledDelta <= regularFrame) return scaledDelta;
            float elapsed = Mathf.Clamp((float)pressAge, regularFrame, .05f);
            return scaledDelta * Mathf.Min(1f, elapsed / unscaledDelta);
        }

        private void Update()
        {
            if (ecsBridge.PlayerDefeated) EndDash();
            if (ecsBridge.PlayerDefeated || FeedbackTimeController.BlocksGameplayInput) { LocomotionVelocity = Vector3.zero; return; }
            ApplyResolvedMovement(false);

            Vector2 moveInput = ReadMovement();

            Vector3 cameraForward = cameraFollow != null && cameraFollow.isActiveAndEnabled
                ? cameraFollow.GameplayForward(playerPunch != null && playerPunch.CommittingDisplayedAim)
                : movementCamera == null ? Vector3.forward : movementCamera.forward;
            cameraForward.y = 0f;
            cameraForward.Normalize();

            Vector3 cameraRight = Vector3.Cross(Vector3.up, cameraForward);

            Vector3 movement = Vector3.ClampMagnitude(
                cameraRight * moveInput.x + cameraForward * moveInput.y,
                1f);

            float dashDelta = Time.deltaTime;
            if (dashPressFrame == Time.frameCount && !IsDashing && Time.time >= nextDashTime)
            {
                dashDirection = ResolveDashDirection(dashPressMovement, moveInput, cameraRight, cameraForward);
                dashDelta = FirstDashStep(dashDelta, Time.unscaledDeltaTime,
                    Time.realtimeSinceStartupAsDouble - dashPressTime);
                dashTimeRemaining = settings.DashDuration;
                dashActive = true;
                nextDashTime = Time.time + dashTimeRemaining + settings.DashCooldown;
                DashStarted?.Invoke();
            }

            Vector3 facingDirection = cameraForward;
            Vector3 playerDisplacement = Time.deltaTime * settings.MoveSpeed * movement;
            if (IsDashing && dashTimeRemaining <= 0f)
            {
                EndDash();
            }
            else if (IsDashing)
            {
                float safeDashDuration = Mathf.Max(0.001f, settings.DashDuration);
                float dashStep = Mathf.Min(dashDelta, dashTimeRemaining);
                float dashSpeed = settings.DashDistance / safeDashDuration;
                playerDisplacement = dashStep * dashSpeed * dashDirection;
                dashTimeRemaining -= dashStep;

                if (dashTimeRemaining <= 0f)
                {
                    EndDash();
                }
            }

            Vector3 movementStart = transform.position;
            Vector3 command = Time.deltaTime > 0f ? playerDisplacement / Time.deltaTime : Vector3.zero;
            // Animation samples before the current sweep. Reuse its last result only while pushing the same way.
            if (travelWeight < 1f && Vector3.Dot(command.normalized, submittedLocomotion.normalized) < .995f)
                travelWeight = 1f;
            submittedLocomotion = command;
            submittedVelocity = command + knockbackVelocity;
            LocomotionVelocity = command * travelWeight;
            transform.position += playerDisplacement + Time.deltaTime * knockbackVelocity;
            submittedMovementSequence = ecsBridge.PublishMovement(
                movementStart,
                transform.position,
                settings.PlayerRadius,
                Time.deltaTime);
            knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, settings.KnockbackDamping * Time.deltaTime);

            if (facingDirection.sqrMagnitude > 0.001f)
            {
                transform.forward = facingDirection;
            }

            ecsBridge.PublishPlayerSnapshot(transform.position, transform.forward, settings.PlayerRadius);
        }

        private void LateUpdate()
        {
            ApplyResolvedMovement(true);
        }

        private void ApplyResolvedMovement(bool requireLatestSubmission)
        {
            if (ecsBridge.PlayerDefeated || FeedbackTimeController.IsTransitioning) return;
            uint resolvedSequence = ecsBridge.ResolvedMovementSequence;
            if (resolvedSequence == appliedMovementSequence
                || (requireLatestSubmission && resolvedSequence != submittedMovementSequence))
            {
                return;
            }

            float3 resolved = ecsBridge.ResolvedMovementPosition;
            travelWeight = TravelWeight(submittedLocomotion, submittedVelocity, ecsBridge.Velocity);
            LocomotionVelocity = submittedLocomotion * travelWeight;
            transform.position = new Vector3(resolved.x, resolved.y, resolved.z);
            appliedMovementSequence = resolvedSequence;
            ecsBridge.PublishPlayerSnapshot(transform.position, transform.forward, settings.PlayerRadius);
        }

        internal static float TravelWeight(Vector3 command, Vector3 submitted, Vector3 resolved)
        {
            // Only the blocked part of voluntary travel matters. Ignore external movement and keep slides.
            Vector3 lost = submitted - resolved;
            if (lost.sqrMagnitude < .0001f || command.sqrMagnitude < .0001f) return 1f;
            Vector3 normal = lost.normalized;
            float blocked = Mathf.Max(0f, Mathf.Min(Vector3.Dot(command, normal), Vector3.Dot(submitted, normal))
                - Mathf.Max(0f, Vector3.Dot(resolved, normal)));
            float fraction = (command - normal * blocked).magnitude / command.magnitude;
            return Mathf.InverseLerp(.05f, .25f, fraction);
        }

        private void ApplyObstacleDisplacement(Vector3 position)
        {
            if (ecsBridge.PlayerDefeated || FeedbackTimeController.IsTransitioning) return;
            transform.position = position;
            appliedMovementSequence = ecsBridge.ResolvedMovementSequence;
            ecsBridge.PublishPlayerSnapshot(position, transform.forward, settings.PlayerRadius);
        }

        private void ApplyKnockback(Vector3 impulse)
        {
            if (ecsBridge.PlayerDefeated || FeedbackTimeController.IsTransitioning) return;
            knockbackVelocity += new Vector3(impulse.x, 0f, impulse.z);
        }

        private void EndDash()
        {
            if (!IsDashing)
            {
                return;
            }

            dashDirection = Vector3.zero;
            dashTimeRemaining = 0f;
            dashActive = false;
            DashEnded?.Invoke();
        }

        public void ResetPlayerState()
        {
            EndDash();
            LocomotionVelocity = Vector3.zero;
            dashDirection = Vector3.zero;
            nextDashTime = 0f;
            dashPressFrame = -1;
            knockbackVelocity = Vector3.zero;
            travelWeight = 1f;
            transform.SetPositionAndRotation(initialPosition, initialRotation);
            ecsBridge.PublishPlayerSnapshot(transform.position, transform.forward, settings.PlayerRadius);
            ecsBridge.ClearMovement();
            submittedMovementSequence = ecsBridge.MovementSequence;
            appliedMovementSequence = submittedMovementSequence;
        }

        /// <summary>Sets the authored spawn used by subsequent resets and places the player there immediately.</summary>
        public void SetLevelEntryPoint(Vector3 position, Quaternion rotation)
        {
            initialPosition = position;
            initialRotation = rotation;
            ResetPlayerState();
        }
    }
}
