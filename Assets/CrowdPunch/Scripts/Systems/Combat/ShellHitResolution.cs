using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Combat
{
    internal static class ShellHitResolution
    {
        public static float CoreAfterImpact(in ShellTarget shell, float damage, bool allowed, bool recorded)
            => allowed && !recorded && shell.ExplosionsRemaining <= 0 && damage > 0
                ? math.max(0, shell.CoreHealth - damage) : shell.CoreHealth;

        public static void Punch(EntityManager em, Entity target, float damage, double now, float3 point,
            float invincibilitySeconds = ObjectiveDamageSettings.DefaultHitInvincibilitySeconds, uint punch = 0)
        {
            if (!FinaleHitResolution.Active(em, target)) return;
            var shell = em.GetComponentData<ShellTarget>(target);
            if (shell.CoreHealth <= 0) return;
            bool blocked = shell.ExplosionsRemaining > 0;
            float before = shell.CoreHealth;
            var solid = em.GetComponentData<Barricade>(target);
            if (!blocked)
            {
                if (now < solid.DamageInvulnerableUntil || !(damage > 0)) return;
                shell.CoreHealth = math.max(0, shell.CoreHealth - damage);
            }
            ObjectiveScoreCredit.Record(em, target, punch, ObjectiveScoreCredit.HealthLoss(before, shell.CoreHealth, shell.CoreMaxHealth, ObjectiveScoreCredit.Core), point);
            Record(em, target, ref shell, ref solid, now, point, blocked, invincibilitySeconds);
        }

        public static void Explosion(EntityManager em, Entity target, float damage, double now, float3 point,
            Entity source = default, float invincibilitySeconds = ObjectiveDamageSettings.DefaultHitInvincibilitySeconds, uint punch = 0)
        {
            var shell = em.GetComponentData<ShellTarget>(target);
            float before = shell.CoreHealth;
            var solid = em.GetComponentData<Barricade>(target);
            if (shell.CoreHealth <= 0 || now < solid.DamageInvulnerableUntil) return;
            // SHELL-002 / FINALE-004: any reaching blast can damage an intact shell while its anchor is active.
            if (shell.ExplosionsRemaining > 0)
            {
                if (!FinaleHitResolution.Active(em, target)) return;
                shell.ExplosionsRemaining--;
                ObjectiveScoreCredit.Record(em, target, punch, ObjectiveScoreCredit.ShellLayer, point);
                if (shell.ExplosionsRemaining == 0) shell.ShellBrokenAt = now;
            }
            else
            {
                if (!(damage > 0) || !FinaleHitResolution.Allows(em, target, source)) return;
                shell.CoreHealth = math.max(0, shell.CoreHealth - damage);
            }
            ObjectiveScoreCredit.Record(em, target, punch, ObjectiveScoreCredit.HealthLoss(before, shell.CoreHealth, shell.CoreMaxHealth, ObjectiveScoreCredit.Core), point);
            Record(em, target, ref shell, ref solid, now, point, false, invincibilitySeconds);
        }

        public static bool Impact(EntityManager em, Entity target, Entity source, uint sequence,
            float damage, double now, float3 point,
            float invincibilitySeconds = ObjectiveDamageSettings.DefaultHitInvincibilitySeconds, uint punch = 0)
        {
            if (!FinaleHitResolution.Allows(em, target, source)) return false;
            var shell = em.GetComponentData<ShellTarget>(target);
            if (shell.CoreHealth <= 0 || shell.ExplosionsRemaining > 0 || !(damage > 0)) return false;
            float before = shell.CoreHealth;
            var solid = em.GetComponentData<Barricade>(target);
            if (now < solid.DamageInvulnerableUntil) return false;
            var history = em.GetBuffer<BarricadeHitHistory>(target);
            if (BarricadeHitResolution.Recorded(history, source, sequence)) return false;
            history.Add(new BarricadeHitHistory { Source = source, LaunchSequence = sequence });
            shell.CoreHealth = CoreAfterImpact(shell, damage, true, false);
            ObjectiveScoreCredit.Record(em, target, punch, ObjectiveScoreCredit.HealthLoss(before, shell.CoreHealth, shell.CoreMaxHealth, ObjectiveScoreCredit.Core), point);
            Record(em, target, ref shell, ref solid, now, point, false, invincibilitySeconds);
            return true;
        }

        private static void Record(EntityManager em, Entity target, ref ShellTarget shell, ref Barricade solid,
            double now, float3 point, bool blocked, float invincibilitySeconds)
        {
            shell.LastHitBlocked = blocked ? (byte)1 : (byte)0;
            em.SetComponentData(target, shell);
            solid.HitSequence++;
            solid.LastHitTime = now;
            solid.LastHitPosition = point;
            if (!blocked)
                solid.DamageInvulnerableUntil = BarricadeHitResolution.DamageInvulnerableUntil(em, target, now, invincibilitySeconds);
            // The shared solid remains alive through shell break. Only core death completes it.
            if (shell.CoreHealth <= 0)
            {
                solid.HitsRemaining = 0;
                em.SetComponentData(target, new PhysicsCollider { Value = solid.BrokenCollider });
            }
            em.SetComponentData(target, solid);
            FinaleHitResolution.CompleteAnchor(em, target);
        }
    }
}
