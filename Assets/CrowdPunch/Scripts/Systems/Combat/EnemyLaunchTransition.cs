using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>Defines the one normal transition into the launched lifecycle for every launch source.</summary>
    internal static class EnemyLaunchTransition
    {
        public static bool IsOutOfPlay(EntityManager em, Entity entity)
            => em.HasComponent<EnemyLaunchState>(entity)
                && (em.GetComponentData<EnemyLaunchState>(entity).Phase == EnemyLaunchPhase.Defeated
                    || em.HasComponent<RespawnRequest>(entity) && em.IsComponentEnabled<RespawnRequest>(entity));

        public static bool CanReceivePlayerPunch(in EnemyLaunchState state, in Health health)
        {
            return state.Phase == EnemyLaunchPhase.Launched
                || (health.Current > 0f
                    && (state.Phase == EnemyLaunchPhase.Active
                        || state.Phase == EnemyLaunchPhase.Recovering));
        }

        public static bool IsLaunchable(in EnemyTier tier)
        {
            return tier.Value == EnemyCombatTier.Normal;
        }

        public static bool MushroomFiresInPlace(EntityManager em, Entity entity)
            => em.HasComponent<MushroomShooterSettings>(entity)
                && em.GetComponentData<MushroomShooterSettings>(entity).FireInPlaceOnHit;

        public static bool SporellaResistsBodyImpact(EntityManager em, Entity entity)
            => em.HasComponent<SporellaSettings>(entity) && em.GetComponentData<SporellaSettings>(entity).FireInPlaceOnHit;

        public static LaunchChainOrigin GetFallbackChain(Entity source, uint lifetime, in EnemyLaunchState launch)
            => launch.Owner != EnemyLaunchOwner.Player || launch.OriginatingPunchSequence != 0 ? default
                : launch.FallbackChain.Source != Entity.Null ? launch.FallbackChain
                : new LaunchChainOrigin { Source = source, Lifetime = lifetime, Sequence = launch.LaunchSequence };

        // ENEMY-013. The flying bomb keeps its chain unless a player launch takes priority.
        public static bool UseOtherTrigger(in EnemyLaunchState bomb, in EnemyLaunchState other) =>
            bomb.Phase != EnemyLaunchPhase.Launched
            || bomb.Owner != EnemyLaunchOwner.Player && other.Phase == EnemyLaunchPhase.Launched
                && other.Owner == EnemyLaunchOwner.Player;

        public static LaunchChainAttribution CaptureChain(Entity source, uint lifetime, in EnemyLaunchState launch)
            => new LaunchChainAttribution
            {
                Owner = launch.Owner,
                PunchSequence = launch.OriginatingPunchSequence,
                FallbackChain = GetFallbackChain(source, lifetime, launch),
                Depth = launch.FeedbackChainDepth
            };

        public static LaunchChainAttribution CaptureChain(EntityManager em, Entity source, in EnemyLaunchState launch)
            => CaptureChain(source, em.HasComponent<EnemyLifetime>(source)
                ? em.GetComponentData<EnemyLifetime>(source).Generation : 0, launch);

        public static void BeginFromChain(ref EnemyLaunchState state, EnemyLaunchCause cause, float launchDamage,
            in LaunchChainAttribution trigger)
        {
            bool bodyCollision = cause == EnemyLaunchCause.EnemyCollision;
            var owner = trigger.Owner == EnemyLaunchOwner.None && !bodyCollision
                ? EnemyLaunchOwnership.FromCause(cause) : trigger.Owner;
            Begin(ref state, cause, launchDamage, owner, trigger.PunchSequence);
            state.FallbackChain = trigger.FallbackChain;
            state.FeedbackChainDepth = bodyCollision || owner == EnemyLaunchOwner.Player
                ? math.min(64, trigger.Depth + 1) : 0;
        }

        public static void QueueLaunchAttack(EntityManager em, Entity target, float3 position, float3 direction,
            in EnemyLaunchState launch)
        {
            if (launch.Owner != EnemyLaunchOwner.Player) return;
            if (em.HasBuffer<MushroomBeamImpact>(target))
                MushroomShooterAttackSystem.RecordLaunchHit(em.GetBuffer<MushroomBeamImpact>(target), position, direction, launch);
            else if (em.HasComponent<SporellaImpactBurst>(target))
                em.SetComponentData(target, SporellaImpactRecording.BodyLaunch(launch.LaunchSequence, direction));
        }

        public static void Begin(ref EnemyLaunchState state, EnemyLaunchCause cause, float launchDamage)
        {
            EnemyLaunchOwner owner = EnemyLaunchOwnership.FromCause(cause);
            Begin(ref state, cause, launchDamage, owner);
        }

        public static void Begin(
            ref EnemyLaunchState state,
            EnemyLaunchCause cause,
            float launchDamage,
            EnemyLaunchOwner owner, uint originatingPunchSequence = 0)
        {
            if (state.Phase != EnemyLaunchPhase.Launched) state.ContinuousFlight++;
            state.Phase = EnemyLaunchPhase.Launched;
            state.LastCause = cause;
            state.Owner = owner;
            state.OriginatingPunchSequence = originatingPunchSequence;
            state.FallbackChain = default;
            state.BelowUsefulMomentumSeconds = 0f;
            state.RecoverySecondsRemaining = 0f;
            state.LaunchSequence++;
            state.WallBankCount = 0;
            state.PunchTransferDepth = 0;
            state.WallBankPending = 0;
            state.FeedbackChainDepth = owner == EnemyLaunchOwner.Player ? 1 : 0;
            state.LaunchDamage = launchDamage < 0f ? 0f : launchDamage;
            state.PropagatedLaunchCount = 0;
            state.LastPropagationImpulse = 0f;
            state.HomingTarget = default;
            state.HomingSecondsRemaining = 0f;
            state.RicochetSurface = default;
            state.RicochetNormal = default;
        }
    }
}
