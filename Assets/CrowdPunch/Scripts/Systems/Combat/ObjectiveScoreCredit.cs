using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Combat
{
    internal static class ObjectiveScoreCredit
    {
        internal const int Gate = 300, CoveredTarget = 400, ShellLayer = 300, Core = 300;
        internal const int RailStep = 100, DinoPillar = 1000, BossHealth = 3000, FinaleHealth = 6000;

        internal static uint PlayerPunch(in EnemyLaunchState launch) =>
            launch.Owner == EnemyLaunchOwner.Player ? launch.OriginatingPunchSequence : 0;

        internal static double HealthLoss(float before, float after, float maximum, int pool) =>
            maximum > 0 ? ((double)before - after) * pool / maximum : 0;

        internal static void Record(EntityManager em, Entity target, uint punch, double points, float3 position)
        {
            if (punch == 0 || !(points > 0) || em.HasComponent<FinaleAnchor>(target)
                || !em.HasBuffer<ObjectiveScoreHit>(target)) return;
            em.GetBuffer<ObjectiveScoreHit>(target).Add(new ObjectiveScoreHit
                { PunchSequence = punch, Points = points, Position = position });
        }
    }
}
