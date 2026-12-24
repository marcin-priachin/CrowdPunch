using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(MushroomShooterAttackSystem))]
    [UpdateBefore(typeof(EnemyRecoverySystem))]
    [UpdateBefore(typeof(EnemyFacingSystem))]
    [UpdateBefore(typeof(PlayerContactDamageSystem))]
    public partial struct MushroomBeamSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<MushroomBeam>();
            state.RequireForUpdate<PlayerSnapshot>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager;
            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            var player = SystemAPI.GetSingleton<PlayerSnapshot>();
            var enemies = SystemAPI.GetComponentLookup<Enemy>(true);
            var bounds = world.CalculateAabb();
            PlayerBridgeRegistry.TryGetBridge(out var bridge);
            double now = SystemAPI.Time.ElapsedTime;
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            var hits = new NativeList<ColliderCastHit>(Allocator.Temp);
            var damaged = new NativeHashSet<Entity>(16, Allocator.Temp);
            var heartSweeps = SystemAPI.TryGetSingleton<LoveHeart>(out var heart) && heart.Phase == LoveHeartPhase.Flying
                ? SystemAPI.GetSingletonBuffer<LoveHeartSweep>() : default;
            foreach (var (beamRef, entity) in SystemAPI.Query<RefRW<MushroomBeam>>().WithEntityAccess())
            {
                ref var beam = ref beamRef.ValueRW;
                bool hostile = beam.Owner == EnemyLaunchOwner.Enemy;
                bool sweeping = !hostile && beam.SweepHalfAngle > 0f;
                if ((sweeping ? beam.SweepProgress >= 1f : now >= beam.ExpiresAt) || !em.HasComponent<ArenaGroundPlane>(beam.Arena)
                    || hostile && !CanContinueFiring(em, beam.Emitter))
                {
                    commands.DestroyEntity(entity);
                    continue;
                }

                float ground = em.GetComponentData<ArenaGroundPlane>(beam.Arena).SurfaceHeight;
                if (!hostile)
                {
                    var history = em.GetBuffer<BodyProjectileHit>(entity);
                    // A lifetime can change between ticks, never between rays of this synchronous sweep.
                    damaged.Clear();
                    foreach (var hit in history)
                    {
                        uint generation = em.HasComponent<EnemyLifetime>(hit.Enemy)
                            ? em.GetComponentData<EnemyLifetime>(hit.Enemy).Generation : 0;
                        if (hit.Lifetime == generation) damaged.Add(hit.Enemy);
                    }
                    float3 muzzle = TrackMuzzle(em, ref beam);
                    ResolveLaunchBeam(ref beam, muzzle, entity, world, enemies, bounds, ground, em, history, player,
                        bridge, now, damaged, ref hits, heartSweeps);
                    if (beam.InPlace && em.HasComponent<MushroomWarningLane>(beam.Emitter))
                    {
                        var lane = em.GetComponentData<MushroomWarningLane>(beam.Emitter);
                        if (lane.FacingBeam == entity)
                        {
                            lane.Direction = beam.Direction;
                            em.SetComponentData(beam.Emitter, lane);
                        }
                    }
                    continue;
                }

                bool blocked = MushroomShotGeometry.FindCover(world, enemies, beam.Origin, beam.Direction,
                    beam.Range, beam.Radius, ground, out var cover);
                float end = blocked ? cover.Fraction : 1f;
                beam.Length = beam.Range * end;
                if (blocked && cover.Entity != beam.CoverContact)
                    bridge?.ReceiveProjectileBurst(ProjectileVisualKind.MushroomBeam, cover.Position, cover.SurfaceNormal,
                        owner: beam.Owner, playSound: false);
                beam.CoverContact = blocked ? cover.Entity : Entity.Null;

                ResolvePlayerHit(ref beam, player, end, bridge);
            }
            commands.Playback(em);
            hits.Dispose();
            damaged.Dispose();
        }

        private static float3 TrackMuzzle(EntityManager em, ref MushroomBeam beam)
        {
            if (!beam.FollowEmitter) return beam.Origin;

            Entity emitter = beam.Emitter;
            if (em.HasComponent<EnemyLaunchState>(emitter) && em.HasComponent<LocalTransform>(emitter)
                && !em.HasComponent<Disabled>(emitter)
                && (!em.HasComponent<RespawnRequest>(emitter) || !em.IsComponentEnabled<RespawnRequest>(emitter)))
            {
                var launch = em.GetComponentData<EnemyLaunchState>(emitter);
                if (launch.Phase == EnemyLaunchPhase.Launched && launch.LaunchSequence == beam.LaunchSequence
                    && launch.ContinuousFlight == beam.ContinuousFlight)
                {
                    var pose = em.GetComponentData<LocalTransform>(emitter);
                    return em.HasComponent<MushroomShotSource>(emitter)
                        ? pose.TransformPoint(em.GetComponentData<MushroomShotSource>(emitter).LocalPosition)
                        : pose.Position + math.up() * beam.FallbackMuzzleHeight;
                }
            }

            beam.FollowEmitter = false;
            return beam.Origin;
        }

        private static void ResolveLaunchBeam(ref MushroomBeam beam, float3 muzzle, Entity entity, in CollisionWorld world,
            ComponentLookup<Enemy> enemies, in Aabb bounds, float ground, EntityManager em,
            DynamicBuffer<BodyProjectileHit> history, in PlayerSnapshot player, PlayerEcsBridge bridge, double now,
            NativeHashSet<Entity> damaged, ref NativeList<ColliderCastHit> hits, DynamicBuffer<LoveHeartSweep> heartSweeps)
        {
            if (beam.SweepHalfAngle <= 0f)
            {
                beam.Origin = muzzle;
                ResolveLaunchRay(ref beam, entity, world, enemies, ground, em, history, player, bridge, now,
                    damaged, ref hits, heartSweeps, 1f);
                return;
            }

            float previous = math.max(0f, beam.SweepProgress);
            float progress = math.saturate((float)((now - beam.StartedAt) / (beam.ExpiresAt - beam.StartedAt)));
            float3 previousMuzzle = beam.Origin;
            // Keep adjacent casts overlapping even at the farthest reachable collider.
            float2 extent = math.max(math.abs(bounds.Min.xz - previousMuzzle.xz), math.abs(bounds.Max.xz - previousMuzzle.xz));
            extent = math.max(extent, math.max(math.abs(bounds.Min.xz - muzzle.xz), math.abs(bounds.Max.xz - muzzle.xz)));
            float reach = math.length(extent);
            if (CanHitPlayer(beam, player))
            {
                // The GameObject player is outside the ECS collision world's bounds.
                float playerReach = math.max(math.distance(player.Position.xz, previousMuzzle.xz),
                    math.distance(player.Position.xz, muzzle.xz)) + math.max(0f, player.Radius);
                reach = math.max(reach, playerReach);
            }
            reach = math.min(beam.Range, reach);
            float arcRadius = reach + (beam.InPlace ? math.length(beam.StationaryMuzzleOffset.xz) : 0f);
            float arcLength = (progress - previous) * 2f * beam.SweepHalfAngle * arcRadius;
            float travel = math.distance(muzzle, previousMuzzle);
            int steps = math.max(1, (int)math.ceil((arcLength + travel) / beam.Radius));
            int first = beam.SweepProgress < 0f && (progress > 0f || travel > 0f) ? 0 : 1;
            for (int i = first; i <= steps; i++)
            {
                float fraction = (float)i / steps;
                float t = math.lerp(previous, progress, fraction);
                float angle = math.lerp(-beam.SweepHalfAngle, beam.SweepHalfAngle, t);
                beam.Direction = math.mul(quaternion.RotateY(angle), beam.LaunchDirection);
                beam.Origin = beam.InPlace ? MushroomShotGeometry.StationaryMuzzle(beam, beam.Direction)
                    : math.lerp(previousMuzzle, muzzle, fraction);
                ResolveLaunchRay(ref beam, entity, world, enemies, ground, em, history, player, bridge, now,
                    damaged, ref hits, heartSweeps, fraction);
            }
            beam.SweepProgress = progress;
        }

        private static void ResolveLaunchRay(ref MushroomBeam beam, Entity entity, in CollisionWorld world,
            ComponentLookup<Enemy> enemies, float ground, EntityManager em, DynamicBuffer<BodyProjectileHit> history,
            in PlayerSnapshot player, PlayerEcsBridge bridge, double now, NativeHashSet<Entity> damaged,
            ref NativeList<ColliderCastHit> hits, DynamicBuffer<LoveHeartSweep> heartSweeps, float stepFraction)
        {
            hits.Clear();
            var collector = new LaunchCollector
            {
                Emitter = beam.Emitter, Enemies = enemies, Ground = ground, Damaged = damaged, Hits = hits
            };
            world.SphereCastCustom(beam.Origin, beam.Radius, beam.Direction, beam.Range, ref collector,
                MushroomShotGeometry.Filter, QueryInteraction.IgnoreTriggers);
            Entity contact = collector.Cover.Entity;
            float end = contact == Entity.Null ? 1f : collector.Cover.Fraction;
            if (contact != Entity.Null && contact != beam.CoverContact)
                bridge?.ReceiveProjectileBurst(ProjectileVisualKind.MushroomBeam, collector.Cover.Position,
                    collector.Cover.SurfaceNormal, owner: beam.Owner, playSound: false);
            beam.CoverContact = contact;
            beam.Length = beam.Range * end;
            if (heartSweeps.IsCreated && beam.Owner == EnemyLaunchOwner.Player)
                LoveHeartSweepSystem.RecordProjectile(heartSweeps, beam.Origin, beam.Origin + beam.Direction * beam.Length,
                    beam.Radius, stepFraction, stepFraction);
            ResolvePlayerHit(ref beam, player, end, bridge);
            if (hits.Length > 1) hits.Sort(new ContactOrder());
            foreach (var hit in hits)
            {
                if (contact != Entity.Null && hit.Fraction >= end) break;
                if (BodyProjectileDamage.ResolveHit(em, hit.Entity, entity, history,
                    beam.Damage, beam.PunchSequence, now, beam.ChainDepth, beam.FallbackChain) == BodyProjectileHitOutcome.Damaged)
                {
                    damaged.Add(hit.Entity);
                    if (++beam.EnemiesHit == 3)
                        AchievementRecording.Unlock(em, CampaignAchievement.LaserShow);
                    bridge?.ReceiveMushroomBeamEnemyHit(hit.Position, hit.SurfaceNormal, beam.Owner);
                }
            }
        }

        private static bool CanHitPlayer(in MushroomBeam beam, in PlayerSnapshot player) =>
            !beam.HitPlayer && player.CanBeHitByAttack(beam.Owner) && (beam.PlayerLayers & player.CollisionLayer) != 0;

        private static void ResolvePlayerHit(ref MushroomBeam beam, in PlayerSnapshot player, float coverFraction,
            PlayerEcsBridge bridge)
        {
            if (!CanHitPlayer(beam, player)) return;

            float radius = math.max(0f, player.Radius);
            float3 displacement = beam.Direction * beam.Range;
            if (!MushroomShotGeometry.SweepPlayer(beam.Origin, displacement, player.Position, beam.Radius + radius, out float fraction)
                || (beam.CoverContact != Entity.Null && fraction >= coverFraction))
                return;

            beam.HitPlayer = true;
            bridge?.ReceiveEnemyHit(beam.PlayerDamage, beam.PlayerInvincibility, float3.zero);
            float3 center = beam.Origin + displacement * fraction;
            float3 normal = math.normalizesafe(center - player.Position, -beam.Direction);
            bridge?.ReceiveProjectileBurst(ProjectileVisualKind.MushroomBeam, player.Position + normal * radius,
                normal, 1.2f, beam.Owner, playSound: false);
        }

        private static bool CanContinueFiring(EntityManager em, Entity emitter)
            => em.HasComponent<EnemyLaunchState>(emitter)
                && em.GetComponentData<EnemyLaunchState>(emitter).Phase == EnemyLaunchPhase.Active
                && (!em.HasComponent<RangedAttackState>(emitter)
                    || em.GetComponentData<RangedAttackState>(emitter).Phase != RangedAttackPhase.FiringInPlace)
                && (!em.HasComponent<RespawnRequest>(emitter) || !em.IsComponentEnabled<RespawnRequest>(emitter));

        // MUSHROOM-003: preserve nearest cover, including ties. Only damage candidates need sorting.
        private struct LaunchCollector : ICollector<ColliderCastHit>
        {
            public Entity Emitter;
            public ComponentLookup<Enemy> Enemies;
            public float Ground;
            public NativeHashSet<Entity> Damaged;
            public NativeList<ColliderCastHit> Hits;
            public ColliderCastHit Cover;

            public bool EarlyOutOnFirstHit => false;
            public float MaxFraction => 1f;
            public int NumHits => Hits.Length + (Cover.Entity == Entity.Null ? 0 : 1);

            public bool AddHit(ColliderCastHit hit)
            {
                if (hit.Entity == Emitter) return false;
                if (Enemies.HasComponent(hit.Entity))
                {
                    if (Damaged.Contains(hit.Entity) || Cover.Entity != Entity.Null && hit.Fraction >= Cover.Fraction)
                        return false;
                    Hits.Add(hit);
                    return true;
                }
                if (!MushroomShotGeometry.IsCover(hit, Enemies, Ground)
                    || Cover.Entity != Entity.Null && new ContactOrder().Compare(hit, Cover) >= 0) return false;
                Cover = hit;
                return true;
            }
        }

        private struct ContactOrder : IComparer<ColliderCastHit>
        {
            public int Compare(ColliderCastHit a, ColliderCastHit b)
            {
                int fraction = a.Fraction.CompareTo(b.Fraction);
                return fraction != 0 ? fraction : a.Entity.Index.CompareTo(b.Entity.Index);
            }
        }
    }
}
