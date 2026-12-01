using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Physics;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace CrowdPunch.Systems.Combat
{
    [BurstCompile, UpdateInGroup(typeof(GamePrePhysicsGroup))]
    [UpdateAfter(typeof(ApplyImpulseSystem))]
    public partial struct DragonFlameCycleSystem : ISystem
    {
        public void OnCreate(ref SystemState state) { state.RequireForUpdate<DragonTuning>(); state.RequireForUpdate<PlayerSnapshot>(); }
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var player = SystemAPI.GetSingleton<PlayerSnapshot>();
            var mouths = SystemAPI.GetBufferLookup<DragonMouthFrame>(true);
            foreach (var (flame, tuning, launch, pose, life, clocks, entity) in
                SystemAPI.Query<RefRW<DragonFlameState>, RefRO<DragonTuning>, RefRO<EnemyLaunchState>, RefRO<LocalTransform>,
                    RefRO<EnemyLifetime>, DynamicBuffer<DragonFlameClock>>().WithNone<RespawnRequest>().WithEntityAccess())
            {
                ref var f = ref flame.ValueRW; var t = tuning.ValueRO; var l = launch.ValueRO;
                if (f.Initialized == 0 || f.Generation != life.ValueRO.Generation)
                {
                    clocks.Clear();
                    f = new DragonFlameState { Initialized = 1, Generation = life.ValueRO.Generation,
                        Remaining = t.InitialDelay + (math.hash(new uint2((uint)entity.Index + 1, life.ValueRO.Generation)) % 10000) / 10000f * t.InitialVariation };
                }
                Advance(ref f, t, l, player.IsAvailable && math.distance(player.Position.xz, pose.ValueRO.Position.xz) <= t.EngagementRange,
                    SystemAPI.Time.DeltaTime);
                bool moving = SystemAPI.HasComponent<DesiredMovement>(entity) && SystemAPI.GetComponent<DesiredMovement>(entity).Speed > .01f;
                f.Motion = l.Phase == EnemyLaunchPhase.Launched
                    || l.Phase == EnemyLaunchPhase.Active && f.Phase != DragonFlamePhase.Cooldown ? 2 : !moving ? 0 : 1;
                if (f.Motion == 2)
                {
                    // DRAGON-002/006: one uninterrupted cast; the jaw uses exactly this phase.
                    if (l.Phase == EnemyLaunchPhase.Launched)
                        f.AnimationPhase = math.frac(f.AnimationPhase + SystemAPI.Time.DeltaTime / math.max(.01f, t.CastDuration));
                    else if (f.Phase == DragonFlamePhase.Warning)
                        f.AnimationPhase = math.saturate(1 - f.Remaining / math.max(.01f, t.WarningDuration)) * .45f;
                    else
                        f.AnimationPhase = .45f + .55f * math.saturate(1 - f.Remaining / math.max(.01f, t.ActiveDuration));
                }
                else
                    f.AnimationPhase = math.frac(f.AnimationPhase + SystemAPI.Time.DeltaTime
                        / math.max(.01f, f.Motion == 0 ? t.IdleDuration : t.MoveDuration));
                f.MouthOffset = t.MouthOffset;
                f.FlameOutletLift = 0f;
                var mouth = mouths[entity];
                if (mouth.Length == 96)
                {
                    float frame = f.AnimationPhase * (f.Motion == 2 ? 31 : 32);
                    int from = (int)frame, to = f.Motion == 2 ? math.min(from + 1, 31) : (from + 1) % 32;
                    var a = mouth[f.Motion * 32 + from];
                    var b = mouth[f.Motion * 32 + to];
                    float blend = math.frac(frame);
                    f.MouthOffset = math.lerp(a.Position, b.Position, blend);
                    f.FlameOutletLift = math.lerp(a.FlameOutletLift, b.FlameOutletLift, blend);
                }
            }
        }

        public static void Advance(ref DragonFlameState f, in DragonTuning t, in EnemyLaunchState l, bool engaged, float dt)
        {
            if (l.Phase != EnemyLaunchPhase.Active)
            { f.WasInactive = 1; f.ObservedLaunchSequence = l.LaunchSequence; f.Phase = DragonFlamePhase.Cooldown; f.Remaining = t.CooldownDuration; return; }
            if (f.WasInactive != 0 || f.ObservedLaunchSequence != l.LaunchSequence)
            { f.WasInactive = 0; f.ObservedLaunchSequence = l.LaunchSequence; f.Phase = DragonFlamePhase.Cooldown; f.Remaining = t.CooldownDuration; return; }
            f.Remaining = math.max(0, f.Remaining - dt);
            if (f.Remaining > 0) return;
            if (f.Phase == DragonFlamePhase.Cooldown)
            { if (engaged) { f.Phase = DragonFlamePhase.Warning; f.Remaining = t.WarningDuration; } }
            else if (f.Phase == DragonFlamePhase.Warning) { f.Phase = DragonFlamePhase.Active; f.Remaining = t.ActiveDuration; }
            else { f.Phase = DragonFlamePhase.Cooldown; f.Remaining = t.CooldownDuration; }
        }
    }
}
