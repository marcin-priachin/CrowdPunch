using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Initialization;
using CrowdPunch.Systems.Physics;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Lifetime
{
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyRecoverySystem))]
    [UpdateAfter(typeof(OutOfBoundsSystem))]
    [UpdateBefore(typeof(DefeatedEnemyLifecycleSystem))]
    public partial struct EnemyWaveDefeatCountSystem : ISystem
    {
        private EntityQuery objectiveEncounters;
        private EntityQuery eliteSequences;

        public void OnCreate(ref SystemState state)
        {
            Entity score = state.EntityManager.CreateEntity(typeof(LevelClearScore), typeof(LevelClearSubject));
            state.EntityManager.AddBuffer<ScoredDefeat>(score);
            state.EntityManager.AddBuffer<AchievementSignal>(score);
            state.EntityManager.AddComponentData(state.SystemHandle, new AchievementInbox { Score = score });
            state.EntityManager.AddBuffer<ShotScoreAward>(score);
            state.EntityManager.AddBuffer<ObjectiveScoreHit>(score);
            eliteSequences = new EntityQueryBuilder(Allocator.Temp).WithAll<EliteWaveSequence>()
                .WithOptions(EntityQueryOptions.IncludeDisabledEntities).Build(ref state);
            objectiveEncounters = state.GetEntityQuery(new EntityQueryDesc
            {
                Any = new[] { ComponentType.ReadOnly<BossEncounter>(), ComponentType.ReadOnly<ChickenBoss>(),
                    ComponentType.ReadOnly<RollingBoss>(), ComponentType.ReadOnly<DinoBoss>(),
                    ComponentType.ReadOnly<FinaleBoss>(), ComponentType.ReadOnly<Barricade>() }
            });
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            bool waveClear = objectiveEncounters.IsEmpty;
            bool defending = SystemAPI.HasSingleton<ProtectedPoint>();
            bool hasEliteRoster = waveClear && !defending && !eliteSequences.IsEmpty;
            var score = SystemAPI.GetSingletonRW<LevelClearScore>();
            score.ValueRW.IsScored = true;
            score.ValueRW.UsesObjectiveScoring = !waveClear;
            score.ValueRW.MinimalHud = !waveClear || defending;
            var subject = SystemAPI.GetSingletonRW<LevelClearSubject>();
            var objectiveKills = state.EntityManager.GetBuffer<ObjectiveScoreHit>(SystemAPI.GetSingletonEntity<LevelClearScore>());
            var scoredDefeats = SystemAPI.GetSingletonBuffer<ScoredDefeat>();
            ComponentLookup<EnemyWaveSequence> sequences = SystemAPI.GetComponentLookup<EnemyWaveSequence>();
            var health = SystemAPI.GetComponentLookup<Health>(true);
            var protectedPoints = SystemAPI.GetComponentLookup<ProtectedPoint>(true);
            var waves = SystemAPI.GetBufferLookup<EnemyWaveDefinition>(true);
            NativeList<Entity> pendingDefeats = default;
            NativeHashMap<Entity, int> pendingBySequence = default;
            foreach ((RefRW<EnemyWaveOwnership> ownership, RefRO<EnemyLaunchState> launchState,
                         EnabledRefRO<RespawnRequest> respawnRequest, Entity enemy) in
                     SystemAPI.Query<RefRW<EnemyWaveOwnership>, RefRO<EnemyLaunchState>, EnabledRefRO<RespawnRequest>>()
                         .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
            {
                if (ownership.ValueRO.DefeatCounted != 0) continue;
                bool defeated = launchState.ValueRO.Phase == EnemyLaunchPhase.Defeated;
                bool zeroHealth = health.TryGetComponent(enemy, out var hitPoints) && hitPoints.Current <= 0;
                if (!defeated && !respawnRequest.ValueRO && !zeroHealth) continue;

                Entity owner = ownership.ValueRO.Sequence;
                if (!sequences.TryGetComponent(owner, out var sequence)
                    || ownership.ValueRO.RunGeneration != sequence.RunGeneration) continue;

                if (!waveClear && state.EntityManager.HasComponent<EnemyDamageState>(enemy))
                {
                    var damage = state.EntityManager.GetComponentData<EnemyDamageState>(enemy);
                    if (damage.DefeatPunchSequence != 0 && damage.ObjectiveDefeatReported == 0)
                    {
                        damage.ObjectiveDefeatReported = 1;
                        objectiveKills.Add(new ObjectiveScoreHit { PunchSequence = damage.DefeatPunchSequence });
                        state.EntityManager.SetComponentData(enemy, damage);
                        RecordScore(state.EntityManager, enemy, ref score.ValueRW, scoredDefeats, ref subject.ValueRW, true);
                    }
                }

                // Settle first-life credit before a boss can clear the crowd or a pool return
                // can reset DefeatCounted. A live recall consumes that life without an award.
                if (hasEliteRoster && ownership.ValueRO.FirstLifeScoreResolved == 0)
                {
                    ownership.ValueRW.FirstLifeScoreResolved = 1;
                    if (sequence.IsReplacementPopulation == 0 &&
                        (defeated || zeroHealth || launchState.ValueRO.Phase == EnemyLaunchPhase.Launched))
                        RecordScore(state.EntityManager, enemy, ref score.ValueRW, scoredDefeats, ref subject.ValueRW, true);
                }

                // A replenishing normal can pool straight from the defeat bounds. Its return
                // path restores the ownership counters while its elite is still alive.
                if (defeated || respawnRequest.ValueRO)
                {
                    CountDefeat(ref ownership.ValueRW, ref sequence);
                    sequences[owner] = sequence;
                    if (waveClear && !hasEliteRoster && defeated)
                        RecordScore(state.EntityManager, enemy, ref score.ValueRW, scoredDefeats, ref subject.ValueRW, defending);
                    continue;
                }

                if (((!waveClear || defending) && !protectedPoints.HasComponent(owner))
                    || !waves.TryGetBuffer(owner, out var definitions)
                    || !EnemyWaveSpawnSystem.IsFinalDefeatWave(sequence, definitions))
                    continue;

                if (!pendingDefeats.IsCreated)
                {
                    pendingDefeats = new NativeList<Entity>(Allocator.Temp);
                    pendingBySequence = new NativeHashMap<Entity, int>(1, Allocator.Temp);
                }
                pendingDefeats.Add(enemy);
                pendingBySequence.TryGetValue(owner, out int count);
                pendingBySequence[owner] = count + 1;
            }

            if (!pendingDefeats.IsCreated) return;
            var owners = SystemAPI.GetComponentLookup<EnemyWaveOwnership>();
            foreach (Entity enemy in pendingDefeats)
            {
                var ownership = owners[enemy];
                Entity owner = ownership.Sequence;
                var sequence = sequences[owner];
                // Wait for every remaining enemy to reach zero before counting deferred defeats.
                // Until then their normal wave accounting and ammunition behavior still apply.
                if (pendingBySequence[owner] < sequence.UndefeatedCount) continue;
                CountDefeat(ref ownership, ref sequence);
                owners[enemy] = ownership;
                sequences[owner] = sequence;
                if (waveClear && !hasEliteRoster)
                    RecordScore(state.EntityManager, enemy, ref score.ValueRW, scoredDefeats, ref subject.ValueRW, defending);
            }
            pendingBySequence.Dispose();
            pendingDefeats.Dispose();
        }

        private static void CountDefeat(ref EnemyWaveOwnership ownership, ref EnemyWaveSequence sequence)
        {
            ownership.DefeatCounted = 1;
            if (sequence.UndefeatedCount > 0)
                sequence.UndefeatedCount--;
            if (ownership.WaveIndex == sequence.CurrentWaveIndex)
                sequence.DefeatedCount++;
        }

        private static void RecordScore(EntityManager entityManager, Entity enemy, ref LevelClearScore score,
            DynamicBuffer<ScoredDefeat> scoredDefeats, ref LevelClearSubject subject, bool allowReplenishing)
        {
            if (!entityManager.HasComponent<EnemyDamageState>(enemy)) return;
            var damage = entityManager.GetComponentData<EnemyDamageState>(enemy);
            // Capture the root before the defeated enemy can be pooled or destroyed.
            float3 position = entityManager.HasComponent<LocalTransform>(enemy)
                ? entityManager.GetComponentData<LocalTransform>(enemy).Position : new float3(float.NaN);
            if (math.all(math.isfinite(position)) && (subject.Entity == Entity.Null || damage.DefeatedAt > subject.DefeatedAt
                || damage.DefeatedAt == subject.DefeatedAt && enemy.Index > subject.Entity.Index))
                subject = new LevelClearSubject { Entity = enemy, Position = position, DefeatedAt = damage.DefeatedAt };

            if (!score.UsesObjectiveScoring && entityManager.HasComponent<ArmoredAmmunitionReplacement>(enemy)) return;
            if (!allowReplenishing && (entityManager.HasComponent<EliteWaveReplenishment>(enemy)
                || entityManager.HasComponent<BossCrowdMember>(enemy)
                || entityManager.HasComponent<BarricadeCrowdMember>(enemy)
                || entityManager.HasComponent<EnemyRespawnSettings>(enemy)
                    && entityManager.GetComponentData<EnemyRespawnSettings>(enemy).Enabled != 0))
                return;

            score.IsScored = true;
            if (damage.DefeatPunchSequence == 0) return;
            score.Defeats++;
            scoredDefeats.Add(new ScoredDefeat { PunchSequence = damage.DefeatPunchSequence, WorldPosition = position });
        }
    }
}
