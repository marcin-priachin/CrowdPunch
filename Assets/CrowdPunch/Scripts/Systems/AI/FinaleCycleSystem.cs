using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.InputBridge;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Systems.AI
{
    [UpdateInGroup(typeof(GamePrePhysicsGroup), OrderFirst = true)]
    [UpdateAfter(typeof(PlayerBridgeSystem))]
    public partial struct FinaleCycleSystem : ISystem
    {
        public void OnCreate(ref SystemState state) => state.RequireForUpdate<FinaleBoss>();

        public void OnUpdate(ref SystemState state)
        {
            float dt = SystemAPI.Time.DeltaTime;
            var player = SystemAPI.HasSingleton<PlayerSnapshot>() ? SystemAPI.GetSingleton<PlayerSnapshot>() : default;
            bool resolvedAttack = false;
            foreach (var (boss, tuning, pose, wall, collider, entity) in SystemAPI.Query<RefRW<FinaleBoss>,RefRO<FinaleTuning>,
                RefRW<LocalTransform>,RefRO<Barricade>,RefRW<PhysicsCollider>>().WithEntityAccess())
            {
                ref var b = ref boss.ValueRW; var t = tuning.ValueRO;
                var history = SystemAPI.GetBuffer<FinaleHit>(entity);
                for (int i=history.Length-1;i>=0;i--) {
                    var h=history[i];
                    if (!SystemAPI.HasComponent<EnemyLaunchState>(h.Source) || SystemAPI.GetComponent<EnemyLaunchState>(h.Source).LaunchSequence!=h.Sequence)
                        history.RemoveAtSwapBack(i);
                }
                b.Stage = b.Health <= t.Health*t.StageThree ? 3 : b.Health <= t.Health*t.StageTwo ? 2 : 1;
                collider.ValueRW.Value = b.Phase == FinalePhase.Downed ? wall.ValueRO.IntactCollider : wall.ValueRO.BrokenCollider;
                if (b.Phase == FinalePhase.Defeated) continue;
                if (b.Phase == FinalePhase.Flying)
                {
                    Fly(ref b, t, player, dt, ref pose.ValueRW);
                }
                else if (b.Phase == FinalePhase.Falling)
                {
                    b.Remaining -= dt; b.AttackRemaining = b.Remaining;
                    pose.ValueRW.Position = math.lerp(b.TransitionStart,b.Landing,math.smoothstep(0,1,1-b.Remaining/t.FallSeconds));
                    if (b.Remaining <= 0) {
                        ResolveAttack(state.EntityManager, entity, ref b, t, player);
                        resolvedAttack = true;
                        b.Phase = FinalePhase.Downed; b.Remaining=t.DownedSeconds;
                        b.Attack=FinaleAttack.None; b.AttackRemaining=t.StunSeconds; b.GroundAttackIndex=0;
                        pose.ValueRW.Position=b.Landing;
                        collider.ValueRW.Value=wall.ValueRO.IntactCollider;
                    }
                    continue;
                }
                else if (b.Phase == FinalePhase.TakingOff)
                {
                    b.Remaining -= dt;
                    pose.ValueRW.Position = math.lerp(b.Landing,new float3(b.Landing.x,t.FlightHeight,b.Landing.z),math.smoothstep(0,1,1-b.Remaining/t.TakeoffSeconds));
                    if (b.Remaining <= 0) {
                        b.Phase=FinalePhase.Flying; b.AttackRemaining=t.AirIntervals[b.Stage-1];
                        if (b.SpentCount == 4) { Initialization.FinaleEncounterReset.ResetAnchors(state.EntityManager,entity); b.SpentCount=0; }
                    }
                    continue;
                }
                else
                {
                    b.Remaining -= dt;
                    if (b.Remaining <= 0) {
                        b.Phase=FinalePhase.TakingOff; b.Remaining=t.TakeoffSeconds; b.Attack=FinaleAttack.None;
                        collider.ValueRW.Value=wall.ValueRO.BrokenCollider; continue;
                    }
                }
                b.AttackRemaining -= dt;
                if (b.AttackRemaining > 0 || !player.IsAvailable) continue;
                if (b.Attack != FinaleAttack.None) {
                    ResolveAttack(state.EntityManager, entity, ref b, t, player);
                    resolvedAttack = true;
                    b.Attack=FinaleAttack.None;
                    b.AttackRemaining=b.Phase==FinalePhase.Flying?t.AirIntervals[b.Stage-1]:t.GroundInterval;
                }
                else {
                    b.AttackSequence++;
                    b.Attack=b.Phase==FinalePhase.Flying ? (++b.AttackIndex%3==0?FinaleAttack.Sweep:FinaleAttack.Strike)
                        : (++b.GroundAttackIndex%2==1?FinaleAttack.Slam:FinaleAttack.Shockwave);
                    b.WarningCenter=b.Phase==FinalePhase.Flying?player.Position:pose.ValueRO.Position;
                    b.WarningCenter.y=-.9f;
                    b.WarningDirection=math.normalizesafe(new float3(player.Position.x-pose.ValueRO.Position.x,0,player.Position.z-pose.ValueRO.Position.z),new float3(0,0,1));
                    b.AttackRemaining=t.WarningSeconds[b.Stage-1];
                }
            }

            if (!resolvedAttack || !player.IsAvailable
                || !PlayerBridgeRegistry.TryGetBridge(out var bridge) || !bridge.PlayerDefeated) return;

            // The bridge sampled input before this attack. Keep defeat ahead of punch detection.
            SystemAPI.GetSingletonRW<PlayerSnapshot>().ValueRW.IsAvailable = false;
            if (SystemAPI.TryGetSingletonRW<PlayerHealthSnapshot>(out var health))
                health.ValueRW.Current = bridge.CurrentHealth;

            Entity playerEntity = SystemAPI.GetSingletonEntity<PlayerSnapshot>();
            if (SystemAPI.HasComponent<PunchRequest>(playerEntity) && SystemAPI.IsComponentEnabled<PunchRequest>(playerEntity))
            {
                SystemAPI.SetComponentEnabled<PunchRequest>(playerEntity, false);
                if (SystemAPI.TryGetSingletonRW<LevelClearScore>(out var score) && score.ValueRO.Punches > 0)
                    score.ValueRW.Punches--;
            }
        }

        private static void Fly(ref FinaleBoss boss, in FinaleTuning tuning, in PlayerSnapshot player, float dt,
            ref LocalTransform pose)
        {
            const float followResponse = 4f;
            bool sweeping = boss.Attack == FinaleAttack.Sweep;
            float3 goal;
            if (sweeping)
            {
                boss.HasFlightGoal = false;
                goal = boss.WarningCenter + boss.WarningDirection * tuning.SweepLength * .5f
                    + new float3(0f, tuning.FlightHeight + 1f, 0f);
            }
            else
            {
                if (!player.IsAvailable)
                {
                    boss.HasFlightGoal = false;
                    return;
                }

                float2 forward = math.normalizesafe(player.Forward.xz, new float2(0f, 1f));
                float3 target = new float3(0f, tuning.FlightHeight, 0f);
                target.xz = math.clamp(player.Position.xz + forward * tuning.FlightOffset, -38f, 38f);
                // Filter the destination so a short facing reversal cannot flip the flight path.
                if (!boss.HasFlightGoal)
                {
                    boss.FlightGoal = pose.Position;
                    boss.HasFlightGoal = true;
                }
                boss.FlightGoal = math.lerp(boss.FlightGoal, target, 1f - math.exp(-followResponse * dt));
                goal = boss.FlightGoal;
            }

            float3 delta = goal - pose.Position;
            float distance = math.length(delta);
            float step = tuning.FlightSpeed * dt;
            // Ease into a moving follow goal. A committed sweep retains its full approach speed.
            if (!sweeping) step = math.min(step, distance * (1f - math.exp(-followResponse * dt)));
            pose.Position += math.normalizesafe(delta) * math.min(distance, step);
            if (math.lengthsq(delta.xz) < .01f) return;

            quaternion wanted = quaternion.LookRotationSafe(new float3(delta.x, 0f, delta.z), math.up());
            float angle = math.acos(math.min(1f, math.abs(math.dot(pose.Rotation.value, wanted.value)))) * 2f;
            pose.Rotation = math.slerp(pose.Rotation, wanted, math.min(1f, tuning.TurnSpeed * dt / math.max(.0001f, angle)));
        }

        private static void ResolveAttack(EntityManager em, Entity entity, ref FinaleBoss boss,
            in FinaleTuning tuning, in PlayerSnapshot player)
        {
            FinaleAreaAttack.Resolve(em, entity, boss, tuning, player);
            boss.ResolvedAttack = boss.Attack;
            boss.ResolvedAttackSequence = boss.AttackSequence;
            boss.ResolvedAttackCenter = boss.WarningCenter;
            boss.ResolvedAttackDirection = boss.WarningDirection;
        }
    }
}
