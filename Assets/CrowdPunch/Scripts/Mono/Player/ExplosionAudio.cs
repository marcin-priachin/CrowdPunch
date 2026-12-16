using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    // One foreground blast per burst. Keep at most one previous tail, outside the attack pool.
    internal sealed class ExplosionAudio
    {
        private readonly AudioSource[] voices;
        private readonly float[] gains = new float[2];
        private readonly GameplaySfxPlayback playback;
        private readonly AudioClip[] clips;
        private int next;
        private double nextBurst;
        private float gain, pitch, previousGain;
        private Vector3 position;

        internal ExplosionAudio(AudioSource first, AudioSource second, GameplaySfxPlayback playback, AudioClip[] clips)
        {
            voices = new[] { first, second };
            this.playback = playback;
            this.clips = clips;
        }

        internal void Offer(Vector3 center, float radius, float attenuation)
        {
            float size = Mathf.InverseLerp(1.5f, 5f, radius);
            float strength = Mathf.Lerp(.52f, .68f, size) * attenuation;
            if (strength <= gain) return;
            position = center;
            gain = strength;
            pitch = Mathf.Lerp(1.04f, .88f, size);
        }

        internal void Flush(double now)
        {
            for (int i = 0; i < voices.Length; i++)
            {
                var voice = voices[i];
                if (!voice.isPlaying) continue;
                float fade = Mathf.InverseLerp(1.05f, .35f, voice.time);
                if (fade <= 0f) voice.Stop();
                else voice.volume = gains[i] * fade * PlayerPreferences.Gain(PlayerPreference.Effects);
            }

            if (gain > 0f && (now >= nextBurst || gain > previousGain * 1.4f))
            {
                var voice = voices[next];
                voice.Stop();
                voice.transform.position = position;
                voice.pitch = pitch;
                playback.Play(voice, clips, gain);
                gains[next] = previousGain = gain;
                next = 1 - next;
                nextBurst = now + .12;
            }
            gain = 0f;
        }

        internal void Clear()
        {
            foreach (var voice in voices) voice.Stop();
            nextBurst = 0;
            gain = previousGain = 0f;
        }
    }
}
