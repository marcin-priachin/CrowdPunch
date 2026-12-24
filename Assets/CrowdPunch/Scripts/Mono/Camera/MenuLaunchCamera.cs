using CrowdPunch.Configuration;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.UI;
using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    // LOOP-007. The display rig contains only frozen skins, lighting and the impact backdrop.
    internal sealed class MenuLaunchCamera
    {
        private readonly UnityEngine.Camera view;
        private GameObject stage;
        private float fieldOfView, farClip, phase;

        internal MenuLaunchCamera(UnityEngine.Camera view) => this.view = view;

        internal void Frame()
        {
            if (stage == null)
            {
                fieldOfView = view.fieldOfView;
                farClip = view.farClipPlane;
                // Keep the persistent gameplay player and effects outside the menu frustum.
                stage = Object.Instantiate(Resources.Load<GameObject>("MenuLaunch"),
                    Vector3.up * 200f, Quaternion.identity);
                stage.SetActive(true);
                view.farClipPlane = 80f;
                phase = 0f;
            }

            if (PlayerPreferences.Enabled(PlayerPreference.CameraMotion) && !PlatformSession.OverlayActive)
                phase += Mathf.Min(Time.unscaledDeltaTime, .1f) * (2f * Mathf.PI / 36f);

            SetOrbit(view, stage.transform.position, phase);
        }

        internal static void SetOrbit(UnityEngine.Camera view, Vector3 contact, float phase)
        {
            // Combat feedback restores the gameplay lens every Update while input is suspended.
            view.fieldOfView = 28f;
            // Orbit through the side view so neither body ever eclipses the other.
            float swing = Mathf.Sin(phase);
            float edge = RingsideBackdrop.ArenaEdge(view.aspect, .55f, false);
            float height = Mathf.Max(7.7f, 8.25f / (view.aspect * (1f - edge)));
            float halfAngle = Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float distance = .5f * height / halfAngle;
            float pan = Mathf.Atan(edge * view.aspect * halfAngle) * Mathf.Rad2Deg;
            Quaternion orbit = Quaternion.Euler(2f + 5f * swing, -111f + 24f * swing, 0f);
            Vector3 focus = contact + new Vector3(0f, -.8f, -.65f);
            view.transform.SetPositionAndRotation(focus - orbit * Vector3.forward * distance,
                orbit * Quaternion.Euler(0f, -pan, 0f));
        }

        internal void Release()
        {
            if (stage == null) return;
            stage.SetActive(false);
            Object.Destroy(stage);
            stage = null;
            view.fieldOfView = fieldOfView;
            view.farClipPlane = farClip;
        }
    }
}
