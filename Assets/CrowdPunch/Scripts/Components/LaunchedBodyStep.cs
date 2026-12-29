using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public struct LaunchedBodyStep : IComponentData
    {
        public float3 Start;
        public uint Sequence;
        public bool InFlight;
    }
}
