using System;
using Unity.Entities;
using UnityEngine;

namespace CrowdPunch.Components
{
    [Serializable]
    public struct MushroomShooterSettings : IComponentData
    {
        [Min(.01f)] public float TravelRange, Height;
        [Min(.01f)] public float BeamDuration;
        [Range(0f, 90f), Tooltip("Degrees to each side of the launch direction. Zero fires a straight beam.")]
        public float LaunchSweepHalfAngle;
        [Min(0f)] public float EnemyDamage;
        [Tooltip("Punches and launched-enemy hits trigger the impact laser without launching the Shooter.")]
        public bool FireInPlaceOnHit;

        public static MushroomShooterSettings Default => new MushroomShooterSettings
        {
            TravelRange = 45f, Height = .95f,
            BeamDuration = .25f, LaunchSweepHalfAngle = 15f, EnemyDamage = 5f
        };
    }
}
