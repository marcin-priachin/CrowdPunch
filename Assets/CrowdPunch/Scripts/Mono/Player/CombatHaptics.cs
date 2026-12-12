using Lofelt.NiceVibrations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace CrowdPunch.Mono.Player
{
    internal enum CombatHapticCue
    {
        None, Dash, Blast, CrowdImpact, BossAttack, ObjectiveImpact, PillarLanding, Punch, BossDamage, Damage
    }

    internal sealed class CombatHaptics
    {
        private const double CueInterval = .16;
        private const double ImpactFollowUpWindow = .24;
        private const double PillarLandingWindow = .4;
        private CombatHapticCue pending, followUp, playing;
        private double nextCueTime, followUpUntil, pillarLandingUntil;
#if (!UNITY_ANDROID && !UNITY_IOS) || UNITY_EDITOR
        private Gamepad playingGamepad;
        private int playingGamepadIndex;
#endif

        internal void Request(CombatHapticCue cue)
        {
            if (!HapticController.hapticsEnabled) return;
            // A pillar can hit the boss and the floor in the same step. Keep the landing for a second pulse.
            if (cue == CombatHapticCue.PillarLanding)
                pillarLandingUntil = Time.unscaledTimeAsDouble + PillarLandingWindow;
            else if (cue is CombatHapticCue.CrowdImpact or CombatHapticCue.ObjectiveImpact or CombatHapticCue.BossDamage)
            {
                double now = Time.unscaledTimeAsDouble;
                if (cue < followUp && now < followUpUntil) return;
                followUp = cue;
                followUpUntil = now + ImpactFollowUpWindow;
            }
            else if (cue > pending) pending = cue;
        }

        internal void PlayPending()
        {
#if (!UNITY_ANDROID && !UNITY_IOS) || UNITY_EDITOR
            if (playingGamepad != null && !HasSameGamepadSlot()) StopPlayback();
#endif
            if (!HapticController.hapticsEnabled || !Application.isFocused)
            {
                Stop();
                return;
            }

            double now = Time.unscaledTimeAsDouble;
            if (now >= followUpUntil) followUp = CombatHapticCue.None;
            CombatHapticCue cue = pending > followUp ? pending : followUp;
            if (now < pillarLandingUntil && cue < CombatHapticCue.PillarLanding)
                cue = CombatHapticCue.PillarLanding;
            pending = CombatHapticCue.None;
            if (cue == CombatHapticCue.None || now < nextCueTime && cue <= playing) return;
            if (cue == followUp) followUp = CombatHapticCue.None;
            if (cue == CombatHapticCue.PillarLanding) pillarLandingUntil = 0;

#if (!UNITY_ANDROID && !UNITY_IOS) || UNITY_EDITOR
            var gamepad = Gamepad.current;
            if (gamepad == null) return;
            if (playingGamepad != gamepad)
            {
                int index = Gamepad.all.IndexOfReference(gamepad);
                if (index < 0 || !GamepadRumbler.IsConnected(index)) return;
                StopPlayback();
                GamepadRumbler.SetCurrentGamepad(index);
                playingGamepad = gamepad;
                playingGamepadIndex = index;
            }
#endif

            HapticPatterns.PlayPreset(cue switch
            {
                CombatHapticCue.Punch or CombatHapticCue.BossDamage or CombatHapticCue.Damage => HapticPatterns.PresetType.HeavyImpact,
                CombatHapticCue.ObjectiveImpact => HapticPatterns.PresetType.RigidImpact,
                CombatHapticCue.PillarLanding or CombatHapticCue.BossAttack => HapticPatterns.PresetType.MediumImpact,
                _ => HapticPatterns.PresetType.LightImpact
            });
            playing = cue;
            nextCueTime = now + CueInterval;
        }

        internal void Stop(bool keepObjectiveImpact = false)
        {
            pending = CombatHapticCue.None;
            if (!keepObjectiveImpact) pillarLandingUntil = 0;
            if (!keepObjectiveImpact || !CanFinishDuringClear(followUp)) followUp = CombatHapticCue.None;
            if (!keepObjectiveImpact || !CanFinishDuringClear(playing)) StopPlayback();
        }

        private static bool CanFinishDuringClear(CombatHapticCue cue) =>
            cue is CombatHapticCue.ObjectiveImpact or CombatHapticCue.PillarLanding or CombatHapticCue.BossDamage;

        private void StopPlayback()
        {
            if (playing == CombatHapticCue.None) return;
            HapticController.Stop();
#if (!UNITY_ANDROID && !UNITY_IOS) || UNITY_EDITOR
            // Nice Vibrations stops by slot index, which can move when another pad disconnects.
            if (playingGamepad is { added: true } && !HasSameGamepadSlot()) playingGamepad.ResetHaptics();
            playingGamepad = null;
#endif
            playing = CombatHapticCue.None;
            nextCueTime = 0;
        }

#if (!UNITY_ANDROID && !UNITY_IOS) || UNITY_EDITOR
        private bool HasSameGamepadSlot()
        {
            var gamepads = Gamepad.all;
            return playingGamepadIndex < gamepads.Count && gamepads[playingGamepadIndex] == playingGamepad;
        }
#endif
    }
}
