using CrowdPunch.Authoring;
using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Bakers
{
    public sealed class LoveHeartBaker : Baker<LoveHeartAuthoring>
    {
        public override void Bake(LoveHeartAuthoring authoring)
        {
            // Aim queries use the same world pose as other targets, without adding a solid collider.
            var entity = GetEntity(TransformUsageFlags.Dynamic);
            float3 forward = authoring.transform.forward;
            AddComponent(entity, new LoveHeart
            {
                Position = authoring.transform.position,
                Heading = math.normalizesafe(forward.xz, new float2(1, 0)),
                Radius = authoring.hitRadius,
                CruiseSpeed = authoring.cruiseSpeed,
                EscapeSpeed = math.max(authoring.cruiseSpeed, authoring.escapeSpeed),
                Remaining = authoring.lifetimeSeconds,
                WarningSeconds = math.min(authoring.lifetimeSeconds, authoring.warningSeconds)
            });
            AddBuffer<LoveHeartSweep>(entity);
            if (authoring.sequence == null) return;
            DependsOn(authoring.spawnClip);
            AddComponent(entity, new LoveHeartSpawn
            {
                Sequence = GetEntity(authoring.sequence, TransformUsageFlags.None),
                WaveIndex = authoring.wave - 1,
                Batch = authoring.batch,
                Duration = authoring.spawnClip != null ? authoring.spawnClip.length : 0f,
                Lifetime = authoring.lifetimeSeconds
            });
        }
    }
}
