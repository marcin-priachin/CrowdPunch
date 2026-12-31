using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Combat
{
    internal static class LaunchAimPrediction
    {
        public static float3 TargetVelocity(EntityManager em, Entity target)
        {
            if (em.HasComponent<PhysicsVelocity>(target)) return em.GetComponentData<PhysicsVelocity>(target).Linear;
            if (!em.HasComponent<LoveHeart>(target)) return default;
            var heart = em.GetComponentData<LoveHeart>(target);
            float2 velocity = heart.Heading * math.lerp(heart.CruiseSpeed, heart.EscapeSpeed, heart.Urgency);
            return new float3(velocity.x, 0, velocity.y);
        }

        public static float3 ObstructionPoint(EntityManager em, Entity target, float3 start, float3 end)
        {
            if (em.HasComponent<LoveHeart>(target)) end.y = start.y;
            if (em.HasComponent<PillarTuning>(target))
                return PillarObstructionPoint(em.GetComponentData<PillarTuning>(target), start, end);
            return end;
        }

        public static float3 PillarObstructionPoint(in PillarTuning pillar, float3 start, float3 end)
        {
            // PILLAR-006: the floor meets the pillar pivot. Check visibility to its shaft at launch height.
            end.y = math.clamp(start.y, pillar.InitialPosition.y, pillar.InitialPosition.y + pillar.Height);
            return end;
        }

        public static float3 Displacement(float3 velocity, float seconds, float maximumDistance)
        {
            float3 delta = new float3(velocity.x, 0f, velocity.z) * math.max(0f, seconds);
            float length = math.length(delta);
            return delta * math.min(1f, math.max(0f, maximumDistance) / math.max(.0001f, length));
        }

        public static float3 Point(float3 source, float3 target, float3 velocity, float speed,
            float maximumSeconds, float maximumDistance)
        {
            if (speed <= .0001f || maximumSeconds <= 0f) return target;
            float time = math.min(math.distance(source.xz, target.xz) / speed, maximumSeconds);
            // One refinement handles lateral travel without an unstable intercept root for fast targets.
            float3 point = target + Displacement(velocity, time, maximumDistance);
            time = math.min(math.distance(source.xz, point.xz) / speed, maximumSeconds);
            return target + Displacement(velocity, time, maximumDistance);
        }

        public static void UpdateLock(ref PunchAimAssistTarget aim, Entity preferred, bool retain,
            double now, float delay)
        {
            if (!retain)
            {
                aim.Target = preferred;
                aim.Challenger = Entity.Null;
            }
            else if (preferred == Entity.Null || preferred == aim.Target)
                aim.Challenger = Entity.Null;
            else
            {
                if (aim.Challenger != preferred)
                {
                    aim.Challenger = preferred;
                    aim.ChallengerSince = now;
                }
                if (now - aim.ChallengerSince + .000001 >= math.max(0f, delay))
                {
                    aim.Target = preferred;
                    aim.Challenger = Entity.Null;
                }
            }
            aim.IsAiming = 1;
        }

        public static bool WithinAngle(float3 direction, float3 offset, float maximumDegrees)
        {
            return maximumDegrees > 0f && math.lengthsq(offset.xz) > .000001f
                && math.dot(math.normalizesafe(direction.xz), math.normalizesafe(offset.xz))
                    >= math.cos(math.radians(math.clamp(maximumDegrees, 0f, 180f))) - .000001f;
        }

        public static void StopHoming(ref EnemyLaunchState launch)
        {
            launch.HomingTarget = Entity.Null;
            launch.HomingSecondsRemaining = 0f;
        }

        public static bool BetterCorrection(float3 direction, float3 offset, float radius, float angleDegrees,
            int candidateIndex, int bestIndex, float bestDot, float bestDistanceSq, out float dot, out float distanceSq)
        {
            offset.y = 0f;
            distanceSq = math.lengthsq(offset); dot = -1f;
            if (radius <= 0f || angleDegrees <= 0f || distanceSq <= .000001f || distanceSq > radius * radius) return false;
            dot = math.dot(math.normalizesafe(new float3(direction.x, 0, direction.z)), offset * math.rsqrt(distanceSq));
            if (dot < math.cos(math.radians(angleDegrees))) return false;
            return dot > bestDot || dot == bestDot && distanceSq < bestDistanceSq
                || dot == bestDot && distanceSq == bestDistanceSq && candidateIndex < bestIndex;
        }

        // A disc already in the swept lane wins over a better aligned near miss.
        // Entries are measured along that lane. No-hit ties keep the old scoring.
        public static bool PreferIntercept(float3 velocity, float3 offset, float3 motion, float combinedRadius,
            in EnemyLaunchSettings settings, int candidate, int best, float bestEntry, float bestDot,
            float bestDistance, out float entry, out float dot, out float distance, float guidanceRange = 0f)
        {
            entry = float.MaxValue;
            float close = settings.PropagationAimCorrectionRadius;
            float radius = combinedRadius > 0f && close > 0f && settings.Arcade.Enabled
                ? math.max(close, guidanceRange) : close;
            if (!BetterCorrection(velocity, offset, radius,
                settings.PropagationAimMaximumAngleDegrees, candidate, best, float.MinValue, float.MaxValue,
                out dot, out distance)) return false;
            if (settings.Arcade.Enabled && combinedRadius > 0f)
            {
                float2 delta = Point(default, offset, motion, math.length(velocity.xz),
                    settings.AimLeadSeconds, settings.AimLeadMaximumDistance).xz;
                float2 forward = math.normalizesafe(velocity.xz);
                float along = math.dot(delta, forward);
                float lateral = math.dot(delta, new float2(-forward.y, forward.x));
                float chord = combinedRadius * combinedRadius - lateral * lateral;
                if (along > 0 && chord >= 0f) entry = math.max(0, along - math.sqrt(chord));
                if (distance > close * close)
                {
                    // A long-range rescue must be reachable at the normal turn
                    // rate. Estimate lateral travel while turning, then coasting.
                    if (along <= 0f || !WithinAngle(velocity, offset, settings.LaunchHomingMaximumAngleDegrees))
                        return false;
                    float speed = math.max(.001f, math.length(velocity.xz));
                    float time = along / speed;
                    float turn = math.min(time, settings.LaunchHomingDuration);
                    float reach = speed * math.radians(settings.LaunchHomingDegreesPerSecond) * turn * (time - .5f * turn);
                    if (math.abs(lateral) > combinedRadius + reach) return false;
                }
            }
            if (entry != bestEntry) return entry < bestEntry;
            return dot > bestDot || dot == bestDot && (distance < bestDistance
                || distance == bestDistance && candidate < best);
        }

        public static float3 CorrectVelocity(float3 velocity, float3 position, float3 target, float3 targetVelocity,
            float angleDegrees, float leadSeconds, float leadDistance)
        {
            if (angleDegrees <= 0f) return velocity;
            float3 point = Point(position, target, targetVelocity, math.length(velocity.xz), leadSeconds, leadDistance);
            return CrowdPunch.Systems.Physics.EnemyLaunchHoming.RotateHorizontalVelocity(velocity,
                point - position, math.radians(angleDegrees));
        }
    }

    // Other crowd bodies remain real collisions; fixed cover must not attract steering through itself.
    internal struct LaunchObstructionCollector : ICollector<RaycastHit>
    {
        public Entity Source, Target;
        public ComponentLookup<Enemy> Enemies;
        public ComponentLookup<RotatingCover> Covers;
        public ComponentLookup<CoverEnclosure> Enclosures;
        public ComponentLookup<BossPart> BossParts;
        public bool IgnoreMovingCovers;
        public bool IgnoreTargetBossHands;
        public bool EarlyOutOnFirstHit => true;
        public float MaxFraction => 1f;
        public int NumHits { get; private set; }
        public bool AddHit(RaycastHit hit)
        {
            if (hit.Entity == Source || hit.Entity == Target || Enemies.HasComponent(hit.Entity)
                || IgnoreMovingCovers && (Covers.HasComponent(hit.Entity) || Enclosures.HasComponent(hit.Entity))
                || IgnoreTargetBossHands && BossParts.TryGetComponent(hit.Entity, out var part)
                    && part.Kind != BossPartKind.Head && part.Encounter == Target
                || hit.Material.CollisionResponse == CollisionResponsePolicy.RaiseTriggerEvents
                || hit.Material.CollisionResponse == CollisionResponsePolicy.None) return false;
            NumHits = 1;
            return true;
        }
    }
}
