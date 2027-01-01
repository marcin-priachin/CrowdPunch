using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public struct MushroomBeam : IComponentData
    {
        public Entity Arena, Emitter, CoverContact;
        public float3 Origin, Direction;
        public float Radius, Range, Length;
        public float Damage, PlayerDamage, PlayerInvincibility;
        public double ExpiresAt;
        public double StartedAt;
        public float3 LaunchDirection;
        public float3 StationaryPivot, StationaryMuzzleOffset;
        public float SweepHalfAngle, SweepProgress;
        public uint LaunchSequence, ContinuousFlight;
        public float FallbackMuzzleHeight;
        public uint PlayerLayers, PunchSequence;
        public LaunchChainOrigin FallbackChain;
        public int ChainDepth;
        public int EnemiesHit;
        public EnemyLaunchOwner Owner;
        public bool HitPlayer, FollowEmitter, InPlace;
    }

    [InternalBufferCapacity(1)]
    public struct MushroomBeamImpact : IBufferElementData
    {
        public float3 Position, Direction;
        public float InPlaceImpulse;
        public uint PunchSequence, LaunchSequence, ContinuousFlight;
        public LaunchChainOrigin FallbackChain;
        public int ChainDepth;
        public bool InPlace, DirectPunch;
    }

    [InternalBufferCapacity(2)]
    public struct MushroomBodyHit : IBufferElementData
    {
        public Entity Source;
        public uint LaunchSequence, ContinuousFlight;
    }
}
