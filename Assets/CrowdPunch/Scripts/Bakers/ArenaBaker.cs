using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Bakers
{
    /// <summary>
    /// Converts arena authoring data into ECS bounds.
    /// </summary>
    public sealed class ArenaBaker : Baker<ArenaAuthoring>
    {
        public override void Bake(ArenaAuthoring authoring)
        {
            Entity entity = GetEntity(TransformUsageFlags.WorldSpace);
            UnityEngine.Vector3 position = authoring.transform.position;
            float3 origin = new float3(position.x, position.y, position.z);

            AddComponent(entity, new ArenaGroundPlane { SurfaceHeight = authoring.GroundSurfaceHeight });

            AddComponent(entity, new ArenaBounds
            {
                Center = origin + authoring.SpacingCenterOffset,
                Extents = authoring.SpacingSize * 0.5f
            });
            if (authoring.UseSpacingAsPerimeter)
            {
                float2 center = (origin + authoring.SpacingCenterOffset).xz;
                float2 half = authoring.SpacingSize.xz * .5f;
                if (math.all(half > 0f))
                {
                    var geometry = ArenaPerimeterBaker.CreateGeometry(new UnityEngine.Vector2[]
                    {
                        center - half, center + new float2(half.x, -half.y),
                        center + half, center + new float2(-half.x, half.y)
                    });
                    AddBlobAsset(ref geometry, out _);
                    AddComponent(entity, new ArenaPerimeter { Geometry = geometry });
                }
            }
            AddComponent(entity, new EnemyDefeatBounds
            {
                Center = origin + authoring.DefeatCenterOffset,
                Extents = authoring.DefeatSize * 0.5f
            });
        }
    }
}
