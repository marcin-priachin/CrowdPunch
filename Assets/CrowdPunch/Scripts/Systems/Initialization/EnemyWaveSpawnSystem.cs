using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Utilities;
using CrowdPunch.Systems.Groups;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using UnityEngine;
using MathematicsRandom = Unity.Mathematics.Random;

namespace CrowdPunch.Systems.Initialization
{
    /// <summary>Owns wave timing, deterministic allocation, safe placement, and sequence progression.</summary>
    [UpdateInGroup(typeof(GamePrePhysicsGroup))]
    public partial struct EnemyWaveSpawnSystem : ISystem
    {
        private EntityQuery supplyQuery;

        public void OnCreate(ref SystemState state)
        {
            supplyQuery = new EntityQueryBuilder(Allocator.Temp)
                .WithAll<EnemyWaveOwnership, EnemyLaunchState, Health, EnemyTier>()
                .WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build(ref state);
            state.RequireForUpdate<EnemyWaveSequence>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            NavigationGrid navigationGrid = SystemAPI.HasSingleton<NavigationGrid>() ? SystemAPI.GetSingleton<NavigationGrid>() : default;
            double now = SystemAPI.Time.ElapsedTime;
            PhysicsWorldSingleton physicsWorld = SystemAPI.GetSingleton<PhysicsWorldSingleton>();
            PlayerSnapshot player = SystemAPI.HasSingleton<PlayerSnapshot>() ? SystemAPI.GetSingleton<PlayerSnapshot>() : default;
            int rejectedNavigation = 0;
            NativeList<float4> occupiedEnemies = default;
            NativeList<EnemySpawnSpacing.Occupant> spacing = default;
            using var commands = new EntityCommandBuffer(Allocator.Temp);

            foreach ((RefRW<EnemyWaveSequence> sequenceReference,
                         DynamicBuffer<EnemyWaveDefinition> waves,
                         DynamicBuffer<EnemyWaveProfile> profiles,
                         DynamicBuffer<EnemyWaveEliteProfile> eliteProfiles,
                         DynamicBuffer<EnemyWaveSpawnRange> ranges,
                         Entity sequenceEntity) in
                     SystemAPI.Query<RefRW<EnemyWaveSequence>, DynamicBuffer<EnemyWaveDefinition>,
                             DynamicBuffer<EnemyWaveProfile>, DynamicBuffer<EnemyWaveEliteProfile>, DynamicBuffer<EnemyWaveSpawnRange>>()
                         .WithEntityAccess())
            {
                ref EnemyWaveSequence sequence = ref sequenceReference.ValueRW;
                if (SystemAPI.HasComponent<BarricadeRoom>(sequenceEntity)
                    && SystemAPI.GetComponent<BarricadeRoom>(sequenceEntity).Activated == 0) continue;
                if (SystemAPI.HasComponent<ProtectedPoint>(sequenceEntity) && SystemAPI.GetComponent<ProtectedPoint>(sequenceEntity).Failed) continue;
                bool bossOwned = SystemAPI.HasComponent<BossCrowdSequence>(sequenceEntity);
                bool barricadeOwned = SystemAPI.HasComponent<BarricadeCrowdSequence>(sequenceEntity);
                if (barricadeOwned)
                {
                    var wall = SystemAPI.GetComponent<BarricadeCrowdSequence>(sequenceEntity).Barricade;
                    if (!SystemAPI.HasComponent<Barricade>(wall) || SystemAPI.GetComponent<Barricade>(wall).HitsRemaining <= 0) continue;
                }
                if (bossOwned)
                {
                    var bossEntity=SystemAPI.GetComponent<BossCrowdSequence>(sequenceEntity).Encounter;
                    if (SystemAPI.HasComponent<FinaleSupply>(sequenceEntity) && SystemAPI.HasComponent<FinaleBoss>(bossEntity)
                        && SystemAPI.GetComponent<FinaleBoss>(bossEntity).Stage < SystemAPI.GetComponent<FinaleSupply>(sequenceEntity).MinimumStage) continue;
                    bool alive = SystemAPI.HasComponent<FinaleBoss>(bossEntity)
                        && SystemAPI.GetComponent<FinaleBoss>(bossEntity).Phase != FinalePhase.Defeated
                        || SystemAPI.HasComponent<BossEncounter>(bossEntity)
                        && SystemAPI.GetComponent<BossEncounter>(bossEntity).Cycle != BossCycle.Defeated
                        || SystemAPI.HasComponent<ChickenBoss>(bossEntity)
                        && SystemAPI.GetComponent<ChickenBoss>(bossEntity).Phase != ChickenPhase.Defeated
                        || SystemAPI.HasComponent<RollingBoss>(bossEntity)
                        && SystemAPI.GetComponent<RollingBoss>(bossEntity).Phase != RollingPhase.Defeated
                        || SystemAPI.HasComponent<DinoBoss>(bossEntity)
                        && SystemAPI.GetComponent<DinoBoss>(bossEntity).Phase != DinoPhase.Defeated;
                    if (!alive) continue;
                }
                if (sequence.Initialized == 0)
                {
                    InitializeSequence(commands, sequenceEntity, waves, ref sequence, now);
                    continue;
                }

                if (sequence.Phase == EnemyWaveRuntimePhase.Complete || sequence.Phase == EnemyWaveRuntimePhase.Invalid)
                    continue;

                EnemyWaveDefinition wave = waves[sequence.CurrentWaveIndex];
                if (sequence.Phase == EnemyWaveRuntimePhase.AwaitingActivation)
                {
                    if (bossOwned || barricadeOwned) continue; // Objective-owned crowds never complete by clearing enemies.
                    if (wave.AmmunitionSafeguard != 0 && now >= sequence.NextAmmunitionCheckAt)
                    {
                        sequence.NextAmmunitionCheckAt = now + .25d;
                        CaptureOccupancy(ref state, ref occupiedEnemies, ref spacing);
                        ArmoredAmmunitionSupply.TrySpawn(state.EntityManager, commands, sequenceEntity, ref sequence,
                            wave, ranges, physicsWorld, navigationGrid, player, occupiedEnemies, spacing);
                    }
                    if (wave.WizardAmmunitionSafeguard != 0)
                    {
                        using var supplyEnemies = supplyQuery.ToEntityArray(Allocator.Temp);
                        bool needed = ArmoredAmmunitionSupply.NeedsAmmunition(state.EntityManager, supplyEnemies, sequenceEntity,
                            sequence.RunGeneration, true, sequence.CurrentWaveIndex);
                        if (!needed) sequence.WizardSupplyAt = 0;
                        else if (sequence.WizardSupplyAt == 0) sequence.WizardSupplyAt = now + math.max(.001f, wave.WizardAmmunitionDelay);
                        else if (now >= sequence.WizardSupplyAt)
                        {
                            CaptureOccupancy(ref state, ref occupiedEnemies, ref spacing);
                            ArmoredAmmunitionSupply.TrySpawn(state.EntityManager, commands, sequenceEntity, ref sequence,
                                wave, ranges, physicsWorld, navigationGrid, player, occupiedEnemies, spacing, true);
                            sequence.WizardSupplyAt = now + math.max(.001f, wave.WizardAmmunitionDelay);
                        }
                    }
                    bool shouldAdvance;
                    if (wave.ActivationMode == (byte)EnemyWaveActivationMode.DurationElapsed)
                        shouldAdvance = now >= sequence.NextActionAt;
                    else if (wave.ActivationMode == (byte)EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated
                        || IsFinalDefeatWave(sequence, waves))
                        shouldAdvance = sequence.UndefeatedCount == 0;
                    else
                        shouldAdvance = sequence.DefeatedCount >= wave.TotalEnemyCount + wave.TotalEliteCount + sequence.AmmunitionSpawnedCount;
                    if (shouldAdvance && wave.WaitForPersistentHazards != 0)
                    {
                        foreach (var zone in SystemAPI.Query<RefRO<WizardZone>>())
                            if (zone.ValueRO.Sequence == sequenceEntity && zone.ValueRO.RunGeneration == sequence.RunGeneration &&
                                zone.ValueRO.WaveIndex <= sequence.CurrentWaveIndex && now < zone.ValueRO.ExpiresAt) shouldAdvance = false;
                    }
                    if (shouldAdvance)
                    {
                        Debug.Log($"Wave {sequence.CurrentWaveIndex} activation condition satisfied " +
                                  $"(spawned {sequence.SpawnedCount}/{wave.TotalEnemyCount + wave.TotalEliteCount}, " +
                                  $"defeated {sequence.DefeatedCount}/{wave.TotalEnemyCount + wave.TotalEliteCount}); advancing.");
                        Advance(commands, sequenceEntity, waves, ref sequence, now);
                    }
                    continue;
                }

                if (sequence.Phase == EnemyWaveRuntimePhase.PreWaveDelay)
                {
                    if (now < sequence.NextActionAt) continue;
                    if (wave.IsValid == 0 || !HasParticipatingSpawnSpace(navigationGrid, wave, profiles, eliteProfiles, ranges))
                    {
                        Debug.LogError($"Wave sequence entity {sequenceEntity.Index}, wave {sequence.CurrentWaveIndex} has invalid data or no connected navigation spawn space for an authored profile, and has stopped without affecting other spawners.");
                        sequence.Phase = EnemyWaveRuntimePhase.Invalid;
                        continue;
                    }
                    if (wave.TotalEnemyCount == 0 && wave.TotalEliteCount == 0)
                    {
                        BeginAwaitingActivation(ref sequence, wave, now);
                    }
                    else
                    {
                        sequence.Phase = EnemyWaveRuntimePhase.Spawning;
                    }
                }

                if (sequence.Phase != EnemyWaveRuntimePhase.Spawning || now < sequence.NextActionAt) continue;
                int remainingElites = wave.TotalEliteCount - sequence.EliteSpawnedCount;
                int spawnedNormals = sequence.SpawnedCount - sequence.EliteSpawnedCount;
                int remainingNormals = math.max(0, wave.TotalEnemyCount - spawnedNormals);
                int remaining = remainingElites + remainingNormals;
                if (remaining <= 0) continue;
                int requested = wave.SpawnMode == (byte)EnemyWaveSpawnMode.AllAtOnce
                    ? remaining
                    : math.min(remaining, math.max(1, wave.BatchSize));
                CaptureOccupancy(ref state, ref occupiedEnemies, ref spacing);
                int spawned = SpawnBatch(commands, state.EntityManager, navigationGrid, physicsWorld, player, sequenceEntity, wave, profiles, eliteProfiles, ranges,
                    occupiedEnemies, spacing, ref sequence, requested, ref rejectedNavigation);

                if (sequence.SpawnedCount >= wave.TotalEnemyCount + wave.TotalEliteCount)
                {
                    Debug.Log($"Wave {sequence.CurrentWaveIndex} finished spawning " +
                              $"{sequence.SpawnedCount}/{wave.TotalEnemyCount + wave.TotalEliteCount} enemies; " +
                              $"awaiting {GetActivationDescription(wave)}.");
                    BeginAwaitingActivation(ref sequence, wave, now);
                }
                else
                {
                    if (spawned > 0 && wave.SpawnMode == (byte)EnemyWaveSpawnMode.Batched)
                        sequence.NextActionAt = now + math.max(0f, wave.BatchInterval);

                    if (spawned < requested && now >= sequence.NextPlacementWarningAt)
                    {
                        Debug.LogWarning($"Wave {sequence.CurrentWaveIndex} spawned {spawned}/{requested} requested enemies this update " +
                                         $"({sequence.SpawnedCount}/{wave.TotalEnemyCount + wave.TotalEliteCount} total). " +
                                         $"Safe placement or prefab initialization failed for the remaining enemies; pending enemies will retry.");
                        sequence.NextPlacementWarningAt = now + 5d;
                    }
                }
            }
            if (SystemAPI.HasSingleton<NavigationDiagnostics>())
            { var d = SystemAPI.GetSingleton<NavigationDiagnostics>(); d.RejectedSpawns += rejectedNavigation; SystemAPI.SetSingleton(d); }
            commands.Playback(state.EntityManager);
            if (spacing.IsCreated) spacing.Dispose();
            if (occupiedEnemies.IsCreated) occupiedEnemies.Dispose();
        }

        // All batches and ammunition suppliers in this tick append their reservations to the same lists.
        private void CaptureOccupancy(ref SystemState state, ref NativeList<float4> occupiedEnemies,
            ref NativeList<EnemySpawnSpacing.Occupant> spacing)
        {
            if (spacing.IsCreated) return;
            spacing = EnemySpawnSpacing.Capture(state.EntityManager);
            occupiedEnemies = new NativeList<float4>(Allocator.Temp);
            foreach (var (transform, clearance) in
                     SystemAPI.Query<RefRO<Unity.Transforms.LocalTransform>, RefRO<EnemySpawnClearance>>()
                         .WithAll<Enemy>().WithOptions(EntityQueryOptions.IncludeDisabledEntities))
                occupiedEnemies.Add(new float4(transform.ValueRO.Position, clearance.ValueRO.Value));
        }

        private static bool HasParticipatingSpawnSpace(NavigationGrid grid, EnemyWaveDefinition wave,
            DynamicBuffer<EnemyWaveProfile> profiles, DynamicBuffer<EnemyWaveEliteProfile> elites, DynamicBuffer<EnemyWaveSpawnRange> ranges)
        {
            if (!grid.Data.IsCreated) return true;
            if (wave.LinkedPairCount > 0 && !HasSpace(grid, wave.LinkedPairProfile.NavigationRadius, wave, ranges)) return false;
            for (int i = 0; i < wave.ProfileCount; i++)
            {
                var profile = profiles[wave.ProfileStart + i];
                if ((profile.MinimumCount > 0 || profile.Weight > 0) && !HasSpace(grid, profile.Profile.NavigationRadius, wave, ranges)) return false;
            }
            for (int i = 0; i < wave.EliteProfileCount; i++)
                if (elites[wave.EliteProfileStart + i].Count > 0 && !HasSpace(grid, elites[wave.EliteProfileStart + i].Profile.NavigationRadius, wave, ranges)) return false;
            return true;
        }
        private static bool HasSpace(NavigationGrid grid, float radius, EnemyWaveDefinition wave, DynamicBuffer<EnemyWaveSpawnRange> ranges)
        {
            ref var g = ref grid.Data.Value; int cls = NavigationGeometry.ClearanceClass(ref g, radius);
            int region = NavigationGeometry.Region(ref g, NavigationGeometry.Anchor(ref g, grid.ParticipationAnchor, cls), cls);
            if (region == 0) return false;
            for (int r = 0; r < wave.RangeCount; r++)
            {
                var range = ranges[wave.RangeStart + r]; var half = new float2(range.Width, range.Depth) * .5f;
                for (int cell = 0; cell < g.Size.x * g.Size.y; cell++)
                {
                    if (NavigationGeometry.Region(ref g, cell, cls) != region) continue;
                    float2 candidate = math.clamp(NavigationGeometry.Center(ref g, cell), range.Center.xz - half, range.Center.xz + half);
                    if (NavigationGeometry.SpawnAllowed(grid, candidate, radius)) return true;
                }
            }
            return false;
        }

        private static void BeginAwaitingActivation(ref EnemyWaveSequence sequence, EnemyWaveDefinition wave, double now)
        {
            sequence.Phase = EnemyWaveRuntimePhase.AwaitingActivation;
            if (wave.ActivationMode == (byte)EnemyWaveActivationMode.DurationElapsed)
                sequence.NextActionAt = now + math.max(0f, wave.Duration);
        }

        internal static bool IsFinalDefeatWave(in EnemyWaveSequence sequence, DynamicBuffer<EnemyWaveDefinition> waves)
        {
            int wave = sequence.CurrentWaveIndex;
            return sequence.Phase == EnemyWaveRuntimePhase.AwaitingActivation && wave >= 0
                && wave == waves.Length - 1
                && waves[wave].ActivationMode != (byte)EnemyWaveActivationMode.DurationElapsed;
        }

        private static string GetActivationDescription(EnemyWaveDefinition wave)
        {
            if (wave.ActivationMode == (byte)EnemyWaveActivationMode.DurationElapsed)
                return $"the {math.max(0f, wave.Duration):0.###}-second activation delay";
            if (wave.ActivationMode == (byte)EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated)
                return "all current and previous wave enemies to be defeated";
            return $"{wave.TotalEnemyCount + wave.TotalEliteCount} counted defeats";
        }

        private static void InitializeSequence(EntityCommandBuffer commands, Entity entity,
            DynamicBuffer<EnemyWaveDefinition> waves, ref EnemyWaveSequence sequence, double now)
        {
            sequence.Initialized = 1;
            sequence.CurrentWaveIndex = 0;
            sequence.SpawnedCount = 0;
            sequence.DefeatedCount = 0;
            sequence.AmmunitionSpawnedCount = 0;
            sequence.NextAmmunitionCheckAt = 0;
            sequence.WizardSupplyAt = 0;
            sequence.UndefeatedCount = 0;
            sequence.EliteSpawnedCount = 0;
            sequence.EliteProfileCursor = 0;
            sequence.EliteProfileSpawnedInEntry = 0;
            sequence.NormalMinimumProfileCursor = 0;
            sequence.NormalMinimumRound = 0;
            sequence.NormalMinimumSpawnedCount = 0;
            sequence.WizardMinimumSpawnedCount = 0;
            sequence.LinkedPairsSpawned = 0;
            sequence.RandomState = sequence.InitialSeed == 0 ? 1u : sequence.InitialSeed;
            if (waves.Length == 0)
            {
                sequence.Phase = EnemyWaveRuntimePhase.Complete;
                commands.SetComponentEnabled<EnemyWaveEncounterComplete>(entity, true);
                return;
            }
            sequence.Phase = EnemyWaveRuntimePhase.PreWaveDelay;
            sequence.NextActionAt = now + waves[0].DelayBeforeWave;
            commands.SetComponentEnabled<EnemyWaveEncounterComplete>(entity, false);
        }

        private static void Advance(EntityCommandBuffer commands, Entity entity, DynamicBuffer<EnemyWaveDefinition> waves,
            ref EnemyWaveSequence sequence, double now)
        {
            sequence.CurrentWaveIndex++;
            sequence.SpawnedCount = 0;
            sequence.DefeatedCount = 0;
            sequence.AmmunitionSpawnedCount = 0;
            sequence.NextAmmunitionCheckAt = 0;
            sequence.WizardSupplyAt = 0;
            sequence.EliteSpawnedCount = 0;
            sequence.EliteProfileCursor = 0;
            sequence.EliteProfileSpawnedInEntry = 0;
            sequence.NormalMinimumProfileCursor = 0;
            sequence.NormalMinimumRound = 0;
            sequence.NormalMinimumSpawnedCount = 0;
            sequence.WizardMinimumSpawnedCount = 0;
            sequence.LinkedPairsSpawned = 0;
            if (sequence.CurrentWaveIndex >= waves.Length)
            {
                sequence.Phase = EnemyWaveRuntimePhase.Complete;
                commands.SetComponentEnabled<EnemyWaveEncounterComplete>(entity, true);
                return;
            }
            sequence.Phase = EnemyWaveRuntimePhase.PreWaveDelay;
            sequence.NextActionAt = now + waves[sequence.CurrentWaveIndex].DelayBeforeWave;
        }

        private static int SpawnBatch(EntityCommandBuffer commands, EntityManager entityManager,
            NavigationGrid navigationGrid, PhysicsWorldSingleton physicsWorld, PlayerSnapshot player,
            Entity sequenceEntity, EnemyWaveDefinition wave, DynamicBuffer<EnemyWaveProfile> profiles,
            DynamicBuffer<EnemyWaveEliteProfile> eliteProfiles,
            DynamicBuffer<EnemyWaveSpawnRange> ranges, NativeList<float4> occupiedEnemies,
            NativeList<EnemySpawnSpacing.Occupant> spacing,
            ref EnemyWaveSequence sequence, int requested, ref int rejectedNavigation)
        {
            MathematicsRandom random = new MathematicsRandom(sequence.RandomState == 0 ? 1u : sequence.RandomState);
            using var groundHazards = GroundHazardSpawnClearance.Capture(entityManager);
            using var groundPlaneQuery = entityManager.CreateEntityQuery(ComponentType.ReadOnly<ArenaGroundPlane>());
            bool hasGroundPlane = groundPlaneQuery.CalculateEntityCount() == 1;
            float surfaceHeight = hasGroundPlane ? groundPlaneQuery.GetSingleton<ArenaGroundPlane>().SurfaceHeight : 0f;
            NativeList<float4> accepted = new NativeList<float4>(Allocator.Temp);
            int wizardMinimum = 0;
            for (int i = 0; i < wave.ProfileCount; i++)
                if (profiles[wave.ProfileStart + i].Profile.Archetype == EnemyArchetypeKind.Wizard) wizardMinimum += profiles[wave.ProfileStart + i].MinimumCount;
            int wizards = 0;
            if (wave.MaximumWizardsAlive > 0)
            {
                using var q = entityManager.CreateEntityQuery(new EntityQueryDesc {
                    All = new[] { ComponentType.ReadOnly<WizardSettings>(), ComponentType.ReadOnly<EnemyWaveOwnership>(), ComponentType.ReadOnly<EnemyLaunchState>() },
                    Options = EntityQueryOptions.IncludeDisabledEntities });
                using var roots = q.ToEntityArray(Allocator.Temp);
                foreach (var root in roots)
                {
                    var owner = entityManager.GetComponentData<EnemyWaveOwnership>(root);
                    if (owner.Sequence == sequenceEntity && owner.RunGeneration == sequence.RunGeneration && owner.WaveIndex == sequence.CurrentWaveIndex &&
                        entityManager.GetComponentData<EnemyLaunchState>(root).Phase != EnemyLaunchPhase.Defeated) wizards++;
                }
            }
            int spawned = 0;
            while (sequence.LinkedPairsSpawned < wave.LinkedPairCount && spawned < requested)
            {
                if (!LinkedPairWaveSpawning.TrySpawn(commands, entityManager, wave, ranges, navigationGrid,
                    physicsWorld, player, occupiedEnemies, spacing, sequenceEntity, ref sequence, ref random)) break;
                spawned += 2;
            }
            if (sequence.LinkedPairsSpawned < wave.LinkedPairCount) {
                sequence.RandomState = random.state; accepted.Dispose(); return spawned;
            }
            for (int index = spawned; index < requested; index++)
            {
                bool spawningElite = sequence.EliteSpawnedCount < wave.TotalEliteCount;
                bool selectedMinimum = false;
                EnemySpawnProfile selectedProfile;
                if (spawningElite)
                {
                    EnemyWaveEliteProfile selectedElite = eliteProfiles[wave.EliteProfileStart + sequence.EliteProfileCursor];
                    selectedProfile = selectedElite.Profile;
                }
                else
                {
                    selectedProfile = SelectNormalProfile(ref random, wave, profiles, ref sequence,
                        sequence.SpawnedCount - sequence.EliteSpawnedCount - sequence.LinkedPairsSpawned * 2, out selectedMinimum).Profile;
                }
                if (!selectedMinimum && selectedProfile.Archetype == EnemyArchetypeKind.Wizard &&
                    wave.MaximumWizardsAlive > 0 && wizards >= wave.MaximumWizardsAlive - math.max(0, wizardMinimum - sequence.WizardMinimumSpawnedCount))
                    selectedProfile = SelectNonWizard(ref random, wave, profiles).Profile;
                bool found = false;
                float3 position = default;
                for (int attempt = 0; attempt < math.max(1, sequence.PlacementAttemptsPerEnemy); attempt++)
                {
                    position = SelectPosition(ref random, wave, ranges);
                    if (hasGroundPlane && !EnemyGroundSpawnClearance.IsClear(physicsWorld.CollisionWorld,
                            position, selectedProfile.NavigationRadius, surfaceHeight)) continue;
                    if (!GroundHazardGeometry.Clear(groundHazards.AsArray(), position.xz, position.xz, selectedProfile.NavigationRadius)) continue;
                    if (!NavigationGeometry.SpawnAllowed(navigationGrid, position.xz, selectedProfile.NavigationRadius))
                    { rejectedNavigation++; continue; }
                    if (EnemySpawnSpacing.IsClear(position, EnemySpawnSpacing.Minimum(selectedProfile.MovementSettings), spacing)
                        && IsSafe(physicsWorld, player, position, selectedProfile.SpawnClearance,
                            sequence.MinimumPlayerDistance, occupiedEnemies, accepted))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found)
                {
                    if (spawningElite) break;
                    continue;
                }

                Entity enemy = EnemySpawnInitialization.Create(commands, entityManager, selectedProfile, position, ref random);
                if (enemy == Entity.Null)
                {
                    if (spawningElite) break;
                    continue;
                }
                commands.SetComponent(enemy, new EnemyRespawnSettings { Enabled = 0 });
                if (entityManager.HasComponent<BarricadeCrowdSequence>(sequenceEntity))
                    commands.AddComponent(enemy, new BarricadeCrowdMember {
                        Barricade = entityManager.GetComponentData<BarricadeCrowdSequence>(sequenceEntity).Barricade });
                if (entityManager.HasComponent<BossCrowdSequence>(sequenceEntity))
                    commands.AddComponent(enemy,new BossCrowdMember {
                        Encounter=entityManager.GetComponentData<BossCrowdSequence>(sequenceEntity).Encounter,
                        ReplenishDelay=wave.BossReplenishment!=0?wave.BossReplenishDelay:-1 });
                commands.AddComponent(enemy, new EnemyWaveOwnership
                {
                    Sequence = sequenceEntity,
                    SteeringSeed = random.state,
                    RunGeneration = sequence.RunGeneration,
                    WaveIndex = sequence.CurrentWaveIndex
                });
                // PROTECT-001: defense populations are finite, including waves with elites.
                if (!spawningElite && wave.TotalEliteCount > 0 && !entityManager.HasComponent<ProtectedPoint>(sequenceEntity)
                    && !entityManager.HasComponent<FinaleSupply>(sequenceEntity))
                    commands.AddComponent<EliteWaveReplenishment>(enemy);
                occupiedEnemies.Add(new float4(position, selectedProfile.SpawnClearance));
                spacing.Add(new EnemySpawnSpacing.Occupant { Position = position,
                    MinimumDistance = EnemySpawnSpacing.Minimum(selectedProfile.MovementSettings) });
                spawned++;
                if (selectedProfile.Archetype == EnemyArchetypeKind.Wizard) wizards++;
                sequence.SpawnedCount++;
                sequence.UndefeatedCount++;
                if (spawningElite)
                {
                    sequence.EliteSpawnedCount++;
                    sequence.EliteProfileSpawnedInEntry++;
                    EnemyWaveEliteProfile current = eliteProfiles[wave.EliteProfileStart + sequence.EliteProfileCursor];
                    if (sequence.EliteProfileSpawnedInEntry >= current.Count)
                    {
                        sequence.EliteProfileCursor++;
                        sequence.EliteProfileSpawnedInEntry = 0;
                    }
                }
                else
                {
                    if (selectedMinimum)
                    {
                        sequence.NormalMinimumSpawnedCount++;
                        if (selectedProfile.Archetype == EnemyArchetypeKind.Wizard) sequence.WizardMinimumSpawnedCount++;
                        AdvanceNormalMinimumCursor(wave, profiles, ref sequence);
                    }
                }
            }
            sequence.RandomState = random.state;
            accepted.Dispose();
            return spawned;
        }

        internal static EnemyWaveProfile SelectNonWizard(ref MathematicsRandom random, EnemyWaveDefinition wave, DynamicBuffer<EnemyWaveProfile> profiles)
        {
            float total = 0;
            for (int i = 0; i < wave.ProfileCount; i++)
                if (profiles[wave.ProfileStart + i].Profile.Archetype != EnemyArchetypeKind.Wizard) total += math.max(0, profiles[wave.ProfileStart + i].Weight);
            float roll = random.NextFloat() * total;
            EnemyWaveProfile fallback = default;
            for (int i = 0; i < wave.ProfileCount; i++)
            {
                var p = profiles[wave.ProfileStart + i];
                if (p.Profile.Archetype == EnemyArchetypeKind.Wizard || p.Weight <= 0) continue;
                fallback = p; roll -= p.Weight; if (roll < 0) return p;
            }
            return fallback;
        }

        internal static EnemyWaveProfile SelectProfile(ref MathematicsRandom random, EnemyWaveDefinition wave,
            DynamicBuffer<EnemyWaveProfile> profiles)
        {
            float selection = random.NextFloat(0f, wave.TotalProfileWeight);
            for (int i = 0; i < wave.ProfileCount; i++)
            {
                EnemyWaveProfile profile = profiles[wave.ProfileStart + i];
                selection -= profile.Weight;
                if (selection <= 0f) return profile;
            }
            return profiles[wave.ProfileStart + wave.ProfileCount - 1];
        }

        private static EnemyWaveProfile SelectNormalProfile(ref MathematicsRandom random, EnemyWaveDefinition wave,
            DynamicBuffer<EnemyWaveProfile> profiles, ref EnemyWaveSequence sequence, int normalSpawnedCount,
            out bool selectedMinimum)
        {
            SkipCompletedNormalMinimums(wave, profiles, ref sequence);
            int ordinaryCount = wave.TotalEnemyCount - wave.LinkedPairCount * 2;
            int expectedMinimumCount = ordinaryCount > 0
                ? (int)math.ceil((normalSpawnedCount + 1) * (double)wave.TotalMinimumNormalCount / ordinaryCount)
                : 0;
            selectedMinimum = sequence.NormalMinimumProfileCursor < wave.ProfileCount
                && sequence.NormalMinimumSpawnedCount < expectedMinimumCount;
            if (selectedMinimum)
                return profiles[wave.ProfileStart + sequence.NormalMinimumProfileCursor];
            return SelectProfile(ref random, wave, profiles);
        }

        private static void AdvanceNormalMinimumCursor(EnemyWaveDefinition wave,
            DynamicBuffer<EnemyWaveProfile> profiles, ref EnemyWaveSequence sequence)
        {
            if (sequence.NormalMinimumProfileCursor >= wave.ProfileCount) return;
            sequence.NormalMinimumProfileCursor++;
            SkipCompletedNormalMinimums(wave, profiles, ref sequence);
        }

        private static void SkipCompletedNormalMinimums(EnemyWaveDefinition wave,
            DynamicBuffer<EnemyWaveProfile> profiles, ref EnemyWaveSequence sequence)
        {
            while (true)
            {
                while (sequence.NormalMinimumProfileCursor < wave.ProfileCount)
                {
                    EnemyWaveProfile profile = profiles[wave.ProfileStart + sequence.NormalMinimumProfileCursor];
                    if (profile.MinimumCount > sequence.NormalMinimumRound) return;
                    sequence.NormalMinimumProfileCursor++;
                }

                sequence.NormalMinimumRound++;
                sequence.NormalMinimumProfileCursor = 0;
                for (int i = 0; i < wave.ProfileCount; i++)
                {
                    if (profiles[wave.ProfileStart + i].MinimumCount > sequence.NormalMinimumRound)
                    {
                        sequence.NormalMinimumProfileCursor = i;
                        return;
                    }
                }

                sequence.NormalMinimumProfileCursor = wave.ProfileCount;
                return;
            }
        }

        internal static float3 SelectPosition(ref MathematicsRandom random, EnemyWaveDefinition wave,
            DynamicBuffer<EnemyWaveSpawnRange> ranges)
        {
            float selection = random.NextFloat(0f, wave.TotalRangeArea);
            EnemyWaveSpawnRange selected = ranges[wave.RangeStart + wave.RangeCount - 1];
            for (int i = 0; i < wave.RangeCount; i++)
            {
                selected = ranges[wave.RangeStart + i];
                selection -= selected.Area;
                if (selection <= 0f) break;
            }
            return selected.Center + new float3(
                random.NextFloat(-selected.Width * 0.5f, selected.Width * 0.5f), 0f,
                random.NextFloat(-selected.Depth * 0.5f, selected.Depth * 0.5f));
        }

        internal static bool IsSafe(PhysicsWorldSingleton world, PlayerSnapshot player, float3 position,
            float clearance, float minimumPlayerDistance, NativeList<float4> occupiedEnemies,
            NativeList<float4> accepted)
        {
            if (clearance <= 0f) return false;
            if (player.IsAvailable)
            {
                float required = clearance + math.max(0f, player.Radius) + math.max(0f, minimumPlayerDistance);
                if (math.distancesq(position, player.Position) < required * required) return false;
            }
            if (Overlaps(position, clearance, occupiedEnemies)) return false;
            if (Overlaps(position, clearance, accepted)) return false;
            return !world.CalculateDistance(new PointDistanceInput
            {
                Position = position,
                MaxDistance = clearance,
                Filter = CollisionFilter.Default
            });
        }

        private static bool Overlaps(float3 position, float clearance, NativeList<float4> occupied)
        {
            for (int i = 0; i < occupied.Length; i++)
            {
                float4 other = occupied[i];
                float required = clearance + other.w;
                if (math.distancesq(position, other.xyz) < required * required) return true;
            }
            return false;
        }
    }
}
