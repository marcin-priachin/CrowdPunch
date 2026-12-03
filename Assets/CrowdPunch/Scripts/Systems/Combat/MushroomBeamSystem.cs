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
                    float3 muzzle = TrackMuzzle(em, ref beam);
                    ResolveLaunchBeam(ref beam, muzzle, entity, world, enemies, bounds, ground, em, history, bridge, now, ref hits);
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

                if (!beam.HitPlayer && player.IsAvailable && (beam.PlayerLayers & player.CollisionLayer) != 0
                    && MushroomShotGeometry.SweepPlayer(beam.Origin, beam.Direction * beam.Range, player.Position,
                        beam.Radius + math.max(0f, player.Radius), out float fraction)
                    && (!blocked || fraction < end))
                {
                    beam.HitPlayer = true;
                    bridge?.ReceiveEnemyHit(beam.Damage, beam.PlayerInvincibility, float3.zero);
                    float3 center = beam.Origin + beam.Direction * (beam.Range * fraction);
                    float3 normal = math.normalizesafe(center - player.Position, -beam.Direction);
                    bridge?.ReceiveProjectileBurst(ProjectileVisualKind.MushroomBeam,
                        player.Position + normal * math.max(0f, player.Radius), normal, 1.2f,
                        beam.Owner, playSound: false);
                }
            }
            commands.Playback(em);
            hits.Dispose();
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
            DynamicBuffer<BodyProjectileHit> history, PlayerEcsBridge bridge, double now, ref NativeList<ColliderCastHit> hits)
        {
            if (beam.SweepHalfAngle <= 0f)
            {
                beam.Origin = muzzle;
                ResolvePlayerRay(ref beam, entity, world, enemies, ground, em, history, bridge, now, ref hits);
                return;
            }

            float previous = math.max(0f, beam.SweepProgress);
            float progress = math.saturate((float)((now - beam.StartedAt) / (beam.ExpiresAt - beam.StartedAt)));
            float3 previousMuzzle = beam.Origin;
            // Keep adjacent casts overlapping even at the farthest reachable collider.
            float2 extent = math.max(math.abs(bounds.Min.xz - previousMuzzle.xz), math.abs(bounds.Max.xz - previousMuzzle.xz));
            extent = math.max(extent, math.max(math.abs(bounds.Min.xz - muzzle.xz), math.abs(bounds.Max.xz - muzzle.xz)));
            float reach = math.min(beam.Range, math.length(extent));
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
                ResolvePlayerRay(ref beam, entity, world, enemies, ground, em, history, bridge, now, ref hits);
            }
            beam.SweepProgress = progress;
        }

        private static void ResolvePlayerRay(ref MushroomBeam beam, Entity entity, in CollisionWorld world,
            ComponentLookup<Enemy> enemies, float ground, EntityManager em, DynamicBuffer<BodyProjectileHit> history,
            PlayerEcsBridge bridge, double now, ref NativeList<ColliderCastHit> hits)
        {
            hits.Clear();
            world.SphereCastAll(beam.Origin, beam.Radius, beam.Direction, beam.Range, ref hits,
                MushroomShotGeometry.Filter, QueryInteraction.IgnoreTriggers);
            hits.Sort(new ContactOrder());
            float end = 1f;
            Entity contact = Entity.Null;
            foreach (var hit in hits)
            {
                if (hit.Entity == beam.Emitter || !MushroomShotGeometry.IsCover(hit, enemies, ground)) continue;
                contact = hit.Entity;
                end = hit.Fraction;
                if (contact != beam.CoverContact)
                    bridge?.ReceiveProjectileBurst(ProjectileVisualKind.MushroomBeam, hit.Position, hit.SurfaceNormal,
                        owner: beam.Owner, playSound: false);
                break;
            }
            beam.CoverContact = contact;
            beam.Length = beam.Range * end;
            foreach (var hit in hits)
            {
                if (contact != Entity.Null && hit.Fraction >= end) break;
                if (hit.Entity == beam.Emitter) continue;
                if (BodyProjectileDamage.TryDamage(em, hit.Entity, entity, history,
                    beam.Damage, beam.PunchSequence, now, beam.ChainDepth))
                    bridge?.ReceiveProjectileBurst(ProjectileVisualKind.MushroomBeam, hit.Position, hit.SurfaceNormal,
                        .9f, beam.Owner);
            }
        }

        private static bool CanContinueFiring(EntityManager em, Entity emitter)
            => em.HasComponent<EnemyLaunchState>(emitter)
                && em.GetComponentData<EnemyLaunchState>(emitter).Phase == EnemyLaunchPhase.Active
                && (!em.HasComponent<RangedAttackState>(emitter)
                    || em.GetComponentData<RangedAttackState>(emitter).Phase != RangedAttackPhase.FiringInPlace)
                && (!em.HasComponent<RespawnRequest>(emitter) || !em.IsComponentEnabled<RespawnRequest>(emitter));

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
