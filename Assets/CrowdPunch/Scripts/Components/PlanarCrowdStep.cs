using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public enum PlanarFallback : byte
    {
        None, Settings, Empty, JointOrTimeStep, UnsupportedListener, InvalidMotor,
        Projectile, EnemyMass, DynamicBody, OnlyTriggers, Ground, MissingLaunch, Tier, Dash,
        Motion, SweepBudget, NonFinite, Resistance, DefeatedCollider, StaticBody,
        MissingSettings, Vertical, Spin, CenterOffset, Shape, Response
    }

    // The branch that owns the most recent fixed step, including steps with no contacts.
    public struct PlanarCrowdStep : IComponentData
    {
        public bool Active;
        public PlanarFallback Fallback;
    }

    [InternalBufferCapacity(0)]
    public struct PlanarImpact : IBufferElementData
    {
        public Entity EntityA, EntityB;
        public int BodyIndexA, BodyIndexB;
        public float3 Normal, Point;
        public float Impulse;
    }
}
