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
    [UpdateAfter(typeof(EnemyLaunchCollisionSystem))]
    [UpdateAfter(typeof(ExplosionResolutionSystem))]
    [UpdateBefore(typeof(EnemyRecoverySystem))]
    [UpdateBefore(typeof(PlayerContactDamageSystem))]
    public partial struct SporellaProjectileSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SporellaProjectile>();
            state.RequireForUpdate<PlayerSnapshot>();
            state.RequireForUpdate<PhysicsWorldSingleton>();
        }

        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager;
            var world = SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
            bool hasArena = SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var floor);
            Entity arena = hasArena ? SystemAPI.GetSingletonEntity<ArenaGroundPlane>() : Entity.Null;
            var player = SystemAPI.GetSingleton<PlayerSnapshot>();
            var enemies = SystemAPI.GetComponentLookup<Enemy>(true);
            var lifetimes = SystemAPI.GetComponentLookup<EnemyLifetime>(true);
            PlayerBridgeRegistry.TryGetBridge(out var bridge);
            float dt = SystemAPI.Time.DeltaTime;
            double now = SystemAPI.Time.ElapsedTime;
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            var hits = new NativeList<ColliderCastHit>(Allocator.Temp);
            var heartSweeps = SystemAPI.TryGetSingleton<LoveHeart>(out var heart) && heart.Phase == LoveHeartPhase.Flying
                ? SystemAPI.GetSingletonBuffer<LoveHeartSweep>() : default;

            foreach (var (shotRef, pose, entity) in SystemAPI.Query<RefRW<SporellaProjectile>, RefRW<LocalTransform>>().WithEntityAccess())
            {
                ref var shot = ref shotRef.ValueRW;
                if (!hasArena || shot.Arena != arena)
                {
                    commands.DestroyEntity(entity);
                    continue;
                }

                bool playerOwned = shot.Kind != SporellaShotKind.EnemyShot;
                var owner = playerOwned ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Enemy;
                var visual = playerOwned ? ProjectileVisualKind.SporellaPlayer : ProjectileVisualKind.SporellaEnemy;
                var history = playerOwned ? em.GetBuffer<BodyProjectileHit>(entity) : default;
                float playerRadius = shot.Radius + math.max(0f, player.Radius);
                float length = math.min(shot.Range - shot.Distance, shot.Speed * dt);
                if (length <= 0f)
                {
                    if (shot.Distance >= shot.Range) commands.DestroyEntity(entity);
                    continue;
                }

                float3 start = pose.ValueRO.Position;
                float3 displacement = shot.Direction * length;
                bool skipEmitter = !lifetimes.TryGetComponent(shot.Emitter, out var emitterLife)
                    || emitterLife.Generation == shot.EmitterLifetime;
                float stopAt = 1f;
                bool playerHit = player.CanBeHitByAttack(owner)
                    && (shot.PlayerLayers & player.CollisionLayer) != 0
                    && MushroomShotGeometry.SweepPlayer(start, displacement, player.Position, playerRadius, out stopAt);
                if (!playerHit) stopAt = 1f;
                bool coverHit = MushroomShotGeometry.FindCover(world, enemies, start, shot.Direction, length,
                    shot.Radius, floor.SurfaceHeight, out var cover) && cover.Fraction <= stopAt;
                if (coverHit)
                {
                    stopAt = cover.Fraction;
                    playerHit = false;
                }

                bool enemyStop = false;
                if (playerOwned && length > .00001f)
                {
                    hits.Clear();
                    world.SphereCastAll(start, shot.Radius, shot.Direction, length, ref hits,
                        MushroomShotGeometry.Filter, QueryInteraction.IgnoreTriggers);
                    hits.Sort(new TravelOrder());
                    foreach (var hit in hits)
                    {
                        if (hit.Fraction > stopAt || ((coverHit || playerHit) && hit.Fraction >= stopAt)) break;
                        if (skipEmitter && hit.Entity == shot.Emitter)
                            continue;
                        var outcome = BodyProjectileDamage.ResolveHit(em, hit.Entity, entity, history, shot.EnemyDamage,
                            shot.PunchSequence, now, shot.ChainDepth, shot.FallbackChain);
                        if (outcome == BodyProjectileHitOutcome.Ignored) continue;
                        if (outcome == BodyProjectileHitOutcome.Damaged && shot.PunchSequence != 0
                            && em.GetComponentData<Health>(hit.Entity).Current <= 0f)
                            AchievementRecording.Record(em, new AchievementSignal
                            {
                                Event = AchievementEvent.SporellaKnockout, Punch = shot.PunchSequence,
                                Emitter = shot.Emitter, Lifetime = shot.EmitterLifetime
                            });
                        bridge?.ReceiveProjectileBurst(visual, hit.Position, hit.SurfaceNormal, owner: owner);
                        enemyStop = true;
                        stopAt = hit.Fraction;
                        break;
                    }
                }
                pose.ValueRW.Position = start + displacement * stopAt;
                if (heartSweeps.IsCreated && playerOwned)
                    LoveHeartSweepSystem.RecordProjectile(heartSweeps, start, pose.ValueRO.Position,
                        shot.Radius, 0f, length * stopAt / (shot.Speed * dt));
                shot.Distance += length * stopAt;

                if (playerHit && !enemyStop)
                {
                    bridge?.ReceiveEnemyHit(shot.PlayerDamage, shot.PlayerInvincibility, float3.zero);
                    float3 normal = math.normalizesafe(pose.ValueRO.Position - player.Position, -shot.Direction);
                    bridge?.ReceiveProjectileBurst(visual, player.Position + normal * math.max(0f, player.Radius),
                        normal, owner: owner);
                }
                if (coverHit && !enemyStop)
                    bridge?.ReceiveProjectileBurst(visual, cover.Position, cover.SurfaceNormal, owner: owner);
                if (playerHit || coverHit || enemyStop || shot.Distance >= shot.Range) commands.DestroyEntity(entity);
            }
            commands.Playback(em);
            hits.Dispose();
        }

        private struct TravelOrder : IComparer<ColliderCastHit>
        {
            public int Compare(ColliderCastHit a, ColliderCastHit b)
            {
                int fraction = a.Fraction.CompareTo(b.Fraction);
                return fraction != 0 ? fraction : a.Entity.Index.CompareTo(b.Entity.Index);
            }
        }
    }
}
