using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    // One entry per dynamic solver index, valid only during the current physics step.
    [InternalBufferCapacity(0)]
    public struct CrowdSolverSlot : IBufferElementData
    {
        public int ExportIndex;
        public float3 Incoming;
    }
}
