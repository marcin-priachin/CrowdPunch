using CrowdPunch.Components;
using CrowdPunch.Utilities;
using Unity.Collections;
using CrowdPunch.Systems.AI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Movement
{
    /// <summary>
    /// Applies enemy movement intent to Unity Physics velocity.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(GamePrePhysicsGroup))]
    [UpdateAfter(typeof(EnemyChaseSystem))]
    [UpdateAfter(typeof(RangedEnemyPositioningSystem))]
    [UpdateAfter(typeof(EnemyNavigationSystem))]
    [UpdateBefore(typeof(PunchDetectionSystem))]
    public partial struct EnemyMovementSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<Enemy>();
            state.RequireForUpdate<ArenaBounds>();
            state.RequireForUpdate<PhysicsVelocity>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            ArenaBounds arenaBounds = SystemAPI.GetSingleton<ArenaBounds>();

            var warnings = new NativeList<float4>(Allocator.TempJob);
            // INFO-006: once the warning elapses, its activation can wait for clearance
            // without holding the same enemy that needs to move out of the reserved area.
            foreach (var (warning, movement) in SystemAPI.Query<RefRO<EnemySpawnWarning>, RefRO<EnemyMovementSettings>>()
                         .WithOptions(EntityQueryOptions.IncludeDisabledEntities))
                if (warning.ValueRO.SecondsRemaining > 0f)
                    warnings.Add(new float4(warning.ValueRO.Position, EnemySpawnSpacing.Minimum(movement.ValueRO)));

            state.Dependency = new EnemyMovementJob
            {
                Armors = SystemAPI.GetComponentLookup<EnemyArmor>(true),
                SporellaBursts = SystemAPI.GetComponentLookup<SporellaNormalBurst>(true),
                MushroomShooters = SystemAPI.GetComponentLookup<MushroomShooterSettings>(true),
                RangedAttacks = SystemAPI.GetComponentLookup<RangedAttackState>(true),
                Owners = SystemAPI.GetComponentLookup<EnemyWaveOwnership>(true),
                Rooms = SystemAPI.GetComponentLookup<BarricadeRoom>(true),
                PillarMembers = SystemAPI.GetComponentLookup<PillarCrowdMember>(true),
                Pillars = SystemAPI.GetComponentLookup<FallingPillar>(true),
                PillarSettings = SystemAPI.GetComponentLookup<PillarTuning>(true),
                DinoBosses = SystemAPI.GetComponentLookup<DinoBoss>(true),
                DinoSettings = SystemAPI.GetComponentLookup<DinoTuning>(true),
                Warnings = warnings.AsDeferredJobArray(),
                Now = SystemAPI.Time.ElapsedTime,
                ArenaBounds = arenaBounds,
                DeltaTime = SystemAPI.Time.DeltaTime
            }.ScheduleParallel(state.Dependency);
            state.Dependency = warnings.Dispose(state.Dependency);
        }

        [BurstCompile]
        [WithAll(typeof(Enemy))]
        [WithNone(typeof(SnakeSegment))]
        [WithOptions(EntityQueryOptions.IgnoreComponentEnabledState)]
        private partial struct EnemyMovementJob : IJobEntity
        {
            [Unity.Collections.ReadOnly] public ComponentLookup<EnemyArmor> Armors;
            [ReadOnly] public ComponentLookup<SporellaNormalBurst> SporellaBursts;
            [ReadOnly] public ComponentLookup<MushroomShooterSettings> MushroomShooters;
            [ReadOnly] public ComponentLookup<RangedAttackState> RangedAttacks;
            [Unity.Collections.ReadOnly] public ComponentLookup<EnemyWaveOwnership> Owners;
            [Unity.Collections.ReadOnly] public ComponentLookup<BarricadeRoom> Rooms;
            [Unity.Collections.ReadOnly] public ComponentLookup<PillarCrowdMember> PillarMembers;
            [Unity.Collections.ReadOnly] public ComponentLookup<FallingPillar> Pillars;
            [Unity.Collections.ReadOnly] public ComponentLookup<PillarTuning> PillarSettings;
            [Unity.Collections.ReadOnly] public ComponentLookup<DinoBoss> DinoBosses;
            [Unity.Collections.ReadOnly] public ComponentLookup<DinoTuning> DinoSettings;
            [ReadOnly] public NativeArray<float4> Warnings;
            public double Now;
            public ArenaBounds ArenaBounds;
            public float DeltaTime;

            private void Execute(
                Entity entity,
                ref PhysicsVelocity physicsVelocity,
                ref PhysicsMass physicsMass,
                EnabledRefRO<RespawnRequest> respawnRequest,
                in RespawnRequest respawnState,
                in EnemyLaunchState launchState,
                in LocalTransform transform,
                in DesiredMovement desiredMovement,
                in EnemyMovementSettings movementSettings)
            {
                physicsMass.InverseInertia.x = 0f;
                physicsMass.InverseInertia.z = 0f;
                physicsVelocity.Angular.x = 0f;
                physicsVelocity.Angular.z = 0f;

                if (respawnRequest.ValueRO)
                {
                    if (respawnState.IsPooled != 0)
                    {
                        physicsVelocity.Linear = float3.zero;
                    }

                    return;
                }

                if (launchState.Phase != EnemyLaunchPhase.Active
                    || Armors.HasComponent(entity) && Now < Armors[entity].StaggerUntil)
                {
                    return;
                }

                if ((MushroomShooters.HasComponent(entity)
                        && RangedAttacks[entity].Phase is RangedAttackPhase.WindUp or RangedAttackPhase.FiringInPlace)
                    || (SporellaBursts.TryGetComponent(entity, out var burst)
                        && (burst.ShotsRemaining > 0 || RangedAttacks[entity].Phase == RangedAttackPhase.FiringInPlace)))
                {
                    physicsVelocity.Linear.xz = float2.zero;
                    return;
                }

                float2 currentVelocity = physicsVelocity.Linear.xz;
                float2 targetVelocity;
                float acceleration;

                if (desiredMovement.Speed <= 0f || math.lengthsq(desiredMovement.Direction) <= 0.0001f)
                {
                    targetVelocity = float2.zero;
                    acceleration = movementSettings.BrakingAcceleration;
                }
                else
                {
                    float3 direction = math.normalizesafe(desiredMovement.Direction);
                    targetVelocity = direction.xz * desiredMovement.Speed;
                    acceleration = movementSettings.Acceleration;
                }

                // Slow the motor before a reserved spawn circle. Launched/recovering bodies
                // returned above still obey physics, and activation waits for them to clear.
                for (int i = 0; i < Warnings.Length; i++)
                {
                    float2 limited = EnemySpawnSpacing.LimitApproachVelocity(transform.Position.xz, targetVelocity,
                        Warnings[i].xz, math.max(EnemySpawnSpacing.Minimum(movementSettings), Warnings[i].w),
                        movementSettings.BrakingAcceleration);
                    if (math.distancesq(limited, targetVelocity) > .000001f)
                        acceleration = movementSettings.BrakingAcceleration;
                    targetVelocity = limited;
                }

                bool hasRoom = BarricadeRoomMovement.TryGetRoom(entity, Owners, Rooms, out var room);
                ArenaBounds roomBounds = hasRoom ? BarricadeRoomMovement.Bounds(room) : default;
                if (hasRoom) targetVelocity = BarricadeRoomMovement.LimitTargetVelocity(transform.Position, targetVelocity,
                    roomBounds, movementSettings.BrakingAcceleration);
                physicsVelocity.Linear.xz = MoveTowards(
                    currentVelocity,
                    targetVelocity,
                    math.max(0f, acceleration) * DeltaTime);

                if (hasRoom)
                {
                    physicsVelocity.Linear.xz = BarricadeRoomMovement.RemoveOutwardVelocity(
                        transform.Position, physicsVelocity.Linear.xz, roomBounds);
                }
                else if (IsWandering(desiredMovement, movementSettings))
                {
                    physicsVelocity.Linear.xz = RemoveOutwardBoundaryVelocity(transform.Position, physicsVelocity.Linear.xz);
                }
                if(PillarMembers.HasComponent(entity))
                {
                    Entity pillar=PillarMembers[entity].Pillar;
                    if(Pillars.HasComponent(pillar) && DinoSettings.HasComponent(Pillars[pillar].Boss))
                    {
                        var p=Pillars[pillar]; var t=DinoSettings[p.Boss];
                        if(Initialization.PillarCrowdPlacement.Needed(p,DinoBosses[p.Boss],t))
                            physicsVelocity.Linear.xz=PillarCrowdBoundary.RemoveOutwardVelocity(transform.Position.xz,
                                PillarSettings[pillar].InitialPosition.xz,t.PillarCrowdRadius,physicsVelocity.Linear.xz);
                    }
                }
            }

            private static float2 MoveTowards(float2 current, float2 target, float maxDelta)
            {
                float2 delta = target - current;
                float distance = math.length(delta);

                if (distance <= maxDelta || distance <= 0.0001f)
                {
                    return target;
                }

                return current + delta / distance * maxDelta;
            }

            private static bool IsWandering(DesiredMovement desiredMovement, EnemyMovementSettings movementSettings)
            {
                return desiredMovement.Speed > 0f
                    && math.abs(desiredMovement.Speed - movementSettings.WanderSpeed) <= 0.001f;
            }

            private float2 RemoveOutwardBoundaryVelocity(float3 position, float2 velocity)
            {
                float2 positionXZ = position.xz;
                float2 center = ArenaBounds.Center.xz;
                float2 extents = math.max(ArenaBounds.Extents.xz, new float2(0f));
                float2 min = center - extents;
                float2 max = center + extents;

                if (positionXZ.x <= min.x && velocity.x < 0f)
                {
                    velocity.x = 0f;
                }
                else if (positionXZ.x >= max.x && velocity.x > 0f)
                {
                    velocity.x = 0f;
                }

                if (positionXZ.y <= min.y && velocity.y < 0f)
                {
                    velocity.y = 0f;
                }
                else if (positionXZ.y >= max.y && velocity.y > 0f)
                {
                    velocity.y = 0f;
                }

                return velocity;
            }
        }
    }

}
