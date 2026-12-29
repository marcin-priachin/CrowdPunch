using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    /// <summary>
    /// One-frame request written by MonoBehaviour player code and consumed by ECS combat systems.
    /// </summary>
    public struct PunchRequest : IComponentData, IEnableableComponent
    {
        public float3 Origin;
        public float3 Direction;
        public float Radius;
        public float Range;
        public float Strength;
        public float EliteKnockbackMultiplier;
        public float Damage;
        public float PushDirectionPositionWeight;
        public uint Sequence;
        public uint AimRevision;
        public float3 ContactOffset;
        public float3 ApproachDisplacement;
        public bool HasContactPose;
        public bool IsResolved;
        public bool HitEnemy;
        public bool HitEnemyBody;
        public bool HitArmor;
        public bool HitTrooperArmor;
        public float3 ArmorContact;
        public bool ShowBlock;
        public float3 BlockContact;
        public bool RedirectedProjectile;
        public float3 ProjectileRedirectContact;
    }
}
