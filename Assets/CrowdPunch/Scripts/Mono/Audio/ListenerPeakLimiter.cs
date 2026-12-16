using System;
using UnityEngine;

namespace CrowdPunch.Mono.Audio
{
    // Last line of defense for coincident transients across music, UI and direct SFX.
    [DisallowMultipleComponent, RequireComponent(typeof(AudioListener))]
    public sealed class ListenerPeakLimiter : MonoBehaviour
    {
        private PeakEnvelope limiter;

        private void Awake() => limiter = new PeakEnvelope(AudioSettings.outputSampleRate);

        private void OnAudioFilterRead(float[] data, int channels) => limiter?.Limit(data, channels);
    }

    internal sealed class PeakEnvelope
    {
        internal const float Ceiling = .84f;
        private readonly float[] envelope = new float[2048];
        private float gain = 1f;
        private readonly float attackStep, releaseStep;

        internal PeakEnvelope(int sampleRate)
        {
            int rate = sampleRate > 0 ? sampleRate : 48000;
            attackStep = 1f / (.004f * rate);
            releaseStep = 1f / (.1f * rate);
        }

        internal void Limit(float[] data, int channels)
        {
            // Look ahead only inside the buffer already supplied. No extra queued audio,
            // managed allocation or Unity object access on the mixer thread.
            int frames = data.Length / channels;
            for (int first = 0; first < frames; first += envelope.Length)
            {
                int count = Math.Min(frames - first, envelope.Length);
                float target = 1f;
                for (int i = count - 1; i >= 0; --i)
                {
                    int offset = (first + i) * channels;
                    float peak = 0f;
                    for (int c = 0; c < channels; ++c)
                        peak = Math.Max(peak, Math.Abs(data[offset + c]));
                    target = Math.Min(1f, target + attackStep);
                    if (peak > Ceiling) target = Math.Min(target, Ceiling / peak);
                    envelope[i] = target;
                }

                for (int i = 0; i < count; ++i)
                {
                    gain = Math.Min(envelope[i], gain + releaseStep);
                    if (gain >= 1f) continue;
                    int offset = (first + i) * channels;
                    for (int c = 0; c < channels; ++c)
                        data[offset + c] *= gain;
                }
            }
        }
    }
}
