using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    /// <summary>Applies launched-body collision damage to the hybrid player.</summary>
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyLaunchCollisionSystem))]
    [UpdateBefore(typeof(CrowdPunch.Systems.Physics.EnemyRecoverySystem))]
    [UpdateBefore(typeof(PlayerContactDamageSystem))]
    public partial class LaunchedEnemyPlayerImpactSystem : SystemBase
    {
        protected override void OnCreate()
        {
            RequireForUpdate<PlayerSnapshot>();
            RequireForUpdate<EnemyLaunchSettings>();
        }

        protected override void OnUpdate()
        {
            PlayerSnapshot player = SystemAPI.GetSingleton<PlayerSnapshot>();
            bool sampled = SystemAPI.TryGetSingletonBuffer<PlayerMotionSample>(out var samples);
            if (!player.IsAvailable || !PlayerBridgeRegistry.TryGetBridge(out PlayerEcsBridge bridge))
            {
                if (sampled) samples.Clear();
                return;
            }

            // A cart push or punch approach may have moved the player since frame capture.
            if (sampled && samples.Length > 0 && math.distancesq(samples[samples.Length - 1].End, player.Position) > 1e-8f)
                samples.Clear();
            double now = SystemAPI.Time.ElapsedTime;
            var steps = SystemAPI.GetComponentLookup<LaunchedBodyStep>(true);
            EnemyLaunchSettings settings = SystemAPI.GetSingleton<EnemyLaunchSettings>();
            float minimumImpulse = math.max(0f, settings.MinimumDamageImpulse);
            float deltaTime = math.max(0f, SystemAPI.Time.DeltaTime);
            bool hasImpact = false;
            float strongestDamage = 0f;
            float strongestInvincibility = 0f;

            foreach ((RefRO<LocalTransform> transform, RefRO<PhysicsVelocity> velocity,
                         RefRO<PhysicsMass> mass, RefRO<EnemyContactDamageSettings> contactSettings,
                         RefRW<EnemyLaunchState> launchState, Entity source) in
                     SystemAPI.Query<RefRO<LocalTransform>, RefRO<PhysicsVelocity>, RefRO<PhysicsMass>,
                             RefRO<EnemyContactDamageSettings>, RefRW<EnemyLaunchState>>()
                         .WithAll<Enemy>()
                         .WithNone<RespawnRequest>().WithEntityAccess())
            {
                if (!CanDamagePlayer(launchState.ValueRO))
                {
                    continue;
                }

                float hitRadius = math.max(0f, player.Radius)
                    + math.max(0f, contactSettings.ValueRO.ContactRadius);
                float3 currentPosition = transform.ValueRO.Position;
                bool captured = steps.TryGetComponent(source, out var step);
                bool fresh = captured && (!step.InFlight || step.Sequence != launchState.ValueRO.LaunchSequence);
                float3 previousPosition = captured ? step.Start : currentPosition - velocity.ValueRO.Linear * deltaTime;
                if (!CrossesPlayer(previousPosition, currentPosition, player.Position, hitRadius,
                        samples, now, deltaTime, fresh))
                {
                    continue;
                }

                float estimatedImpulse = EstimateImpactImpulse(velocity.ValueRO.Linear, mass.ValueRO.InverseMass);
                if (estimatedImpulse < minimumImpulse)
                {
                    continue;
                }

                float damage = CalculatePlayerDamage(
                    launchState.ValueRO,
                    estimatedImpulse,
                    settings);
                LaunchAimPrediction.StopHoming(ref launchState.ValueRW);
                CommittedLaunchPlan.Cancel(EntityManager, source, ref launchState.ValueRW);
                if (damage <= 0f)
                {
                    continue;
                }

                // Consume this source launch even if another simultaneous impact wins player invulnerability.
                launchState.ValueRW.PlayerImpactLaunchSequence = launchState.ValueRO.LaunchSequence;
                if (!hasImpact || damage > strongestDamage)
                {
                    hasImpact = true;
                    strongestDamage = damage;
                    strongestInvincibility = math.max(
                        0f,
                        contactSettings.ValueRO.PlayerInvincibilitySeconds);
                }
            }

            if (sampled)
            {
                int consumed = 0;
                while (consumed < samples.Length && samples[consumed].EndTime <= now + 1e-7) consumed++;
                if (consumed != 0) samples.RemoveRange(0, consumed);
            }
            if (hasImpact)
            {
                bridge.ReceiveEnemyHit(strongestDamage, strongestInvincibility, float3.zero);
            }
        }

        private static bool CrossesPlayer(float3 start, float3 end, float3 player, float radius,
            DynamicBuffer<PlayerMotionSample> samples, double now, float dt, bool fresh)
        {
            // Restrict both paths to their common time interval. A new post-solve launch
            // can only hit at its endpoint, never along the earlier walking trajectory.
            double from = now - dt;
            bool covered = false;
            if (samples.IsCreated && dt > 0f)
            {
                foreach (var frame in samples)
                {
                    double a = math.max(from, frame.StartTime);
                    double b = math.min(now, frame.EndTime);
                    if (b <= a) continue;
                    double duration = frame.EndTime - frame.StartTime;
                    float3 p1 = math.lerp(frame.Start, frame.End, (float)((b - frame.StartTime) / duration));
                    if (fresh)
                    {
                        if (b >= now - 1e-7) return math.distancesq(end, p1) <= radius * radius;
                        continue;
                    }
                    covered = true;
                    float3 p0 = math.lerp(frame.Start, frame.End, (float)((a - frame.StartTime) / duration));
                    float3 b0 = math.lerp(start, end, (float)((a - from) / dt));
                    float3 b1 = math.lerp(start, end, (float)((b - from) / dt));
                    if (SegmentIntersectsSphere(b0 - p0, b1 - p1, float3.zero, radius)) return true;
                }
            }
            return !covered && SegmentIntersectsSphere(fresh ? end : start, end, player, radius);
        }

        public static float EstimateImpactImpulse(float3 linearVelocity, float inverseMass)
        {
            if (inverseMass <= 0.0001f)
            {
                return 0f;
            }

            return math.length(linearVelocity) / inverseMass;
        }

        public static float CalculatePlayerDamage(in EnemyLaunchState launchState, float estimatedImpulse,
            in EnemyLaunchSettings settings)
        {
            float damage = EnemyCollisionDamage.Calculate(launchState.LaunchDamage, estimatedImpulse, settings);
            if (launchState.Owner == EnemyLaunchOwner.Player)
                damage *= 1f - math.saturate(settings.PlayerOwnedLaunchDamageReduction);
            return math.min(damage, math.max(0f, settings.MaximumPlayerImpactDamage));
        }

        public static bool CanDamagePlayer(in EnemyLaunchState launchState)
        {
            return launchState.Phase == EnemyLaunchPhase.Launched
                && launchState.PlayerImpactLaunchSequence != launchState.LaunchSequence;
        }

        public static bool SegmentIntersectsSphere(
            float3 segmentStart,
            float3 segmentEnd,
            float3 center,
            float radius)
        {
            float3 segment = segmentEnd - segmentStart;
            float lengthSq = math.lengthsq(segment);
            float segmentTime = lengthSq <= 0.0001f
                ? 0f
                : math.saturate(math.dot(center - segmentStart, segment) / lengthSq);
            float3 closestPoint = segmentStart + segment * segmentTime;
            float clampedRadius = math.max(0f, radius);
            return math.distancesq(closestPoint, center) <= clampedRadius * clampedRadius;
        }
    }
}
