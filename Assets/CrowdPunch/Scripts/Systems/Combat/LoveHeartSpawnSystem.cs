using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Movement;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    // HEART-001. Observe committed placements, including retries, without changing wave progression.
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(LoveHeartSystem))]
    public partial struct LoveHeartSpawnSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<LoveHeartSpawn>();
            state.RequireForUpdate<ArenaBounds>();
            state.RequireForUpdate<PlayerSnapshot>();
        }

        public void OnUpdate(ref SystemState state)
        {
            ref var heart = ref SystemAPI.GetSingletonRW<LoveHeart>().ValueRW;
            if (heart.Phase != LoveHeartPhase.Waiting) return;
            var spawn = SystemAPI.GetSingleton<LoveHeartSpawn>();
            var player = SystemAPI.GetSingleton<PlayerSnapshot>();
            if (!player.IsAvailable || FeedbackTimeController.IsMenuPreview ||
                !SystemAPI.HasComponent<EnemyWaveSequence>(spawn.Sequence)) return;

            var sequence = SystemAPI.GetComponent<EnemyWaveSequence>(spawn.Sequence);
            if (sequence.Initialized == 0 || sequence.CurrentWaveIndex < spawn.WaveIndex ||
                sequence.Phase == EnemyWaveRuntimePhase.Complete || sequence.Phase == EnemyWaveRuntimePhase.Invalid) return;
            if (sequence.CurrentWaveIndex == spawn.WaveIndex)
            {
                var waves = SystemAPI.GetBufferLookup<EnemyWaveDefinition>(true)[spawn.Sequence];
                var wave = waves[spawn.WaveIndex];
                int threshold = math.min(spawn.Batch * wave.BatchSize, wave.TotalEnemyCount + wave.TotalEliteCount);
                if (sequence.SpawnedCount < threshold) return;
            }

            // A cleared batch may leave only armor, elites or enemies still emerging.
            // Stay armed across the wave boundary until a living body can actually be launched.
            foreach (var (owner, tier, launch, health, enemy) in
                     SystemAPI.Query<RefRO<EnemyWaveOwnership>, RefRO<EnemyTier>, RefRO<EnemyLaunchState>, RefRO<Health>>()
                         .WithAll<Enemy>().WithNone<RespawnRequest, EnemySpawnAnimation>().WithEntityAccess())
            {
                if (owner.ValueRO.Sequence != spawn.Sequence || owner.ValueRO.RunGeneration != sequence.RunGeneration ||
                    owner.ValueRO.DefeatCounted != 0 || health.ValueRO.Current <= 0 ||
                    !EnemyLaunchTransition.IsLaunchable(tier.ValueRO) ||
                    !EnemyLaunchTransition.CanReceivePlayerPunch(launch.ValueRO, health.ValueRO) ||
                    ArmorHitResolution.IsProtected(state.EntityManager, enemy) ||
                    PunchResolution.FiresInPlace(state.EntityManager, enemy, launch.ValueRO.Phase)) continue;

                SystemAPI.TryGetSingleton<NavigationGrid>(out var grid);
                if (!TryEntrance(player, SystemAPI.GetSingleton<ArenaBounds>(), grid, heart.Radius, out float2 offset)) return;
                heart.Position.xz = player.Position.xz + offset;
                heart.Heading = math.normalizesafe(new float2(offset.y, -offset.x), new float2(1, 0));
                heart.Phase = LoveHeartPhase.Spawning;
                SystemAPI.GetComponentRW<LocalTransform>(SystemAPI.GetSingletonEntity<LoveHeart>()).ValueRW.Position = heart.Position;
                return;
            }
        }

        // Prefer straight ahead. Near walls, rotate toward the closest open direction.
        internal static bool TryEntrance(in PlayerSnapshot player, in ArenaBounds arena, NavigationGrid grid,
            float hitRadius, out float2 offset)
        {
            float2 forward = math.normalizesafe(player.Forward.xz, new float2(0, 1));
            float2 center = arena.Center.xz - player.Position.xz;
            float radius = math.max(LoveHeartFlight.WingClearance, hitRadius);
            offset = default;
            bool found = false;
            // Prefer a clear sight line. A player tucked behind cover may have
            // no clear ray, so retain the first unoccupied entrance as a fallback.
            for (int ring = 0; ring < 3; ring++)
            for (int i = 0; i < 32; i++)
            {
                int steps = (i + 1) / 2;
                math.sincos(steps * (i % 2 == 0 ? 1 : -1) * (math.PI / 16), out float s, out float c);
                float distance = ring == 0 ? 22f : ring == 1 ? 18f : 26f;
                float2 candidate = distance * (forward * c + new float2(forward.y, -forward.x) * s);
                if (math.any(math.abs(candidate - center) > arena.Extents.xz - math.max(4f, radius))) continue;
                float2 point = player.Position.xz + candidate;
                if (!LoveHeartFlight.Clear(grid, point, point, radius)) continue;
                if (!found) offset = candidate;
                found = true;
                if (!LoveHeartFlight.Clear(grid, player.Position.xz, point, 0f)) continue;
                offset = candidate;
                return true;
            }
            return found;
        }
    }
}
