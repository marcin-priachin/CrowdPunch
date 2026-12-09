using Unity.Entities;

namespace CrowdPunch.Components
{
    /// <summary>
    /// Records the last damaging flight segment for each source launch.
    /// </summary>
    [InternalBufferCapacity(4)]
    public struct CollisionDamageHistory : IBufferElementData
    {
        public Entity Source;
        public uint SourceLaunchSequence;
        public uint SourceWallBankCount;
    }
}
