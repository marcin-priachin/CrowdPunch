using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    internal static class BarricadeHitResolution
    {
        // TRACK-004 / FINALE-002: docking spends the objective but leaves its collider in place.
        public static bool IsBroken(EntityManager em, Entity target)
            => em.HasComponent<Barricade>(target) && em.GetComponentData<Barricade>(target).HitsRemaining <= 0
                && !(em.HasComponent<TrackObjectState>(target) && em.GetComponentData<TrackObjectState>(target).Locked != 0);

        public static int RemainingAfterHit(int remaining, bool accepted, bool alreadyRecorded)
            => remaining > 0 && accepted && !alreadyRecorded ? remaining - 1 : remaining;

        public static bool Recorded(DynamicBuffer<BarricadeHitHistory> history, Entity source, uint sequence)
        {
            foreach (var hit in history)
                if (hit.Source == source && hit.LaunchSequence == sequence) return true;
            return false;
        }

        public static bool AllowsExplosion(EntityManager em, in Barricade wall, Entity source, float3 center)
        {
            if (wall.Cover == Entity.Null) return true;
            if (!em.HasComponent<RotatingCover>(wall.Cover) || !em.HasComponent<EnemyLaunchState>(source)) return false;
            var cover = em.GetComponentData<RotatingCover>(wall.Cover);
            var launch = em.GetComponentData<EnemyLaunchState>(source);
            float radius = cover.Radius - cover.Thickness;
            // COVER-004: outside blasts cannot shoot through the shield, even beside its opening.
            return launch.Phase == EnemyLaunchPhase.Launched && Allows(wall.Sources, launch.Owner)
                && math.distancesq(center.xz, em.GetComponentData<LocalTransform>(wall.Cover).Position.xz) < radius * radius;
        }

        public static bool Allows(BarricadeLaunchSources sources, EnemyLaunchOwner owner)
        {
            var flag = owner == EnemyLaunchOwner.Player ? BarricadeLaunchSources.Player
                : owner == EnemyLaunchOwner.Enemy ? BarricadeLaunchSources.Enemy
                : owner == EnemyLaunchOwner.Boss ? BarricadeLaunchSources.Boss : BarricadeLaunchSources.Unowned;
            return (sources & flag) != 0;
        }

        // BARRICADE-002: impact and blast share source + launch identity; histories are bounded by source lifetimes.
        public static bool TryHit(EntityManager em, Entity target, Entity source, uint sequence, double now, float3 position,
            bool bodyImpact = false, float invincibilitySeconds = ObjectiveDamageSettings.DefaultHitInvincibilitySeconds, uint punch = 0)
        {
            if (!FinaleHitResolution.Allows(em, target, source) || em.HasComponent<FinaleBoss>(target)) return false;
            var wall = em.GetComponentData<Barricade>(target);
            if (wall.HitsRemaining <= 0 || now < wall.DamageInvulnerableUntil) return false;
            var history = em.GetBuffer<BarricadeHitHistory>(target);
            if (Recorded(history, source, sequence)) return false;
            history.Add(new BarricadeHitHistory { Source = source, LaunchSequence = sequence });
            wall.HitsRemaining = RemainingAfterHit(wall.HitsRemaining, true, false);
            ObjectiveScoreCredit.Record(em, target, punch, wall.Cover == Entity.Null
                ? ObjectiveScoreCredit.Gate : ObjectiveScoreCredit.CoveredTarget, position);
            wall.HitSequence++;
            wall.LastHitTime = now;
            wall.DamageInvulnerableUntil = DamageInvulnerableUntil(em, target, now, invincibilitySeconds);
            wall.LastHitPosition = position;
            wall.LastHitWasBody = (byte)(bodyImpact ? 1 : 0);
            em.SetComponentData(target, wall);
            if (wall.HitsRemaining == 0)
                em.SetComponentData(target, new PhysicsCollider { Value = wall.BrokenCollider });
            FinaleHitResolution.CompleteAnchor(em, target);
            return true;
        }

        // Finale anchors reuse objective geometry and damage paths but follow their own encounter rules.
        public static double DamageInvulnerableUntil(EntityManager em, Entity target, double now, float seconds)
            => seconds > 0 && !em.HasComponent<FinaleAnchor>(target) ? now + seconds : 0;

        public static float3 ClosestPoint(in Barricade wall, in LocalTransform transform, float3 point)
        {
            float3 local = math.rotate(math.inverse(transform.Rotation), point - transform.Position);
            return transform.Position + math.rotate(transform.Rotation, math.clamp(local, -wall.Size * .5f, wall.Size * .5f));
        }

        public static bool ContainsPunch(in Barricade wall, in LocalTransform transform, in PunchSpecification punch)
        {
            if (wall.HitsRemaining <= 0 || math.abs(transform.Position.y - punch.Origin.y) > wall.Size.y * .5f + punch.Radius)
                return false;
            float2 forward = math.normalizesafe(punch.Direction.xz);
            if (math.lengthsq(forward) < .5f) return false;
            float2 side = new float2(forward.y, -forward.x);
            float2 right = math.rotate(transform.Rotation, new float3(1, 0, 0)).xz;
            float2 depth = math.rotate(transform.Rotation, new float3(0, 0, 1)).xz;
            float2 offset = transform.Position.xz - (punch.Origin.xz + forward * punch.Range * .5f);
            return Overlap(forward, offset, forward, side, right, depth, punch, wall)
                && Overlap(side, offset, forward, side, right, depth, punch, wall)
                && Overlap(right, offset, forward, side, right, depth, punch, wall)
                && Overlap(depth, offset, forward, side, right, depth, punch, wall);
        }

        private static bool Overlap(float2 axis, float2 offset, float2 forward, float2 side, float2 right, float2 depth,
            in PunchSpecification punch, in Barricade wall)
            => math.abs(math.dot(offset, axis)) <= math.abs(math.dot(forward, axis)) * punch.Range * .5f
                + math.abs(math.dot(side, axis)) * punch.Radius + math.abs(math.dot(right, axis)) * wall.Size.x * .5f
                + math.abs(math.dot(depth, axis)) * wall.Size.z * .5f;
    }
}
