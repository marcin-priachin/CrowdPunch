#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;

namespace CrowdPunch.Mono.Platform
{
    internal sealed class MockSteamSession
    {
#if UNITY_EDITOR
        private const string LanguagePreference = "CrowdPunch.SteamMock.Language";
        private const string PolishPreference = "CrowdPunch.SteamMock.Polish";

        internal static string EditorLanguage
        {
            get => UnityEditor.EditorPrefs.GetString(LanguagePreference,
                UnityEditor.EditorPrefs.GetBool(PolishPreference) ? "polish" : "english");
            set => UnityEditor.EditorPrefs.SetString(LanguagePreference, value);
        }
#endif

        private readonly Action<bool> overlayChanged;
        private readonly Queue<bool> pendingOverlayEvents = new();
        private static readonly string[][] ControllerNames =
        {
            new[] { "Xbox (simulated)" }, new[] { "DualSense (simulated)" },
            new[] { "Switch Pro (simulated)" }, new[] { "Steam Deck (simulated)" }
        };
        private static readonly GlyphFamily[] ControllerGlyphFamilies =
            { GlyphFamily.Xbox, GlyphFamily.PlayStation, GlyphFamily.Switch, GlyphFamily.SteamDeck };
        private int controllerIndex;
        private bool controllerConnected = true;

        internal MockSteamSession(string language, bool secondUser, bool fail, Action<bool> overlayChanged)
        {
            Ready = !fail;
            Language = language;
            AccountId = secondUser ? 2UL : 1UL;
            AccountName = secondUser ? "Local Player 2" : "Local Player 1";
            this.overlayChanged = overlayChanged;
        }

        internal bool Ready { get; }
        internal string Language { get; }
        internal ulong AccountId { get; }
        internal string AccountName { get; }
        internal IReadOnlyList<string> ConnectedControllers => Ready && controllerConnected
            ? ControllerNames[controllerIndex] : Array.Empty<string>();
        internal GlyphFamily SimulatedFamily => ControllerGlyphFamilies[controllerIndex];

        internal void ToggleController() => controllerConnected = !controllerConnected;
        internal void CycleGlyphs() => controllerIndex = (controllerIndex + 1) % ControllerGlyphFamilies.Length;

        internal void EnqueueOverlay(bool active)
        {
            if (Ready) pendingOverlayEvents.Enqueue(active);
        }

        internal void PumpCallbacks()
        {
            while (pendingOverlayEvents.TryDequeue(out bool active)) overlayChanged(active);
        }
    }
}
#endif
