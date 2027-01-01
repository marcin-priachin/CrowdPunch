using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

// Geometry regression tests compile into Unity's separate Editor assembly.
[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Assembly-CSharp-Editor")]

namespace CrowdPunch.Systems.Combat
{
    internal struct PunchSpecification
    {
        public float3 Origin, Direction;
        public float3 AssistedLaunchDirection;
        public Entity AssistedLaunchTarget;
        public Entity CommittedEliteTarget;
        public float Range, Radius, Strength, Damage, PositionWeight;
        public uint PunchSequence;
        public float HomingDuration;
        public uint AimRevision;
        public EnemyLaunchCause Cause;
        public byte AffectActive, AffectRecovering, AffectLaunched, ApplyDamage, HasAssistedLaunchDirection;
        public byte CommitDisplayedPlan;
    }

    internal static class PunchResolution
    {
        public static bool Contains(EntityManager manager, Entity target, float3 position, in PunchSpecification punch)
        {
            if (punch.Cause == EnemyLaunchCause.PlayerPunch
                && math.abs(position.y - punch.Origin.y) > math.max(0f, punch.Radius)
                && manager.HasComponent<SnakeSegment>(target))
            {
                // SNAKE-006: authored low tail centres can sit below the punch's vertical band.
                // Admit overlap with the sphere's height without expanding horizontal reach.
                float radius = math.max(0f, manager.GetComponentData<SnakeSegment>(target).Radius);
                position.y += math.clamp(punch.Origin.y - position.y, -radius, radius);
            }
            return Contains(position, punch);
        }

        public static bool Contains(float3 position, in PunchSpecification punch)
        {
            float3 direction = math.normalizesafe(punch.Direction);
            float3 offset = position - punch.Origin;
            if (punch.Cause == EnemyLaunchCause.PlayerPunch)
            {
                // PLAYER-008: height must not shrink the displayed horizontal footprint.
                if (math.abs(offset.y) > math.max(0f, punch.Radius)) return false;
                direction.y = 0f;
                direction = math.normalizesafe(direction);
                if (math.lengthsq(direction) <= 0.001f) return false;
                offset.y = 0f;
            }
            float forward = math.dot(offset, direction);
            if (forward < 0f || forward > math.max(0f, punch.Range)) return false;
            return math.lengthsq(offset - direction * forward) <= math.max(0f, punch.Radius) * math.max(0f, punch.Radius);
        }

        public static bool IsEligible(in EnemyLaunchState state, in Health health, in PunchSpecification punch)
        {
            if (state.Phase == EnemyLaunchPhase.Defeated) return false;
            if (state.Phase != EnemyLaunchPhase.Launched && health.Current <= 0f) return false;
            return (state.Phase == EnemyLaunchPhase.Active && punch.AffectActive != 0)
                || (state.Phase == EnemyLaunchPhase.Recovering && punch.AffectRecovering != 0)
                || (state.Phase == EnemyLaunchPhase.Launched && punch.AffectLaunched != 0);
        }

        internal static float3 UnassistedDirection(in PunchSpecification punch, float3 position)
        {
            float3 forward = math.normalizesafe(punch.Direction);
            float3 outward = math.normalizesafe(position - punch.Origin, forward);
            return math.normalizesafe(math.lerp(forward, outward, math.saturate(punch.PositionWeight)), outward);
        }

        internal static bool FiresInPlace(EntityManager em, Entity target, EnemyLaunchPhase phase)
            => em.HasBuffer<MushroomBeamImpact>(target) && EnemyLaunchTransition.MushroomFiresInPlace(em, target)
                || phase != EnemyLaunchPhase.Launched && em.HasComponent<SporellaImpactBurst>(target)
                    && em.HasComponent<SporellaSettings>(target)
                    && em.GetComponentData<SporellaSettings>(target).FiresInPlace(EnemyLaunchCause.PlayerPunch);

        public static bool TryApply(EntityManager manager, Entity target, in PunchSpecification punch)
        {
            if (!manager.Exists(target) || manager.HasComponent<BossPart>(target) || !manager.HasComponent<Enemy>(target)
                || !manager.HasComponent<LocalTransform>(target) || !manager.HasComponent<EnemyTier>(target)
                || !manager.HasComponent<EnemyLaunchState>(target) || !manager.HasComponent<Health>(target)
                || manager.HasComponent<RespawnRequest>(target) && manager.IsComponentEnabled<RespawnRequest>(target)) return false;
            EnemyTier tier = manager.GetComponentData<EnemyTier>(target);
            EnemyLaunchState launch = manager.GetComponentData<EnemyLaunchState>(target);
            Health health = manager.GetComponentData<Health>(target);
            float3 position = manager.GetComponentData<LocalTransform>(target).Position;
            // ENEMY-009: after Sweep Attack starts, the chosen projectile can move or be
            // punched into another live phase without cancelling the committed launch.
            bool committed = punch.Cause == EnemyLaunchCause.ElitePunch && punch.CommittedEliteTarget == target;
            if (committed ? launch.Phase == EnemyLaunchPhase.Defeated || health.Current <= 0f && launch.Phase != EnemyLaunchPhase.Launched
                : !IsEligible(launch, health, punch) || !Contains(manager, target, position, punch)) return false;
            if (ArmorHitResolution.IsProtected(manager, target)) return false;
            if (punch.Cause == EnemyLaunchCause.PlayerPunch && !SnakePunchOcclusion.CanReach(manager, target, punch.Origin)) return false;
            bool elite = tier.Value == EnemyCombatTier.Elite;
            bool firesInPlace = punch.Cause == EnemyLaunchCause.PlayerPunch && FiresInPlace(manager, target, launch.Phase);
            if (!elite && !firesInPlace && punch.Cause == EnemyLaunchCause.PlayerPunch && manager.HasComponent<EnemyGroundConstraint>(target))
            {
                EnemyGroundConstraint ground = manager.GetComponentData<EnemyGroundConstraint>(target);
                ground.SnapRequested = 1;
                manager.SetComponentData(target, ground);
            }
            float3 impulseDirection = !firesInPlace && punch.HasAssistedLaunchDirection != 0
                ? math.normalizesafe(punch.AssistedLaunchDirection,
                    math.normalizesafe(position - punch.Origin, math.normalizesafe(punch.Direction)))
                : UnassistedDirection(punch, position);
            // PLAYER-004: normal launches follow the preview even when the body is moving.
            if (!firesInPlace && EnemyLaunchTransition.IsLaunchable(tier) && manager.HasComponent<PhysicsVelocity>(target))
            {
                PhysicsVelocity replacementVelocity = manager.GetComponentData<PhysicsVelocity>(target);
                EnemyLaunchVelocity.ResetForPlayerPunchReplacement(
                    ref replacementVelocity,
                    launch.Phase,
                    punch.Cause);
                manager.SetComponentData(target, replacementVelocity);
            }
            if (manager.HasComponent<DasherState>(target))
            {
                DasherState dash = manager.GetComponentData<DasherState>(target);
                dash.Phase = DasherPhase.Positioning; dash.SecondsRemaining = 0f; dash.LockedDirection = impulseDirection;
                dash.LockedRotation = quaternion.LookRotationSafe(impulseDirection, math.up()); dash.HasLockedRotation = 1;
                manager.SetComponentData(target, dash);
                if (manager.HasComponent<PhysicsVelocity>(target))
                {
                    PhysicsVelocity velocity = manager.GetComponentData<PhysicsVelocity>(target); velocity.Linear.xz = float2.zero;
                    manager.SetComponentData(target, velocity);
                }
            }
            if (!elite && !firesInPlace)
            {
                manager.SetComponentData(target, new ExternalImpulse { Value = impulseDirection * math.max(0f, punch.Strength) });
                manager.SetComponentEnabled<ExternalImpulse>(target, true);
            }
            if (firesInPlace)
            {
                if (manager.HasBuffer<MushroomBeamImpact>(target))
                {
                    MushroomShooterAttackSystem.QueueInPlace(manager.GetBuffer<MushroomBeamImpact>(target),
                        position, impulseDirection, punch.PunchSequence, 1, math.max(0f, punch.Strength), directPunch: true);
                }
                else
                {
                    var burst = manager.GetComponentData<SporellaImpactBurst>(target);
                    var hit = new EnemyLaunchState { Owner = EnemyLaunchOwner.Player, OriginatingPunchSequence = punch.PunchSequence };
                    SporellaImpactRecording.QueueInPlace(ref burst, manager.GetBuffer<SporellaImpactHistory>(target),
                        Entity.Null, 0, hit, impulseDirection, 1, math.max(0f, punch.Strength));
                    manager.SetComponentData(target, burst);
                }
                if (launch.Phase != EnemyLaunchPhase.Launched && manager.HasComponent<PhysicsVelocity>(target))
                {
                    var velocity = manager.GetComponentData<PhysicsVelocity>(target);
                    velocity.Linear.xz = float2.zero;
                    manager.SetComponentData(target, velocity);
                }
            }
            else if (EnemyLaunchTransition.IsLaunchable(tier))
            {
                if (punch.Cause == EnemyLaunchCause.PlayerPunch && launch.Phase == EnemyLaunchPhase.Launched)
                    AchievementRecording.Unlock(manager, CampaignAchievement.SecondOpinion);
                EnemyLaunchTransition.Begin(ref launch, punch.Cause, punch.Damage,
                    EnemyLaunchOwnership.FromCause(punch.Cause), punch.PunchSequence);
                // COMBAT-015: only this direct shooter launch is safe to touch.
                if (punch.Cause == EnemyLaunchCause.PlayerPunch && (manager.HasBuffer<MushroomBeamImpact>(target)
                    || manager.HasComponent<SporellaImpactBurst>(target)))
                    launch.PlayerImpactLaunchSequence = launch.LaunchSequence;
                launch.HomingTarget = punch.HasAssistedLaunchDirection != 0
                    && !(launch.Owner == EnemyLaunchOwner.Player && manager.HasComponent<DasherSettings>(target))
                    ? punch.AssistedLaunchTarget
                    : Entity.Null;
                launch.HomingSecondsRemaining = launch.HomingTarget != Entity.Null ? punch.HomingDuration : 0f;
                manager.SetComponentData(target, launch);
                if (punch.Cause == EnemyLaunchCause.PlayerPunch && manager.HasBuffer<MushroomBeamImpact>(target))
                {
                    MushroomShooterAttackSystem.RecordLaunchHit(manager.GetBuffer<MushroomBeamImpact>(target),
                        position, impulseDirection, launch);
                }
                CommittedLaunchPlan.Begin(manager, target, punch, launch);
            }
            if (punch.ApplyDamage != 0 && punch.Damage > 0f)
            {
                DamageRequest damage = manager.IsComponentEnabled<DamageRequest>(target) ? manager.GetComponentData<DamageRequest>(target) : default;
                damage.Add(punch.Damage, health.Current, punch.PunchSequence); manager.SetComponentData(target, damage); manager.SetComponentEnabled<DamageRequest>(target, true);
            }
            if (manager.HasComponent<EnemyImpactFeedback>(target))
            {
                var feedback = manager.GetComponentData<EnemyImpactFeedback>(target);
                float inverseMass = manager.HasComponent<PhysicsMass>(target)
                    ? manager.GetComponentData<PhysicsMass>(target).InverseMass : 1f;
                ImpactFeedbackRecording.Record(ref feedback, CombatImpactKind.Punch, position,
                    impulseDirection, punch.Strength * inverseMass, punch.Strength, launch, 0);
                manager.SetComponentData(target, feedback);
            }
            return true;
        }
    }
}
