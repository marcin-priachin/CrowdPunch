using System;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    /// <summary>Campaign attempt totals. Older wave records store only defeats and punches.</summary>
    [Serializable]
    public struct LevelClearScore : IComponentData
    {
        public const int PointsPerDefeat = 100;

        public bool IsScored;
        public int Defeats;
        public int Punches;
        public bool UsesObjectiveScoring;
        [NonSerialized] public bool MinimalHud;
        public int ObjectivePoints;
        public int Points => UsesObjectiveScoring ? ObjectivePoints : Defeats * PointsPerDefeat;

        public bool IsBetterThan(LevelClearScore previous) => IsScored &&
            (!previous.IsScored || Points > previous.Points ||
                (Points == previous.Points && Punches < previous.Punches));
    }

    public struct ObjectiveScoreHit : IBufferElementData
    {
        public uint PunchSequence;
        public double Points;
        public float3 Position;
    }

    public struct ShotScoreAward : IBufferElementData
    {
        public int Points;
        public float3 Position;
    }

    // ECS retains the entity; the completion bridge exports only its world position.
    public struct LevelClearSubject : IComponentData
    {
        public Entity Entity;
        public float3 Position;
        public double DefeatedAt;
    }

    [InternalBufferCapacity(8)]
    public struct ScoredDefeat : IBufferElementData
    {
        public uint PunchSequence;
        public float3 WorldPosition;
    }
}
