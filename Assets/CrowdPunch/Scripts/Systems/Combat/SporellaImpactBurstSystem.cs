using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    [BurstCompile]
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(EnemyRecoverySystem))]
    [UpdateBefore(typeof(EnemyFacingSystem))]
    public partial struct SporellaImpactBurstSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<SporellaImpactBurst>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            bool hasArena = SystemAPI.TryGetSingleton<ArenaGroundPlane>(out var floor);
            Entity arena = hasArena ? SystemAPI.GetSingletonEntity<ArenaGroundPlane>() : Entity.Null;
            var lifetimes = SystemAPI.GetComponentLookup<EnemyLifetime>(true);
            SystemAPI.TryGetSingletonBuffer<EnemyAttackAudioEvent>(out var audio);
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            float dt = SystemAPI.Time.DeltaTime;
            foreach (var (burstRef, launchRef, settings, ranged, pose, velocity, history, emitter) in
                SystemAPI.Query<RefRW<SporellaImpactBurst>, RefRO<EnemyLaunchState>, RefRO<SporellaSettings>,
                    RefRO<RangedEnemySettings>, RefRO<LocalTransform>, RefRO<PhysicsVelocity>,
                    DynamicBuffer<SporellaImpactHistory>>()
                    .WithNone<RespawnRequest>().WithEntityAccess())
            {
                ref var burst = ref burstRef.ValueRW;
                ref readonly var launch = ref launchRef.ValueRO;
                var tuning = settings.ValueRO;
                bool stationary = burst.InPlace;
                bool valid = stationary
                    ? launch.Phase is EnemyLaunchPhase.Active or EnemyLaunchPhase.Recovering
                    : launch.Phase == EnemyLaunchPhase.Launched && launch.Owner == EnemyLaunchOwner.Player
                        && tuning.CanEmitOnLaunch(launch.LastCause);
                if (!hasArena || !valid)
                {
                    burst = default;
                    continue;
                }

                if (burst.Shot.Arena != arena || !stationary && burst.LaunchSequence != launch.LaunchSequence)
                {
                    uint generation = lifetimes.TryGetComponent(emitter, out var life) ? life.Generation : 0;
                    float3 facing = MushroomShotGeometry.Horizontal(math.forward(pose.ValueRO.Rotation), math.forward());
                    float3 direction = stationary || burst.LaunchSequence == launch.LaunchSequence
                        && math.lengthsq(burst.Sweep.Forward.xz) > .0001f
                        ? burst.Sweep.Forward : velocity.ValueRO.Linear;
                    var pendingChain = burst.PendingChain;
                    bool directPunch = stationary ? burst.DirectPunch : launch.LastCause == EnemyLaunchCause.PlayerPunch;
                    uint punchSequence = stationary ? pendingChain.PunchSequence : launch.OriginatingPunchSequence;
                    int chainDepth = stationary ? burst.Shot.ChainDepth : launch.FeedbackChainDepth;
                    var fallbackChain = stationary ? burst.Shot.FallbackChain
                        : EnemyLaunchTransition.GetFallbackChain(emitter, generation, launch);
                    burst = new SporellaImpactBurst
                    {
                        LaunchSequence = launch.LaunchSequence, InPlace = stationary, DirectPunch = directPunch
                    };
                    burst.Shot.Arena = arena;
                    if (!stationary && !SporellaImpactRecording.TryRecord(history, emitter, generation, launch)) continue;
                    if (stationary && (pendingChain.Source != Entity.Null || pendingChain.PunchSequence != 0))
                        history.Add(pendingChain);
                    float height = SporellaShotGeometry.Height(floor.SurfaceHeight, ranged.ValueRO.ProjectileRadius, tuning);
                    burst.Sweep = stationary
                        ? SporellaShotGeometry.AimInPlace(pose.ValueRO.Position, direction, facing, height, tuning)
                        : SporellaShotGeometry.AimAlongImpact(pose.ValueRO.Position, direction, facing, height, tuning);
                    burst.ShotsRemaining = burst.Sweep.ShotCount;
                    burst.Shot = SporellaShotEmission.Create(arena, emitter, generation,
                        SporellaShotKind.ImpactShot, tuning, ranged.ValueRO);
                    burst.Shot.PunchSequence = punchSequence;
                    if (directPunch) burst.Shot.PlayerLayers = 0;
                    burst.Shot.FallbackChain = fallbackChain;
                    burst.Shot.ChainDepth = chainDepth;
                }
                else if (burst.ShotsRemaining > 0)
                {
                    burst.Wait -= dt;
                }
                else if (stationary)
                {
                    burst = default;
                    if (SystemAPI.GetComponent<Health>(emitter).Current <= 0f)
                    {
                        var defeated = launch;
                        var damage = SystemAPI.GetComponentRW<EnemyDamageState>(emitter);
                        EnemyRecoverySystem.MarkDefeated(ref defeated, ref damage.ValueRW);
                        SystemAPI.SetComponent(emitter, defeated);
                        SystemAPI.SetComponentEnabled<DeathRequest>(emitter, true);
                    }
                    continue;
                }

                float interval = SporellaShotEmission.Interval(tuning);
                if (stationary && tuning.InPlaceSweepSpeedMultiplier > 0f)
                    interval = math.max(.01f, interval / tuning.InPlaceSweepSpeedMultiplier);
                int fired = SporellaShotEmission.FireDueShots(commands, burst.Shot, burst.Sweep, interval,
                    audio, ref burst.ShotsRemaining, ref burst.Wait);
                if (stationary)
                {
                    // The next shot's timer also tracks the turn between emission ticks.
                    float shotIndex = burst.Sweep.ShotCount - burst.ShotsRemaining - burst.Wait / interval;
                    burst.FacingDirection = SporellaShotGeometry.RotationDirection(burst.Sweep, shotIndex);
                    if (fired > 0) SystemAPI.GetComponentRW<RangedAttackState>(emitter).ValueRW.ProjectilesSpawned += (uint)fired;
                }
            }
            commands.Playback(state.EntityManager);
        }
    }
}
