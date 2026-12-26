using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CrowdPunch.Mono.Camera
{
    /// <summary>
    /// Traditional camera follower for the GameObject player.
    /// </summary>
    [RequireComponent(typeof(CameraSceneryCutaway))]
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private PlayerMovementSettings movementSettings;
        [SerializeField] private Vector3 offset = new Vector3(0f, 12f, -10f);
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1f, 0f);
        [SerializeField] private float horizontalLookSensitivity = 0.15f;
        [Header("Follow Smoothing")]
        [SerializeField, Min(.01f), Tooltip("Forward and vertical follow sharpness. Sideways travel follows immediately to keep aim stable.")]
        private float followSharpness = 12f;
        [SerializeField, Min(.01f), Tooltip("How quickly the camera catches up after a punch repositions the player. Higher values catch up faster.")]
        private float punchRepositionSharpness = 12f;

        private CombatCameraFeedback feedback;
        private CameraSceneryCutaway sceneryCutaway;
        private InputAction lookAction, gyroLookAction;
        private PlayerEcsBridge aimBridge;
        private LevelClearCamera clearCamera;
        private MenuLaunchCamera menuCamera;
        private HarvestPrint printLook;
        private bool wasFramingClear;
        private float orbitAngle;
        private int lookFrame = -1;
        private float frameTurn, deferredTurn;
        private Vector3 punchFocusLag;
        private uint observedRestart;
        public float EncounterLookHeight { get; set; }
        public float EncounterDistanceScale { get; set; } = 1f;

        private void Awake()
        {
            sceneryCutaway = GetComponent<CameraSceneryCutaway>();
            var sequence = FindFirstObjectByType<GauntletSequence>();
            var view = GetComponent<UnityEngine.Camera>();
            clearCamera = new LevelClearCamera(view, sequence);
            menuCamera = new MenuLaunchCamera(view);
            printLook = new HarvestPrint(view, sequence);
            orbitAngle = Mathf.Atan2(offset.x, -offset.z) * Mathf.Rad2Deg;

            if (movementSettings == null && target != null
                && target.TryGetComponent(out PlayerController controller))
            {
                movementSettings = controller.MovementSettings;
            }

            lookAction = movementSettings == null ? null : movementSettings.FindLookAction();
            gyroLookAction = lookAction?.actionMap?.FindAction("GyroLook");

            if (lookAction == null)
            {
                Debug.LogError($"{nameof(CameraFollow)} requires a movement settings asset with a valid look action.", this);
            }
        }

        private void OnEnable()
        {
            printLook.Enable();
            lookAction?.Enable();
            gyroLookAction?.Enable();
            observedRestart = GameRestartRegistry.Sequence;
            if (target != null && target.TryGetComponent(out aimBridge))
                aimBridge.PunchApproachApplied += OnPunchApproach;
        }

        private void OnDisable()
        {
            menuCamera.Release();
            printLook.Disable();
            lookAction?.Disable();
            gyroLookAction?.Disable();
            if (aimBridge != null)
                aimBridge.PunchApproachApplied -= OnPunchApproach;
            aimBridge = null;
            ResetTurn();
            punchFocusLag = Vector3.zero;
        }

        private void OnPunchApproach(Vector3 displacement)
        {
            punchFocusLag -= displacement;
        }

        internal void SnapToLevelEntry(Vector3 forward)
        {
            if (target == null) return;

            if (feedback == null) feedback = GetComponent<CombatCameraFeedback>();
            feedback?.ResetFeedback();
            orbitAngle = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            ResetTurn();
            punchFocusLag = Vector3.zero;
            wasFramingClear = false;
            Vector3 lookTarget = FollowTarget;
            transform.position = lookTarget + OrbitOffset * EncounterDistanceScale;
            transform.LookAt(lookTarget);
            sceneryCutaway?.SetFocus(lookTarget);
        }

        private Vector3 OrbitOffset => Quaternion.Euler(0f, orbitAngle, 0f)
            * new Vector3(0f, offset.y, -new Vector2(offset.x, offset.z).magnitude);
        private Vector3 FollowTarget => target.position + targetOffset + Vector3.up * EncounterLookHeight;

        // PLAYER-004: keep rate input responsive through hit-stop, limiting any single hitch.
        internal static float RateBasedTurn(float input, float degreesPerSecond, float elapsed) =>
            input * degreesPerSecond * Mathf.Min(elapsed, .05f);

        internal static Vector3 FollowPosition(Vector3 previousFocus, Vector3 focus, Vector3 orbit, float interpolation)
        {
            // Lateral lag would make LookAt steer the player's facing during a strafe or dash.
            Vector3 lateral = Vector3.Cross(orbit, Vector3.up);
            Vector3 lag = Vector3.ProjectOnPlane(previousFocus - focus, lateral);
            return focus + orbit + lag * (1f - interpolation);
        }

        private void ResetTurn()
        {
            lookFrame = -1;
            frameTurn = deferredTurn = 0f;
        }

        // PLAYER-004: gameplay and the rendered camera use one yaw sample.
        internal Vector3 GameplayForward(bool committingDisplayedAim)
        {
            SampleTurn(committingDisplayedAim);
            return Quaternion.Euler(0f, orbitAngle + frameTurn, 0f) * Vector3.forward;
        }

        private void SampleTurn(bool committingDisplayedAim)
        {
            if (lookFrame == Time.frameCount) return;
            lookFrame = Time.frameCount;
            if (FeedbackTimeController.BlocksGameplayInput || aimBridge != null && aimBridge.PlayerDefeated)
            {
                frameTurn = deferredTurn = 0f;
                return;
            }
            InputDevice device = null;
            float horizontalLook = lookAction == null ? 0f
                : PlayerPreferences.ReadStick(lookAction, lookAction.ReadValue<Vector2>(), out device).x;
            bool usesJoystick = device is Gamepad or Joystick;
            bool rateBased = usesJoystick || device is Keyboard;
            float inputRotation = rateBased
                ? RateBasedTurn(horizontalLook, movementSettings.JoystickRotationSpeed, Time.unscaledDeltaTime)
                : horizontalLook * horizontalLookSensitivity;
            inputRotation *= PlayerPreferences.Gain(usesJoystick ? PlayerPreference.ControllerSensitivity : PlayerPreference.MouseSensitivity);
            if (PlayerPreferences.Enabled(usesJoystick ? PlayerPreference.ReverseController : PlayerPreference.ReverseMouse))
                inputRotation = -inputRotation;
            // PLAYER-010: the gyro is a horizontal displacement, independent of the
            // winning Look control, stick dead zone, turn speed and frame duration.
            float gyroDelta = gyroLookAction?.ReadValue<float>() ?? 0f;
            if (gyroDelta != 0f)
            {
                float gyroTurn = gyroDelta * horizontalLookSensitivity * PlayerPreferences.Gain(PlayerPreference.GyroSensitivity);
                inputRotation += PlayerPreferences.Enabled(PlayerPreference.ReverseController) ? -gyroTurn : gyroTurn;
            }

            // Hold the displayed lane for the contact frame only. Preserve the
            // simultaneous look delta for the next sample instead of losing it.
            frameTurn = deferredTurn + (committingDisplayedAim ? 0f : inputRotation);
            deferredTurn = committingDisplayedAim ? inputRotation : 0f;
            aimBridge?.PublishAimRotation(frameTurn);
        }

        private void LateUpdate()
        {
            if (FeedbackTimeController.IsMenuPreview)
            {
                menuCamera.Frame();
                return;
            }
            menuCamera.Release();
            if (target == null || FeedbackTimeController.IsTransitioning)
            {
                ResetTurn();
                return;
            }
            if (feedback == null) feedback = GetComponent<CombatCameraFeedback>();
            feedback?.RemoveOffset();
            if (aimBridge == null && target.TryGetComponent(out aimBridge))
                aimBridge.PunchApproachApplied += OnPunchApproach;
            SampleTurn(false);
            Vector3 previousOrbit = OrbitOffset * EncounterDistanceScale;
            orbitAngle += frameTurn;

            if (observedRestart != GameRestartRegistry.Sequence)
            {
                observedRestart = GameRestartRegistry.Sequence;
                punchFocusLag = Vector3.zero;
            }

            Vector3 orbitOffset = OrbitOffset;
            if (clearCamera.TryFrame(orbitOffset, target.position, targetOffset, out var subject))
            {
                wasFramingClear = true;
                punchFocusLag = Vector3.zero;
                sceneryCutaway?.SetFocus(subject);
                if (feedback != null && feedback.HasPillarLandingShake) feedback.ApplyOffset();
                return;
            }
            Vector3 lookTarget = FollowTarget;
            float followInterpolation = wasFramingClear ? 1f : 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            float punchInterpolation = wasFramingClear ? 1f : 1f - Mathf.Exp(-punchRepositionSharpness * Time.deltaTime);
            wasFramingClear = false;

            // Follow ordinary motion without the pending punch displacement, then apply
            // this frame's punch catch-up equally to the camera position and look target.
            Vector3 previousPunchLag = punchFocusLag;
            punchFocusLag = Vector3.Lerp(previousPunchLag, Vector3.zero, punchInterpolation);
            // PLAYER-004: smooth translation separately so releasing look leaves no queued orbit.
            Vector3 previousFocus = transform.position - previousOrbit - previousPunchLag;
            transform.position = FollowPosition(previousFocus, lookTarget, orbitOffset * EncounterDistanceScale,
                followInterpolation) + punchFocusLag;
            lookTarget += punchFocusLag;
            transform.LookAt(lookTarget);
            feedback?.ApplyOffset();
            sceneryCutaway?.SetFocus(lookTarget);
        }
    }
}
