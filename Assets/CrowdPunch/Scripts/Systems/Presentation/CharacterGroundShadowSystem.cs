using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Deformations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using PhysicsCollider = Unity.Physics.PhysicsCollider;

namespace CrowdPunch.Systems.Presentation
{
    // VISION-006: hard character shadows on the authored arena floor, including baked-only levels.
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateAfter(typeof(EnemyTrailBoundsSystem))]
    [UpdateAfter(typeof(StandingTurnAnimationSystem))]
    [UpdateAfter(typeof(ChickenAnimationSystem))]
    [UpdateAfter(typeof(RollingAnimationSystem))]
    [UpdateBefore(typeof(EnemyImpactVisualSystem))]
    public partial class CharacterGroundShadowSystem : SystemBase
    {
        private const int BatchSize = 128;
        private const float FloorOffset = .012f;
        private const float FootprintSmoothingTime = .055f;
        private const float MaximumDefeatShadowScale = 1.10f;
        private const float TrooperAndNinjaShadowLengthScale = .75f;
        private static readonly int StrengthId = Shader.PropertyToID("_ShadowStrength");
        private static readonly int TintId = Shader.PropertyToID("_ShadowTint");
        private static readonly ProfilerMarker DrawMarker = new("CrowdPunch.CharacterGroundShadows");

        private readonly Matrix4x4[] transforms = new Matrix4x4[BatchSize];
        private readonly float[] strengths = new float[BatchSize];
        private readonly Plane[] frustum = new Plane[6];
        private readonly HashSet<Entity> pooledOwners = new(256);
        private readonly Dictionary<Entity, float2> footRadii = new(128);
        private readonly Dictionary<Entity, float2> animatedCenters = new(16);
        private Dictionary<Entity, ShadowHistory> previousShadows = new(128);
        private Dictionary<Entity, ShadowHistory> currentShadows = new(128);
        private NativeHashMap<Entity, ProjectedFootprint> defeatedFootprints;
        private PlayerEcsBridge shadowPlayer;
        private ShadowFootprint playerFootprint;
        private uint completedRestart;
        private MaterialPropertyBlock properties;
        private Material material;
        private Mesh disc;
        private RenderParams renderParams;
        private EntityQuery bossBodies;
        private int instanceCount;

        protected override void OnCreate()
        {
            RequireForUpdate<ArenaGroundPlane>();
            bossBodies = SystemAPI.QueryBuilder().WithAll<LocalToWorld, LocalTransform, PhysicsCollider>()
                .WithAny<BossPart, ChickenBoss, DinoBoss, RollingBoss, FinaleBoss>().WithNone<Enemy>().Build();
            defeatedFootprints = new NativeHashMap<Entity, ProjectedFootprint>(16, Allocator.Persistent);
        }

        protected override void OnUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null || !SystemInfo.supportsInstancing)
            {
                ClearShadowHistory();
                return;
            }
            if (material == null) material = Resources.Load<Material>("CharacterGroundShadow");
            if (material == null) return;

            using var scope = DrawMarker.Auto();
            if (completedRestart != GameRestartRegistry.CompletedSequence)
            {
                completedRestart = GameRestartRegistry.CompletedSequence;
                ClearShadowHistory();
            }
            disc ??= CreateDisc();
            properties ??= new MaterialPropertyBlock();
            GeometryUtility.CalculateFrustumPlanes(camera, frustum);
            instanceCount = 0;
            renderParams = new RenderParams(material)
            {
                camera = camera,
                matProps = properties,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion
            };

            Color ambient = RenderSettings.ambientEquatorColor;
            float brightest = Mathf.Max(.001f, Mathf.Max(ambient.r, Mathf.Max(ambient.g, ambient.b)));
            properties.SetVector(TintId, new Vector4(.70f * (.25f + .14f * ambient.r / brightest),
                .80f * (.25f + .14f * ambient.g / brightest), .25f + .14f * ambient.b / brightest, 1f));

            float floor = SystemAPI.GetSingleton<ArenaGroundPlane>().SurfaceHeight;
            float blend = 1f - math.exp(-math.max(0f, SystemAPI.Time.DeltaTime) / FootprintSmoothingTime);
            // Only enabled requests participate. A queued defeat can still be visible.
            // Build membership once for the body, feet and animated anchor passes.
            pooledOwners.Clear();
            foreach (var (request, owner) in SystemAPI.Query<RefRO<RespawnRequest>>().WithEntityAccess())
                if (request.ValueRO.IsPooled != 0) pooledOwners.Add(owner);

            CollectEnemyFootprints();
            CollectDefeatedFootprints();

            // Read the live bridge position so the shadow follows per-frame movement between fixed ticks.
            if (PlayerBridgeRegistry.TryGetBridge(out var player) && player.isActiveAndEnabled && player.Radius > 0f)
            {
                float2 facing = math.normalizesafe(player.Forward.xz, new float2(0, 1));
                float2 radii = player.Radius * new float2(1f, 1.25f);
                System.Span<float3> feet = stackalloc float3[4];
                int count = player.CopyShadowFeet(feet);
                for (int i = 0; i < count; i++)
                    FitFoot(ref radii, feet[i].xz - player.Position.xz, facing, .14f);
                var target = new ShadowFootprint(facing, radii);
                playerFootprint = target.BlendFrom(shadowPlayer == player ? playerFootprint : default, blend);
                shadowPlayer = player;
                AddShadow(player.Position, playerFootprint, floor, .8f, 0f);
            }
            else shadowPlayer = null;

            if (SystemAPI.TryGetSingleton<LoveHeart>(out var heart) &&
                (heart.Phase == LoveHeartPhase.Spawning || heart.Phase == LoveHeartPhase.Flying))
            {
                float2 facing = math.normalizesafe((shadowPlayer != null ? shadowPlayer.Position.xz : float2.zero)
                    - heart.Position.xz, new float2(0, 1));
                var footprint = new ShadowFootprint(facing, new float2(1.05f, .78f));
                float emerge = heart.Phase == LoveHeartPhase.Spawning ? math.smoothstep(.08f, .2f, heart.Age) : 1f;
                AddShadow(heart.Position, footprint, floor, .65f * emerge, math.max(0, heart.Position.y - floor));
            }

            EntityManager.CompleteDependencyBeforeRO<EnemyLifetime>();
            var launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true);
            var lifetimes = SystemAPI.GetComponentLookup<EnemyLifetime>(true);
            var landingAnimations = SystemAPI.GetComponentLookup<EnemyLandingAnimation>(true);
            var animations = SystemAPI.GetComponentLookup<EnemyAnimation>(true);
            var tiers = SystemAPI.GetComponentLookup<EnemyTier>(true);
            foreach (var (pose, agent, ground, enemy) in
                     SystemAPI.Query<RefRO<LocalToWorld>, RefRO<NavigationAgent>, RefRO<EnemyGroundConstraint>>()
                         .WithAll<Enemy>().WithEntityAccess())
            {
                // A queued respawn leaves the enemy visible until it enters the pool.
                if (pooledOwners.Contains(enemy))
                    continue;

                float3 anchor = pose.ValueRO.Position;
                float lift = ground.ValueRO.HasGround != 0 ? anchor.y - ground.ValueRO.Height : 0f;
                float2 facing = GroundFacing(pose.ValueRO);
                float2 radii = math.max(.25f, agent.ValueRO.Radius) * new float2(.85f, 1.05f);
                launches.TryGetComponent(enemy, out var launch);
                bool launched = launch.Phase == EnemyLaunchPhase.Launched;
                bool defeated = launch.Phase == EnemyLaunchPhase.Defeated;
                float2 offset = animatedCenters.TryGetValue(enemy, out var center) ? center - anchor.xz : default;
                if (!defeated && footRadii.TryGetValue(enemy, out var feet)) radii = math.max(radii, feet);

                lifetimes.TryGetComponent(enemy, out var lifetime);
                var history = GetShadowHistory(enemy, lifetime.Generation);
                if (launched) history.LaunchRadii = radii;
                else if (defeated && history.LaunchRadii.x > 0f) radii = history.LaunchRadii;

                if (defeated && defeatedFootprints.TryGetValue(enemy, out var bounds))
                {
                    float2 centerInPose = (bounds.Min + bounds.Max) * .5f;
                    offset = new float2(facing.y, -facing.x) * centerInPose.x + facing * centerInPose.y;
                    // A wide pose can push the bounding-box corners far outside a narrow launch ellipse.
                    float2 extents = (bounds.Max - bounds.Min) * .5f;
                    radii *= math.clamp(math.length(extents / radii), 1f, MaximumDefeatShadowScale);
                }
                // Apply the length adjustment once at draw time so the cached ellipse can serve both phases.
                if ((launched || defeated) && landingAnimations.TryGetComponent(enemy, out var landing)
                    && animations.TryGetComponent(landing.Visual, out var animation))
                {
                    var profile = (EnemyAnimationProfile)animation.Profile;
                    bool trooper = (profile is EnemyAnimationProfile.Goblin or EnemyAnimationProfile.GoblinArmored)
                        && (!tiers.TryGetComponent(enemy, out var tier) || tier.Value != EnemyCombatTier.Elite);
                    if (trooper || profile == EnemyAnimationProfile.Ninja)
                        radii.y *= TrooperAndNinjaShadowLengthScale;
                }
                var target = new ShadowFootprint(facing, radii, offset);
                history.Footprint = target.BlendFrom(history.Footprint, blend);
                currentShadows[enemy] = history;
                AddShadow(anchor, history.Footprint, floor, .65f, lift);
            }

            if (!bossBodies.IsEmptyIgnoreFilter)
            {
                using var bosses = bossBodies.ToEntityArray(Allocator.Temp);
                foreach (Entity boss in bosses)
                {
                    var collider = EntityManager.GetComponentData<PhysicsCollider>(boss);
                    if (!collider.IsValid) continue;
                    var bounds = collider.Value.Value.CalculateAabb();
                    float scale = EntityManager.GetComponentData<LocalTransform>(boss).Scale;
                    var pose = EntityManager.GetComponentData<LocalToWorld>(boss);
                    float lift = pose.Position.y + bounds.Min.y * scale - floor;
                    float radius = math.cmax(bounds.Extents.xz) * .4f * scale;
                    float2 radii = radius * new float2(1f, 1.35f);
                    if (footRadii.TryGetValue(boss, out var feet)) radii = math.max(radii, feet);
                    var target = new ShadowFootprint(GroundFacing(pose), radii);
                    var history = GetShadowHistory(boss, 0);
                    history.Footprint = target.BlendFrom(history.Footprint, blend);
                    currentShadows[boss] = history;
                    AddShadow(pose.Position, history.Footprint, floor, .72f, lift);
                }
            }

            // Carry forward only characters sampled in this update.
            (previousShadows, currentShadows) = (currentShadows, previousShadows);
            currentShadows.Clear();
            Flush();
        }

        private ShadowHistory GetShadowHistory(Entity entity, uint generation) =>
            previousShadows.TryGetValue(entity, out var history) && history.Generation == generation
                ? history : new ShadowHistory { Generation = generation };

        private struct ShadowHistory
        {
            public uint Generation;
            public float2 LaunchRadii;
            public ShadowFootprint Footprint;
        }

        private readonly struct ShadowFootprint
        {
            public readonly float2 Forward, Radii, Offset;

            public ShadowFootprint(float2 forward, float2 radii, float2 offset = default)
            {
                Forward = forward;
                Radii = radii;
                Offset = offset;
            }

            public ShadowFootprint BlendFrom(in ShadowFootprint previous, float blend)
            {
                if (previous.Radii.x <= 0f) return this;

                // A disc with an elliptical footprint has the same outline when flipped 180 degrees.
                float2 axis = math.dot(previous.Forward, Forward) < 0f ? -Forward : Forward;
                return new ShadowFootprint(math.normalizesafe(math.lerp(previous.Forward, axis, blend), axis),
                    math.lerp(previous.Radii, Radii, blend), math.lerp(previous.Offset, Offset, blend));
            }
        }

        private void ClearShadowHistory()
        {
            shadowPlayer = null;
            previousShadows.Clear();
            currentShadows.Clear();
        }

        private void CollectEnemyFootprints()
        {
            footRadii.Clear();
            animatedCenters.Clear();
            // The renderer reads finished poses on the main thread through random-access lookups.
            EntityManager.CompleteDependencyBeforeRO<LocalToWorld>();
            EntityManager.CompleteDependencyBeforeRO<SkinMatrix>();
            var poses = SystemAPI.GetComponentLookup<LocalToWorld>(true);
            var skins = SystemAPI.GetBufferLookup<SkinMatrix>(true);
            foreach (var (footprint, animation, entity) in
                     SystemAPI.Query<RefRO<EnemyShadowFeet>, RefRO<EnemyAnimation>>()
                         .WithAll<SkinMatrix>().WithEntityAccess())
            {
                Entity owner = animation.ValueRO.Owner;
                if (pooledOwners.Contains(owner)) continue;
                if (!poses.TryGetComponent(owner, out var pose)
                    || !poses.TryGetComponent(footprint.ValueRO.Root, out var root)) continue;

                var skin = skins[entity];
                if (skin.Length == 0) continue;
                float2 facing = GroundFacing(pose);
                if (!footRadii.TryGetValue(owner, out var radii)) radii = new float2(.25f, .3f);
                foreach (var foot in footprint.ValueRO.Feet)
                {
                    float3 local = math.mul(skin[foot.Bone].Value, new float4(foot.BindPosition, 1f));
                    float2 offset = math.transform(root.Value, local).xz - pose.Position.xz;
                    FitFoot(ref radii, offset, facing, .12f);
                }
                footRadii[owner] = radii;
            }

            foreach (var (anchor, animation, entity) in
                     SystemAPI.Query<RefRO<EnemyShadowAnchor>, RefRO<EnemyAnimation>>()
                         .WithAll<SkinMatrix>().WithEntityAccess())
            {
                if (pooledOwners.Contains(animation.ValueRO.Owner)) continue;
                ref readonly var sample = ref anchor.ValueRO;
                if (!poses.TryGetComponent(sample.Root, out var root)) continue;
                var skin = skins[entity];
                if (sample.Bone >= skin.Length) continue;

                float3 local = math.mul(skin[sample.Bone].Value, new float4(sample.BindPosition, 1f));
                animatedCenters[animation.ValueRO.Owner] = math.transform(root.Value, local).xz;
            }
        }

        private void CollectDefeatedFootprints()
        {
            defeatedFootprints.Clear();
            EntityManager.CompleteDependencyBeforeRO<EnemyLaunchState>();
            EntityManager.CompleteDependencyBeforeRO<EnemyArmor>();
            // The draw consumes the result in the same frame.
            new DefeatedFootprintJob
            {
                Respawns = SystemAPI.GetComponentLookup<RespawnRequest>(true),
                Launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true),
                Poses = SystemAPI.GetComponentLookup<LocalToWorld>(true),
                ArmorVisuals = SystemAPI.GetComponentLookup<EnemyArmorVisual>(true),
                Armors = SystemAPI.GetComponentLookup<EnemyArmor>(true),
                Footprints = defeatedFootprints
            }.Run();
        }

        private struct ProjectedFootprint
        {
            public float2 Min;
            public float2 Max;
        }

        [BurstCompile]
        private partial struct DefeatedFootprintJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<RespawnRequest> Respawns;
            [ReadOnly] public ComponentLookup<EnemyLaunchState> Launches;
            [ReadOnly] public ComponentLookup<LocalToWorld> Poses;
            [ReadOnly] public ComponentLookup<EnemyArmorVisual> ArmorVisuals;
            [ReadOnly] public ComponentLookup<EnemyArmor> Armors;
            public NativeHashMap<Entity, ProjectedFootprint> Footprints;

            private void Execute(Entity entity, in EnemyTrailVisual visual, in DynamicBuffer<SkinMatrix> skin)
            {
                if (!Launches.TryGetComponent(visual.Owner, out var launch) || launch.Phase != EnemyLaunchPhase.Defeated
                    || Respawns.HasComponent(visual.Owner) && Respawns.IsComponentEnabled(visual.Owner)
                    && Respawns[visual.Owner].IsPooled != 0
                    || !visual.Probes.IsCreated || !Poses.TryGetComponent(visual.Owner, out var owner)
                    || !Poses.TryGetComponent(visual.Root, out var root) || skin.Length == 0) return;

                // Detached armor moves independently of the body and should not stretch its shadow.
                if (ArmorVisuals.TryGetComponent(entity, out var armorVisual)
                    && (!Armors.TryGetComponent(visual.Owner, out var armor) || armor.Stages < armorVisual.StagesRequired)) return;

                ref var vertices = ref visual.Probes.Value.Vertices;
                if (vertices.Length == 0) return;

                float2 facing = GroundFacing(owner);
                float2 right = new(facing.y, -facing.x);
                var rootMatrix = root.Value;
                var projectedRoot = new float2x4(
                    Project(rootMatrix.c0.xz, right, facing),
                    Project(rootMatrix.c1.xz, right, facing),
                    Project(rootMatrix.c2.xz, right, facing),
                    Project(root.Position.xz - owner.Position.xz, right, facing));
                var matrices = skin.AsNativeArray();
                if (!Footprints.TryGetValue(visual.Owner, out var bounds))
                    bounds = new ProjectedFootprint { Min = float.PositiveInfinity, Max = float.NegativeInfinity };

                for (int i = 0; i < vertices.Length; i++)
                {
                    ref var vertex = ref vertices[i];
                    float4 point = new(vertex.Position, 1f);
                    float3 local = math.mul(matrices[vertex.Bones.x].Value, point) * vertex.Weights.x;
                    if (vertex.Weights.y > 0f) local += math.mul(matrices[vertex.Bones.y].Value, point) * vertex.Weights.y;
                    if (vertex.Weights.z > 0f) local += math.mul(matrices[vertex.Bones.z].Value, point) * vertex.Weights.z;
                    if (vertex.Weights.w > 0f) local += math.mul(matrices[vertex.Bones.w].Value, point) * vertex.Weights.w;
                    float2 projected = math.mul(projectedRoot, new float4(local, 1f));
                    bounds.Min = math.min(bounds.Min, projected);
                    bounds.Max = math.max(bounds.Max, projected);
                }
                Footprints[visual.Owner] = bounds;
            }

            private static float2 Project(float2 offset, float2 right, float2 forward) =>
                new(math.dot(offset, right), math.dot(offset, forward));
        }

        private static float2 GroundFacing(in LocalToWorld pose) =>
            math.normalizesafe(pose.Forward.xz, new float2(0, 1));

        private static void FitFoot(ref float2 radii, float2 offset, float2 forward, float padding)
        {
            float2 right = new(forward.y, -forward.x);
            float2 corner = math.abs(new float2(math.dot(offset, right), math.dot(offset, forward))) + padding;
            radii = math.max(radii, corner);
            // A diagonal foot needs room inside the ellipse, including at the faceted rim.
            radii *= math.max(1f, math.length(corner / radii) * 1.015f);
        }

        private void AddShadow(float3 anchor, in ShadowFootprint footprint, float floor, float strength, float lift)
        {
            float2 position = anchor.xz + footprint.Offset;
            Vector3 center = new(position.x, floor + FloorOffset, position.y);
            float2 forward = footprint.Forward;
            float2 radii = footprint.Radii * 1.10f;
            float maxRadius = math.cmax(radii);
            foreach (Plane plane in frustum)
                if (Vector3.Dot(plane.normal, center) + plane.distance < -maxRadius) return;

            strength *= 1f - .78f * math.saturate(lift / math.max(2f, radii.x * 4f));
            strength = math.saturate(strength * (1.12f * 1.19f));
            transforms[instanceCount] = new Matrix4x4(
                new Vector4(forward.y * radii.x, 0f, -forward.x * radii.x, 0f),
                new Vector4(0f, 1f, 0f, 0f),
                new Vector4(forward.x * radii.y, 0f, forward.y * radii.y, 0f),
                new Vector4(center.x, center.y, center.z, 1f));
            strengths[instanceCount++] = strength;
            if (instanceCount == BatchSize) Flush();
        }

        private void Flush()
        {
            if (instanceCount == 0) return;
            properties.SetFloatArray(StrengthId, strengths);
            Graphics.RenderMeshInstanced(renderParams, disc, 0, transforms, instanceCount);
            instanceCount = 0;
        }

        protected override void OnDestroy()
        {
            defeatedFootprints.Dispose();
            if (disc != null) Object.Destroy(disc);
        }

        protected override void OnStopRunning() => ClearShadowHistory();

        private static Mesh CreateDisc()
        {
            const int sides = 20;
            var vertices = new Vector3[sides + 1];
            var triangles = new int[sides * 3];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (2f * Mathf.PI / sides);
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                triangles[i * 3 + 1] = (i + 1) % sides + 1;
                triangles[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "Character ground shadow disc" };
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
