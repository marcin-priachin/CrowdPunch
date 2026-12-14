#if UNITY_6000_6
using Unity.Entities;
using UnityEngine;

namespace CrowdPunch.Components
{
    public struct EnemyDeformationMeshRegistration : ICleanupComponentData
    {
        public EntityId Mesh;
    }
}
#endif
