#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using Steamworks;
using UnityEngine;

namespace CrowdPunch.Mono.Platform
{
    // One instance per session. Indices correspond to the named controls in SteamPadState.
    internal sealed class SteamActionBindings
    {
        internal static readonly string[] Buttons =
        {
            "Punch", "Dash", "Pause", "Confirm", "Back", "FocusChapters", "PreviousChapter",
            "NextChapter", "MenuUp", "MenuDown", "MenuLeft", "MenuRight", "Resume"
        };

        internal static readonly string[] Axes =
            { "Move", "Rotate", "PunchPressure", "DashPressure", "Navigate", "NavigateRight" };

        internal const string GyroAction = "GyroLook";
        private InputAnalogActionHandle_t gyro;
        private readonly InputDigitalActionHandle_t[] buttons = new InputDigitalActionHandle_t[Buttons.Length];
        private readonly InputAnalogActionHandle_t[] axes = new InputAnalogActionHandle_t[Axes.Length];
        private readonly EInputActionOrigin[] origins = new EInputActionOrigin[Constants.STEAM_INPUT_MAX_ORIGINS];
        private InputActionSetHandle_t gameplay, menus;

        internal bool Resolve()
        {
            gameplay = SteamInput.GetActionSetHandle("Gameplay");
            menus = SteamInput.GetActionSetHandle("Menus");
            if (gameplay.m_InputActionSetHandle == 0 || menus.m_InputActionSetHandle == 0) return false;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i] = SteamInput.GetDigitalActionHandle(Buttons[i]);
                if (buttons[i].m_InputDigitalActionHandle == 0) return false;
            }
            for (int i = 0; i < axes.Length; i++)
            {
                axes[i] = SteamInput.GetAnalogActionHandle(Axes[i]);
                if (axes[i].m_InputAnalogActionHandle == 0) return false;
            }
            // Legacy manifests without gyro still provide a complete native controller.
            gyro = SteamInput.GetAnalogActionHandle(GyroAction);
            return true;
        }

        internal bool HasGyroBinding(InputHandle_t handle) =>
            gyro.m_InputAnalogActionHandle != 0 && SteamInput.GetAnalogActionOrigins(handle, gameplay, gyro, origins) > 0;

        internal float ReadGyro(InputHandle_t handle) => gyro.m_InputAnalogActionHandle == 0
            ? 0f : HorizontalDelta(SteamInput.GetAnalogActionData(handle, gyro));

        internal static float HorizontalDelta(InputAnalogActionData_t value) =>
            value.bActive != 0 && value.eMode == EInputSourceMode.k_EInputSourceMode_AbsoluteMouse
            && float.IsFinite(value.x) ? value.x : 0f;

        internal InputActionSetHandle_t Set(bool menu) => menu ? menus : gameplay;

        internal EInputActionOrigin Origin(InputHandle_t handle, int index) =>
            SteamInput.GetDigitalActionOrigins(handle, menus, buttons[index], origins) > 0
                ? origins[0] : EInputActionOrigin.k_EInputActionOrigin_None;

        internal bool Poll(InputHandle_t handle, bool menu, out SteamPadState state)
        {
            state = default;
            bool available = false;
            for (int i = menu ? 3 : 0; i < (menu ? buttons.Length : 3); i++)
            {
                var value = SteamInput.GetDigitalActionData(handle, buttons[i]);
                if (value.bActive == 0) continue;
                available = true;
                if (value.bState != 0) state.buttons |= 1u << i;
            }
            for (int i = menu ? 4 : 0; i < (menu ? axes.Length : 4); i++)
            {
                var value = SteamInput.GetAnalogActionData(handle, axes[i]);
                available |= SetAxis(ref state, i, value);
            }
            return available;
        }

        internal void Apply(ref SteamPadState state, bool menu, in SteamInputActionEvent_t change)
        {
            if (change.eEventType == ESteamInputActionEventType.ESteamInputActionEventType_DigitalAction)
            {
                var action = change.m_val.digitalAction;
                for (int i = menu ? 3 : 0; i < (menu ? buttons.Length : 3); i++)
                {
                    if (buttons[i] != action.actionHandle) continue;
                    if (action.digitalActionData.bState != 0 && action.digitalActionData.bActive != 0)
                        state.buttons |= 1u << i;
                    else state.buttons &= ~(1u << i);
                    return;
                }
            }
            else
            {
                var action = change.m_val.analogAction;
                for (int i = menu ? 4 : 0; i < (menu ? axes.Length : 4); i++)
                {
                    if (axes[i] != action.actionHandle) continue;
                    SetAxis(ref state, i, action.analogActionData);
                    return;
                }
            }
        }

        internal static bool SetAxis(ref SteamPadState state, int index, InputAnalogActionData_t value)
        {
            // PLAYER-010: a stale Steam Link layout can send gyro deltas on a
            // pressure handle. Check the source before clamping, even for short taps.
            if (index is 2 or 3)
            {
                bool valid = value.bActive != 0 && value.eMode == EInputSourceMode.k_EInputSourceMode_Trigger
                    && float.IsFinite(value.x);
                float pressure = valid ? Mathf.Clamp01(value.x) : 0f;
                if (index == 2) state.punchPressure = pressure;
                else state.dashPressure = pressure;
                return valid;
            }

            Vector2 v = value.bActive == 0 ? default : new Vector2(value.x, value.y);
            switch (index)
            {
                case 0: state.move = v; break;
                case 1: state.rotate = v; break;
                case 4: state.navigate = v; break;
                case 5: state.navigateRight = v; break;
                default: return false;
            }
            return value.bActive != 0;
        }
    }
}
#endif
