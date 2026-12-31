using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Entities;

namespace CrowdPunch.Bakers
{
    /// <summary>
    /// Converts scene-level game settings into ECS singleton data.
    /// </summary>
    public sealed class GameSettingsBaker : Baker<GameSettingsAuthoring>
    {
        public override void Bake(GameSettingsAuthoring authoring)
        {
            if (authoring.Settings == null)
            {
                return;
            }

            DependsOn(authoring.Settings);
            Entity entity = GetEntity(TransformUsageFlags.None);

            AddComponent(entity, new MatchState
            {
                IsRunning = authoring.Settings.StartRunning,
                ElapsedSeconds = 0f
            });
            AddComponent(entity, new PlayerSnapshot
            {
                PlayerOwnedAttacksDamagePlayer = authoring.Settings.PlayerOwnedAttacksDamagePlayer
            });
            AddComponent<PlayerHealthSnapshot>(entity);
            AddBuffer<PlayerMotionSample>(entity);
            AddComponent(entity, authoring.Settings.CrowdPressure);
            if (authoring.Settings.UsePlanarCrowdPhysics)
            {
                AddComponent(entity, Unity.Physics.PhysicsStep.Default);
                AddComponent<PlanarCrowdStep>(entity);
                AddBuffer<PlanarImpact>(entity);
            }
            AddComponent(entity, new ObjectiveDamageSettings
            {
                HitInvincibilitySeconds = authoring.Settings.ObjectiveHitInvincibilitySeconds
            });
            AddComponent(entity, new EnemyLaunchSettings
            {
                Arcade = authoring.Settings.Arcade,
                LaunchDirectionInheritanceDepth = authoring.Settings.LaunchDirectionInheritanceDepth,
                MinimumPropagationImpulse = authoring.Settings.MinimumPropagationImpulse,
                PropagationAimCorrectionRadius = authoring.Settings.PropagationAimCorrectionRadius,
                LaunchHomingDegreesPerSecond = authoring.Settings.LaunchHomingDegreesPerSecond,
                PropagationAimMaximumAngleDegrees = authoring.Settings.PropagationAimMaximumAngleDegrees,
                LaunchHomingDuration = authoring.Settings.LaunchHomingDuration,
                LaunchHomingMaximumAngleDegrees = authoring.Settings.LaunchHomingMaximumAngleDegrees,
                AimLeadSeconds = authoring.Settings.AimLeadSeconds,
                AimLeadMaximumDistance = authoring.Settings.AimLeadMaximumDistance,
                MinimumDamageImpulse = authoring.Settings.MinimumDamageImpulse,
                BaseCollisionDamageMultiplier = authoring.Settings.BaseCollisionDamageMultiplier,
                DamageMultiplierPerExcessImpulse = authoring.Settings.DamageMultiplierPerExcessImpulse,
                MaximumCollisionDamageMultiplier = authoring.Settings.MaximumCollisionDamageMultiplier,
                PlayerOwnedLaunchDamageReduction = authoring.Settings.PlayerOwnedLaunchDamageReduction,
                MaximumPlayerImpactDamage = authoring.Settings.MaximumPlayerImpactDamage,
                UsefulMomentumSpeed = authoring.Settings.UsefulMomentumSpeed,
                LowMomentumPeriod = authoring.Settings.LowMomentumPeriod,
                RecoveryDuration = authoring.Settings.RecoveryDuration
            });
            AddComponent<PunchRequest>(entity);
            SetComponentEnabled<PunchRequest>(entity, false);
        }
    }
}
