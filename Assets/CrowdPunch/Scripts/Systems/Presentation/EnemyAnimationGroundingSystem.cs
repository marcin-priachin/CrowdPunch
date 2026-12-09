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
    // TRAIL-006 / INFO-004: measure the actual blended skin, then translate it in world-up.
    // Neither physics transforms nor authored bone rotations/scales are changed.
    [BurstCompile, UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateAfter(typeof(EnemyAnimationSystem))]
    [UpdateAfter(typeof(StandingTurnAnimationSystem))]
    public partial struct EnemyAnimationGroundingSystem : ISystem
    {
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            bool hasGround = SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var ground);
            state.Dependency = new GroundPoseJob
            {
                Roots = SystemAPI.GetComponentLookup<LocalToWorld>(true),
                Respawns = SystemAPI.GetComponentLookup<RespawnRequest>(true),
                Launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true),
                Playback = SystemAPI.GetComponentLookup<EnemyAnimationPlayback>(true),
                GroundY = ground.SurfaceHeight,
                HasGround = hasGround
            }.ScheduleParallel(state.Dependency);
            state.Dependency = new DinoEquipmentJob
            {
                Poses = SystemAPI.GetComponentLookup<EnemyAnimationGrounding>(true)
            }.ScheduleParallel(state.Dependency);
            state.Dependency = new GroundBoundsJob
            {
                Poses = SystemAPI.GetComponentLookup<EnemyAnimationGrounding>(true),
                DinoEquipment = SystemAPI.GetComponentLookup<DinoEquipmentGrounding>(true)
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        private partial struct GroundPoseJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<LocalToWorld> Roots;
            [ReadOnly] public ComponentLookup<RespawnRequest> Respawns;
            [ReadOnly] public ComponentLookup<EnemyLaunchState> Launches;
            [ReadOnly] public ComponentLookup<EnemyAnimationPlayback> Playback;
            public float GroundY;
            public bool HasGround;

            private void Execute(Entity entity, ref EnemyAnimationGrounding grounding, ref DynamicBuffer<SkinMatrix> skin)
            {
                grounding.Offset = 0;
                if (!HasGround || !grounding.Mesh.IsCreated || !Roots.HasComponent(grounding.Root) || skin.Length == 0) return;
                bool hasLaunch = Launches.TryGetComponent(grounding.Owner, out var launch);
                bool launched = hasLaunch && launch.Phase == EnemyLaunchPhase.Launched;
                if (grounding.DefeatOnly && (!hasLaunch || launch.Phase != EnemyLaunchPhase.Defeated)) return;
                float clearance = math.max(0f, grounding.Clearance);
                if (grounding.LaunchedOnly && !launched)
                {
                    if (!hasLaunch || launch.Phase != EnemyLaunchPhase.Defeated
                        || !Playback.TryGetComponent(entity, out var playback) || playback.DefeatFlightWeight <= 0f) return;
                    clearance *= playback.DefeatFlightWeight;
                }
                if (Respawns.HasComponent(grounding.Owner) && Respawns.IsComponentEnabled(grounding.Owner)
                    && Respawns[grounding.Owner].IsPooled != 0) return;
                float4x4 root = Roots[grounding.Root].Value;
                var axes = new float3x3(root);
                if (math.abs(math.determinant(axes)) < .000001f) return;
                float3 upRow = new float3(root.c0.y, root.c1.y, root.c2.y);
                float bottom = float.PositiveInfinity;
                ref var mesh = ref grounding.Mesh.Value;
                for (int index = 0; index < mesh.Vertices.Length; index++)
                {
                    var vertex = mesh.Vertices[index];
                    float4 point = new float4(vertex.Position, 1);
                    float3 position = math.mul(skin[vertex.Bones.x].Value, point) * vertex.Weights.x
                        + math.mul(skin[vertex.Bones.y].Value, point) * vertex.Weights.y
                        + math.mul(skin[vertex.Bones.z].Value, point) * vertex.Weights.z
                        + math.mul(skin[vertex.Bones.w].Value, point) * vertex.Weights.w;
                    bottom = math.min(bottom, root.c3.y + math.dot(upRow, position));
                }
                float lift = GroundY + clearance - bottom;
                // Grounded clips sit at the configured gap, including authored vertical root offsets.
                // Launched bodies retain their physical flight height and only receive a minimum clamp.
                if (!grounding.PlantOnGround && (!hasLaunch || launched || grounding.LaunchedOnly))
                    lift = math.max(0, lift);
                if (!math.isfinite(lift) || math.abs(lift) <= .000001f) return;
                grounding.Offset = math.mul(math.inverse(axes), new float3(0, lift, 0));
                Translate(ref skin, grounding.Offset);
            }
        }

        [BurstCompile]
        private partial struct DinoEquipmentJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<EnemyAnimationGrounding> Poses;

            private void Execute(in DinoEquipmentGrounding equipment, ref DynamicBuffer<SkinMatrix> skin)
            {
                if (Poses.TryGetComponent(equipment.Body, out var body)) Translate(ref skin, body.Offset);
            }
        }

        internal static void Translate(ref DynamicBuffer<SkinMatrix> skin, float3 offset)
        {
            if (math.all(offset == float3.zero)) return;
            for (int bone = 0; bone < skin.Length; bone++)
            {
                var pose = skin[bone].Value;
                pose.c3 += offset;
                skin[bone] = new SkinMatrix { Value = pose };
            }
        }

        [BurstCompile]
        private partial struct GroundBoundsJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<EnemyAnimationGrounding> Poses;
            [ReadOnly] public ComponentLookup<DinoEquipmentGrounding> DinoEquipment;

            private void Execute(in EnemyGroundingVisual visual, ref RenderBounds bounds)
            {
                Entity support = DinoEquipment.TryGetComponent(visual.Animation, out var equipment)
                    ? equipment.Body : visual.Animation;
                if (!Poses.TryGetComponent(support, out var pose)) return;
                var authored = visual.AuthoredBounds;
                authored.Center += pose.Offset;
                bounds.Value = authored;
            }
        }
    }
}
