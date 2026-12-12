using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Initialization;
using Unity.Entities;

namespace CrowdPunch.Systems.Lifetime
{
    // LOOP-004/006: settle the final wave after this step's damage, defeats and breaches.
    [UpdateInGroup(typeof(GamePostPhysicsGroup), OrderLast = true)]
    [UpdateAfter(typeof(ProtectedPointBreachSystem))]
    public partial class WaveClearOutcomeSystem : SystemBase
    {
        private EntityQuery objectiveEncounters;
        private uint? clearRestartSequence;

        internal bool HasWon => clearRestartSequence == GameRestartRegistry.Sequence;
        internal LevelClearScore Score { get; private set; }
        internal LevelClearSubject Subject { get; private set; }

        protected override void OnCreate()
        {
            RequireForUpdate<EnemyWaveSequence>();
            objectiveEncounters = SystemAPI.QueryBuilder()
                .WithAny<Barricade, BossEncounter, ChickenBoss, DinoBoss, RollingBoss, FinaleBoss>().Build();
        }

        protected override void OnUpdate()
        {
            if (HasWon || !objectiveEncounters.IsEmpty) return;
            if (SystemAPI.TryGetSingleton<ProtectedPoint>(out var point) && point.Failed) return;
            // The health snapshot is sampled before combat. The bridge has the result of this step.
            if (PlayerBridgeRegistry.TryGetBridge(out var bridge) && bridge.PlayerDefeated) return;

            bool hasSequence = false;
            var waveDefinitions = SystemAPI.GetBufferLookup<EnemyWaveDefinition>(true);
            foreach (var (sequence, complete, entity) in SystemAPI
                         .Query<RefRO<EnemyWaveSequence>, EnabledRefRO<EnemyWaveEncounterComplete>>()
                         .WithOptions(EntityQueryOptions.IgnoreComponentEnabledState).WithEntityAccess())
            {
                hasSequence = true;
                if (complete.ValueRO) continue;
                // Defeat counting can settle the last enemy before the spawner's next tick.
                // Waves that wait for hazards must go through the spawner's full completion check.
                if (sequence.ValueRO.UndefeatedCount != 0
                    || !waveDefinitions.TryGetBuffer(entity, out var waves)
                    || !EnemyWaveSpawnSystem.IsFinalDefeatWave(sequence.ValueRO, waves)
                    || waves[sequence.ValueRO.CurrentWaveIndex].WaitForPersistentHazards != 0)
                    return;
            }
            if (!hasSequence) return;

            SystemAPI.TryGetSingleton<LevelClearScore>(out var score);
            SystemAPI.TryGetSingleton<LevelClearSubject>(out var subject);
            Score = score;
            Subject = subject;
            clearRestartSequence = GameRestartRegistry.Sequence;
            bridge?.ProtectWaveClear();
        }
    }
}
