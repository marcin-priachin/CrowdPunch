using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public enum EnemyWaveRuntimePhase : byte { PreWaveDelay, Spawning, AwaitingActivation, Complete, Invalid }

    public struct EnemyWaveSequence : IComponentData
    {
        public uint InitialSeed;
        public uint RandomState;
        public uint RunGeneration;
        public int CurrentWaveIndex;
        public int SpawnedCount;
        public int DefeatedCount;
        public int AmmunitionSpawnedCount;
        public double NextAmmunitionCheckAt;
        public double WizardSupplyAt;
        public int UndefeatedCount;
        public int EliteSpawnedCount;
        public int EliteProfileCursor;
        public int EliteProfileSpawnedInEntry;
        public int NormalMinimumProfileCursor;
        public int NormalMinimumRound;
        public int NormalMinimumSpawnedCount;
        public int WizardMinimumSpawnedCount;
        public int LinkedPairsSpawned;
        public double NextActionAt;
        public double NextPlacementWarningAt;
        public float MinimumPlayerDistance;
        public int PlacementAttemptsPerEnemy;
        public EnemyWaveRuntimePhase Phase;
        public byte Initialized;
        public byte IsReplacementPopulation;
    }

    // Baked on sequences with a fixed elite in any wave, including later stages.
    public struct EliteWaveSequence : IComponentData { }

    public struct EnemyWaveEncounterComplete : IComponentData, IEnableableComponent { }

    public struct EnemyWaveDefinition : IBufferElementData
    {
        public EnemySpawnProfile LinkedPairProfile;
        public int LinkedPairCount;
        public EnemySpawnProfile WizardAmmunitionProfile;
        public byte WizardAmmunitionSafeguard, WaitForPersistentHazards;
        public float WizardAmmunitionDelay;
        public int MaximumWizardsAlive;
        public EnemySpawnProfile AmmunitionProfile;
        public byte AmmunitionSafeguard;
        public byte BossReplenishment;
        public float BossReplenishDelay;
        public int TotalEnemyCount;
        public int TotalMinimumNormalCount;
        public int ProfileStart;
        public int ProfileCount;
        public int EliteProfileStart;
        public int EliteProfileCount;
        public int TotalEliteCount;
        public int RangeStart;
        public int RangeCount;
        public float TotalProfileWeight;
        public float TotalRangeArea;
        public float DelayBeforeWave;
        public float Duration;
        public float BatchInterval;
        public int BatchSize;
        public byte ActivationMode;
        public byte SpawnMode;
        public byte IsValid;
    }

    public struct EnemyWaveEliteProfile : IBufferElementData
    {
        public EnemySpawnProfile Profile;
        public int Count;
    }

    public struct EnemyWaveProfile : IBufferElementData
    {
        public EnemySpawnProfile Profile;
        public int MinimumCount;
        public float Weight;
    }

    public struct EnemyWaveSpawnRange : IBufferElementData
    {
        public float3 Center;
        public float Width;
        public float Depth;
        public float Area;
    }

    public struct EnemyWaveOwnership : IComponentData
    {
        public Entity Sequence;
        public uint RunGeneration;
        public int WaveIndex;
        // COMBAT-016. Snapshot of the spawn RNG, independent of the entity allocator.
        public uint SteeringSeed;
        public byte DefeatCounted;
        // Unlike wave defeat accounting, first-life score eligibility never resets on pool return.
        public byte FirstLifeScoreResolved;
    }
}
