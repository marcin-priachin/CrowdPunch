using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    /// <summary>Objective failure handoff from ECS to level flow, without exposing entities.</summary>
    public static class GauntletFailureRegistry
    {
        public static uint Sequence { get; private set; }
        public static Vector3? Focus { get; private set; }

        public static void ReportFailure(Vector3? focus = null)
        {
            Focus = focus;
            Sequence++;
        }

        internal static void UpdateFocus(Vector3 position) => Focus = position;
    }
}
