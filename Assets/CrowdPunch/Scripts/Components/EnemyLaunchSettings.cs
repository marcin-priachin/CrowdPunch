using Unity.Entities;

namespace CrowdPunch.Components
{
    // PLAYER-003/004, COMBAT-002/003/012. Zero-initialized fixtures and
    // unconfigured worlds keep their native contact behavior.
    public struct ArcadeFlight
    {
        public bool Enabled;
        public float Retain, Transfer, Bank, Deceleration, WalkingInfluence, GuidanceRange;
    }

    /// <summary>
    /// Provisional sandbox tuning for launched-enemy propagation and recovery.
    /// </summary>
    public struct EnemyLaunchSettings : IComponentData
    {
        public ArcadeFlight Arcade;
        public int LaunchDirectionInheritanceDepth;
        public float MinimumPropagationImpulse;
        public float PropagationAimCorrectionRadius;
        public float LaunchHomingDegreesPerSecond;
        public float PropagationAimMaximumAngleDegrees;
        public float LaunchHomingDuration;
        public float LaunchHomingMaximumAngleDegrees;
        public float AimLeadSeconds;
        public float AimLeadMaximumDistance;
        public float MinimumDamageImpulse;
        public float BaseCollisionDamageMultiplier;
        public float DamageMultiplierPerExcessImpulse;
        public float MaximumCollisionDamageMultiplier;
        public float PlayerOwnedLaunchDamageReduction;
        public float MaximumPlayerImpactDamage;
        public float UsefulMomentumSpeed;
        public float LowMomentumPeriod;
        public float RecoveryDuration;
    }
}
