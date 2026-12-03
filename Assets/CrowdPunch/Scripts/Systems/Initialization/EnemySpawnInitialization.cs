using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace CrowdPunch.Systems.Initialization
{
    /// <summary>Creates and configures one enemy from a baked profile and resolved position.</summary>
    internal static class EnemySpawnInitialization
    {
        public static Entity Create(
            EntityCommandBuffer commandBuffer,
            EntityManager entityManager,
            in EnemySpawnProfile profile,
            float3 position,
            ref Random random)
        {
            if (profile.EnemyPrefab == Entity.Null
                || !entityManager.HasComponent<EnemyMovementSettings>(profile.EnemyPrefab))
            {
                return Entity.Null;
            }
            if (!Utilities.GroundHazardSpawnClearance.Allowed(entityManager, position.xz, profile.NavigationRadius)) return Entity.Null;

            EnemyMovementSettings movementSettings = profile.MovementSettings;
            float separationMin = math.max(0f, math.min(
                movementSettings.SeparationDistanceMin,
                movementSettings.SeparationDistanceMax));
            float separationMax = math.max(separationMin, math.max(
                movementSettings.SeparationDistanceMin,
                movementSettings.SeparationDistanceMax));

            Entity enemy = commandBuffer.Instantiate(profile.EnemyPrefab);
            commandBuffer.SetComponent(enemy, LocalTransform.FromPosition(position));
            // Instantiation remaps the baked landing visual to this enemy's renderer.
            if (profile.DefeatAnimationFramesToSkip > 0 && entityManager.HasComponent<EnemyLandingAnimation>(profile.EnemyPrefab))
                commandBuffer.AddComponent(enemy, new EnemyDefeatFrameOffset { Frames = profile.DefeatAnimationFramesToSkip });
            if (entityManager.HasComponent<EnemySpawnAnimation>(profile.EnemyPrefab))
            {
                var spawn = entityManager.GetComponentData<EnemySpawnAnimation>(profile.EnemyPrefab);
                spawn.UseAnimation = profile.SpawnFromGround;
                commandBuffer.SetComponent(enemy, spawn);
                commandBuffer.SetComponentEnabled<EnemySpawnAnimation>(enemy, false);
            }
            commandBuffer.SetComponent(enemy, movementSettings);
            commandBuffer.SetComponent(enemy, new NavigationAgent { Radius = profile.NavigationRadius });
            commandBuffer.SetComponent(enemy, profile.Health);
            commandBuffer.SetComponent(enemy, profile.ContactDamageSettings);
            commandBuffer.SetComponent(enemy, new EnemyContactAttemptState
            {
                SecondsRemaining = random.NextFloat(
                    math.max(0f, math.min(profile.ContactDamageSettings.AttemptIntervalMin, profile.ContactDamageSettings.AttemptIntervalMax)),
                    math.max(0f, math.max(profile.ContactDamageSettings.AttemptIntervalMin, profile.ContactDamageSettings.AttemptIntervalMax)))
            });
            commandBuffer.SetComponent(enemy, new EnemySeparationDistance
            {
                Value = random.NextFloat(separationMin, separationMax)
            });
            commandBuffer.SetComponent(enemy, CreateArchetypeSeparationDistances(
                profile.ArchetypeSeparationSettings,
                ref random));
            commandBuffer.AddComponent(enemy, new EnemyArchetype
            {
                Value = profile.Archetype
            });
            commandBuffer.AddComponent(enemy, new EnemyTier
            {
                Value = profile.Archetype == EnemyArchetypeKind.Elite
                    ? EnemyCombatTier.Elite
                    : EnemyCombatTier.Normal
            });
            commandBuffer.AddComponent(enemy, new EnemyHealthBarPolicy
            {
                Value = profile.Archetype == EnemyArchetypeKind.Elite
                    ? EnemyHealthBarPolicyKind.AlwaysWhileAlive
                    : EnemyHealthBarPolicyKind.TemporaryAfterDamage
            });
            commandBuffer.SetComponent(enemy, new KnockbackResponse
            {
                Tier = profile.Archetype == EnemyArchetypeKind.Elite
                    ? KnockbackResponseTier.PlayerElite
                    : KnockbackResponseTier.Normal
            });
            commandBuffer.AddComponent(enemy, new EnemyRespawnSettings
            {
                Enabled = profile.RespawnEnabled
            });
            commandBuffer.AddComponent(enemy, new EnemySpawnClearance
            {
                Value = profile.SpawnClearance
            });
            commandBuffer.AddComponent<ElitePunchReservation>(enemy);

            AddArchetypeComponents(commandBuffer, enemy, profile, ref random);
            QueueWarning(commandBuffer, enemy, position, profile.NavigationRadius);
            return enemy;
        }

        internal static void QueueWarning(EntityCommandBuffer commands, Entity enemy, float3 position, float radius)
        {
            commands.AddComponent(enemy, new EnemySpawnWarning
            {
                Position = position,
                Radius = math.max(.75f, radius),
                SecondsRemaining = EnemySpawnWarning.Duration
            });
            commands.SetEnabled(enemy, false);
        }

        private static EnemyArchetypeSeparationDistances CreateArchetypeSeparationDistances(
            EnemyArchetypeSeparationSettings settings,
            ref Random random)
        {
            return new EnemyArchetypeSeparationDistances
            {
                OverrideMask = settings.OverrideMask,
                Baseline = NextDistance(settings.BaselineMin, settings.BaselineMax, ref random),
                BaselineWeight = math.max(0f, settings.BaselineWeight),
                Ranged = NextDistance(settings.RangedMin, settings.RangedMax, ref random),
                RangedWeight = math.max(0f, settings.RangedWeight),
                Explosive = NextDistance(settings.ExplosiveMin, settings.ExplosiveMax, ref random),
                ExplosiveWeight = math.max(0f, settings.ExplosiveWeight),
                Dasher = NextDistance(settings.DasherMin, settings.DasherMax, ref random),
                Wizard = NextDistance(settings.WizardMin, settings.WizardMax, ref random),
                WizardWeight = math.max(0f, settings.WizardWeight),
                Trail = NextDistance(settings.TrailMin, settings.TrailMax, ref random),
                TrailWeight = math.max(0f, settings.TrailWeight),
                Ninja = (settings.OverrideMask & (1 << (int)EnemyArchetypeKind.Ninja)) != 0
                    ? NextDistance(settings.NinjaMin, settings.NinjaMax, ref random) : 0,
                NinjaWeight = math.max(0f, settings.NinjaWeight),
                Armored = NextDistance(settings.ArmoredMin, settings.ArmoredMax, ref random),
                ArmoredWeight = math.max(0f, settings.ArmoredWeight),
                DasherWeight = math.max(0f, settings.DasherWeight)
            };
        }

        private static float NextDistance(float first, float second, ref Random random)
        {
            float minimum = math.max(0f, math.min(first, second));
            float maximum = math.max(minimum, math.max(first, second));
            return random.NextFloat(minimum, maximum);
        }

        private static void AddArchetypeComponents(
            EntityCommandBuffer commandBuffer,
            Entity enemy,
            in EnemySpawnProfile profile,
            ref Random random)
        {
            if (profile.Archetype == EnemyArchetypeKind.Trail)
            {
                commandBuffer.AddComponent(enemy, profile.TrailSettings);
                commandBuffer.AddComponent(enemy, new TrailEmitter
                {
                    ReverseRemaining = profile.TrailSettings.ReversalInterval,
                    OrbitSign = random.NextBool() ? 1 : -1
                });
                return;
            }
            if (profile.Archetype == EnemyArchetypeKind.Wizard)
            {
                commandBuffer.AddComponent(enemy, profile.WizardSettings);
                commandBuffer.AddComponent(enemy, new WizardCastState { Remaining = profile.WizardSettings.Cooldown,
                    RandomState = random.NextUInt(1u, uint.MaxValue) });
                commandBuffer.AddBuffer<WizardIncomingImpactHistory>(enemy);
                var movement = profile.MovementSettings;
                movement.MoveSpeed = profile.WizardSettings.ApproachSpeed;
                movement.Acceleration = profile.WizardSettings.Acceleration;
                movement.BrakingAcceleration = profile.WizardSettings.Braking;
                movement.TurnSpeed = profile.WizardSettings.TurnSpeed;
                commandBuffer.SetComponent(enemy, movement);
                return;
            }
            if (profile.Archetype == EnemyArchetypeKind.Armored)
            {
                commandBuffer.AddComponent(enemy, profile.ArmorSettings);
                commandBuffer.AddComponent(enemy, EnemyArmor.Fresh);
                commandBuffer.AddBuffer<ArmorHitHistory>(enemy);
                return;
            }
            if (profile.Archetype == EnemyArchetypeKind.Elite)
            {
                commandBuffer.AddComponent(enemy, profile.ElitePunchSettings);
                commandBuffer.AddComponent(enemy, new ElitePunchState
                {
                    Phase = ElitePunchPhase.InitialDelay,
                    SecondsRemaining = math.max(0f, profile.ElitePunchSettings.InitialDelay),
                    Target = Entity.Null,
                    RandomState = random.NextUInt(1u, uint.MaxValue)
                });
                return;
            }
            if (profile.Archetype == EnemyArchetypeKind.Baseline)
            {
                return;
            }
            if (profile.Archetype is EnemyArchetypeKind.Ranged or EnemyArchetypeKind.MushroomShooter or EnemyArchetypeKind.Sporella)
            {
                commandBuffer.AddComponent(enemy, profile.RangedSettings);
                commandBuffer.AddComponent(enemy, new RangedPositioningState
                {
                    Mode = RangedPositioningMode.Hold
                });
                if (profile.Archetype == EnemyArchetypeKind.MushroomShooter)
                {
                    commandBuffer.AddComponent(enemy, profile.MushroomShooter);
                    commandBuffer.AddComponent<MushroomWarningLane>(enemy);
                    commandBuffer.AddBuffer<MushroomBeamImpact>(enemy);
                    if (profile.MushroomShooter.FireInPlaceOnHit)
                        commandBuffer.AddBuffer<MushroomBodyHit>(enemy);
                }
                else if (profile.Archetype == EnemyArchetypeKind.Sporella)
                {
                    commandBuffer.AddComponent(enemy, profile.Sporella);
                    commandBuffer.AddComponent<SporellaNormalBurst>(enemy);
                    commandBuffer.AddComponent<SporellaImpactBurst>(enemy);
                    commandBuffer.AddBuffer<SporellaImpactHistory>(enemy);
                }
                else commandBuffer.AddComponent(enemy, new URPMaterialPropertyBaseColor
                {
                    Value = new float4(0.15f, 0.65f, 1f, 1f)
                });
                float delayVariation = math.max(0f, profile.RangedSettings.InitialDelayVariation);
                commandBuffer.AddComponent(enemy, new RangedAttackState
                {
                    Phase = RangedAttackPhase.InitialDelay,
                    SecondsRemaining = math.max(0f, profile.RangedSettings.InitialAttackDelay)
                        + random.NextFloat(0f, delayVariation)
                });
            }
            else if (profile.Archetype == EnemyArchetypeKind.Explosive)
            {
                commandBuffer.AddComponent(enemy, profile.ExplosiveSettings);
                commandBuffer.AddComponent<ExplosiveEnemyState>(enemy);
                commandBuffer.AddComponent<ExplosiveDetonationRequest>(enemy);
                commandBuffer.SetComponentEnabled<ExplosiveDetonationRequest>(enemy, false);
                commandBuffer.AddComponent(enemy, new URPMaterialPropertyBaseColor
                {
                    Value = new float4(1f, 0.25f, 0.05f, 1f)
                });
            }
            else if (profile.Archetype == EnemyArchetypeKind.Dasher)
            {
                commandBuffer.AddComponent(enemy, profile.DasherSettings);
                commandBuffer.AddComponent(enemy, new DasherState { Phase = DasherPhase.Positioning });
                commandBuffer.AddComponent<DasherColliderState>(enemy);
                commandBuffer.AddBuffer<DasherHitHistory>(enemy);
                commandBuffer.AddComponent(enemy, new URPMaterialPropertyBaseColor
                {
                    Value = new float4(0.38f, 0.38f, 0.42f, 1f)
                });
            }
        }
    }
}
