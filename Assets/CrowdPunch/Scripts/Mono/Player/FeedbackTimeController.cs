using CrowdPunch.Mono.Platform;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    // The pause menu and additive scene transition have separate gates. Neither captures
    // a transient hit-stop scale as its future resume value.
    [DefaultExecutionOrder(-300)]
    public sealed class FeedbackTimeController : MonoBehaviour
    {
        private static FeedbackTimeController instance;
        private double freezeUntil, slowUntil;
        private float slowScale = 1f, baseline = 1f;
        private double levelClearUntil;
        private float levelClearScale;
        private bool paused, transitioning, transitionPhysicsWarmup, menuPreview, levelClear;
        private int resumedFrame = -1;
        // A UI submit can also be bound to gameplay (for example Enter punches).
        internal static bool BlocksGameplayInput => IsSuspended
            || instance != null && instance.resumedFrame == Time.frameCount;
        public static bool IsMenuPreview => instance != null && instance.menuPreview;
        internal static bool IsPaused => instance != null && instance.paused;
        internal static bool IsTransitioning => instance != null && instance.transitioning;
        public static bool IsLevelClear => instance != null && instance.levelClear;
        public static bool IsLevelClearSlowMotion => IsLevelClear && Time.unscaledTimeAsDouble < instance.levelClearUntil;
        internal static float LevelClearStepScale => IsLevelClearSlowMotion ? instance.levelClearScale : 1f;
        public static bool IsSuspended => PlatformSession.BlocksInput || instance != null && (instance.paused || instance.transitioning || instance.menuPreview || instance.levelClear);
        internal static bool AllowsLaunchTrails => !PlatformSession.BlocksInput
            && (!IsSuspended || IsLevelClear && !instance.transitioning && !instance.menuPreview);

        private void Awake()
        {
            if (instance != null && instance != this) { enabled = false; return; }
            instance = this;
            baseline = Time.timeScale > 0f ? Time.timeScale : 1f;
        }
        private void OnEnable() { if (instance == null) instance = this; }
        private void Update()
        {
            if (levelClear && PlatformSession.OverlayActive) levelClearUntil += Time.unscaledDeltaTime;
            Apply();
        }
        public static void Freeze(float duration)
        {
            if (instance == null || IsSuspended || duration <= 0f) return;
            instance.freezeUntil = System.Math.Max(instance.freezeUntil, Time.unscaledTimeAsDouble + Mathf.Clamp(duration, 0f, .15f));
            instance.Apply();
        }
        public static void Slow(float scale, float duration)
        {
            if (instance == null || IsSuspended || duration <= 0f) return;
            if (Time.unscaledTimeAsDouble >= instance.slowUntil) instance.slowScale = 1f;
            instance.slowScale = Mathf.Min(instance.slowScale, Mathf.Clamp(scale, .01f, 1f));
            instance.slowUntil = System.Math.Max(instance.slowUntil, Time.unscaledTimeAsDouble + Mathf.Clamp(duration, 0f, .3f));
            instance.Apply();
        }
        public static void SetPaused(bool value)
        {
            if (instance == null) { Time.timeScale = value ? 0f : 1f; return; }
            if (instance.paused && !value) instance.resumedFrame = Time.frameCount;
            instance.paused = value;
            CancelEffects();
        }
        public static void SetTransition(bool value)
        {
            if (instance == null) { Time.timeScale = value ? 0f : 1f; return; }
            instance.transitioning = value;
            instance.transitionPhysicsWarmup = false;
            if (value) instance.levelClear = false;
            CancelEffects();
        }
        internal static void SetTransitionPhysicsWarmup(bool value)
        {
            if (instance == null) return;
            instance.transitionPhysicsWarmup = value;
            instance.Apply();
        }
        public static void BeginLevelClear(float scale, float seconds)
        {
            if (instance == null) return;
            instance.levelClear = true;
            instance.levelClearScale = scale;
            instance.levelClearUntil = Time.unscaledTimeAsDouble + seconds;
            CancelEffects();
        }
        public static void EndLevelClear()
        {
            if (!IsLevelClear) return;
            instance.levelClear = false;
            instance.Apply();
        }
        public static void SetMenuPreview(bool value)
        {
            if (instance == null) return;
            instance.menuPreview = value;
            CancelEffects();
        }
        public static void CancelEffects()
        {
            if (instance == null) return;
            instance.freezeUntil = instance.slowUntil = 0;
            instance.slowScale = 1f;
            instance.Apply();
        }
        internal static float ResolveScale(float baseline, bool blocked, double now,
            double freezeEnd, double slowEnd, float slowScale)
            => blocked || now < freezeEnd ? 0f : baseline * (now < slowEnd ? slowScale : 1f);
        private void Apply()
        {
            // Level entry still needs one physics step while the arena is covered.
            Time.timeScale = ResolvePlaybackScale(baseline, paused, transitioning, transitionPhysicsWarmup,
                PlatformSession.OverlayActive, levelClear, IsLevelClearSlowMotion, levelClearScale,
                Time.unscaledTimeAsDouble, freezeUntil, slowUntil, slowScale);
        }

        internal static float ResolvePlaybackScale(float baseline, bool paused, bool transitioning, bool warmup,
            bool overlayPaused, bool levelClear, bool clearSlowMotion, float clearScale,
            double now, double freezeEnd, double slowEnd, float slowScale)
        {
            if (overlayPaused && !(transitioning && warmup)) return 0f;
            if (levelClear && !transitioning) return clearSlowMotion ? baseline * clearScale : 0f;
            return ResolveScale(baseline, paused || (transitioning && !warmup), now, freezeEnd, slowEnd, slowScale);
        }
        private void OnDisable()
        {
            if (instance != this) return;
            Time.timeScale = baseline;
            instance = null;
        }
    }
}
