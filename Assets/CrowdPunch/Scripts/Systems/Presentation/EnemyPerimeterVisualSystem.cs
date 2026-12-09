using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Deformations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;

namespace CrowdPunch.Systems.Presentation
{
    [BurstCompile, UpdateInGroup(typeof(GamePresentationGroup))]
    // The feedback bridge consumes trail bounds before it supplies impact deformation.
    [UpdateAfter(typeof(EnemyImpactVisualSystem))]
    [UpdateAfter(typeof(EnemyAnimationGroundingSystem))]
    [UpdateAfter(typeof(EnemyArmorVisualSystem))]
    public partial struct EnemyPerimeterVisualSystem : ISystem
    {
        private EntityQuery renderers;

        public void OnCreate(ref SystemState state)
        {
            renderers = SystemAPI.QueryBuilder().WithAll<EnemyPerimeterRenderer, EnemyVisualOwner, LocalToWorld, MaterialMeshInfo>().Build();
            state.RequireForUpdate(renderers);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            if (!SystemAPI.TryGetSingleton<ArenaPerimeter>(out var arena)) return;
            var bounds = new NativeParallelMultiHashMap<Entity, float4>(renderers.CalculateEntityCount(), Allocator.TempJob);
            var dependency = new MeasureJob
            {
                Trails = SystemAPI.GetComponentLookup<EnemyTrailVisual>(true),
                Skin = SystemAPI.GetBufferLookup<SkinMatrix>(true),
                Debris = SystemAPI.GetComponentLookup<EnemyArmorDebris>(true),
                Respawns = SystemAPI.GetComponentLookup<RespawnRequest>(true),
                Bounds = bounds.AsParallelWriter()
            }.ScheduleParallel(renderers, state.Dependency);
            dependency = new ResolveJob { Bounds = bounds, Geometry = arena.Geometry }.ScheduleParallel(dependency);
            var cleanup = bounds.Dispose(dependency);
            dependency = new ApplyJob
            {
                Offsets = SystemAPI.GetComponentLookup<EnemyPerimeterVisualOffset>(true),
                Debris = SystemAPI.GetComponentLookup<EnemyArmorDebris>(true)
            }.ScheduleParallel(renderers, dependency);
            state.Dependency = Unity.Jobs.JobHandle.CombineDependencies(dependency, cleanup);
        }

        [BurstCompile]
        private partial struct MeasureJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<EnemyTrailVisual> Trails;
            [ReadOnly] public BufferLookup<SkinMatrix> Skin;
            [ReadOnly] public ComponentLookup<EnemyArmorDebris> Debris;
            [ReadOnly] public ComponentLookup<RespawnRequest> Respawns;
            public NativeParallelMultiHashMap<Entity, float4>.ParallelWriter Bounds;

            private void Execute(in EnemyPerimeterRenderer renderer, in EnemyVisualOwner owner, in LocalToWorld world)
            {
                if (!Respawns.TryGetComponent(owner.Value, out var respawn) || respawn.IsPooled != 0
                    || Debris.TryGetComponent(renderer.Animation, out var debris) && debris.Detached != 0
                    || !Trails.TryGetComponent(renderer.Animation, out var trail) || !trail.Probes.IsCreated
                    || !Skin.TryGetBuffer(renderer.Animation, out var skin) || skin.Length == 0) return;
                ref var boxes = ref trail.Probes.Value.BoneBounds;
                float2 minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
                // Each skinned vertex is a weighted average of transformed points inside these bone boxes.
                var axes = new float3x3(world.Value);
                for (int i = 0; i < boxes.Length; i++)
                {
                    var box = boxes[i];
                    if (box.Bone < 0 || box.Bone >= skin.Length) continue;
                    var bone = skin[box.Bone].Value;
                    float2 center = math.transform(world.Value, math.mul(bone, new float4(box.Center, 1f))).xz;
                    float2 half = math.abs(math.mul(axes, bone.c0).xz) * box.Extents.x
                        + math.abs(math.mul(axes, bone.c1).xz) * box.Extents.y
                        + math.abs(math.mul(axes, bone.c2).xz) * box.Extents.z;
                    minimum = math.min(minimum, center - half);
                    maximum = math.max(maximum, center + half);
                }
                if (math.all(minimum <= maximum)) Bounds.Add(owner.Value, new float4(minimum, maximum));
            }
        }

        [BurstCompile]
        private partial struct ResolveJob : IJobEntity
        {
            [ReadOnly] public NativeParallelMultiHashMap<Entity, float4> Bounds;
            public BlobAssetReference<ArenaPerimeterGeometryData> Geometry;

            private void Execute(Entity entity, ref EnemyPerimeterVisualOffset offset)
            {
                float2 minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
                foreach (var part in Bounds.GetValuesForKey(entity))
                {
                    minimum = math.min(minimum, part.xy);
                    maximum = math.max(maximum, part.zw);
                }
                offset.Value = math.all(minimum <= maximum)
                    ? EnemyPerimeterVisualGeometry.InsideOffset(ref Geometry.Value, minimum, maximum) : float2.zero;
            }
        }

        [BurstCompile]
        private partial struct ApplyJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<EnemyPerimeterVisualOffset> Offsets;
            [ReadOnly] public ComponentLookup<EnemyArmorDebris> Debris;

            private void Execute(ref EnemyPerimeterRenderer renderer, in EnemyVisualOwner owner, ref LocalToWorld world)
            {
                if (!Offsets.TryGetComponent(owner.Value, out var offset) || math.lengthsq(offset.Value) == 0f
                    || Debris.TryGetComponent(renderer.Animation, out var debris) && debris.Detached != 0) return;
                renderer.OriginalPosition = world.Value.c3.xyz;
                world.Value.c3.xz += offset.Value;
                renderer.ShiftedPosition = world.Value.c3.xyz;
                renderer.Shifted = 1;
            }
        }
    }
}
