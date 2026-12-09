using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public struct EnemySkinBoneBounds
    {
        public int Bone;
        public float3 Center;
        public float3 Extents;
    }

    public struct EnemyPerimeterVisualOffset : IComponentData
    {
        public float2 Value;
    }

    public struct EnemyPerimeterRenderer : IComponentData
    {
        public Entity Animation;
        public float3 OriginalPosition;
        public float3 ShiftedPosition;
        public byte Shifted;
    }
}
