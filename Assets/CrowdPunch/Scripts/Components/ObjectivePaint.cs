using Unity.Entities;
using Unity.Rendering;

namespace CrowdPunch.Components
{
    // Per-renderer finish. The base color remains owned by hit, shell and docking feedback.
    [MaterialProperty("_ObjectivePaint")]
    public struct ObjectivePaint : IComponentData
    {
        public float Value;

        // Keep in sync with ObjectivePaint.hlsl. Zero leaves scenery unchanged.
        public const float Panel = 1;
        public const float Shutter = 2;
        public const float Opening = 3;
        public const float Strike = 4;
        public const float Cart = 5;
        public const float Armour = 6;
        public const float Lens = 7;
        public const float Dock = 8;
        public const float Pillar = 9;
        public const float GateWall = 10;
        public const float GateBlock = 11;
    }
}
