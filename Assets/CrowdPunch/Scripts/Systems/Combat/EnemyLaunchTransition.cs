using CrowdPunch.Components;
using Unity.Entities;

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
