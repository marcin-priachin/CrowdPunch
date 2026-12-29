using System.Collections.Generic;
using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    internal sealed class GameplaySfxPlayback
    {
        internal const float PunchGain = .66f;
        internal const float TransferGain = .72f;

        private readonly GameplaySfxProfile profile;
        private readonly Dictionary<AudioClip[], (AudioClip last, bool repeated)> history = new();
        private AudioClip lastTransfer;

        internal GameplaySfxPlayback(GameplaySfxProfile profile) => this.profile = profile;

        internal void Reset()
        {
            history.Clear();
            lastTransfer = null;
        }

        internal AudioClip Pick(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips == profile.LaunchDeparture || clips == profile.CrowdCollision)
                return lastTransfer = GameplaySfx.SelectClip(clips, lastTransfer);
            if (clips.Length == 1) return clips[0];

            // Allow occasional pairs without forcing strict A/B alternation.
            history.TryGetValue(clips, out var recent);
            var clip = GameplaySfx.SelectClip(clips, recent.repeated ? recent.last : null);
            history[clips] = (clip, clip == recent.last);
            return clip;
        }

        internal bool Play(AudioSource source, AudioClip[] clips, float volume, float delay = 0f)
        {
            var clip = Pick(clips);
            if (clip == null) return false;
            float offset = clips == profile.PunchConfirmed ? profile.PunchConfirmedStartSeconds : 0f;
            if (profile.Adjustments != null)
            {
                foreach (var adjustment in profile.Adjustments)
                {
                    if (adjustment.Clip != clip) continue;
                    volume *= Mathf.Pow(10f, adjustment.TrimDb / 20f);
                    offset = Mathf.Max(offset, adjustment.SkipSeconds);
                    break;
                }
            }

            source.clip = clip;
            if (offset > 0f && offset < clip.length)
                source.timeSamples = Mathf.RoundToInt(offset * clip.frequency);
            source.volume = volume * PlayerPreferences.Gain(PlayerPreference.Effects);
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
            return true;
        }

        internal void Preview(AudioSource source, bool crowd)
        {
            if (crowd)
                Play(source, profile.CrowdCollision, TransferGain * PlayerPreferences.Gain(PlayerPreference.CrowdImpacts));
            else
                Play(source, profile.PunchConfirmed, PunchGain);
        }
    }
}
