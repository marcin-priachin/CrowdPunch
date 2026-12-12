using CrowdPunch.Components;
using CrowdPunch.Utilities;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Lifetime
{
    /// <summary>
    /// Returns invalid enemies to spawn positions instead of destroying them.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(OutOfBoundsSystem))]
    [UpdateAfter(typeof(DefeatedEnemyLifecycleSystem))]
    public partial struct EnemyRespawnSystem : ISystem
    {
        private const double RespawnDelaySeconds = 5d;
        private const float PoolSpeedThreshold = 0.75f;
        private const float PendingPoolBrakingAcceleration = 18f;
        private const float DefeatSlideDrag = 12f;
        private const float DefeatSlideStopSpeed = .05f;
        // This project simulates world 0 only. Reserve this unsimulated index for pooled bodies.
        private const uint PooledPhysicsWorldIndex = uint.MaxValue;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<RespawnRequest>();
            state.RequireForUpdate<ArenaBounds>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            double elapsedTime = SystemAPI.Time.ElapsedTime;
            NativeList<EnemySpawnSpacing.Occupant> spacing = default;
            NativeList<GroundHazard> groundHazards = default;
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            ArenaBounds arenaBounds = SystemAPI.GetSingleton<ArenaBounds>();
            bool hasFloor = SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var floor);
            PlayerSnapshot playerSnapshot = SystemAPI.HasSingleton<PlayerSnapshot>()
                ? SystemAPI.GetSingleton<PlayerSnapshot>()
                : default;
            var waveSequences = SystemAPI.GetComponentLookup<EnemyWaveSequence>(true);

            foreach ((RefRW<RespawnRequest> respawnRequest,
                         RefRW<LocalTransform> transform,
                         RefRW<Health> health,
                         RefRW<HealthBar> healthBar,
                         RefRW<EnemyDamageState> damageState,
                         RefRO<EnemyRespawnSettings> respawnSettings,
                         RefRW<PhysicsVelocity> physicsVelocity,
                         Entity enemy) in
                     SystemAPI.Query<RefRW<RespawnRequest>,
                             RefRW<LocalTransform>,
                             RefRW<Health>,
                             RefRW<HealthBar>,
                             RefRW<EnemyDamageState>,
                             RefRO<EnemyRespawnSettings>,
                             RefRW<PhysicsVelocity>>()
                         .WithAll<Enemy>()
                         .WithEntityAccess())
            {
                SystemAPI.SetComponent(enemy, new DesiredMovement());

                if (respawnRequest.ValueRO.IsPooled == 0)
                {
                    // Maintain the grounded defeat animation and slide with contacts suspended.
                    if (SystemAPI.HasComponent<EnemyGroundConstraint>(enemy))
                    {
                        var ground = SystemAPI.GetComponentRW<EnemyGroundConstraint>(enemy);
                        if (ground.ValueRO.HasGround != 0)
                        {
                            ground.ValueRW.SnapRequested = 1;
                            EnemyGroundProjection.Apply(ref ground.ValueRW, ref transform.ValueRW, ref physicsVelocity.ValueRW);
                        }
                    }

                    if (elapsedTime < respawnRequest.ValueRO.PoolNotBefore
                        && SystemAPI.HasComponent<AlienSpikeTuning>(enemy))
                    {
                        float2 slide = physicsVelocity.ValueRO.Linear.xz * math.exp(-DefeatSlideDrag * SystemAPI.Time.DeltaTime);
                        physicsVelocity.ValueRW.Linear.xz = math.lengthsq(slide) <= DefeatSlideStopSpeed * DefeatSlideStopSpeed
                            ? float2.zero : slide;
                    }
                    if (elapsedTime < respawnRequest.ValueRO.PoolNotBefore
                        || (respawnRequest.ValueRO.WaitForDefeatAnimation != 0
                            && DefeatedEnemyLifecycleSystem.TryGetDefeatPlayback(state.EntityManager, enemy, out var playback)
                            && playback.DefeatFinished == 0)
                        || !IsReadyToPool(
                            elapsedTime,
                            respawnRequest.ValueRO,
                            SystemAPI.IsComponentEnabled<KnockbackRecovery>(enemy),
                            ref physicsVelocity.ValueRW,
                            SystemAPI.Time.DeltaTime))
                    {
                        continue;
                    }

                    float3 lastPosition = transform.ValueRO.Position;
                    transform.ValueRW.Position = GetPoolPosition(arenaBounds);
                    physicsVelocity.ValueRW = default;
                    health.ValueRW.Current = health.ValueRO.Max;
                    healthBar.ValueRW.Normalized = health.ValueRO.Normalized;
                    damageState.ValueRW = default;
                    var lifetime = SystemAPI.GetComponent<EnemyLifetime>(enemy);
                    lifetime.Generation++;
                    if (lifetime.Generation == 0) lifetime.Generation = 1;
                    SystemAPI.SetComponent(enemy, lifetime);
                    if (SystemAPI.HasComponent<DragonFlameState>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, new DragonFlameState());
                        SystemAPI.GetBuffer<DragonFlameClock>(enemy).Clear();
                    }
                    if (SystemAPI.HasComponent<TrailEmitter>(enemy))
                        SystemAPI.SetComponent(enemy, new TrailEmitter { OrbitSign = 1,
                            ReverseRemaining = SystemAPI.GetComponent<TrailSettings>(enemy).ReversalInterval });
                    if (SystemAPI.HasComponent<EnemyContactAttemptState>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, new EnemyContactAttemptState());
                    }
                    if (SystemAPI.HasComponent<EnemyCrowdAssignment>(enemy))
                        SystemAPI.SetComponent(enemy, new EnemyCrowdAssignment());
                    if (SystemAPI.HasComponent<EnemySurroundAssignment>(enemy))
                        SystemAPI.SetComponent(enemy, new EnemySurroundAssignment());
                    if (SystemAPI.HasComponent<DirectContactPursuit>(enemy))
                        SystemAPI.SetComponentEnabled<DirectContactPursuit>(enemy, false);
                    if (SystemAPI.HasComponent<WizardCastState>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, new WizardCastState { Remaining = SystemAPI.GetComponent<WizardSettings>(enemy).Cooldown,
                            RandomState = math.max(1u, SystemAPI.GetComponent<WizardCastState>(enemy).RandomState) });
                        SystemAPI.GetBuffer<WizardIncomingImpactHistory>(enemy).Clear();
                    }
                    if (SystemAPI.HasComponent<RangedAttackState>(enemy))
                    {
                        RangedEnemySettings rangedSettings = SystemAPI.GetComponent<RangedEnemySettings>(enemy);
                        SystemAPI.SetComponent(enemy, new RangedAttackState
                        {
                            Phase = RangedAttackPhase.InitialDelay,
                            SecondsRemaining = math.max(0f, rangedSettings.InitialAttackDelay)
                                + GetRangedInitialDelayVariation(enemy, rangedSettings.InitialDelayVariation)
                        });
                    }
                    if (SystemAPI.HasComponent<RangedPositioningState>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, new RangedPositioningState
                        {
                            Mode = RangedPositioningMode.Hold
                        });
                    }
                    SystemAPI.GetBuffer<CollisionDamageHistory>(enemy).Clear();
                    if (SystemAPI.HasBuffer<MushroomBeamImpact>(enemy)) SystemAPI.GetBuffer<MushroomBeamImpact>(enemy).Clear();
                    if (SystemAPI.HasBuffer<MushroomBodyHit>(enemy)) SystemAPI.GetBuffer<MushroomBodyHit>(enemy).Clear();
                    if (SystemAPI.HasBuffer<SporellaImpactHistory>(enemy))
                    {
                        SystemAPI.GetBuffer<SporellaImpactHistory>(enemy).Clear();
                        SystemAPI.SetComponent(enemy, default(SporellaImpactBurst));
                        SystemAPI.SetComponent(enemy, default(SporellaNormalBurst));
                    }
                    if (SystemAPI.HasBuffer<AlienSpikeBurstHistory>(enemy))
                    {
                        SystemAPI.GetBuffer<AlienSpikeBurstHistory>(enemy).Clear();
                        SystemAPI.GetBuffer<AlienSpikeBurst>(enemy).Clear();
                        SystemAPI.SetComponent(enemy, new AlienSpikeVolley
                        {
                            Remaining = SystemAPI.GetComponent<AlienSpikeTuning>(enemy).Cooldown
                        });
                    }
                    if (SystemAPI.HasComponent<EnemyArmor>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, EnemyArmor.Fresh);
                        SystemAPI.GetBuffer<ArmorHitHistory>(enemy).Clear();
                    }
                    if (SystemAPI.HasComponent<EnemyImpactFeedback>(enemy))
                    {
                        var feedback = new EnemyImpactFeedback
                        {
                            ObjectImpact = SystemAPI.GetComponent<EnemyImpactFeedback>(enemy).ObjectImpact
                        };
                        if (SystemAPI.HasComponent<EnemyLaunchState>(enemy)
                            && SystemAPI.GetComponent<EnemyLaunchState>(enemy).Phase == EnemyLaunchPhase.Defeated
                            && math.all(math.isfinite(lastPosition)))
                        {
                            if (hasFloor && math.abs(lastPosition.y - floor.SurfaceHeight) < 3f) lastPosition.y = floor.SurfaceHeight;
                            feedback.DefeatDustPosition = lastPosition;
                            feedback.DefeatDustSize = math.clamp(transform.ValueRO.Scale, .75f, 1.8f);
                        }
                        SystemAPI.SetComponent(enemy, feedback);
                    }
                    Combat.CommittedLaunchPlan.Reset(state.EntityManager, enemy);
                    if (SystemAPI.HasComponent<EnemyLaunchState>(enemy))
                    {
                        uint continuousFlight = SystemAPI.GetComponent<EnemyLaunchState>(enemy).ContinuousFlight;
                        SystemAPI.SetComponent(enemy, new EnemyLaunchState
                        {
                            Phase = EnemyLaunchPhase.Active,
                            // Incoming Wizard-zone deduplication must distinguish later flights of a pooled source.
                            ContinuousFlight = continuousFlight
                        });
                    }
                    if (SystemAPI.HasComponent<ExplosiveEnemyState>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, new ExplosiveEnemyState());
                    }
                    if (SystemAPI.HasComponent<DasherState>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, new DasherState { Phase = DasherPhase.Positioning });
                        SystemAPI.GetBuffer<DasherHitHistory>(enemy).Clear();
                    }
                    if (SystemAPI.HasComponent<ElitePunchState>(enemy))
                    {
                        ElitePunchSettings eliteSettings = SystemAPI.GetComponent<ElitePunchSettings>(enemy);
                        SystemAPI.SetComponent(enemy, new ElitePunchState
                        {
                            Phase = ElitePunchPhase.InitialDelay,
                            SecondsRemaining = math.max(0f, eliteSettings.InitialDelay),
                            RandomState = (uint)math.max(1, enemy.Index + 1)
                        });
                    }
                    if (SystemAPI.HasComponent<ElitePunchReservation>(enemy))
                        SystemAPI.SetComponent(enemy, new ElitePunchReservation());
                    if (SystemAPI.HasComponent<NavigationPathState>(enemy))
                    {
                        var navigation = SystemAPI.GetComponent<NavigationPathState>(enemy); navigation.Reset();
                        SystemAPI.SetComponent(enemy, navigation); SystemAPI.GetBuffer<NavigationWaypoint>(enemy).Clear();
                    }
                    if (SystemAPI.HasComponent<GroundHazardRoute>(enemy))
                    {
                        var route = SystemAPI.GetComponent<GroundHazardRoute>(enemy);
                        SystemAPI.SetComponent(enemy,new GroundHazardRoute { Version = route.Version + 1 });
                        SystemAPI.GetBuffer<GroundHazardWaypoint>(enemy).Clear();
                    }
                    respawnRequest.ValueRW.IsPooled = 1;
                    DefeatedEnemyColliderSystem.RestoreCollider(state.EntityManager, enemy, ref respawnRequest.ValueRW);
                    // Remove hidden bodies before the next build to avoid coincident pooled contacts.
                    if (state.EntityManager.HasComponent<PhysicsWorldIndex>(enemy))
                        commands.SetSharedComponent(enemy, new PhysicsWorldIndex(PooledPhysicsWorldIndex));
                    respawnRequest.ValueRW.RespawnAt = respawnSettings.ValueRO.Enabled != 0
                        ? elapsedTime + RespawnDelaySeconds
                        : double.MaxValue;
                    if (SystemAPI.HasComponent<BossCrowdMember>(enemy) && respawnSettings.ValueRO.Enabled != 0)
                        respawnRequest.ValueRW.RespawnAt=elapsedTime+SystemAPI.GetComponent<BossCrowdMember>(enemy).ReplenishDelay;
                    if (SystemAPI.HasComponent<BarricadeCrowdMember>(enemy) && respawnSettings.ValueRO.Enabled != 0)
                        respawnRequest.ValueRW.RespawnAt = elapsedTime + SystemAPI.GetComponent<Barricade>(SystemAPI.GetComponent<BarricadeCrowdMember>(enemy).Barricade).ReplenishDelay;
                    DisableTransientState(ref state, enemy);
                }

                if (elapsedTime < respawnRequest.ValueRO.RespawnAt)
                {
                    physicsVelocity.ValueRW = default;
                    transform.ValueRW.Position = GetPoolPosition(arenaBounds);
                    continue;
                }

                bool eliteWaveMember = SystemAPI.HasComponent<EliteWaveReplenishment>(enemy);
                bool replenishes = eliteWaveMember || SystemAPI.HasComponent<BossCrowdMember>(enemy)
                    || SystemAPI.HasComponent<BarricadeCrowdMember>(enemy);
                bool canReplenish = respawnSettings.ValueRO.Enabled != 0;
                if (canReplenish && eliteWaveMember && SystemAPI.HasComponent<EnemyWaveOwnership>(enemy))
                {
                    // The last elite can be counted after this tick's replenishment permissions were set.
                    var ownership = SystemAPI.GetComponent<EnemyWaveOwnership>(enemy);
                    if (waveSequences.TryGetComponent(ownership.Sequence, out var sequence)
                        && sequence.RunGeneration == ownership.RunGeneration && sequence.UndefeatedCount == 0)
                        canReplenish = false;
                }
                if (replenishes && !canReplenish)
                {
                    respawnRequest.ValueRW.RespawnAt = double.MaxValue;
                    physicsVelocity.ValueRW = default;
                    transform.ValueRW.Position = GetPoolPosition(arenaBounds);
                    continue;
                }

                if (!spacing.IsCreated)
                {
                    spacing = EnemySpawnSpacing.Capture(state.EntityManager);
                    groundHazards = GroundHazardSpawnClearance.Capture(state.EntityManager);
                }

                uint seed = (uint)math.max(1, enemy.Index + 1)
                    ^ ((uint)math.max(1, enemy.Version + 1) * 747796405u)
                    ^ ((uint)math.max(1, (int)math.round((float)elapsedTime * 1000f)) * 2891336453u);
                Random random = Random.CreateFromIndex(seed);

                var grid = SystemAPI.HasSingleton<NavigationGrid>() ? SystemAPI.GetSingleton<NavigationGrid>() : default;
                float radius = SystemAPI.HasComponent<NavigationAgent>(enemy) ? SystemAPI.GetComponent<NavigationAgent>(enemy).Radius : .5f;
                var spawnBounds = arenaBounds;
                if (grid.Data.IsCreated)
                {
                    ref var data = ref grid.Data.Value; int cls = NavigationGeometry.ClearanceClass(ref data, radius);
                    if (cls < 0) { respawnRequest.ValueRW.RespawnAt = elapsedTime + 3; continue; }
                    spawnBounds.Extents.xz = math.max(new float2(0), spawnBounds.Extents.xz - data.Radii[cls] - data.CellSize * .5f);
                }
                float3 respawnPosition = default; bool foundPosition = false;
                for (int attempt = 0; attempt < 32; attempt++)
                {
                    respawnPosition = GetRespawnPosition(ref random, spawnBounds, playerSnapshot);
                    if (SystemAPI.HasSingleton<ArenaGroundPlane>() && SystemAPI.HasSingleton<PhysicsWorldSingleton>()
                        && !EnemyGroundSpawnClearance.IsClear(SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld,
                            respawnPosition, radius, SystemAPI.GetSingleton<ArenaGroundPlane>().SurfaceHeight)) continue;
                    if (EnemySpawnSpacing.IsClear(respawnPosition, EnemySpawnSpacing.Minimum(SystemAPI.GetComponent<EnemyMovementSettings>(enemy)), spacing, enemy)
                        && NavigationGeometry.SpawnAllowed(grid, respawnPosition.xz, radius) &&
                        GroundHazardGeometry.Clear(groundHazards.AsArray(), respawnPosition.xz, respawnPosition.xz, radius)) { foundPosition = true; break; }
                }
                if (!foundPosition) { respawnRequest.ValueRW.RespawnAt = elapsedTime + 1; continue; }
                if ((SystemAPI.HasComponent<BossCrowdMember>(enemy) || SystemAPI.HasComponent<BarricadeCrowdMember>(enemy))
                    && (!SystemAPI.HasSingleton<PhysicsWorldSingleton>()
                    || !BossCrowdPlacement.TryFind(state.EntityManager,enemy,SystemAPI.GetSingleton<PhysicsWorldSingleton>(),
                        playerSnapshot,grid,ref random,out respawnPosition)))
                { respawnRequest.ValueRW.RespawnAt=elapsedTime+1; continue; }
                if (!EnemySpawnSpacing.IsClear(respawnPosition, EnemySpawnSpacing.Minimum(SystemAPI.GetComponent<EnemyMovementSettings>(enemy)), spacing, enemy)
                    || !GroundHazardGeometry.Clear(groundHazards.AsArray(), respawnPosition.xz, respawnPosition.xz, radius))
                { respawnRequest.ValueRW.RespawnAt = elapsedTime + 1; continue; }
                spacing.Add(new EnemySpawnSpacing.Occupant { Entity = enemy, Position = respawnPosition,
                    MinimumDistance = EnemySpawnSpacing.Minimum(SystemAPI.GetComponent<EnemyMovementSettings>(enemy)) });
                transform.ValueRW.Position = respawnPosition;
                SystemAPI.SetComponent(enemy, new EnemyGroundConstraint());
                physicsVelocity.ValueRW = default;
                RestoreEliteWaveOwnership(ref state, enemy);
                respawnRequest.ValueRW = default;
                SystemAPI.SetComponentEnabled<RespawnRequest>(enemy, false);
                if (state.EntityManager.HasComponent<PhysicsWorldIndex>(enemy))
                    commands.SetSharedComponent(enemy, new PhysicsWorldIndex());
                Initialization.EnemySpawnInitialization.QueueWarning(commands, enemy, respawnPosition, radius);
            }
            if (spacing.IsCreated) spacing.Dispose();
            if (groundHazards.IsCreated) groundHazards.Dispose();
            commands.Playback(state.EntityManager);
        }

        private void RestoreEliteWaveOwnership(ref SystemState state, Entity enemy)
        {
            EntityManager entityManager = state.EntityManager;
            if ((!entityManager.HasComponent<EliteWaveReplenishment>(enemy) && !entityManager.HasComponent<BossCrowdMember>(enemy) && !entityManager.HasComponent<BarricadeCrowdMember>(enemy))
                || !entityManager.HasComponent<EnemyWaveOwnership>(enemy))
                return;

            EnemyWaveOwnership ownership = entityManager.GetComponentData<EnemyWaveOwnership>(enemy);
            if (ownership.DefeatCounted == 0
                || !entityManager.HasComponent<EnemyWaveSequence>(ownership.Sequence))
                return;

            EnemyWaveSequence sequence = entityManager.GetComponentData<EnemyWaveSequence>(ownership.Sequence);
            if (ownership.RunGeneration != sequence.RunGeneration)
                return;

            ownership.DefeatCounted = 0;
            sequence.UndefeatedCount++;
            if (ownership.WaveIndex == sequence.CurrentWaveIndex && sequence.DefeatedCount > 0)
                sequence.DefeatedCount--;
            entityManager.SetComponentData(enemy, ownership);
            entityManager.SetComponentData(ownership.Sequence, sequence);
        }

        private static bool IsReadyToPool(
            double elapsedTime,
            RespawnRequest respawnRequest,
            bool isRecoveringFromKnockback,
            ref PhysicsVelocity physicsVelocity,
            float deltaTime)
        {
            if (elapsedTime >= respawnRequest.ForcePoolAt)
            {
                return true;
            }

            if (isRecoveringFromKnockback)
            {
                return false;
            }

            float2 horizontalVelocity = physicsVelocity.Linear.xz;
            float speed = math.length(horizontalVelocity);
            if (speed <= PoolSpeedThreshold)
            {
                physicsVelocity.Linear.xz = float2.zero;
                return true;
            }

            float nextSpeed = math.max(0f, speed - PendingPoolBrakingAcceleration * deltaTime);
            physicsVelocity.Linear.xz = horizontalVelocity / math.max(0.0001f, speed) * nextSpeed;

            return false;
        }

        private void DisableTransientState(ref SystemState state, Entity enemy)
        {
            if (SystemAPI.HasComponent<EnemySpawnAnimation>(enemy))
                SystemAPI.SetComponentEnabled<EnemySpawnAnimation>(enemy, false);
            if (SystemAPI.HasComponent<DamageRequest>(enemy))
            {
                SystemAPI.SetComponentEnabled<DamageRequest>(enemy, false);
            }

            if (SystemAPI.HasComponent<DeathRequest>(enemy))
            {
                SystemAPI.SetComponentEnabled<DeathRequest>(enemy, false);
            }

            if (SystemAPI.HasComponent<ExternalImpulse>(enemy))
            {
                SystemAPI.SetComponentEnabled<ExternalImpulse>(enemy, false);
            }

            if (SystemAPI.HasComponent<EnemyHealthBarVisibility>(enemy))
            {
                SystemAPI.SetComponentEnabled<EnemyHealthBarVisibility>(enemy, false);
            }

            if (SystemAPI.HasComponent<KnockbackRecovery>(enemy))
            {
                SystemAPI.SetComponentEnabled<KnockbackRecovery>(enemy, false);
            }

            if (SystemAPI.HasComponent<ExplosiveDetonationRequest>(enemy))
            {
                SystemAPI.SetComponentEnabled<ExplosiveDetonationRequest>(enemy, false);
            }
        }

        private static float3 GetPoolPosition(ArenaBounds arenaBounds)
        {
            return arenaBounds.Center - new float3(0f, math.max(25f, arenaBounds.Extents.y + 25f), 0f);
        }

        private static float GetRangedInitialDelayVariation(Entity enemy, float maximumVariation)
        {
            uint seed = (uint)math.max(1, enemy.Index + 1) * 747796405u;
            float normalized = (seed & 0x00ffffffu) / 16777216f;
            return normalized * math.max(0f, maximumVariation);
        }

        private static float3 GetRespawnPosition(ref Random random, ArenaBounds arenaBounds, PlayerSnapshot playerSnapshot)
        {
            float2 center = arenaBounds.Center.xz;
            float2 extents = math.max(arenaBounds.Extents.xz, new float2(0f));
            float playerAvoidDistance = math.max(6f, playerSnapshot.Radius + 5f);
            float playerAvoidDistanceSq = playerAvoidDistance * playerAvoidDistance;

            for (int attempt = 0; attempt < 12; attempt++)
            {
                float3 position = GetRandomEdgePosition(ref random, arenaBounds.Center.y, center, extents);
                if (!playerSnapshot.IsAvailable
                    || math.distancesq(position.xz, playerSnapshot.Position.xz) >= playerAvoidDistanceSq)
                {
                    return position;
                }
            }

            return GetFarthestEdgePosition(arenaBounds.Center.y, center, extents, playerSnapshot);
        }

        private static float3 GetRandomEdgePosition(ref Random random, float y, float2 center, float2 extents)
        {
            int edge = random.NextInt(0, 4);
            float x = random.NextFloat(center.x - extents.x, center.x + extents.x);
            float z = random.NextFloat(center.y - extents.y, center.y + extents.y);

            if (edge == 0)
            {
                x = center.x - extents.x;
            }
            else if (edge == 1)
            {
                x = center.x + extents.x;
            }
            else if (edge == 2)
            {
                z = center.y - extents.y;
            }
            else
            {
                z = center.y + extents.y;
            }

            return new float3(x, y, z);
        }

        private static float3 GetFarthestEdgePosition(float y, float2 center, float2 extents, PlayerSnapshot playerSnapshot)
        {
            if (!playerSnapshot.IsAvailable)
            {
                return new float3(center.x + extents.x, y, center.y);
            }

            float3 bestPosition = new float3(center.x + extents.x, y, center.y);
            float bestDistanceSq = math.distancesq(bestPosition.xz, playerSnapshot.Position.xz);

            float3 candidate = new float3(center.x - extents.x, y, center.y);
            SelectFarthest(candidate, playerSnapshot.Position.xz, ref bestPosition, ref bestDistanceSq);

            candidate = new float3(center.x, y, center.y + extents.y);
            SelectFarthest(candidate, playerSnapshot.Position.xz, ref bestPosition, ref bestDistanceSq);

            candidate = new float3(center.x, y, center.y - extents.y);
            SelectFarthest(candidate, playerSnapshot.Position.xz, ref bestPosition, ref bestDistanceSq);

            return bestPosition;
        }

        private static void SelectFarthest(float3 candidate, float2 playerPosition, ref float3 bestPosition, ref float bestDistanceSq)
        {
            float distanceSq = math.distancesq(candidate.xz, playerPosition);
            if (distanceSq > bestDistanceSq)
            {
                bestPosition = candidate;
                bestDistanceSq = distanceSq;
            }
        }
    }
}
