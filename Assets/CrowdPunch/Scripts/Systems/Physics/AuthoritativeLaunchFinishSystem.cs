using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Physics
{
    [UpdateInGroup(typeof(GamePostPhysicsGroup))]
    [UpdateAfter(typeof(CommittedLaunchReboundSystem))]
    [UpdateAfter(typeof(EnemyRicochetAimSystem))]
    [UpdateAfter(typeof(BarricadeReboundSystem))]
    [UpdateAfter(typeof(CoverReflectionSystem))]
    [UpdateBefore(typeof(EnemyRecoverySystem))]
    public partial struct AuthoritativeLaunchFinishSystem : ISystem
    {
        public void OnUpdate(ref SystemState state)
        {
            var em = state.EntityManager;
            bool arcade = SystemAPI.TryGetSingleton<EnemyLaunchSettings>(out var settings) && settings.Arcade.Enabled;
            foreach (var (path, launch, velocity, pose, points, source) in
                SystemAPI.Query<RefRW<AuthoritativeLaunchPath>, RefRW<EnemyLaunchState>, RefRW<PhysicsVelocity>,
                    RefRO<LocalTransform>, DynamicBuffer<CommittedLaunchPathPoint>>().WithEntityAccess())
            {
                if (launch.ValueRO.LaunchSequence != path.ValueRO.LaunchSequence || launch.ValueRO.Phase != EnemyLaunchPhase.Launched
                    || launch.ValueRO.Owner != EnemyLaunchOwner.Player || path.ValueRO.NextPoint >= points.Length
                    || em.HasComponent<RespawnRequest>(source) && em.IsComponentEnabled<RespawnRequest>(source)
                    || math.distancesq(pose.ValueRO.Position, path.ValueRO.ScheduledPosition) > .0025f)
                { AuthoritativeLaunchPlan.Release(em, source); continue; }
                // A moving body can enter the sweep between the cast and the solve.
                // The live contact already chose the outgoing velocity.
                if (path.ValueRO.CrowdRelease != 0)
                {
                    AuthoritativeLaunchPlan.Release(em, source);
                    continue;
                }
                var point = points[path.ValueRO.NextPoint].Value;
                float3 desired = path.ValueRO.ExitVelocity;
                Entity surface = path.ValueRO.Contact;
                if (AuthoritativeLaunchPlan.PlantedShooter(em, surface) && LaunchContactResponse.Meaningful(
                    path.ValueRO.ContactNormal, path.ValueRO.ContactImpulse, .01f))
                {
                    SystemAPI.TryGetSingleton<PlayerSnapshot>(out var snapshot);
                    velocity.ValueRW.Linear = LaunchContactResponse.PlantedShooterRebound(velocity.ValueRO.Linear,
                        path.ValueRO.IncomingVelocity, pose.ValueRO.Position, path.ValueRO.ContactNormal, snapshot);
                    if (em.HasComponent<DasherState>(source))
                    {
                        var dash = em.GetComponentData<DasherState>(source);
                        dash.PreservedLaunchedVelocity = velocity.ValueRO.Linear;
                        if (math.lengthsq(velocity.ValueRO.Linear.xz) > .0001f)
                            CrowdPunch.Systems.Movement.DasherMovementSystem.LockDirection(ref dash,
                                MushroomShotGeometry.Horizontal(velocity.ValueRO.Linear, dash.LockedDirection));
                        em.SetComponentData(source, dash);
                    }
                    if (em.HasComponent<CommittedLaunchFlight>(source) && em.IsComponentEnabled<CommittedLaunchFlight>(source))
                    {
                        var flight = em.GetComponentData<CommittedLaunchFlight>(source);
                        CommittedLaunchPlan.Cancel(ref flight, ref launch.ValueRW);
                        em.SetComponentData(source, flight);
                    }
                    LaunchAimPrediction.StopHoming(ref launch.ValueRW);
                    AuthoritativeLaunchPlan.Release(em, source);
                    continue;
                }
                // COVER-003 samples the player at impact. A changed return direction takes
                // precedence over the old preview; the existing reflection already set velocity.
                if (path.ValueRO.ExpectedContact != 0 && em.HasComponent<RotatingCover>(surface)
                    && math.distancesq(velocity.ValueRO.Linear.xz, desired.xz) > .000001f)
                { AuthoritativeLaunchPlan.Release(em, source); continue; }
                if (path.ValueRO.ReleaseAfterStep != 0)
                {
                    bool reflected = em.HasComponent<RotatingCover>(surface)
                        || em.HasComponent<Barricade>(surface) && !BarricadeHitResolution.IsBroken(em, surface);
                    desired = reflected ? velocity.ValueRO.Linear : path.ValueRO.IncomingVelocity;
                }
                if (surface != Entity.Null && SystemAPI.TryGetSingleton<PlayerSnapshot>(out var player) && player.IsAvailable)
                {
                    float3 safe = desired;
                    if (em.HasComponent<FinaleBoss>(surface))
                        safe = LaunchContactResponse.FinaleSafety(desired, pose.ValueRO.Position, player.Position, path.ValueRO.ContactNormal,
                            em.GetComponentData<FinaleTuning>(surface).ReboundSafetyDegrees);
                    else if (em.HasComponent<ChickenBoss>(surface) || em.HasComponent<RollingBoss>(surface)
                        || em.HasComponent<BossPart>(surface) && em.GetComponentData<BossPart>(surface).Kind == BossPartKind.Head)
                        safe = BossHeadBounceSystem.Redirect(desired, pose.ValueRO.Position,
                            em.GetComponentData<LocalTransform>(surface).Position, player.Position, source.Index);
                    if (math.distancesq(safe, desired) > .000001f)
                    { velocity.ValueRW.Linear = safe; AuthoritativeLaunchPlan.Release(em, source); continue; }
                }
                velocity.ValueRW.Linear = desired;
                if (path.ValueRO.ReleaseAfterStep == 0 && path.ValueRO.ExpectedContact != 0 && surface != Entity.Null
                    && !em.HasComponent<Enemy>(surface) && !em.HasComponent<PhysicsVelocity>(surface)
                    && !em.HasComponent<Barricade>(surface) && !em.HasComponent<RotatingCover>(surface)
                    && LaunchContactResponse.Meaningful(path.ValueRO.ContactNormal, path.ValueRO.ContactImpulse, .01f)
                    && LaunchContactResponse.IsWallBank(path.ValueRO.IncomingVelocity, desired, path.ValueRO.ContactNormal))
                    launch.ValueRW.WallBankCount++;
                if (path.ValueRO.ReleaseAfterStep != 0)
                { AuthoritativeLaunchPlan.Release(em, source); continue; }
                if (path.ValueRO.ReachedPoint != 0)
                {
                    if (path.ValueRO.ExpectedContact != 0)
                        SnakeProjectileCollision.RecordRebound(em, source, path.ValueRO.IncomingVelocity, point.Normal,
                            path.ValueRO.ContactPoint, SystemAPI.Time.ElapsedTime,
                            wall: !em.HasComponent<PhysicsVelocity>(surface) && !em.HasComponent<Enemy>(surface));
                    if (arcade && path.ValueRO.ExpectedContact != 0 && ArcadeLaunchResponse.Ordinary(em, source)
                        && LaunchContactResponse.Meaningful(path.ValueRO.ContactNormal, path.ValueRO.ContactImpulse, .01f))
                    {
                        AuthoritativeLaunchPlan.Release(em, source);
                        if (em.HasComponent<CommittedLaunchFlight>(source))
                            em.SetComponentEnabled<CommittedLaunchFlight>(source, false);
                        continue;
                    }
                    path.ValueRW.NextPoint++;
                    if (path.ValueRO.NextPoint >= points.Length)
                    {
                        // The displayed endpoint ends the launch. A lethal Alien Spike hands its
                        // remaining horizontal velocity back to physics for the defeat slide.
                        if (em.HasComponent<AlienSpikeTuning>(source) && em.GetComponentData<Health>(source).Current <= 0f)
                        {
                            var damage = SystemAPI.GetComponentRW<EnemyDamageState>(source);
                            EnemyRecoverySystem.MarkDefeated(ref launch.ValueRW, ref damage.ValueRW);
                            SystemAPI.SetComponentEnabled<DeathRequest>(source, true);
                            velocity.ValueRW.Linear.y = 0f;
                        }
                        else
                        {
                            velocity.ValueRW.Linear = float3.zero;
                        }
                        velocity.ValueRW.Angular = float3.zero;
                        if (em.HasComponent<DasherState>(source))
                        {
                            var dash = em.GetComponentData<DasherState>(source);
                            dash.PreservedLaunchedVelocity = float3.zero; em.SetComponentData(source, dash);
                        }
                        AuthoritativeLaunchPlan.Release(em, source);
                    }
                }
            }
        }
    }
}
