using CrowdPunch.Components;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Combat
{
    // COMBAT-002/003/012. Shape motion only. The physical solver decides whether
    // contact occurred and supplies the impulses used by damage and propagation.
    internal static class ArcadeLaunchResponse
    {
        public static bool Ordinary(EntityManager em, Entity body) =>
            em.HasComponent<EnemyTier>(body) && EnemyLaunchTransition.IsLaunchable(em.GetComponentData<EnemyTier>(body))
            && !em.HasComponent<DasherSettings>(body) && !em.HasComponent<SnakeSegment>(body)
            && !em.HasComponent<SnakeHead>(body) && !em.HasComponent<LinkedPairEndpoint>(body)
            && !em.HasComponent<BossPart>(body);

        public static bool Rail(EntityManager em, Entity surface) =>
            surface != Entity.Null && !em.HasComponent<Enemy>(surface) && !em.HasComponent<PhysicsVelocity>(surface)
            && !em.HasComponent<Barricade>(surface) && !em.HasComponent<RotatingCover>(surface)
            && !em.HasComponent<FallingPillar>(surface) && !em.HasComponent<TrackObject>(surface)
            && !em.HasComponent<BossPart>(surface) && !em.HasComponent<BossEncounter>(surface);

        // COMBAT-012. A fast body crosses the close correction radius in only
        // a few ticks. Search once for receivers that enter it within the turn
        // window. Neither the angle nor the time available to steer increases.
        public static float GuidanceRange(float speed, in EnemyLaunchSettings settings)
        {
            float close = settings.PropagationAimCorrectionRadius;
            var flight = settings.Arcade;
            if (!flight.Enabled || close <= 0f || flight.GuidanceRange <= close
                || settings.LaunchHomingDegreesPerSecond <= 0f || settings.LaunchHomingMaximumAngleDegrees <= 0f
                || settings.LaunchHomingDuration <= 0f || speed <= settings.UsefulMomentumSpeed) return close;
            float duration = settings.LaunchHomingDuration;
            if (flight.Deceleration > 0f)
                duration = math.min(duration, (speed - settings.UsefulMomentumSpeed) / flight.Deceleration);
            float travel = duration * (speed - .5f * flight.Deceleration * duration);
            return math.min(flight.GuidanceRange, close + travel);
        }

        // COMBAT-012, PLAYER-003. Rotate the solved transfer without borrowing speed from the hitter.
        public static bool InheritDirection(float2 incoming, ref float3 outgoing)
        {
            if (math.lengthsq(incoming) <= 1e-8f || math.lengthsq(outgoing.xz) <= 1e-8f) return false;
            outgoing.xz = math.normalize(incoming) * math.length(outgoing.xz);
            return true;
        }

        public static float2 Slow(float2 velocity, float loss)
        {
            float speed = math.length(velocity);
            return speed > loss && speed > 0 ? velocity * (1f - loss / speed) : float2.zero;
        }

        public static float2 Mirror(float2 incoming, float2 normal, float retention) =>
            math.reflect(incoming, math.normalizesafe(normal)) * retention;

        // Only transfer the component along the line of centers. A thin cut
        // leaves both the tangent and the walker's previous motion intact.
        public static bool Split(float2 incoming, float2 walking, float2 toward, in ArcadeFlight tuning,
            float usefulSpeed, out float2 source, out float2 target)
        {
            source = incoming;
            target = walking;
            float2 n = math.normalizesafe(toward);
            float strike = math.dot(incoming, n);
            float closing = strike - math.dot(walking, n);
            if (strike <= .001f || closing <= .001f) return false;

            float fast = math.saturate(strike / math.max(.01f, usefulSpeed));
            float2 drift = walking * math.lerp(1f, tuning.WalkingInfluence, fast);
            float relative = strike - math.dot(drift, n);
            source -= n * (relative * (1f - tuning.Retain));
            target = drift + n * (relative * tuning.Transfer);
            return true;
        }

        public static float Radius(PhysicsCollider collider, float scale)
        {
            if (!collider.Value.IsCreated) return 0f;
            float2 span = collider.Value.Value.CalculateAabb().Extents.xz;
            return .5f * math.cmin(span) * math.abs(scale);
        }

        public static float Radius(EntityManager em, Entity entity, float scale) =>
            em.HasComponent<PhysicsCollider>(entity) && em.HasComponent<Enemy>(entity)
                ? Radius(em.GetComponentData<PhysicsCollider>(entity), scale) : 0f;
    }
}
