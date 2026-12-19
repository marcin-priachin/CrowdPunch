using Unity.Mathematics;

namespace CrowdPunch.Systems.Presentation
{
    // Remap only the sampled clip time. Playback, movement and attack clocks stay linear.
    internal static class BossPoseTiming
    {
        public static float Brace(float t) => math.smoothstep(0f, .78f, t);

        // Hit the recoil pose quickly, leaving the rest of the clip for settling.
        public static float Recoil(float t) => t + .8f * t * (1f - t) * (1f - t);

        // CHICKEN-007: gather, hang briefly, then whip through the keyed release frame.
        public static float Cast(float phase, float release)
        {
            if (phase >= release)
            {
                if (release >= 1f) return 1f;
                return release + (1f - release) * Recoil((phase - release) / (1f - release));
            }
            float t = phase / release;
            float gather = math.smoothstep(0f, .53f, t);
            float snap = math.saturate((t - .66f) / .34f);
            return release * (.56f * gather + .44f * snap * snap);
        }
    }
}
