using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    internal static class EnemyDamageResolution
    {
        // Shared by pre-physics requests and same-step Wizard ticks before recovery.
        public static void ApplyPending(EntityManager em, Entity target, double now,
            EnemyLaunchOwner owner = EnemyLaunchOwner.None, Entity source = default, int chainDepth = 0,
            uint sourceLifetime = 0, LaunchChainAttribution detonationTrigger = default,
            bool lethalOnly = false)
        {
            if (!em.IsComponentEnabled<DamageRequest>(target)) return;
            var health = em.GetComponentData<Health>(target);
            var launch = em.GetComponentData<EnemyLaunchState>(target);
            var damage = em.GetComponentData<EnemyDamageState>(target);
            if (launch.Phase == EnemyLaunchPhase.Defeated)
            {
                damage.LastDamageReceived = 0; damage.IsDefeatDeferred = 0;
                em.SetComponentData(target, damage); em.SetComponentEnabled<DamageRequest>(target, false); return;
            }
            var request = em.GetComponentData<DamageRequest>(target);
            float amount = health.Current <= 0 ? 0 : math.max(0, request.Amount);
            if (SnakeHitRules.Protected(em, target) || SnakeHitRules.Attached(em, target)) amount = 0;
            if (em.HasComponent<EnemyArmor>(target))
            {
                var armor = em.GetComponentData<EnemyArmor>(target);
                if (armor.Stages > 0 || now < armor.ProtectedUntil) amount = 0;
            }
            if (lethalOnly && (amount <= 0f || amount < health.Current)) return;
            health.Current = math.clamp(health.Current - amount, 0, math.max(0, health.Max));
            bool detonates = amount > 0 && health.Current <= 0 && detonationTrigger.Owner == EnemyLaunchOwner.Player
                && em.HasComponent<ExplosiveDetonationRequest>(target)
                && em.HasComponent<ExplosiveEnemyState>(target)
                && em.GetComponentData<ExplosiveEnemyState>(target).HasExploded == 0;
            if (detonates)
            {
                ExplosionResolutionSystem.RequestDetonation(em, target, detonationTrigger);
                owner = detonationTrigger.Owner;
                chainDepth = detonationTrigger.Depth;
            }
            damage.LastDamageReceived = amount;
            if (amount > 0)
            {
                damage.LastDamageOwner = owner;
                damage.LastDamageSource = source;
                damage.LastDamageSourceLifetime = sourceLifetime;
                damage.LastDamageChainDepth = owner == EnemyLaunchOwner.Player ? chainDepth : 0;
                if (health.Current <= 0)
                {
                    damage.DefeatedAt = now;
                    damage.DefeatPunchSequence = detonates ? detonationTrigger.PunchSequence : request.DefeatPunchSequence;
                    damage.DefeatOwner = owner; damage.DefeatSource = source;
                    damage.DefeatSourceLifetime = sourceLifetime;
                    damage.DefeatChainDepth = damage.LastDamageChainDepth;
                    damage.PlayDefeatAnimation = request.PlayDefeatAnimation;
                }
                em.SetComponentData(target, new EnemyHealthBarVisibility { SecondsRemaining = 1 });
                em.SetComponentEnabled<EnemyHealthBarVisibility>(target, true);
            }
            em.SetComponentEnabled<DamageRequest>(target, false);
            if (detonates)
                damage.IsDefeatDeferred = 0;
            else if (health.Current <= 0)
            {
                bool deferred = launch.Phase == EnemyLaunchPhase.Launched || FinishingInPlaceAttack(em, target);
                damage.IsDefeatDeferred = deferred ? (byte)1 : (byte)0;
                if (!deferred)
                { launch.Phase = EnemyLaunchPhase.Defeated; em.SetComponentEnabled<DeathRequest>(target, true); }
            }
            em.SetComponentData(target, health); em.SetComponentData(target, damage); em.SetComponentData(target, launch);
        }

        private static bool FinishingInPlaceAttack(EntityManager em, Entity target)
        {
            if (em.HasComponent<SporellaImpactBurst>(target) && em.GetComponentData<SporellaImpactBurst>(target).InPlace)
                return true;
            if (!em.HasBuffer<MushroomBodyHit>(target) || !em.HasComponent<RangedAttackState>(target)) return false;
            if (em.GetComponentData<RangedAttackState>(target).Phase == RangedAttackPhase.FiringInPlace) return true;
            foreach (var impact in em.GetBuffer<MushroomBeamImpact>(target, true))
                if (impact.InPlace) return true;
            return false;
        }
    }
}
