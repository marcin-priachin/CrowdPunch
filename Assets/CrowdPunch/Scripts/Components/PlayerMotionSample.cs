using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    // One resolved rendered-frame interval. A fixed step may span several intervals or part of one.
    [InternalBufferCapacity(4)]
    public struct PlayerMotionSample : IBufferElementData
    {
        public double StartTime, EndTime;
        public float3 Start, End;
    }
}
