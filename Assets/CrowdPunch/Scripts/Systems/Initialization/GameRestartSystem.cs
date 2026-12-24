using CrowdPunch.Components;
using CrowdPunch.Utilities;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Initialization
{
    /// <summary>Resets ECS-owned gameplay state without reloading scenes or SubScenes.</summary>
    [UpdateInGroup(typeof(GameInitializationGroup))]
    [UpdateAfter(typeof(EnemySpawnSystem))]
    public partial class GameRestartSystem : SystemBase
    {
        private uint lastRestartSequence;

        protected override void OnCreate()
        {
            RequireForUpdate<MatchState>();
            lastRestartSequence = GameRestartRegistry.Sequence;
        }

        protected override void OnUpdate()
        {
            uint restartSequence = GameRestartRegistry.Sequence;
            if (restartSequence == lastRestartSequence)
            {
                return;
            }

            lastRestartSequence = restartSequence;
            if (SystemAPI.TryGetSingletonBuffer<EnemyAttackAudioEvent>(out var attackAudio))
                attackAudio.Clear();
            if (SystemAPI.TryGetSingletonRW<LevelClearScore>(out var score))
            {
                score.ValueRW = default;
                SystemAPI.GetSingletonBuffer<ScoredDefeat>().Clear();
                if (SystemAPI.TryGetSingletonBuffer<AchievementSignal>(out var signals)) signals.Clear();
                SystemAPI.GetSingletonBuffer<ShotScoreAward>().Clear();
                foreach (var hits in SystemAPI.Query<DynamicBuffer<ObjectiveScoreHit>>()) hits.Clear();
            }
            if (SystemAPI.TryGetSingletonRW<LevelClearSubject>(out var subject))
                subject.ValueRW = default;
            EntityManager.DestroyEntity(SystemAPI.QueryBuilder().WithAll<LinkedPair>().Build());
            foreach (var hits in SystemAPI.Query<DynamicBuffer<LinkedPairPlayerHit>>()) hits.Clear();
            if (SystemAPI.TryGetSingletonRW<LinkedPairEnemyShock>(out var linkedPairShock))
                linkedPairShock.ValueRW = default;
            using (var oldOrbs = SystemAPI.QueryBuilder().WithAll<SnakeSegment>().Build().ToEntityArray(Allocator.Temp))
                foreach (var orb in oldOrbs)
                    if (EntityManager.Exists(orb)) EntityManager.DestroyEntity(orb);
            // Fired shots are independent of their shooter and are not owned by a SubScene.
            EntityQuery oldProjectiles = SystemAPI.QueryBuilder().WithAll<RangedProjectile>().Build();
            EntityManager.DestroyEntity(SystemAPI.QueryBuilder().WithAll<MushroomBeam>().Build());
            foreach (var impacts in SystemAPI.Query<DynamicBuffer<MushroomBeamImpact>>()) impacts.Clear();
            foreach (var history in SystemAPI.Query<DynamicBuffer<MushroomBodyHit>>()) history.Clear();
            EntityManager.DestroyEntity(SystemAPI.QueryBuilder().WithAll<SporellaProjectile>().Build());
            foreach (var burst in SystemAPI.Query<RefRW<SporellaImpactBurst>>()) burst.ValueRW = default;
            foreach (var history in SystemAPI.Query<DynamicBuffer<SporellaImpactHistory>>()) history.Clear();
            foreach (var burst in SystemAPI.Query<RefRW<SporellaNormalBurst>>()) burst.ValueRW = default;
            using (NativeArray<Entity> projectileRoots = oldProjectiles.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity projectileRoot in projectileRoots)
                    if (EntityManager.Exists(projectileRoot)) EntityManager.DestroyEntity(projectileRoot);
            }
            EntityManager.DestroyEntity(SystemAPI.QueryBuilder().WithAll<AlienSpikeProjectile>().Build());
            foreach (var pending in SystemAPI.Query<DynamicBuffer<AlienSpikeBurst>>()) pending.Clear();
            foreach (var history in SystemAPI.Query<DynamicBuffer<AlienSpikeBurstHistory>>()) history.Clear();
            foreach (var (tuning, volley) in SystemAPI.Query<RefRO<AlienSpikeTuning>, RefRW<AlienSpikeVolley>>())
                volley.ValueRW = new AlienSpikeVolley { Remaining = tuning.ValueRO.Cooldown };
            EntityQuery oldZones = SystemAPI.QueryBuilder().WithAll<WizardZone>().Build();
            EntityManager.DestroyEntity(oldZones);
            EntityManager.DestroyEntity(SystemAPI.QueryBuilder().WithAll<TrailSection>().Build());
            EntityManager.DestroyEntity(SystemAPI.QueryBuilder().WithAll<TrailSource>().Build());
            foreach (var hits in SystemAPI.Query<DynamicBuffer<TrailPlayerHit>>()) hits.Clear();
            foreach (var hits in SystemAPI.Query<DynamicBuffer<DragonPlayerHit>>()) hits.Clear();
            foreach (var flame in SystemAPI.Query<RefRW<DragonFlameState>>()) flame.ValueRW = default;
            foreach (var clocks in SystemAPI.Query<DynamicBuffer<DragonFlameClock>>()) clocks.Clear();
            foreach (var hits in SystemAPI.Query<DynamicBuffer<GroundHazardPlayerHit>>()) hits.Clear();
            foreach (var clock in SystemAPI.Query<RefRW<GroundHazardPlayerClock>>()) clock.ValueRW = default;
            foreach (var clock in SystemAPI.Query<RefRW<GroundHazardDamageClock>>()) clock.ValueRW = default;
            foreach (var status in SystemAPI.Query<RefRW<GroundHazardState>>()) status.ValueRW = default;
            foreach (var route in SystemAPI.Query<RefRW<GroundHazardRoute>>()) route.ValueRW = new GroundHazardRoute { Version = route.ValueRO.Version + 1 };
            foreach (var path in SystemAPI.Query<DynamicBuffer<GroundHazardWaypoint>>()) path.Clear();
            foreach (var (settings, cast) in SystemAPI.Query<RefRO<WizardSettings>, RefRW<WizardCastState>>())
                cast.ValueRW = new WizardCastState { Remaining = settings.ValueRO.Cooldown, RandomState = math.max(1u, cast.ValueRO.RandomState) };
            foreach (var history in SystemAPI.Query<DynamicBuffer<WizardIncomingImpactHistory>>()) history.Clear();
            ResetWaveSequences();
            foreach (var room in SystemAPI.Query<RefRW<BarricadeRoom>>()) room.ValueRW.Activated = 0;
            foreach (var feedback in SystemAPI.Query<RefRW<BarricadeFeedbackState>>()) feedback.ValueRW = default;
            foreach (var objective in SystemAPI.Query<RefRW<ProtectedPoint>>())
            {
                objective.ValueRW.Breaches = 0;
                objective.ValueRW.BreachingEnemy = Entity.Null;
            }
            foreach (var attackers in SystemAPI.Query<DynamicBuffer<ProtectedPointAttacker>>()) attackers.Clear();
            BossEncounterReset.Reset(EntityManager);
            ChickenEncounterReset.Reset(EntityManager);
            RollingEncounterReset.Reset(EntityManager);
            DinoEncounterReset.Reset(EntityManager);
            FinaleEncounterReset.Reset(EntityManager);
            foreach (var reflections in SystemAPI.Query<DynamicBuffer<CoverReflection>>()) reflections.Clear();
            foreach (var (cover, motion, transform) in SystemAPI.Query<RefRO<RotatingCover>, RefRW<RotatingCoverState>, RefRW<LocalTransform>>())
            {
                motion.ValueRW = new RotatingCoverState { Angle = cover.ValueRO.InitialAngle };
                transform.ValueRW.Rotation = quaternion.RotateY(cover.ValueRO.InitialAngle);
            }
            foreach (var shell in SystemAPI.Query<RefRW<ShellTarget>>())
            {
                shell.ValueRW.ExplosionsRemaining = shell.ValueRO.RequiredExplosions;
                shell.ValueRW.CoreHealth = shell.ValueRO.CoreMaxHealth;
                shell.ValueRW.ReplaceExplodersAt = -1;
                shell.ValueRW.ReplacementBatchActive = shell.ValueRW.LastHitBlocked = 0;
                shell.ValueRW.ShellBrokenAt = 0;
            }
            foreach (var (track, motion, pose, velocity, history) in
                SystemAPI.Query<RefRO<TrackObject>, RefRW<TrackObjectState>, RefRW<LocalTransform>, RefRW<PhysicsVelocity>, DynamicBuffer<TrackPushHistory>>())
            {
                motion.ValueRW = default;
                pose.ValueRW.Position = track.ValueRO.Start;
                velocity.ValueRW = default;
                history.Clear();
            }
            foreach (var rebounds in SystemAPI.Query<DynamicBuffer<BarricadeRebound>>()) rebounds.Clear();
            foreach (var contacts in SystemAPI.Query<DynamicBuffer<TrackPushContact>>()) contacts.Clear();
            foreach (var (wall, collider, history) in SystemAPI.Query<RefRW<Barricade>, RefRW<PhysicsCollider>, DynamicBuffer<BarricadeHitHistory>>())
            {
                wall.ValueRW.HitsRemaining = wall.ValueRO.RequiredHits;
                wall.ValueRW.HitSequence = 0;
                wall.ValueRW.LastHitTime = 0;
                wall.ValueRW.DamageInvulnerableUntil = 0;
                collider.ValueRW.Value = wall.ValueRO.IntactCollider;
                history.Clear();
            }
            EntityQuery oldWaveEnemies = SystemAPI.QueryBuilder().WithAll<EnemyWaveOwnership>()
                .WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build();
            using (NativeArray<Entity> waveEnemyRoots = oldWaveEnemies.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity waveEnemyRoot in waveEnemyRoots)
                {
                    // Destroying roots individually lets Entities include every prefab-linked child in its
                    // LinkedEntityGroup. Query destruction rejects those children because ownership belongs
                    // only to the spawned root entity.
                    if (EntityManager.Exists(waveEnemyRoot))
                    {
                        EntityManager.DestroyEntity(waveEnemyRoot);
                    }
                }
            }
            Random random = Random.CreateFromIndex(1);
            NavigationGrid navigationGrid = SystemAPI.HasSingleton<NavigationGrid>() ? SystemAPI.GetSingleton<NavigationGrid>() : default;
            using var groundHazards = GroundHazardSpawnClearance.Capture(EntityManager);

            // Legacy enemies are reset in place; pending reservations must join that reset.
            using (var pending = SystemAPI.QueryBuilder().WithAll<EnemySpawnWarning>()
                       .WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build().ToEntityArray(Allocator.Temp))
            {
                foreach (var enemy in pending)
                {
                    EntityManager.SetEnabled(enemy, true);
                    EntityManager.RemoveComponent<EnemySpawnWarning>(enemy);
                }
            }
            using var spawnCommands = new EntityCommandBuffer(Allocator.Temp);

            foreach ((RefRW<LocalTransform> transform,
                         RefRW<Health> health,
                         RefRW<HealthBar> healthBar,
                         RefRW<EnemyDamageState> damageState,
                         Entity enemy) in
                     SystemAPI.Query<RefRW<LocalTransform>, RefRW<Health>, RefRW<HealthBar>, RefRW<EnemyDamageState>>()
                         .WithAll<Enemy>()
                         .WithEntityAccess())
            {
                if (SystemAPI.HasComponent<RespawnRequest>(enemy))
                    DefeatedEnemyColliderSystem.RestoreCollider(EntityManager, enemy,
                        ref SystemAPI.GetComponentRW<RespawnRequest>(enemy).ValueRW);

                if (SystemAPI.HasComponent<AuthoredEnemyInitialPosition>(enemy))
                {
                    float3 position = SystemAPI.GetComponent<AuthoredEnemyInitialPosition>(enemy).Value;
                    float radius = SystemAPI.HasComponent<NavigationAgent>(enemy) ? SystemAPI.GetComponent<NavigationAgent>(enemy).Radius : .5f;
                    if (!GroundHazardGeometry.Clear(groundHazards.AsArray(),position.xz,position.xz,radius))
                    { SystemAPI.SetComponent(enemy,new RespawnRequest()); SystemAPI.SetComponentEnabled<RespawnRequest>(enemy,true); continue; }
                    transform.ValueRW = LocalTransform.FromPosition(position);
                }
                else if (SystemAPI.HasComponent<RandomEnemySpawnRegion>(enemy))
                {
                    RandomEnemySpawnRegion region = SystemAPI.GetComponent<RandomEnemySpawnRegion>(enemy);
                    float radius = SystemAPI.HasComponent<NavigationAgent>(enemy) ? SystemAPI.GetComponent<NavigationAgent>(enemy).Radius : 0;
                    float3 position = transform.ValueRO.Position; bool found = false;
                    for (int attempt = 0; attempt < 32; attempt++)
                    {
                        position = GetRandomSpawnPosition(ref random, region.Center, region.Radius);
                        if (NavigationGeometry.SpawnAllowed(navigationGrid, position.xz, radius) &&
                            GroundHazardGeometry.Clear(groundHazards.AsArray(),position.xz,position.xz,radius)) { found = true; break; }
                    }
                    if (!found)
                    {
                        var navigation = SystemAPI.GetComponent<NavigationPathState>(enemy); navigation.Reset(); SystemAPI.SetComponent(enemy, navigation);
                        SystemAPI.GetBuffer<NavigationWaypoint>(enemy).Clear();
                        SystemAPI.SetComponent(enemy, new RespawnRequest());
                        SystemAPI.SetComponentEnabled<RespawnRequest>(enemy, true);
                        continue;
                    }
                    transform.ValueRW = LocalTransform.FromPosition(position);
                }

                health.ValueRW.Current = health.ValueRO.Max;
                healthBar.ValueRW.Normalized = health.ValueRO.Normalized;
                damageState.ValueRW = default;
                var lifetime = SystemAPI.GetComponent<EnemyLifetime>(enemy);
                lifetime.Generation++;
                if (lifetime.Generation == 0) lifetime.Generation = 1;
                SystemAPI.SetComponent(enemy, lifetime);
                if (SystemAPI.HasComponent<TrailEmitter>(enemy))
                    SystemAPI.SetComponent(enemy, new TrailEmitter { OrbitSign = 1,
                        ReverseRemaining = SystemAPI.GetComponent<TrailSettings>(enemy).ReversalInterval });
                SystemAPI.SetComponent(enemy, new EnemyGroundConstraint());
                if (SystemAPI.HasComponent<NavigationPathState>(enemy))
                {
                    var navigation = SystemAPI.GetComponent<NavigationPathState>(enemy); navigation.Reset();
                    SystemAPI.SetComponent(enemy, navigation); SystemAPI.SetComponent(enemy, new NavigationIntent());
                    SystemAPI.GetBuffer<NavigationWaypoint>(enemy).Clear();
                }
                SystemAPI.SetComponent(enemy, new DesiredMovement());
                SystemAPI.SetComponent(enemy, new WanderDestination());
                SystemAPI.SetComponent(enemy, new PunchAimAssistTarget());
                Combat.CommittedLaunchPlan.Reset(EntityManager, enemy);
                if (SystemAPI.HasComponent<EnemyContactAttemptState>(enemy))
                {
                    SystemAPI.SetComponent(enemy, new EnemyContactAttemptState());
                }
                SystemAPI.GetBuffer<CollisionDamageHistory>(enemy).Clear();
                    if (SystemAPI.HasComponent<EnemyArmor>(enemy))
                    {
                        SystemAPI.SetComponent(enemy, EnemyArmor.Fresh);
                        SystemAPI.GetBuffer<ArmorHitHistory>(enemy).Clear();
                    }

                if (SystemAPI.HasComponent<EnemyImpactFeedback>(enemy))
                    SystemAPI.SetComponent(enemy, new EnemyImpactFeedback());
                if (SystemAPI.HasComponent<EnemyLaunchState>(enemy))
                {
                    SystemAPI.SetComponent(enemy, new EnemyLaunchState
                    {
                        Phase = EnemyLaunchPhase.Active
                    });
                }

                if (SystemAPI.HasComponent<PhysicsVelocity>(enemy))
                {
                    SystemAPI.SetComponent(enemy, new PhysicsVelocity());
                }

                ResetArchetypeState(enemy);
                ResetTransientState(enemy);
                if (SystemAPI.HasComponent<AuthoredEnemyInitialPosition>(enemy) || SystemAPI.HasComponent<RandomEnemySpawnRegion>(enemy))
                {
                    if (EntityManager.HasComponent<PhysicsWorldIndex>(enemy))
                        spawnCommands.SetSharedComponent(enemy, new PhysicsWorldIndex());
                    EnemySpawnInitialization.QueueWarning(spawnCommands, enemy, transform.ValueRO.Position,
                        SystemAPI.HasComponent<NavigationAgent>(enemy) ? SystemAPI.GetComponent<NavigationAgent>(enemy).Radius : .5f);
                }
            }
            spawnCommands.Playback(EntityManager);
            // Reset may run later than the request while the new SubScene's MatchState loads.
            World.GetExistingSystemManaged<GamePrePhysicsGroup>()?.RequestPhysicsRebuild();
            if (World == Unity.Entities.World.DefaultGameObjectInjectionWorld)
                GameRestartRegistry.CompletedSequence = restartSequence;
        }

        private void ResetWaveSequences()
        {
            foreach (var (heart, spawn, sweeps) in SystemAPI.Query<RefRW<LoveHeart>, RefRO<LoveHeartSpawn>, DynamicBuffer<LoveHeartSweep>>())
            {
                heart.ValueRW.Phase = LoveHeartPhase.Waiting;
                heart.ValueRW.Remaining = spawn.ValueRO.Lifetime;
                heart.ValueRW.Age = heart.ValueRW.Urgency = 0;
                heart.ValueRW.ReturnProgress = heart.ValueRW.ReturnDuration = 0;
                sweeps.Clear();
            }
            foreach ((RefRW<EnemyWaveSequence> sequence, Entity entity) in
                     SystemAPI.Query<RefRW<EnemyWaveSequence>>().WithEntityAccess())
            {
                sequence.ValueRW.RunGeneration++;
                if (sequence.ValueRW.RunGeneration == 0) sequence.ValueRW.RunGeneration = 1;
                sequence.ValueRW.RandomState = sequence.ValueRO.InitialSeed == 0 ? 1u : sequence.ValueRO.InitialSeed;
                sequence.ValueRW.CurrentWaveIndex = 0;
                sequence.ValueRW.SpawnedCount = 0;
                sequence.ValueRW.DefeatedCount = 0;
                sequence.ValueRW.AmmunitionSpawnedCount = 0;
                sequence.ValueRW.NextAmmunitionCheckAt = 0;
                sequence.ValueRW.UndefeatedCount = 0;
                sequence.ValueRW.EliteSpawnedCount = 0;
                sequence.ValueRW.EliteProfileCursor = 0;
                sequence.ValueRW.EliteProfileSpawnedInEntry = 0;
                sequence.ValueRW.NormalMinimumProfileCursor = 0;
                sequence.ValueRW.NormalMinimumRound = 0;
                sequence.ValueRW.NormalMinimumSpawnedCount = 0;
                sequence.ValueRW.NextActionAt = 0d;
                sequence.ValueRW.NextPlacementWarningAt = 0d;
                sequence.ValueRW.Phase = EnemyWaveRuntimePhase.PreWaveDelay;
                sequence.ValueRW.Initialized = 0;
                sequence.ValueRW.IsReplacementPopulation = 0;
                SystemAPI.SetComponentEnabled<EnemyWaveEncounterComplete>(entity, false);
            }
        }

        private void ResetArchetypeState(Entity enemy)
        {
            if (SystemAPI.HasComponent<RangedAttackState>(enemy))
            {
                RangedEnemySettings settings = SystemAPI.GetComponent<RangedEnemySettings>(enemy);
                SystemAPI.SetComponent(enemy, new RangedAttackState
                {
                    Phase = RangedAttackPhase.InitialDelay,
                    SecondsRemaining = math.max(0f, settings.InitialAttackDelay)
                        + GetRangedInitialDelayVariation(enemy, settings.InitialDelayVariation)
                });
                SystemAPI.SetComponent(enemy, new RangedPositioningState
                {
                    Mode = RangedPositioningMode.Hold
                });
            }

            if (SystemAPI.HasComponent<ExplosiveEnemyState>(enemy))
            {
                SystemAPI.SetComponent(enemy, new ExplosiveEnemyState());
                SystemAPI.SetComponentEnabled<ExplosiveDetonationRequest>(enemy, false);
            }

            if (SystemAPI.HasComponent<DasherState>(enemy))
            {
                SystemAPI.SetComponent(enemy, new DasherState
                {
                    Phase = DasherPhase.Positioning
                });
                SystemAPI.GetBuffer<DasherHitHistory>(enemy).Clear();
            }
            if (SystemAPI.HasComponent<ElitePunchState>(enemy))
            {
                ElitePunchSettings settings = SystemAPI.GetComponent<ElitePunchSettings>(enemy);
                SystemAPI.SetComponent(enemy, new ElitePunchState
                {
                    Phase = ElitePunchPhase.InitialDelay,
                    SecondsRemaining = math.max(0f, settings.InitialDelay),
                    RandomState = (uint)math.max(1, enemy.Index + 1)
                });
            }
            if (SystemAPI.HasComponent<ElitePunchReservation>(enemy))
                SystemAPI.SetComponent(enemy, new ElitePunchReservation());
        }

        private void ResetTransientState(Entity enemy)
        {
            if (SystemAPI.HasComponent<EnemySpawnAnimation>(enemy))
                SystemAPI.SetComponentEnabled<EnemySpawnAnimation>(enemy, false);
            if (SystemAPI.HasComponent<DamageRequest>(enemy))
            {
                SystemAPI.SetComponent(enemy, new DamageRequest());
                SystemAPI.SetComponentEnabled<DamageRequest>(enemy, false);
            }

            if (SystemAPI.HasComponent<DeathRequest>(enemy))
            {
                SystemAPI.SetComponentEnabled<DeathRequest>(enemy, false);
            }

            if (SystemAPI.HasComponent<ExternalImpulse>(enemy))
            {
                SystemAPI.SetComponent(enemy, new ExternalImpulse());
                SystemAPI.SetComponentEnabled<ExternalImpulse>(enemy, false);
            }

            if (SystemAPI.HasComponent<EnemyHealthBarVisibility>(enemy))
            {
                SystemAPI.SetComponent(enemy, new EnemyHealthBarVisibility());
                SystemAPI.SetComponentEnabled<EnemyHealthBarVisibility>(enemy, false);
            }

            if (SystemAPI.HasComponent<KnockbackRecovery>(enemy))
            {
                SystemAPI.SetComponent(enemy, new KnockbackRecovery());
                SystemAPI.SetComponentEnabled<KnockbackRecovery>(enemy, false);
            }

            if (SystemAPI.HasComponent<RespawnRequest>(enemy))
            {
                SystemAPI.SetComponent(enemy, new RespawnRequest());
                SystemAPI.SetComponentEnabled<RespawnRequest>(enemy, false);
            }
        }

        private static float GetRangedInitialDelayVariation(Entity enemy, float maximumVariation)
        {
            uint seed = (uint)math.max(1, enemy.Index + 1) * 747796405u;
            float normalized = (seed & 0x00ffffffu) / 16777216f;
            return normalized * math.max(0f, maximumVariation);
        }

        private static float3 GetRandomSpawnPosition(ref Random random, float3 center, float radius)
        {
            float angle = random.NextFloat(0f, math.PI * 2f);
            float distance = math.sqrt(random.NextFloat()) * math.max(0f, radius);
            float x = math.cos(angle) * distance;
            float z = math.sin(angle) * distance;
            return center + new float3(x, 0f, z);
        }
    }
}
