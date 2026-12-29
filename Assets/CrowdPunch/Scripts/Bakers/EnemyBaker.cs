using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Entities;

namespace CrowdPunch.Bakers
{
    /// <summary>
    /// Converts enemy authoring data into the components required by enemy systems.
    /// </summary>
    public sealed class EnemyBaker : Baker<EnemyAuthoring>
    {
        public override void Bake(EnemyAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.Dynamic);

            AddComponent<Enemy>(entity);
            if (authoring.ShotSource != null)
            {
                DependsOn(authoring.ShotSource);
                AddComponent(entity, new MushroomShotSource
                {
                    LocalPosition = authoring.transform.InverseTransformPoint(authoring.ShotSource.position)
                });
            }
            AddComponent(entity, new EnemyLifetime { Generation = 1 });
            AddComponent<EnemyImpactFeedback>(entity);
            AddComponent<EnemyGroundConstraint>(entity);
            AddComponent<EnemyPerimeterStep>(entity);
            AddComponent<LaunchedBodyStep>(entity);
            AddComponent<EnemyPerimeterVisualOffset>(entity);
            AddComponent<EnemySpawnAnimation>(entity);
            SetComponentEnabled<EnemySpawnAnimation>(entity, false);
            AddComponent(entity, new KnockbackResponse { Tier = KnockbackResponseTier.Normal });
            AddComponent<EnemyMovementSettings>(entity);
            AddComponent<EnemySeparationDistance>(entity);
            AddComponent<EnemyArchetypeSeparationDistances>(entity);
            AddComponent<DesiredMovement>(entity);
            AddComponent<NavigationIntent>(entity);
            AddComponent<NavigationPathState>(entity);
            AddComponent<NavigationAgent>(entity);
            AddBuffer<NavigationWaypoint>(entity);
            AddComponent<GroundHazardDamageClock>(entity);
            AddComponent<GroundHazardRoute>(entity);
            AddBuffer<GroundHazardWaypoint>(entity);
            AddComponent<PunchAimAssistTarget>(entity);
            AddComponent<CommittedLaunchFlight>(entity);
            SetComponentEnabled<CommittedLaunchFlight>(entity, false);
            AddBuffer<DisplayedLaunchRebound>(entity);
            AddBuffer<CommittedLaunchRebound>(entity);
            AddComponent<AuthoritativeLaunchPath>(entity);
            SetComponentEnabled<AuthoritativeLaunchPath>(entity, false);
            AddComponent<Unity.Physics.PhysicsMassOverride>(entity);
            AddBuffer<DisplayedLaunchPathPoint>(entity);
            AddBuffer<CommittedLaunchPathPoint>(entity);
            AddComponent(entity, new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Active
            });
            AddComponent<WanderDestination>(entity);
            AddComponent<EnemyCrowdAssignment>(entity);
            AddComponent<EnemySurroundAssignment>(entity);
            AddComponent<DirectContactPursuit>(entity);
            SetComponentEnabled<DirectContactPursuit>(entity, false);
            AddComponent<Health>(entity);
            AddComponent(entity, new HealthBar
            {
                Normalized = 1f
            });
            AddComponent<EnemyHealthBarVisibility>(entity);
            AddComponent<EnemyContactDamageSettings>(entity);
            AddComponent<EnemyContactAttemptState>(entity);
            AddComponent<DamageRequest>(entity);
            AddBuffer<CollisionDamageHistory>(entity);
            AddComponent<EnemyDamageState>(entity);
            AddComponent<DeathRequest>(entity);
            AddComponent<ExternalImpulse>(entity);
            AddComponent<KnockbackRecovery>(entity);
            AddComponent<RespawnRequest>(entity);

            SetComponentEnabled<DamageRequest>(entity, false);
            SetComponentEnabled<EnemyHealthBarVisibility>(entity, false);
            SetComponentEnabled<DeathRequest>(entity, false);
            SetComponentEnabled<ExternalImpulse>(entity, false);
            SetComponentEnabled<KnockbackRecovery>(entity, false);
            SetComponentEnabled<RespawnRequest>(entity, false);
        }
    }
}
