using System.Runtime.CompilerServices;
using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.Physics;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>
    /// Finds enemies affected by the current punch request.
    /// </summary>
    [BurstCompile]
    [UpdateInGroup(typeof(GamePrePhysicsGroup))]
    [UpdateAfter(typeof(InputBridge.PlayerBridgeSystem))]
    [UpdateAfter(typeof(PunchAimAssistSystem))]
    public partial struct PunchDetectionSystem : ISystem
    {
        private const float KnuckleReach = .1f;
        private EntityQuery bossBodies;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PlayerSnapshot>();
            state.RequireForUpdate<PunchRequest>();
            bossBodies = new EntityQueryBuilder(Allocator.Temp).WithAll<PhysicsCollider, LocalTransform>()
                .WithAny<BossPart, ChickenBoss, DinoBoss, RollingBoss>().Build(ref state);
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            Entity punchEntity = SystemAPI.GetSingletonEntity<PlayerSnapshot>();

            if (!SystemAPI.IsComponentEnabled<PunchRequest>(punchEntity))
            {
                return;
            }

            PunchRequest punchRequest = SystemAPI.GetComponent<PunchRequest>(punchEntity);
            SystemAPI.TryGetSingleton<EnemyLaunchSettings>(out var launchSettings);
            float invincibilitySeconds = SystemAPI.TryGetSingleton<ObjectiveDamageSettings>(out var objectiveSettings)
                ? objectiveSettings.HitInvincibilitySeconds : ObjectiveDamageSettings.DefaultHitInvincibilitySeconds;
            PunchSpecification punch = new PunchSpecification
            {
                Origin = punchRequest.Origin, Direction = punchRequest.Direction, Range = punchRequest.Range,
                Radius = punchRequest.Radius, Strength = punchRequest.Strength,
                Damage = punchRequest.Damage, PositionWeight = punchRequest.PushDirectionPositionWeight,
                PunchSequence = punchRequest.Sequence,
                Cause = EnemyLaunchCause.PlayerPunch, AffectActive = 1, AffectRecovering = 1,
                AffectLaunched = 1, ApplyDamage = 1
            };
            punch.AimRevision = punchRequest.AimRevision;
            punch.HomingDuration = launchSettings.LaunchHomingDuration;
            float3 playerPosition = SystemAPI.GetComponent<PlayerSnapshot>(punchEntity).Position;
            var cover = SystemAPI.TryGetSingleton<PhysicsWorldSingleton>(out var physics)
                ? new DirectPunchCover(physics.CollisionWorld, SystemAPI.GetComponentLookup<Enemy>(true)) : default;
            float closestApproach = float.MaxValue;
            float closestCover = float.MaxValue;
            float3 coverContact = default;
            bool appliedPunch = false;
            foreach ((RefRO<LocalTransform> transform, RefRO<EnemyLaunchState> launchState,
                         RefRO<Health> health, RefRO<EnemyTier> tier, Entity enemy) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRO<EnemyLaunchState>, RefRO<Health>, RefRO<EnemyTier>>()
                         .WithAll<Enemy>()
                         .WithNone<RespawnRequest>()
                         .WithEntityAccess())
            {
                LocalTransform pose = transform.ValueRO;
                if (!PunchResolution.IsEligible(launchState.ValueRO, health.ValueRO, punch)
                    || !PunchResolution.Contains(state.EntityManager, enemy, pose.Position, punch)
                    || SystemAPI.HasComponent<BossPart>(enemy)) continue;
                if (cover.Blocks(state.EntityManager, enemy, pose, punch, out var obstruction))
                {
                    float distance = math.distancesq(punch.Origin, obstruction.Position);
                    if (distance < closestCover)
                    {
                        closestCover = distance;
                        coverContact = obstruction.Position;
                    }
                    punchRequest.HitEnemy = true;
                    continue;
                }
                if (ArmorHitResolution.IsProtected(state.EntityManager, enemy))
                {
                    punchRequest.HitEnemy = true;
                    punchRequest.HitEnemyBody = true;
                    if (SystemAPI.HasComponent<EnemyArmor>(enemy))
                        RecordArmorBlock(ref punchRequest, pose.Position, pose.Position + math.up() * .85f, trooper: true);
                    RecordContactApproach(state.EntityManager, enemy, pose, playerPosition,
                        ref punchRequest, ref closestApproach);
                    continue;
                }
                PunchSpecification targetPunch = punch;
                if (!PunchResolution.FiresInPlace(state.EntityManager, enemy, launchState.ValueRO.Phase))
                {
                    bool committed = PunchAimAssist.TryGetCommittedDirection(state.EntityManager, enemy,
                        punchRequest.AimRevision, out float3 assistedDirection, out Entity committedTarget);
                    if (committed || PunchAimAssist.TryGetLockedDirection(
                            state.EntityManager, enemy, transform.ValueRO.Position, out assistedDirection))
                    {
                        targetPunch.AssistedLaunchDirection = assistedDirection;
                        targetPunch.AssistedLaunchTarget = committed ? committedTarget
                            : SystemAPI.GetComponent<PunchAimAssistTarget>(enemy).Target;
                        targetPunch.HasAssistedLaunchDirection = 1;
                        targetPunch.CommitDisplayedPlan = committed ? (byte)1 : (byte)0;
                    }
                }
                if (tier.ValueRO.Value == EnemyCombatTier.Elite)
                    targetPunch.Strength *= math.max(0f, punchRequest.EliteKnockbackMultiplier);
                if (PunchResolution.TryApply(state.EntityManager, enemy, targetPunch))
                {
                    punchRequest.HitEnemy = true;
                    punchRequest.HitEnemyBody = true;
                    appliedPunch = true;
                    RecordContactApproach(state.EntityManager, enemy, pose, playerPosition,
                        ref punchRequest, ref closestApproach);
                }
            }
            RecordBossBlock(state.EntityManager, punch, cover, ref punchRequest);

            if (!punchRequest.ShowBlock && closestCover < float.MaxValue)
            {
                punchRequest.ShowBlock = true;
                punchRequest.BlockContact = coverContact;
            }

            foreach (var (wall, transform, target) in SystemAPI.Query<RefRO<Barricade>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                if (SystemAPI.HasComponent<TrackObject>(target)) continue;
                if (!BarricadeHitResolution.ContainsPunch(wall.ValueRO, transform.ValueRO, punch)) continue;
                float3 contact = BarricadeHitResolution.ClosestPoint(wall.ValueRO, transform.ValueRO, punch.Origin);
                if (SystemAPI.HasComponent<FinaleBoss>(target))
                {
                    if (SystemAPI.GetComponent<FinaleBoss>(target).Phase != FinalePhase.Defeated
                        && !cover.BlocksContact(punch.Origin, contact, target))
                        RecordArmorBlock(ref punchRequest, contact, contact);
                    continue;
                }
                punchRequest.HitEnemy = true;
                if (SystemAPI.HasComponent<ShellTarget>(target))
                {
                    // Shells already distinguish blocks and exposed-core damage.
                    ShellHitResolution.Punch(state.EntityManager, target, punch.Damage, SystemAPI.Time.ElapsedTime,
                        contact, invincibilitySeconds, punch.PunchSequence);
                    appliedPunch = true;
                }
                else if (!punchRequest.ShowBlock)
                {
                    punchRequest.ShowBlock = true;
                    punchRequest.BlockContact = contact;
                }
            }

            foreach (var (projectile, pose, shot) in SystemAPI.Query<RefRW<ChickenProjectile>, RefRO<LocalTransform>>().WithEntityAccess())
            {
                float3 center = pose.ValueRO.Position;
                if (!ChickenProjectilePunch.TryGetTuning(state.EntityManager, projectile.ValueRO, center, punch, out var tuning))
                    continue;
                ChickenProjectilePunch.Redirect(state.EntityManager, shot, ref projectile.ValueRW, center, punch, tuning);
                punchRequest.HitEnemy = true;
                if (!punchRequest.RedirectedProjectile)
                {
                    punchRequest.RedirectedProjectile = true;
                    punchRequest.ProjectileRedirectContact = center;
                }
                if (punchRequest.HasContactPose && closestApproach > 0f)
                {
                    // CHICKEN-003: the orb's swept contact uses its tuning radius without a physics collider.
                    float3 fist = FistOnContactPlane(playerPosition, punchRequest.ContactOffset, center.y);
                    float3 toCenter = center - fist;
                    float distance = math.length(toCenter);
                    float3 gap = math.normalizesafe(toCenter) * math.max(0f, distance - tuning.ProjectileRadius);
                    RecordApproach(ContactApproach(gap, center - playerPosition), ref punchRequest, ref closestApproach);
                }
            }
            // BARRICADE-004 / ENEMY-014 / COMBAT-008: a productive hit takes priority over the block effect.
            punchRequest.ShowBlock &= !appliedPunch && !punchRequest.RedirectedProjectile;
            punchRequest.IsResolved = true;
            SystemAPI.SetComponent(punchEntity, punchRequest);
            SystemAPI.SetComponentEnabled<PunchRequest>(punchEntity, false);
        }

        // COMBAT-007/008: report contact with boss bodies. Their encounters resolve damage.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void RecordBossBlock(EntityManager manager, in PunchSpecification punch, in DirectPunchCover cover,
            ref PunchRequest request)
        {
            if (request.HitArmor || bossBodies.IsEmptyIgnoreFilter) return;

            float closest = float.MaxValue;
            float3 bossContact = default;
            using var bodies = bossBodies.ToEntityArray(Allocator.Temp);
            foreach (Entity target in bodies)
            {
                if (!IsLiveBoss(manager, target)
                    || !TryGetBossContact(manager.GetComponentData<PhysicsCollider>(target),
                        manager.GetComponentData<LocalTransform>(target), punch, out float3 contact)
                    || cover.BlocksContact(punch.Origin, contact, target)) continue;
                float distance = math.distancesq(punch.Origin, contact);
                if (distance >= closest) continue;
                closest = distance;
                bossContact = contact;
            }
            if (closest < float.MaxValue)
                RecordArmorBlock(ref request, bossContact, bossContact);
        }

        private static void RecordArmorBlock(ref PunchRequest request, float3 soundContact, float3 effectContact, bool trooper = false)
        {
            request.HitEnemy = true;
            request.HitEnemyBody = true;
            if (request.HitArmor) return;
            request.HitArmor = true;
            request.HitTrooperArmor = trooper;
            request.ArmorContact = soundContact;
            request.ShowBlock = true;
            request.BlockContact = effectContact;
        }

        private static bool IsLiveBoss(EntityManager manager, Entity target)
        {
            if (manager.HasComponent<BossPart>(target))
            {
                Entity encounter = manager.GetComponentData<BossPart>(target).Encounter;
                return manager.HasComponent<BossEncounter>(encounter)
                    && manager.GetComponentData<BossEncounter>(encounter).Cycle != BossCycle.Defeated;
            }
            return manager.HasComponent<Health>(target) && manager.GetComponentData<Health>(target).Current > 0f;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool TryGetBossContact(in PhysicsCollider collider, in LocalTransform pose,
            in PunchSpecification punch, out float3 contact)
        {
            contact = default;
            float2 forward = math.normalizesafe(punch.Direction.xz);
            if (!collider.IsValid || math.lengthsq(forward) < .5f) return false;

            // The four boss types in this query use upright capsules. Test the point in the
            // punch volume closest to the capsule axis so its surface can be hit at full reach.
            float2 side = new float2(forward.y, -forward.x);
            float3 offset = pose.Position - punch.Origin;
            float radius = math.max(0f, punch.Radius);
            float3 point = punch.Origin;
            point.xz += forward * math.clamp(math.dot(forward, offset.xz), 0f, math.max(0f, punch.Range))
                + side * math.clamp(math.dot(side, offset.xz), -radius, radius);
            point.y += math.clamp(offset.y, -radius, radius);
            var body = new RigidBody
            {
                Collider = collider.Value,
                WorldFromBody = new RigidTransform(pose.Rotation, pose.Position),
                Scale = pose.Scale
            };
            if (!body.CalculateDistance(new PointDistanceInput
                {
                    Position = point, MaxDistance = .001f, Filter = CollisionFilter.Default
                }, out DistanceHit hit)) return false;

            contact = body.CastRay(new RaycastInput
            {
                Start = punch.Origin, End = point, Filter = CollisionFilter.Default
            }, out RaycastHit entry) ? entry.Position : hit.Position;
            return true;
        }

        // Keep collider distance dispatch out of the Burst-compiled update's stack frame.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RecordContactApproach(EntityManager manager, Entity enemy, in LocalTransform pose,
            float3 playerPosition, ref PunchRequest request, ref float closestApproach)
        {
            if (!request.HasContactPose || closestApproach == 0f
                || !manager.HasComponent<PhysicsCollider>(enemy))
                return;

            var collider = manager.GetComponentData<PhysicsCollider>(enemy).Value;
            if (!collider.IsCreated) return;
            var body = new RigidBody
            {
                Collider = collider,
                WorldFromBody = new RigidTransform(pose.Rotation, pose.Position),
                Scale = pose.Scale
            };
            RecordApproach(ContactApproach(body, playerPosition, request.ContactOffset), ref request, ref closestApproach);
        }

        private static void RecordApproach(float3 displacement, ref PunchRequest request, ref float closestApproach)
        {
            float distance = math.lengthsq(displacement);
            // A multi-hit punch only needs one visible contact. Prefer the smallest move.
            if (distance >= closestApproach) return;
            closestApproach = distance;
            request.ApproachDisplacement = displacement;
        }

        internal static float3 ContactApproach(in RigidBody body, float3 playerPosition, float3 contactOffset)
        {
            float3 center = body.CalculateAabb().Center;
            float3 fist = FistOnContactPlane(playerPosition, contactOffset, center.y);
            float maxDistance = math.distance(center, fist);
            if (!body.CalculateDistance(new PointDistanceInput
                {
                    Position = fist, MaxDistance = maxDistance + KnuckleReach, Filter = CollisionFilter.Default
                }, out DistanceHit hit) || hit.Distance <= 0f)
                return float3.zero;

            return ContactApproach(hit.Position - fist, center - playerPosition);
        }

        private static float3 FistOnContactPlane(float3 playerPosition, float3 contactOffset, float height)
        {
            // PLAYER-012: match spacing on the ground plane even when the target sits below the fist.
            float3 fist = playerPosition + contactOffset;
            fist.y = height;
            return fist;
        }

        private static float3 ContactApproach(float3 gap, float3 targetOffset)
        {
            gap.y = 0f;
            // The fist can pass a very close target. Never pull the player back toward it.
            if (math.dot(gap.xz, targetOffset.xz) <= 0f) return float3.zero;
            float distance = math.length(gap);
            return math.normalizesafe(gap) * math.max(0f, distance - KnuckleReach);
        }
    }
}
