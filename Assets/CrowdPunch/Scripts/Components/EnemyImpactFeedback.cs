using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public enum CombatImpactKind : byte
    {
        Punch, EnemyCollision, Environment, PlayerDamage, DashStart, DashMove, DashEnd, Obstacle,
        EnemyDefeat, Landing, DashReady, PillarBossHit, PillarDust
    }

    // One bounded, strongest-pending mailbox per body, independent of gameplay requests.
    public struct EnemyImpactFeedback : IComponentData
    {
        public float3 Position, Direction, IncomingVelocity;
        public float Speed, Impulse;
        public double NextContactTime;
        public int ChainDepth;
        public CombatImpactKind Kind;
        public byte Pending, PlayerOwned;
        public float VisualRemaining, VisualDuration, FlashRemaining, FlashDuration, Intensity, Squash, Flash;
        public float3 VisualDirection;
        // Presentation observes launch identity independently of the throttled contact mailbox.
        public uint ObservedLaunchSequence;
        public byte WasLaunched, WasDefeated;
        public float LaunchAge, LaunchSnapDuration, LaunchCompression, LaunchStretch;
        public float3 LaunchDirection, LaunchPivot;
    }
}
