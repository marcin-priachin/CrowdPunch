using Unity.Entities;
using Unity.Physics;

namespace CrowdPunch.Components
{
    /// <summary>
    /// Enableable marker for enemies that should be returned to a valid spawn position.
    /// </summary>
    public struct RespawnRequest : IComponentData, IEnableableComponent
    {
        public double RespawnAt;
        public byte IsPooled;
        public double ForcePoolAt;
        public double PoolNotBefore;
        public byte WaitForDefeatAnimation;
        public byte FromPlayerPunch;
        public PhysicsCollider SuspendedCollider;
    }
}
