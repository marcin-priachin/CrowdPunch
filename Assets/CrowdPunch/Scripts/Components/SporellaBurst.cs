using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public struct SporellaSweep
    {
        public float3 Origin;
        public float3 Forward;
        public float AimDistance;
        public float HalfWidth;
        public float HalfAngleRadians;
        public int ShotsPerPass;
        public int Passes;
        public bool Rotates;

        public int ShotCount => ShotsPerPass * Passes;
    }

    public struct SporellaNormalBurst : IComponentData
    {
        public SporellaSweep Sweep;
        public float Wait;
        public int ShotsRemaining;
    }

    public struct SporellaImpactBurst : IComponentData
    {
        public bool DirectPunch;
        public SporellaProjectile Shot;
        public SporellaSweep Sweep;
        public SporellaImpactHistory PendingChain;
        public uint LaunchSequence;
        public float3 FacingDirection;
        public int ShotsRemaining;
        public float Wait;
        public float PendingImpulse;
        public bool InPlace;
    }

    [InternalBufferCapacity(4)]
    public struct SporellaImpactHistory : IBufferElementData
    {
        public uint PunchSequence;
        public Entity Source;
        public uint SourceLifetime;
        public uint LaunchSequence;
    }
}
