using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Components
{
    // Bind-space hand markers and torso center follow the final skin, including launch rotation.
    public struct LinkedPairHandAnchors : IComponentData
    {
        public Entity Owner;
        public Entity Root;
        public int LeftBone;
        public int RightBone;
        public int TorsoBone;
        public float3 LeftBindPosition;
        public float3 RightBindPosition;
        public float3 TorsoBindPosition;
    }
}
