#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;

namespace CrowdPunch.Mono.Platform
{
    internal sealed class MockSteamSession
    {
        private readonly Action<bool> overlayChanged;
        private readonly Queue<bool> pendingOverlayEvents = new();
        private static readonly string[] Xbox = { "Xbox (simulated)" };
        private bool xboxConnected = true;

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
        internal IReadOnlyList<string> ConnectedControllers => Ready && xboxConnected ? Xbox : Array.Empty<string>();

        internal void ToggleController() => xboxConnected = !xboxConnected;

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
