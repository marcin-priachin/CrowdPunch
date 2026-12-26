using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.Switch;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.InputSystem.XInput;

namespace CrowdPunch.Mono.Platform
{
    // PLAYER-010, LOOP-007. A native Steam handle without an emulated slot can
    // still have a direct Windows device. Silence that duplicate before Unity
    // processes the frame, including UI actions and individual binding reads.
    internal sealed class SteamPadRouting : IDisposable
    {
        private readonly List<Gamepad> muted = new();

        internal void Synchronize(ReadOnlyArray<Gamepad> pads, bool hasEmulatedXbox)
        {
            for (int i = muted.Count - 1; i >= 0; i--)
            {
                var physical = muted[i];
                if (!physical.added || physical.enabled)
                    muted.RemoveAt(i);
                else if (Owner(pads, physical, hasEmulatedXbox, paired: true) == null)
                    Restore(i);
            }

            foreach (var physical in pads)
            {
                if (physical is SteamActionPad || !physical.enabled) continue;
                var native = Owner(pads, physical, hasEmulatedXbox, paired: false);
                if (native == null) continue;

                // keepSendingEvents also leaves raw button events readable in Input
                // System 1.20. Steam polls independently of Unity's device backend.
                bool current = Gamepad.current == physical;
                InputSystem.DisableDevice(physical);
                muted.Add(physical);
                if (current) native.MakeCurrent();
            }
        }

        private static SteamActionPad Owner(ReadOnlyArray<Gamepad> pads, Gamepad physical,
            bool hasEmulatedXbox, bool paired)
        {
            var family = Family(physical);
            if (family == GlyphFamily.Xbox && hasEmulatedXbox && !paired) return null;
            int directCount = 0, nativeCount = 0;
            SteamActionPad owner = null;
            foreach (var candidate in pads)
            {
                if (candidate is SteamActionPad steam)
                {
                    if (!steam.OwnsInput || !steam.enabled || steam.Glyphs.Family != family) continue;
                    owner = steam;
                    nativeCount++;
                }
                else if (Family(candidate) == family) directCount++;
            }

            // Unity's Windows XInput backend has no public slot identifier. Preserve
            // an established match on hot-plug, but never guess by enumeration order.
            return paired || directCount <= nativeCount ? owner : null;
        }

        private static GlyphFamily Family(Gamepad pad) => pad switch
        {
            XInputController => GlyphFamily.Xbox,
            DualShockGamepad => GlyphFamily.PlayStation,
            SwitchProController => GlyphFamily.Switch,
            _ => GlyphFamily.Generic
        };

        private void Restore(int index)
        {
            var physical = muted[index];
            muted.RemoveAt(index);
            if (!physical.added || physical.enabled) return;
            InputSystem.EnableDevice(physical);
            if (Gamepad.current is SteamActionPad { OwnsInput: false })
                physical.MakeCurrent();
        }

        public void Dispose()
        {
            while (muted.Count != 0) Restore(muted.Count - 1);
        }
    }
}
