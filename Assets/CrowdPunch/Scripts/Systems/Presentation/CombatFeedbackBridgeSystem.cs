using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using Unity.Rendering;

namespace CrowdPunch.Systems.Presentation
{
    [UpdateInGroup(typeof(GamePresentationGroup))]
    [UpdateAfter(typeof(PresentationBridgeSystem))]
    [UpdateAfter(typeof(GauntletCompletionSystem))]
    [UpdateBefore(typeof(EnemyImpactVisualSystem))]
    public partial struct CombatFeedbackBridgeSystem : ISystem
    {
        private uint restart;
        private NativeParallelHashMap<Entity, AABB> modelBounds;
        private NativeParallelHashMap<Entity, AABB> poseBounds;
        private NativeList<DeferredImpact> backgroundImpacts;
        private NativeList<CombatFeedbackMessage> objectImpacts;

        private struct DeferredImpact
        {
            public CombatFeedbackMessage Message;
            public GameplaySfxCue? Reaction;
        }
        private EntityQuery visuals;
        public void OnCreate(ref SystemState state)
        {
            modelBounds = new NativeParallelHashMap<Entity, AABB>(256, Allocator.Persistent);
            poseBounds = new NativeParallelHashMap<Entity, AABB>(256, Allocator.Persistent);
            backgroundImpacts = new NativeList<DeferredImpact>(8, Allocator.Persistent);
            objectImpacts = new NativeList<CombatFeedbackMessage>(8, Allocator.Persistent);
            visuals = state.GetEntityQuery(ComponentType.ReadOnly<EnemyVisualOwner>(),
                ComponentType.ReadOnly<RenderBounds>(), ComponentType.ReadOnly<LocalToWorld>());
        }
        public void OnDestroy(ref SystemState state)
        {
            modelBounds.Dispose();
            poseBounds.Dispose();
            backgroundImpacts.Dispose();
            objectImpacts.Dispose();
        }
        public void OnUpdate(ref SystemState state)
        {
            bool available = PlayerBridgeRegistry.TryGetBridge(out PlayerEcsBridge bridge)
                && bridge.FeedbackSettings != null;
            var settings = available ? bridge.FeedbackSettings : null;
            bool reset = restart != GameRestartRegistry.Sequence || !available || !bridge.gameObject.activeInHierarchy
                || !FeedbackTimeController.AllowsLaunchTrails;
            bool trailsOnly = FeedbackTimeController.IsSuspended;
            restart = GameRestartRegistry.Sequence;
            modelBounds.Clear();
            poseBounds.Clear();
            backgroundImpacts.Clear();
            objectImpacts.Clear();
            bool boundsReady = false;
            float dt = UnityEngine.Time.unscaledDeltaTime;
            float launchDelta = trailsOnly ? UnityEngine.Time.deltaTime : dt;
            int emitted = 0;
            int departures = 0;
            int trails = 0;
            bool hasFloor = SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var floor);
            bridge?.BeginTrails();
            foreach (var (feedback, launch, transform, velocity, entity) in
                     SystemAPI.Query<RefRW<EnemyImpactFeedback>, RefRO<EnemyLaunchState>, RefRO<LocalTransform>, RefRO<PhysicsVelocity>>()
                         .WithEntityAccess())
            {
                if (!reset && feedback.ValueRO.ObjectImpact.Pending != 0)
                    CollectObjectImpact(ref feedback.ValueRW, settings, SystemAPI.Time.ElapsedTime);
                if (feedback.ValueRO.DefeatDustSize > 0f)
                {
                    if (!reset && backgroundImpacts.Length < settings.MaximumImpactsPerFrame)
                        backgroundImpacts.Add(new DeferredImpact
                        {
                            Message = new CombatFeedbackMessage
                            {
                                Kind = CombatImpactKind.DefeatDust, Position = feedback.ValueRO.DefeatDustPosition,
                                Intensity = math.unlerp(.75f, 1.8f, feedback.ValueRO.DefeatDustSize)
                            }
                        });
                    feedback.ValueRW.DefeatDustSize = 0f;
                }

                bool pooled = SystemAPI.HasComponent<RespawnRequest>(entity)
                    && SystemAPI.IsComponentEnabled<RespawnRequest>(entity);
                byte defeated = (byte)(launch.ValueRO.Phase == EnemyLaunchPhase.Defeated ? 1 : 0);
                // The defeat animation and RespawnRequest can start on the same simulation tick.
                bool knockout = defeated != 0 && feedback.ValueRO.WasDefeated == 0
                    && (!pooled || SystemAPI.GetComponent<RespawnRequest>(entity).IsPooled == 0);
                bool landing = !pooled && feedback.ValueRO.WasLaunched != 0 && launch.ValueRO.Phase == EnemyLaunchPhase.Recovering;
                if (!reset && !trailsOnly && (knockout || landing) && backgroundImpacts.Length < settings.MaximumImpactsPerFrame)
                {
                    float3 position = transform.ValueRO.Position;
                    if (landing && hasFloor) position.y = floor.SurfaceHeight + .12f;
                    backgroundImpacts.Add(new DeferredImpact
                    {
                        Message = new CombatFeedbackMessage
                        {
                            Kind = knockout ? CombatImpactKind.EnemyDefeat : CombatImpactKind.Landing,
                            Position = position
                        }
                    });
                }
                if (reset || pooled)
                {
                    feedback.ValueRW = pooled ? new EnemyImpactFeedback { WasDefeated = defeated } : new EnemyImpactFeedback
                    {
                        WasDefeated = defeated,
                        ObservedLaunchSequence = launch.ValueRO.LaunchSequence,
                        WasBanked = (byte)(launch.ValueRO.WallBankCount > 0 ? 1 : 0),
                        WasLaunched = (byte)(launch.ValueRO.Phase == EnemyLaunchPhase.Launched ? 1 : 0),
                        LaunchAge = float.MaxValue
                    };
                    continue;
                }
                ref var f = ref feedback.ValueRW;
                bool firstBank = launch.ValueRO.WallBankCount == 1
                    && (f.WasBanked == 0 || f.ObservedLaunchSequence != launch.ValueRO.LaunchSequence);
                f.WasBanked = (byte)(launch.ValueRO.WallBankCount > 0 ? 1 : 0);
                f.WasDefeated = defeated;
                f.VisualRemaining = trailsOnly ? 0f : math.max(0f, f.VisualRemaining - dt);
                f.FlashRemaining = trailsOnly ? 0f : math.max(0f, f.FlashRemaining - dt);
                if (trailsOnly)
                {
                    f.Pending = 0;
                }
                else if (f.Pending != 0)
                {
                    f.Pending = 0;
                    bool punch = f.Kind == CombatImpactKind.Punch;
                    bool environment = f.Kind is CombatImpactKind.Environment or CombatImpactKind.Obstacle;
                    float minimum = environment ? settings.EnvironmentMinimumSpeed : settings.MinimumCollisionSpeed;
                    if (punch || f.Speed >= minimum && f.Impulse >= settings.MinimumCollisionImpulse)
                    {
                        f.NextContactTime = SystemAPI.Time.ElapsedTime + settings.ContactFeedbackInterval;
                        float intensity = math.saturate(settings.SingleImpactIntensity * (punch ? math.max(.4f, settings.Intensity(f.Speed)) : settings.Intensity(f.Speed))
                            * settings.ChainMultiplier(f.PlayerOwned != 0 ? f.ChainDepth : 0));
                        f.Intensity = intensity;
                        f.VisualDirection = f.Direction;
                        f.Squash = settings.SquashAmount;
                        f.Flash = punch || settings.UseReducedFlashes ? 0f : settings.EnemyFlashIntensity;
                        f.VisualDuration = settings.SquashDuration;
                        f.FlashDuration = settings.FlashDuration;
                        f.VisualRemaining = intensity >= settings.DeformationThreshold ? f.VisualDuration : 0f;
                        f.FlashRemaining = f.Flash > 0f && intensity >= settings.DeformationThreshold ? f.FlashDuration : 0f;
                        if (emitted < settings.MaximumImpactsPerFrame && (punch || backgroundImpacts.Length < settings.MaximumImpactsPerFrame))
                        {
                            var impact = new DeferredImpact
                            {
                                Message = new CombatFeedbackMessage { Kind = f.Kind, Position = f.Position,
                                    FirstWallBank = firstBank && f.Kind == CombatImpactKind.Obstacle,
                                    Direction = f.Direction, Intensity = intensity, ChainDepth = f.ChainDepth, PlayerOwned = f.PlayerOwned != 0 },
                            };
                            if (!SystemAPI.HasComponent<SnakeSegment>(entity) && SystemAPI.HasComponent<EnemyArchetype>(entity))
                            {
                                var kind = SystemAPI.GetComponent<EnemyArchetype>(entity).Value;
                                if (kind == EnemyArchetypeKind.LinkedPair && punch && SystemAPI.HasComponent<LinkedPairEndpoint>(entity))
                                {
                                    var record = SystemAPI.GetComponent<LinkedPairEndpoint>(entity).Pair;
                                    if (SystemAPI.HasComponent<LinkedPair>(record))
                                        impact.Reaction = SystemAPI.GetComponent<LinkedPair>(record).A == entity
                                            ? GameplaySfxCue.PairHitA : GameplaySfxCue.PairHitB;
                                }
                                else if (kind != EnemyArchetypeKind.Armored || !SystemAPI.HasComponent<EnemyArmor>(entity)
                                    || SystemAPI.GetComponent<EnemyArmor>(entity).Stages == 0)
                                    impact.Reaction = HitReaction(kind, impact.Message);
                            }
                            if (punch)
                            {
                                Publish(bridge, impact);
                                emitted++;
                            }
                            else backgroundImpacts.Add(impact);
                        }
                    }
                }
                float speed = math.length(velocity.ValueRO.Linear);
                bool launched = launch.ValueRO.Phase == EnemyLaunchPhase.Launched;
                bool newLaunch = launched && (f.WasLaunched == 0 || f.ObservedLaunchSequence != launch.ValueRO.LaunchSequence);
                f.LaunchAge = newLaunch ? 0f : f.LaunchAge + launchDelta;
                f.WasLaunched = (byte)(launched ? 1 : 0);
                f.ObservedLaunchSequence = launch.ValueRO.LaunchSequence;
                f.LaunchSnapDuration = launched && !trailsOnly && settings.LaunchBodySnap ? math.max(.06f, settings.LaunchBodySnapDuration) : 0f;
                f.LaunchCompression = settings.LaunchBodyCompression;
                f.LaunchStretch = settings.LaunchBodyStretch;
                if (newLaunch) f.LaunchDirection = math.normalizesafe(velocity.ValueRO.Linear, new float3(0, 0, 1));
                float3 centre = transform.ValueRO.Position, size = new float3(1);
                if (launched)
                {
                    if (!boundsReady)
                    {
                        GatherLaunchBounds(ref state);
                        boundsReady = true;
                    }
                    float3 forward = math.normalizesafe(velocity.ValueRO.Linear * new float3(1, 0, 1), new float3(0, 0, 1));
                    float3 right = new float3(forward.z, 0, -forward.x);
                    if (poseBounds.TryGetValue(entity, out var pose))
                    {
                        centre = right * pose.Center.x + new float3(0, pose.Center.y, 0) + forward * pose.Center.z;
                        size = pose.Extents * 2;
                    }
                    else if (modelBounds.TryGetValue(entity, out var bounds))
                    {
                        centre = bounds.Center;
                        size = new float3(math.dot(math.abs(right), bounds.Extents), bounds.Extents.y,
                            math.dot(math.abs(forward), bounds.Extents)) * 2;
                    }
                    // Outside the bounded skin-probe budget, avoid using the oversized
                    // animation-culling envelope as the snap pivot.
                    f.LaunchPivot = poseBounds.ContainsKey(entity) ? centre : transform.ValueRO.Position;
                    if (newLaunch && !trailsOnly && (settings.LaunchDeparturePuff || bridge.GameplayAudio != null)
                        && departures++ < settings.MaximumImpactsPerFrame)
                    {
                        bridge.ReceiveLaunch(centre, f.LaunchDirection, size);
                        if (bridge.GameplayAudio != null && !SystemAPI.HasComponent<SnakeSegment>(entity)
                            && SystemAPI.HasComponent<EnemyArchetype>(entity))
                        {
                            var cue = LaunchReaction(SystemAPI.GetComponent<EnemyArchetype>(entity).Value,
                                launch.ValueRO, settings.ExceptionalChainDepth);
                            if (cue.HasValue) bridge.ReceiveGameplaySfx(cue.Value, centre);
                        }
                    }
                }
                if (launch.ValueRO.Phase == EnemyLaunchPhase.Launched && speed >= settings.TrailMinimumSpeed
                    && trails++ < settings.MaximumTrails)
                {
                    ulong id = ((ulong)(uint)entity.Version << 32) | (uint)entity.Index;
                    bridge.ReceiveTrail(id, launch.ValueRO.LaunchSequence, centre, speed,
                        launch.ValueRO.Owner == EnemyLaunchOwner.Player ? launch.ValueRO.FeedbackChainDepth : 0,
                        size, f.LaunchAge);
                }
            }
            // Confirmed punches emit first, then objective contacts.
            if (!reset)
            {
                int remaining = math.min(objectImpacts.Length, settings.MaximumImpactsPerFrame - emitted);
                for (int i = 0; i < remaining; i++) bridge.ReceiveImpact(objectImpacts[i]);
                emitted += remaining;
            }
            if (!reset)
            {
                int remaining = math.min(backgroundImpacts.Length, settings.MaximumImpactsPerFrame - emitted);
                for (int i = 0; i < remaining; i++) Publish(bridge, backgroundImpacts[i]);
            }
            bridge?.EndTrails();
        }

        private void GatherLaunchBounds(ref SystemState state)
        {
            var launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true);
            var respawns = SystemAPI.GetComponentLookup<RespawnRequest>(true);
            int count = visuals.CalculateEntityCount();
            if (modelBounds.Capacity < count) modelBounds.Capacity = math.ceilpow2(count);
            if (poseBounds.Capacity < count) poseBounds.Capacity = math.ceilpow2(count);
            foreach (var (owner, bounds, world) in SystemAPI.Query<RefRO<EnemyVisualOwner>, RefRO<RenderBounds>, RefRO<LocalToWorld>>()
                .WithNone<DisableRendering>())
            {
                Entity root = owner.ValueRO.Value;
                if (!launches.TryGetComponent(root, out var launch) || launch.Phase != EnemyLaunchPhase.Launched
                    || respawns.HasComponent(root) && respawns.IsComponentEnabled(root)) continue;
                var local = bounds.ValueRO.Value;
                var matrix = world.ValueRO.Value;
                float3 centre = math.transform(matrix, local.Center);
                float3 extents = math.abs(matrix.c0.xyz) * local.Extents.x
                    + math.abs(matrix.c1.xyz) * local.Extents.y + math.abs(matrix.c2.xyz) * local.Extents.z;
                float3 min = centre - extents, max = centre + extents;
                if (modelBounds.TryGetValue(root, out var previous))
                {
                    min = math.min(min, previous.Center - previous.Extents);
                    max = math.max(max, previous.Center + previous.Extents);
                }
                modelBounds[root] = new AABB { Center = (min + max) * .5f, Extents = (max - min) * .5f };
            }
            foreach (var visual in SystemAPI.Query<RefRO<EnemyTrailVisual>>())
            {
                var v = visual.ValueRO;
                if (math.cmax(v.Size) <= .001f || !SystemAPI.HasComponent<PhysicsVelocity>(v.Owner)) continue;
                float3 forward = math.normalizesafe(SystemAPI.GetComponent<PhysicsVelocity>(v.Owner).Linear * new float3(1, 0, 1), new float3(0, 0, 1));
                float3 right = new float3(forward.z, 0, -forward.x);
                float3 centre = new float3(math.dot(v.Center, right), v.Center.y, math.dot(v.Center, forward));
                float3 min = centre - v.Size * .5f, max = centre + v.Size * .5f;
                if (poseBounds.TryGetValue(v.Owner, out var previous))
                {
                    min = math.min(min, previous.Center - previous.Extents);
                    max = math.max(max, previous.Center + previous.Extents);
                }
                poseBounds[v.Owner] = new AABB { Center = (min + max) * .5f, Extents = (max - min) * .5f };
            }
        }

        private void CollectObjectImpact(ref EnemyImpactFeedback feedback, Configuration.CombatFeedbackSettings settings, double time)
        {
            var contact = feedback.ObjectImpact;
            feedback.ObjectImpact = default;
            if (contact.Confirmed == 0 && (contact.Speed < settings.MinimumCollisionSpeed
                || contact.Impulse < settings.MinimumCollisionImpulse)) return;

            feedback.NextContactTime = time + settings.ContactFeedbackInterval;
            if (objectImpacts.Length >= settings.MaximumImpactsPerFrame) return;
            float intensity = math.saturate(settings.SingleImpactIntensity * settings.Intensity(contact.Speed)
                * settings.ChainMultiplier(contact.PlayerOwned != 0 ? contact.ChainDepth : 0));
            objectImpacts.Add(new CombatFeedbackMessage
            {
                Kind = CombatImpactKind.InteractiveObject, Position = contact.Position, Direction = contact.Direction,
                Intensity = contact.Confirmed != 0 ? math.max(.42f, intensity) : intensity,
                ChainDepth = contact.ChainDepth, PlayerOwned = contact.PlayerOwned != 0
            });
        }

        private static void Publish(PlayerEcsBridge bridge, DeferredImpact impact)
        {
            bridge.ReceiveImpact(impact.Message);
            if (impact.Reaction.HasValue) bridge.ReceiveGameplaySfx(impact.Reaction.Value, impact.Message.Position);
        }

        private static GameplaySfxCue? HitReaction(EnemyArchetypeKind kind, in CombatFeedbackMessage impact)
        {
            bool punch = impact.Kind == CombatImpactKind.Punch;
            bool bump = impact.Kind == CombatImpactKind.EnemyCollision;
            if (kind == EnemyArchetypeKind.Dasher)
                return punch || bump ? GameplaySfxCue.GoblinGrunt : null;
            if (kind is not (EnemyArchetypeKind.Baseline or EnemyArchetypeKind.Ranged
                or EnemyArchetypeKind.Armored or EnemyArchetypeKind.LinkedPair)) return null;
            if (GameplaySfx.IsAudibleBank(impact)) return GameplaySfxCue.TrooperBank;
            if (bump) return GameplaySfxCue.TrooperBump;
            if (!punch) return null;
            return kind switch
            {
                EnemyArchetypeKind.Ranged => GameplaySfxCue.RangerHit,
                EnemyArchetypeKind.Armored => GameplaySfxCue.UnarmoredHit,
                _ => GameplaySfxCue.TrooperPunch
            };
        }

        internal static GameplaySfxCue? LaunchReaction(EnemyArchetypeKind kind, in EnemyLaunchState launch, int exceptional)
        {
            // The longer Ranged, Armored and paired reactions already cover a direct punch flight.
            if (kind is not (EnemyArchetypeKind.Baseline or EnemyArchetypeKind.Ranged
                or EnemyArchetypeKind.Armored or EnemyArchetypeKind.LinkedPair)) return null;
            if (launch.LastCause == EnemyLaunchCause.PlayerPunch && kind != EnemyArchetypeKind.Baseline) return null;
            return launch.Owner == EnemyLaunchOwner.Player && launch.FeedbackChainDepth >= exceptional
                ? GameplaySfxCue.TrooperLongLaunch : GameplaySfxCue.TrooperLaunch;
        }
    }
}
