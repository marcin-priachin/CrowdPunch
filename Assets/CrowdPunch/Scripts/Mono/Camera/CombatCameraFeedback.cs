using CrowdPunch.Configuration;
using MoreMountains.Feedbacks;
using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    [DisallowMultipleComponent]
    public sealed class CombatCameraFeedback : MonoBehaviour
    {
        private UnityEngine.Camera view;
        private CombatFeedbackSettings settings;
        private readonly MMSpringFloat dashRecoil = new MMSpringFloat { Damping = .55f, Frequency = 5.5f };
        private Vector3 dashRecoilDirection;
        private Vector3 kick, kickVelocity, appliedOffset;
        private float trauma, fovOffset, baselineFov;
        private double pillarShakeUntil;
        public bool Dashing { get; set; }
        internal bool HasPillarLandingShake => Time.unscaledTimeAsDouble < pillarShakeUntil;
        public void Configure(CombatFeedbackSettings value)
        {
            settings = value;
            view = GetComponent<UnityEngine.Camera>();
            if (view != null) baselineFov = view.fieldOfView;
        }
        public void Impulse(Vector3 direction, float strength, float intensity)
        {
            if (settings == null || !PlayerPreferences.Enabled(PlayerPreference.CameraMotion)) return;
            kick = Vector3.ClampMagnitude(kick + direction.normalized * strength, settings.MaximumCameraOffset);
            trauma = Mathf.Clamp01(trauma + Mathf.Max(0f, intensity) * .55f);
        }

        public void DashTug(Vector3 direction)
        {
            if (settings == null || !PlayerPreferences.Enabled(PlayerPreference.CameraMotion)) return;
            dashRecoilDirection = direction.normalized;
            dashRecoil.MoveToInstant(settings.DashCameraTug);
            dashRecoil.MoveTo(0f);
        }

        internal void PillarLanding(Vector3 direction, float attenuation)
        {
            if (settings == null || settings.PillarLandingKick <= 0f || attenuation <= 0f
                || !PlayerPreferences.Enabled(PlayerPreference.CameraMotion)) return;
            Impulse(direction, settings.PillarLandingKick * attenuation, 1.65f * attenuation);
            pillarShakeUntil = Time.unscaledTimeAsDouble + settings.CameraRecovery * 3f;
        }
        // Called by CameraFollow around its normal update so feedback cannot enter its smoothing history.
        public void RemoveOffset()
        {
            transform.position -= appliedOffset;
            appliedOffset = Vector3.zero;
        }
        public void ApplyOffset()
        {
            if (settings == null) return;
            Advance(Time.unscaledDeltaTime);
        }
        internal void Advance(float dt)
        {
            if (settings == null) return;
            if (!PlayerPreferences.Enabled(PlayerPreference.CameraMotion))
            {
                ClearMotion();
                return;
            }
            float phase = Time.unscaledTime * 47f;
            Vector3 noise = new Vector3(Mathf.Sin(phase), Mathf.Sin(phase * 1.37f), 0f)
                * (settings.Shake * trauma * trauma);
            Vector3 dashOffset = dashRecoilDirection * dashRecoil.CurrentValue;
            Vector3 displacement = Vector3.ClampMagnitude(kick + dashOffset + transform.TransformDirection(noise),
                settings.MaximumCameraOffset) * settings.CameraMotionScale;
            Vector3 before = transform.position;
            transform.position = before + displacement;
            // Remove exactly the rounded displacement next frame so recoil cannot seed follow lag.
            appliedOffset = transform.position - before;
            // Analytic damped spring: one brief counter-kick, stable even after a long frame.
            float frequency = 1.8f / Mathf.Max(.01f, settings.CameraRecovery);
            float damping = 1.35f / Mathf.Max(.01f, settings.CameraRecovery);
            float decay = Mathf.Exp(-damping * dt);
            float sine = Mathf.Sin(frequency * dt), cosine = Mathf.Cos(frequency * dt);
            Vector3 quadrature = (kickVelocity + damping * kick) / frequency;
            Vector3 next = decay * (kick * cosine + quadrature * sine);
            kickVelocity = decay * (-kick * frequency * sine + quadrature * frequency * cosine) - damping * next;
            kick = next;
            if (kick.sqrMagnitude + kickVelocity.sqrMagnitude < .000001f)
                kick = kickVelocity = Vector3.zero;
            if (dashRecoil.CurrentValue != 0f || dashRecoil.Velocity != 0f)
            {
                dashRecoil.UpdateSpringValue(Mathf.Clamp(dt, 0f, .25f));
                if (Mathf.Abs(dashRecoil.CurrentValue) < .0001f && Mathf.Abs(dashRecoil.Velocity) < .001f)
                    dashRecoil.MoveToInstant(0f);
            }
            trauma = Mathf.MoveTowards(trauma, 0f, dt / Mathf.Max(.01f, settings.CameraRecovery * 2.5f));
            fovOffset = Mathf.Lerp(fovOffset, Dashing ? settings.DashFovDelta : 0f,
                1f - Mathf.Exp(-dt / Mathf.Max(.01f, settings.DashFovTransition)));
            if (view != null) view.fieldOfView = baselineFov + fovOffset;
        }
        public void ResetFeedback()
        {
            Dashing = false;
            pillarShakeUntil = 0;
            ClearMotion();
        }

        private void ClearMotion()
        {
            RemoveOffset();
            kick = kickVelocity = Vector3.zero;
            dashRecoil.MoveToInstant(0f);
            trauma = fovOffset = 0f;
            if (view != null) view.fieldOfView = baselineFov;
        }
        private void OnDisable() => ResetFeedback();
    }
}
