using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public enum CombatImpactKind : byte
    {
        Punch, EnemyCollision, Environment, PlayerDamage, DashStart, DashMove, DashEnd, Obstacle,
        EnemyDefeat, Landing,
        // Keep the existing impact IDs after retiring the dash recharge cue.
        BossHit = 11, PillarDust, InteractiveObject, DefeatDust,
        OrbBlinkDeparture, OrbBlinkArrival, OrbReturnHit, GatekeeperSlam, GatekeeperWake, GatekeeperHandStun, DinoDashStreaks,
        OrbBossContact, PunchBlocked, MushroomBeamHit
    }

    // Bounded presentation contacts, independent of gameplay requests.
    public struct EnemyImpactFeedback : IComponentData
    {
        public float3 Position, Direction, IncomingVelocity;
        public float Speed, Impulse;
        public double NextContactTime;
        public int ChainDepth;
        public CombatImpactKind Kind;
        public byte Pending, PlayerOwned;
        public InteractiveObjectImpact ObjectImpact;
        public float3 DefeatDustPosition;
        public float DefeatDustSize;
        public float VisualRemaining, VisualDuration, FlashRemaining, FlashDuration, Intensity, Squash, Flash;
        public float3 VisualDirection;
        // Presentation observes launch identity independently of the throttled contact mailbox.
        public uint ObservedLaunchSequence;
        public byte WasLaunched, WasDefeated, WasBanked;
        public float LaunchAge, LaunchSnapDuration, LaunchCompression, LaunchStretch;
        public float3 LaunchDirection, LaunchPivot;
    }

    // A close-range punch and the resulting object hit can happen in the same frame.
    public struct InteractiveObjectImpact
    {
        public float3 Position, Direction;
        public float Speed, Impulse;
        public int ChainDepth;
        public byte Pending, PlayerOwned, Confirmed;
    }
}
