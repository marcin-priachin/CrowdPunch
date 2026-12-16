using CrowdPunch.Components;
using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    public enum GauntletCompletionKind { Gauntlet, Objective, Boss }

    /// <summary>Process-local handoff from ECS encounter completion to scene flow.</summary>
    public static class GauntletCompletionRegistry
    {
        public static uint Sequence { get; private set; }
        internal static int ReportFrame { get; private set; } = -1;

        public static LevelClearScore Score { get; private set; }
        public static Vector3? Focus { get; private set; }
        public static GauntletCompletionKind Kind { get; private set; }

        public static void ReportCompletion(LevelClearScore score = default, Vector3? focus = null,
            GauntletCompletionKind kind = GauntletCompletionKind.Gauntlet)
        {
            Score = score;
            Focus = focus;
            Kind = kind;
            ReportFrame = Time.frameCount;
            Sequence++;
        }

        internal static void UpdateScore(LevelClearScore score) => Score = score;

        internal static void UpdateFocus(Vector3 position) => Focus = position;
    }
}
