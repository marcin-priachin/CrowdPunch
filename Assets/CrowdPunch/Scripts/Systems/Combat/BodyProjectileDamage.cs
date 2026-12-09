using CrowdPunch.Components;
using Unity.Entities;

namespace CrowdPunch.Systems.Combat
{
    internal enum BodyProjectileHitOutcome : byte { Ignored, ArmorBlocked, Damaged }

    internal static class BodyProjectileDamage
    {
        internal static BodyProjectileHitOutcome ResolveHit(EntityManager em, Entity target, Entity shotEntity,
            DynamicBuffer<BodyProjectileHit> history, float enemyDamage, uint punchSequence, double now, int chainDepth,
            LaunchChainOrigin fallbackChain)
        {
            if (!em.HasComponent<Enemy>(target) || !em.HasComponent<EnemyTier>(target)
                || em.GetComponentData<EnemyTier>(target).Value == EnemyCombatTier.Boss
                || em.HasComponent<BossPart>(target) || em.HasComponent<Barricade>(target)
                || em.HasComponent<RespawnRequest>(target) && em.IsComponentEnabled<RespawnRequest>(target)
                || !em.HasComponent<DamageRequest>(target) || !em.HasComponent<Health>(target)
                || em.GetComponentData<Health>(target).Current <= 0f
                || em.GetComponentData<EnemyLaunchState>(target).Phase == EnemyLaunchPhase.Defeated
                || SnakeHitRules.Protected(em, target) || SnakeHitRules.Attached(em, target))
                return BodyProjectileHitOutcome.Ignored;
            if (em.HasComponent<EnemyArmor>(target))
            {
                var armor = em.GetComponentData<EnemyArmor>(target);
                if (armor.Stages > 0) return BodyProjectileHitOutcome.ArmorBlocked;
                if (now < armor.ProtectedUntil) return BodyProjectileHitOutcome.Ignored;
            }
            uint generation = em.HasComponent<EnemyLifetime>(target) ? em.GetComponentData<EnemyLifetime>(target).Generation : 0;
            foreach (var hit in history)
                if (hit.Enemy == target && hit.Lifetime == generation) return BodyProjectileHitOutcome.Ignored;
            history.Add(new BodyProjectileHit { Enemy = target, Lifetime = generation });
            EnemyDamageResolution.ApplyPending(em, target, now);
            var health = em.GetComponentData<Health>(target);
            if (health.Current <= 0f) return BodyProjectileHitOutcome.Ignored;
            var damage = new DamageRequest();
            damage.Add(enemyDamage, health.Current, punchSequence, playDefeatAnimation: true);
            em.SetComponentData(target, damage);
            em.SetComponentEnabled<DamageRequest>(target, true);
            var trigger = new LaunchChainAttribution
            {
                Owner = EnemyLaunchOwner.Player, PunchSequence = punchSequence, Depth = chainDepth,
                FallbackChain = punchSequence != 0 ? default : fallbackChain.Source != Entity.Null
                    ? fallbackChain : new LaunchChainOrigin { Source = shotEntity }
            };
            EnemyDamageResolution.ApplyPending(em, target, now, trigger.Owner, shotEntity, chainDepth,
                detonationTrigger: trigger);
            return BodyProjectileHitOutcome.Damaged;
        }
    }
}
