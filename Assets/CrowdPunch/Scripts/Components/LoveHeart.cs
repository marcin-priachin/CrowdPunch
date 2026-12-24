using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public enum LoveHeartPhase : byte { Waiting, Spawning, Flying, Returning, Arrived, Expired, Spent }

    public struct LoveHeartSpawn : IComponentData
    {
        public Entity Sequence;
        public int WaveIndex, Batch;
        public float Duration, Lifetime;
    }

    // One optional opportunity per arena. The heart never enters the enemy roster.
    public struct LoveHeart : IComponentData
    {
        public LoveHeartPhase Phase;
        public float3 Position;
        public float2 Heading;
        public float Radius, CruiseSpeed, EscapeSpeed, Urgency;
        public double Remaining;
        public float WarningSeconds, Age;
        public float ReturnProgress, ReturnDuration;
    }

    [InternalBufferCapacity(8)]
    public struct LoveHeartSweep : IBufferElementData
    {
        // Bodies resolve their end after physics. Projectile segments can outlive
        // the shot entity and specify the fraction of this step they occupied.
        public Entity Body;
        public float2 Start, End;
        public float2 Interval;
        public float Radius;
    }
}
