using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    // Delays reserve their voice immediately so a busy chain cannot queue a backlog of cries.
    internal sealed class GoblinVoicePool
    {
        private readonly GameplaySfxPlayback playback;
        private readonly GoblinTrooperSounds sounds;
        private readonly AudioSource[] voices;
        private readonly double[] busyUntil;
        private readonly int[] priorities;
        private readonly System.Random random = new();
        private int bumps;
        private double lastBlock = double.NegativeInfinity;
        private double nextFlight, nextLongFlight;

        internal GoblinVoicePool(GameplaySfxPlayback playback, GoblinTrooperSounds sounds, params AudioSource[] voices)
        {
            this.playback = playback;
            this.sounds = sounds;
            this.voices = voices;
            busyUntil = new double[voices.Length];
            priorities = new int[voices.Length];
        }

        internal void Clear()
        {
            foreach (var voice in voices) voice.Stop();
            System.Array.Clear(busyUntil, 0, busyUntil.Length);
            bumps = 0;
            lastBlock = double.NegativeInfinity;
            nextFlight = nextLongFlight = 0;
        }

        internal void React(GameplaySfxCue cue, double now, float gain, float pan)
        {
            if (gain <= 0f) return;
            var s = sounds;
            switch (cue)
            {
                case GameplaySfxCue.TrooperPunch: Say(s.Punch, .45f, .056f, 3); break;
                case GameplaySfxCue.TrooperBump:
                    if (++bumps % 5 == 2) Say(s.Bump, .32f, .04f, 1);
                    break;
                case GameplaySfxCue.TrooperBank: Say(s.Bank, .36f, .04f, 2); break;
                case GameplaySfxCue.TrooperLaunch:
                case GameplaySfxCue.TrooperLongLaunch:
                    bool big = cue == GameplaySfxCue.TrooperLongLaunch;
                    if (now < (big ? nextLongFlight : nextFlight)) break;
                    if (Say(big ? s.LongLaunch : s.CartoonLaunch, .36f, .36f, big ? 2 : 1))
                    {
                        nextFlight = now + (big ? 1.65 : .95);
                        nextLongFlight = now + (big ? 3.5 : .6);
                    }
                    break;
                case GameplaySfxCue.RangerWindup: Say(s.Windup, .18f, 0f, 1); break;
                case GameplaySfxCue.RangerCast: Say(s.Cast, .35f, 0f, 2); break;
                case GameplaySfxCue.RangerInterrupted: Say(s.Surprise, .32f, .02f, 1); break;
                case GameplaySfxCue.RangerHit: Say(s.Indignant, .44f, .056f, 3); break;
                case GameplaySfxCue.TrooperBlock:
                    bool repeat = now - lastBlock < 1.6;
                    Say(repeat && random.Next(3) == 0 ? s.Taunt : s.Block, .36f, .10f, 3);
                    lastBlock = now;
                    break;
                case GameplaySfxCue.HelmetLost: Say(s.HelmetLost, .40f, .12f, 3); break;
                case GameplaySfxCue.ShieldLost: Say(s.ShieldLost, .40f, .12f, 3); break;
                case GameplaySfxCue.UnarmoredHit: Say(s.Panic, .44f, .056f, 3); break;
                case GameplaySfxCue.PairHitA: Say(s.HitA, .45f, .056f, 3); break;
                case GameplaySfxCue.PairHitB: Say(s.HitB, .45f, .056f, 3); break;
                case GameplaySfxCue.PairSwingA: Say(s.SwingA, .33f, .52f, 2); break;
                case GameplaySfxCue.PairSwingB: Say(s.SwingB, .33f, .52f, 2); break;
                case GameplaySfxCue.PairReplyA: Say(s.ReplyA, .36f, .256f, 2); break;
                case GameplaySfxCue.PairReplyB: Say(s.ReplyB, .36f, .256f, 2); break;
                case GameplaySfxCue.PairSurvivor: Say(s.Survivor, .36f, .22f, 3); break;
            }

            bool Say(AudioClip[] takes, float level, float delay, int priority)
            {
                int slot = FindSlot(now, priority);
                if (slot < 0) return false;
                var source = voices[slot];
                source.panStereo = pan;
                source.pitch = .95f + .1f * (float)random.NextDouble();
                if (busyUntil[slot] > now) source.Stop();
                if (!playback.Play(source, takes, level * gain, delay)) return false;
                busyUntil[slot] = now + delay + source.clip.length / source.pitch;
                priorities[slot] = priority;
                return true;
            }
        }

        internal int FindSlot(double now, int priority)
        {
            int best = -1;
            for (int i = 0; i < voices.Length; i++)
            {
                if (busyUntil[i] <= now) return i;
                if (priorities[i] < priority && (best < 0 || priorities[i] < priorities[best])) best = i;
            }
            return best;
        }
    }
}
