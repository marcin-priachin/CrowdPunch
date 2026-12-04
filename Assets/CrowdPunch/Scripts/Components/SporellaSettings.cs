using System;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Serialization;

namespace CrowdPunch.Components
{
    public enum SporellaOwnershipInteractions : byte
    {
        Both,
        PunchRedirectOnly,
        LaunchedEnemyTriggerOnly
    }

    public enum SporellaImpactDirection : byte
    {
        AnyPlayerLaunch,
        IncomingOnly
    }

    [Serializable]
    public struct SporellaSettings : IComponentData
    {
        public SporellaOwnershipInteractions OwnershipInteractions;
        [Tooltip("Choose any player-owned launch or only a launch propagated by another enemy.")]
        public SporellaImpactDirection ImpactDirection;
        [Tooltip("An eligible player-owned hit triggers the counterattack without launching Sporella.")]
        public bool FireInPlaceOnHit;
        [Range(0f, 90f), Tooltip("Degrees to each side of the aim direction when firing in place. Zero fires straight ahead.")]
        public float InPlaceSweepHalfAngle;
        [Min(0f), Tooltip("Turn and firing rate multiplier after a hit in place. 1 uses the normal cadence, 2 is twice as fast, and 0 uses the default. Seed flight speed is independent.")]
        public float InPlaceSweepSpeedMultiplier;
        [FormerlySerializedAs("ShotsPerBurst"), Min(1)] public int ShotsPerPass;
        [Min(1)] public int SweepPasses;
        [Min(.01f)] public float ShotInterval;
        [Min(.01f)] public float Windup;
        [Min(.01f)] public float ForwardSpeed;
        [Min(0f), Tooltip("Lateral distance from the aim point to the outside shot, in meters.")]
        public float SweepHalfWidth;
        [Min(.01f)] public float Range;
        [Min(.01f)] public float Height;
        [Min(.01f)] public float EnemyDamage;

        public bool CanRedirect => OwnershipInteractions != SporellaOwnershipInteractions.LaunchedEnemyTriggerOnly;
        public bool FiresInPlace(EnemyLaunchCause cause) => FireInPlaceOnHit && CanEmitOnLaunch(cause);
        public bool CanEmitOnLaunch(EnemyLaunchCause cause) =>
            OwnershipInteractions != SporellaOwnershipInteractions.PunchRedirectOnly
            && (ImpactDirection == SporellaImpactDirection.AnyPlayerLaunch || cause == EnemyLaunchCause.EnemyCollision);

        public static SporellaSettings Default => new SporellaSettings
        {
            OwnershipInteractions = SporellaOwnershipInteractions.Both,
            ImpactDirection = SporellaImpactDirection.AnyPlayerLaunch, InPlaceSweepHalfAngle = 15f,
            InPlaceSweepSpeedMultiplier = 1f,
            ShotsPerPass = 3, SweepPasses = 2, ShotInterval = .18f, Windup = .65f, ForwardSpeed = 14f,
            SweepHalfWidth = 1.5f, Range = 26f, Height = .94f, EnemyDamage = 10f
        };
    }
}
