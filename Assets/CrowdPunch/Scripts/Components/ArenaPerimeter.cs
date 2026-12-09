using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    public struct ArenaPerimeter : IComponentData
    {
        public BlobAssetReference<ArenaPerimeterGeometryData> Geometry;
    }

    public struct ArenaPerimeterGeometryData
    {
        public BlobArray<ArenaPerimeterEdge> Edges;
        public float2 InteriorPoint;
        public float InteriorRadius;
    }

    public struct ArenaPerimeterEdge
    {
        public float2 Start;
        public float2 Tangent;
        public float Length;
    }

    public struct EnemyPerimeterStep : IComponentData
    {
        public float2 Start;
    }
}
