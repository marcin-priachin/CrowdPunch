using CrowdPunch.Components;
using CrowdPunch.Systems.Groups;
using CrowdPunch.Systems.Movement;
using Unity.Burst;
using Unity.Collections;
using Unity.Deformations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Rendering;
using Unity.Transforms;

namespace CrowdPunch.Systems.Presentation
{
    [BurstCompile, UpdateInGroup(typeof(GamePresentationGroup))]
    public partial struct EnemyAnimationSystem : ISystem
    {
#if UNITY_EDITOR
        // Per-world preview. The continuous cycle and the attack clock never step.
        public float PreviewJogWeight;

        public static float PreviewJogPhase(float phase, float weight)
        {
            const float posesPerStride = 10f;
            return math.lerp(phase, math.floor(phase * posesPerStride) / posesPerStride, weight);
        }
#endif
        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.Dependency = new EnemyPosePlaybackJob
            {
#if UNITY_EDITOR
                PreviewJogWeight = PreviewJogWeight,
#endif
                Dragons = SystemAPI.GetComponentLookup<DragonFlameState>(true),
                AlienSpikes = SystemAPI.GetComponentLookup<AlienSpikeVolley>(true),
                Wizards = SystemAPI.GetComponentLookup<WizardCastState>(true),
                WizardTuning = SystemAPI.GetComponentLookup<WizardSettings>(true),
                Armors = SystemAPI.GetComponentLookup<EnemyArmor>(true),
                Movement = SystemAPI.GetComponentLookup<DesiredMovement>(true),
                Settings = SystemAPI.GetComponentLookup<EnemyMovementSettings>(true),
                DefeatOffsets = SystemAPI.GetComponentLookup<EnemyDefeatFrameOffset>(true),
                Transforms = SystemAPI.GetComponentLookup<LocalTransform>(true),
                Launches = SystemAPI.GetComponentLookup<EnemyLaunchState>(true),
                Damage = SystemAPI.GetComponentLookup<EnemyDamageState>(true),
                Respawns = SystemAPI.GetComponentLookup<RespawnRequest>(true),
                Velocities = SystemAPI.GetComponentLookup<PhysicsVelocity>(true),
                Dashers = SystemAPI.GetComponentLookup<DasherState>(true),
                DasherTuning = SystemAPI.GetComponentLookup<DasherSettings>(true),
                Ninjas = SystemAPI.GetComponentLookup<NinjaState>(true),
                NinjaTuning = SystemAPI.GetComponentLookup<NinjaTuning>(true),
                RangedAttacks = SystemAPI.GetComponentLookup<RangedAttackState>(true),
                RangedTuning = SystemAPI.GetComponentLookup<RangedEnemySettings>(true),
                ElitePunches = SystemAPI.GetComponentLookup<ElitePunchState>(true),
                Health = SystemAPI.GetComponentLookup<Health>(true),
                Exploders = SystemAPI.GetComponentLookup<ExplosiveEnemyState>(true),
                Contacts = SystemAPI.GetComponentLookup<EnemyContactAttemptState>(true),
                SpawnAnimations = SystemAPI.GetComponentLookup<EnemySpawnAnimation>(true),
                SnakeSegments = SystemAPI.GetComponentLookup<SnakeSegment>(true),
                DeltaTime = SystemAPI.Time.DeltaTime
            }.ScheduleParallel(state.Dependency);
            state.Dependency = new WizardBoundsJob
            {
                Animations = SystemAPI.GetComponentLookup<EnemyAnimation>(true),
                Tuning = SystemAPI.GetComponentLookup<WizardSettings>(true)
            }.ScheduleParallel(state.Dependency);
        }

        [BurstCompile]
        private partial struct WizardBoundsJob : IJobEntity
        {
            [ReadOnly] public ComponentLookup<EnemyAnimation> Animations;
            [ReadOnly] public ComponentLookup<WizardSettings> Tuning;
            private void Execute(in EnemyAnimationBounds original, ref RenderBounds bounds)
            {
                if (!Animations.HasComponent(original.Animation)) return;
                var animation = Animations[original.Animation];
                float clearance = Tuning.HasComponent(animation.Owner)
                    ? math.max(0f, Tuning[animation.Owner].AnimationGroundClearance) * animation.WorldToAnimationHeight : 0f;
                bounds.Value = original.Original;
                // Cover both unshifted emergence and the configurable visual lift.
                bounds.Value.Center.y += clearance * .5f;
                bounds.Value.Extents.y += clearance * .5f;
            }
        }

        [BurstCompile]
        private partial struct EnemyPosePlaybackJob : IJobEntity
        {
#if UNITY_EDITOR
            public float PreviewJogWeight;
#endif
            [ReadOnly] public ComponentLookup<DragonFlameState> Dragons;
            [ReadOnly] public ComponentLookup<AlienSpikeVolley> AlienSpikes;
            [ReadOnly] public ComponentLookup<WizardCastState> Wizards;
            [ReadOnly] public ComponentLookup<WizardSettings> WizardTuning;
            [ReadOnly] public ComponentLookup<EnemyArmor> Armors;
            [ReadOnly] public ComponentLookup<DesiredMovement> Movement;
            [ReadOnly] public ComponentLookup<EnemyMovementSettings> Settings;
            [ReadOnly] public ComponentLookup<EnemyDefeatFrameOffset> DefeatOffsets;
            [ReadOnly] public ComponentLookup<LocalTransform> Transforms;
            [ReadOnly] public ComponentLookup<EnemyLaunchState> Launches;
            [ReadOnly] public ComponentLookup<EnemyDamageState> Damage;
            [ReadOnly] public ComponentLookup<RespawnRequest> Respawns;
            [ReadOnly] public ComponentLookup<PhysicsVelocity> Velocities;
            [ReadOnly] public ComponentLookup<DasherState> Dashers;
            [ReadOnly] public ComponentLookup<DasherSettings> DasherTuning;
            [ReadOnly] public ComponentLookup<NinjaState> Ninjas;
            [ReadOnly] public ComponentLookup<NinjaTuning> NinjaTuning;
            [ReadOnly] public ComponentLookup<RangedAttackState> RangedAttacks;
            [ReadOnly] public ComponentLookup<RangedEnemySettings> RangedTuning;
            [ReadOnly] public ComponentLookup<ElitePunchState> ElitePunches;
            [ReadOnly] public ComponentLookup<Health> Health;
            [ReadOnly] public ComponentLookup<ExplosiveEnemyState> Exploders;
            [ReadOnly] public ComponentLookup<EnemyContactAttemptState> Contacts;
            [ReadOnly] public ComponentLookup<EnemySpawnAnimation> SpawnAnimations;
            [ReadOnly] public ComponentLookup<SnakeSegment> SnakeSegments;
            public float DeltaTime;

            private void Execute(in EnemyAnimation animation, ref EnemyAnimationPlayback playback, ref DynamicBuffer<SkinMatrix> skin)
            {
                Entity owner = animation.Owner;
                if (!Movement.HasComponent(owner) || !Settings.HasComponent(owner) || !Transforms.HasComponent(owner)
                    || !Launches.HasComponent(owner) || !animation.Samples.IsCreated) return;
                ref var samples = ref animation.Samples.Value;
                if (skin.Length != samples.BoneCount) return;
                if (Respawns.HasComponent(owner) && Respawns.IsComponentEnabled(owner) && Respawns[owner].IsPooled != 0)
                {
                    playback = default;
                    return;
                }

                if (playback.Initialized == 0)
                {
                    playback.Phase = (math.hash(new uint2((uint)owner.Index, (uint)owner.Version)) & 65535) / 65536f;
                    playback.Initialized = 1;
                }
                EnemyLaunchState launch = Launches[owner];
                if (launch.Phase != EnemyLaunchPhase.Defeated)
                {
                    if (playback.Landing == RequestedDefeat) playback.Landing = 0;
                    playback.DefeatFinished = 0;
                }
                else if ((Respawns.HasComponent(owner) && Respawns.IsComponentEnabled(owner)
                        && Respawns[owner].WaitForDefeatAnimation != 0)
                    || (Damage.TryGetComponent(owner, out var defeat) && defeat.PlayDefeatAnimation != 0))
                {
                    AnimateRequestedDefeat(owner, animation, launch, ref playback, ref skin, ref samples);
                    return;
                }
                Entity spawnOwner = owner;
                if (animation.Profile == (byte)EnemyAnimationProfile.SlimeSegment && SnakeSegments.HasComponent(owner)
                    && SnakeSegments[owner].Detached == 0) spawnOwner = SnakeSegments[owner].Head;
                if (animation.SpawnMotion >= 0 && animation.SpawnMotion < EnemyAnimationSamples.MotionCount
                    && SpawnAnimations.HasComponent(spawnOwner) && SpawnAnimations.IsComponentEnabled(spawnOwner)
                    && Launches.HasComponent(spawnOwner) && Launches[spawnOwner].Phase == EnemyLaunchPhase.Recovering)
                {
                    float progress = math.saturate(1f - Launches[spawnOwner].RecoverySecondsRemaining
                        / math.max(.001f, SpawnAnimations[spawnOwner].Duration));
                    float spawnFrame = progress * (samples.FrameCount - 1);
                    int from = (int)spawnFrame;
                    if (animation.Profile == (byte)EnemyAnimationProfile.Dasher
                        || animation.Profile == (byte)EnemyAnimationProfile.Dragon
                        || animation.Profile == (byte)EnemyAnimationProfile.AlienSpike
                        || animation.Profile == (byte)EnemyAnimationProfile.Trail
                        || animation.Profile == (byte)EnemyAnimationProfile.Slime
                        || animation.Profile == (byte)EnemyAnimationProfile.SlimeSegment
                        || animation.Profile == (byte)EnemyAnimationProfile.GoblinArmored || ElitePunches.HasComponent(owner))
                        ApplyDasherFrame(ref skin, ref samples, animation.SpawnMotion, from,
                            math.min(from + 1, samples.FrameCount - 1), math.frac(spawnFrame));
                    else
                        ApplyFrame(ref skin, ref samples, animation.SpawnMotion, from,
                            math.min(from + 1, samples.FrameCount - 1), math.frac(spawnFrame));
                    if (animation.Profile == (byte)EnemyAnimationProfile.Wizard)
                    {
                        float lift = WizardTuning.HasComponent(owner) ? math.max(0f, WizardTuning[owner].AnimationGroundClearance)
                            * animation.WorldToAnimationHeight * math.smoothstep(0f, 1f, progress) : 0f;
                        for (int bone = 0; bone < skin.Length; bone++)
                        {
                            var pose = skin[bone].Value;
                            pose.c3.y += lift;
                            skin[bone] = new SkinMatrix { Value = pose };
                        }
                        playback.Phase = 0f;
                    }
                    playback.WasRecovering = (byte)(animation.Profile == (byte)EnemyAnimationProfile.Wizard ? 2 : 0);
                    playback.RecoveryAge = 0;
                    playback.WasAttacking = 0;
                    playback.WasLaunched = 0;
                    playback.Landing = 0;
                    playback.HitActive = 0;
                    playback.Movement = 0;
                    playback.JogPhase = 0;
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Goblin
                    || animation.Profile == (byte)EnemyAnimationProfile.GoblinArmored)
                {
                    AnimateGoblin(owner, ref playback, ref skin, ref samples, launch, animation.LaunchPivot);
                    bool armored = animation.Profile == (byte)EnemyAnimationProfile.GoblinArmored;
                    bool charging = !armored && !ElitePunches.HasComponent(owner)
                        && Contacts.HasComponent(owner) && Contacts[owner].IsAttempting != 0;
                    if (launch.Phase == EnemyLaunchPhase.Active && !charging && animation.JogSamples.IsCreated)
                        AnimateJogLegs(owner, animation.BlendResponse, ref playback, ref skin, ref animation.JogSamples.Value,
                            armored || ElitePunches.HasComponent(owner), animation.MaxLegAnimationSpeed);
                    else
                    {
                        playback.Movement = 0;
                        playback.JogPhase = 0;
                    }
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Slime
                    || animation.Profile == (byte)EnemyAnimationProfile.SlimeSegment)
                {
                    AnimateSlime(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Trail)
                {
                    AnimateTrail(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Explosive)
                {
                    AnimateExplosive(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Dasher)
                {
                    AnimateGoblinDasher(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Wizard)
                {
                    AnimateWizard(owner, ref playback, ref skin, ref samples, launch,
                        WizardTuning.HasComponent(owner) ? math.max(0f, WizardTuning[owner].AnimationGroundClearance)
                            * animation.WorldToAnimationHeight : 0f);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.AlienSpike)
                {
                    AnimateAlienSpike(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Dragon)
                {
                    AnimateDragon(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Ninja)
                {
                    AnimateNinja(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile != (byte)EnemyAnimationProfile.Standard
                    && animation.Profile != (byte)EnemyAnimationProfile.Elite
                    && launch.Phase == EnemyLaunchPhase.Recovering)
                {
                    AnimateCreatureRecovery(ref playback, ref skin, ref samples, launch,
                        animation.Profile != (byte)EnemyAnimationProfile.Dasher
                        && animation.Profile != (byte)EnemyAnimationProfile.Explosive, animation.LaunchPivot);
                    return;
                }
                playback.WasRecovering = 0;
                bool burstShooter = animation.Profile is (byte)EnemyAnimationProfile.MushroomShooter or (byte)EnemyAnimationProfile.Sporella;
                if (animation.Profile == (byte)EnemyAnimationProfile.Ranged || burstShooter)
                {
                    AnimateRanged(owner, ref playback, ref skin, ref samples, launch, burstShooter);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Armored)
                {
                    if (launch.Phase == EnemyLaunchPhase.Launched)
                    {
                        playback.HitActive = 0;
                        AnimateBaseline(owner, ref playback, ref skin, ref samples, launch, animation.LaunchPivot);
                    }
                    else
                    {
                        if (Armors.HasComponent(owner) && playback.ArmorHitSequence != Armors[owner].HitSequence)
                        {
                            playback.ArmorHitSequence = Armors[owner].HitSequence;
                            playback.HitActive = 1;
                            playback.HitPhase = 0;
                        }
                        AnimateElite(owner, ref playback, ref skin, ref samples, launch);
                    }
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Elite)
                {
                    AnimateElite(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                if (animation.Profile == (byte)EnemyAnimationProfile.Baseline)
                {
                    AnimateBaseline(owner, ref playback, ref skin, ref samples, launch, animation.LaunchPivot);
                    return;
                }
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    playback.Landing = 0;
                    bool newLaunch = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                    playback.FlightPhase = newLaunch ? 0f : math.saturate(playback.FlightPhase
                        + DeltaTime / math.max(0.01f, samples.Durations[EnemyAnimationSamples.FlyingMotion]));
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    if (Velocities.HasComponent(owner))
                    {
                        float3 velocity = Velocities[owner].Linear;
                        if (math.lengthsq(velocity) > 0.0001f)
                            playback.FlightPitch = -math.atan2(velocity.y, math.length(velocity.xz));
                    }
                    float flyingFrame = playback.FlightPhase * (samples.FrameCount - 1);
                    int from = (int)flyingFrame;
                    int to = math.min(from + 1, samples.FrameCount - 1);
                    var pitch = new float3x3(quaternion.RotateX(playback.FlightPitch));
                    for (int bone = 0; bone < skin.Length; bone++)
                    {
                        float3x4 pose = Sample(ref samples, EnemyAnimationSamples.FlyingMotion,
                            from, to, bone, math.frac(flyingFrame));
                        skin[bone] = new SkinMatrix { Value = new float3x4(math.mul(pitch, pose.c0),
                            math.mul(pitch, pose.c1), math.mul(pitch, pose.c2), math.mul(pitch, pose.c3)) };
                    }
                    return;
                }
                bool endingLaunch = playback.WasLaunched != 0
                    || (launch.LaunchSequence != 0 && playback.LaunchSequence != launch.LaunchSequence);
                if (launch.Phase == EnemyLaunchPhase.Recovering || launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    if (endingLaunch || (launch.Phase == EnemyLaunchPhase.Defeated && playback.Landing == 0
                        && DefeatOffsets.HasComponent(owner) && DefeatOffsets[owner].Frames > 0))
                    {
                        playback.Landing = 1;
                        playback.ImpactPhase = 0f;
                        float impactDuration = samples.Durations[EnemyAnimationSamples.ImpactMotion];
                        playback.ImpactDuration = launch.Phase == EnemyLaunchPhase.Recovering
                            ? math.min(impactDuration, math.max(0.01f, launch.RecoverySecondsRemaining)) : impactDuration;
                        playback.LaunchSequence = launch.LaunchSequence;
                    }
                    else if (playback.Landing != 0)
                        playback.ImpactPhase = math.saturate(playback.ImpactPhase + DeltaTime / math.max(0.01f, playback.ImpactDuration));
                    if (playback.Landing != 0)
                    {
                        float impactPhase = launch.Phase == EnemyLaunchPhase.Defeated
                            ? DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount) : playback.ImpactPhase;
                        float impactFrame = impactPhase * (samples.FrameCount - 1);
                        int from = (int)impactFrame;
                        int to = math.min(from + 1, samples.FrameCount - 1);
                        for (int bone = 0; bone < skin.Length; bone++)
                            skin[bone] = new SkinMatrix { Value = Sample(ref samples, EnemyAnimationSamples.ImpactMotion,
                                from, to, bone, math.frac(impactFrame)) };
                    }
                }
                else playback.Landing = 0;
                playback.WasLaunched = 0;
                if (launch.Phase != EnemyLaunchPhase.Active) return;

                DesiredMovement intent = Movement[owner];
                float3 local = math.rotate(math.inverse(Transforms[owner].Rotation),
                    math.normalizesafe(intent.Direction) * math.max(0f, intent.Speed));
                float2 target = local.xz / math.max(0.01f, Settings[owner].MoveSpeed);
                target /= math.max(1f, math.length(target));
                float blend = animation.BlendResponse <= 0f ? 1f : 1f - math.exp(-animation.BlendResponse * DeltaTime);
                playback.Movement = math.lerp(playback.Movement, target, blend);
                float amount = math.saturate(math.length(playback.Movement));
                float sector = math.frac(math.atan2(playback.Movement.x, playback.Movement.y) / (2f * math.PI)) * 8f;
                // Float rounding can produce exactly 8 just left of forward.
                int first = (int)math.floor(sector) % 8;
                int second = (first + 1) % 8;
                float turn = math.frac(sector);
                float duration = math.lerp(samples.Durations[0],
                    math.lerp(samples.Durations[first + 1], samples.Durations[second + 1], turn), amount);
                playback.Phase = math.frac(playback.Phase + DeltaTime / math.max(0.01f, duration));
                float frame = playback.Phase * samples.FrameCount;
                int a = (int)frame;
                int b = (a + 1) % samples.FrameCount;
                float between = math.frac(frame);
                for (int bone = 0; bone < skin.Length; bone++)
                {
                    float3x4 idle = Sample(ref samples, 0, a, b, bone, between);
                    float3x4 left = Sample(ref samples, first + 1, a, b, bone, between);
                    float3x4 right = Sample(ref samples, second + 1, a, b, bone, between);
                    skin[bone] = new SkinMatrix { Value = idle * (1f - amount) + (left * (1f - turn) + right * turn) * amount };
                }
            }

            private const byte RequestedDefeat = 2;

            private void AnimateRequestedDefeat(Entity owner, in EnemyAnimation animation, EnemyLaunchState launch,
                ref EnemyAnimationPlayback playback, ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples)
            {
                var profile = (EnemyAnimationProfile)animation.Profile;
                bool starting = playback.Landing != RequestedDefeat;
                if (starting) playback.Landing = 0;
                if (profile == EnemyAnimationProfile.Wizard)
                {
                    float clearance = WizardTuning.TryGetComponent(owner, out var wizard)
                        ? math.max(0f, wizard.AnimationGroundClearance) * animation.WorldToAnimationHeight : 0f;
                    AnimateWizard(owner, ref playback, ref skin, ref samples, launch, clearance);
                }
                else if (profile is EnemyAnimationProfile.MushroomShooter or EnemyAnimationProfile.Sporella)
                    AnimateRanged(owner, ref playback, ref skin, ref samples, launch, true);
                else
                    SampleDefeatClip(owner, profile, starting, ref playback, ref skin, ref samples);

                playback.Landing = RequestedDefeat;
                playback.DefeatFinished = (byte)(playback.ImpactPhase >= 1f ? 1 : 0);
            }

            private void SampleDefeatClip(Entity owner, EnemyAnimationProfile profile, bool starting,
                ref EnemyAnimationPlayback playback, ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples)
            {
                int motion = profile == EnemyAnimationProfile.Explosive
                    && (!Exploders.TryGetComponent(owner, out var exploder) || exploder.HasExploded == 0)
                    ? 8 : EnemyAnimationSamples.ImpactMotion;
                playback.WasLaunched = playback.WasAttacking = playback.HitActive = 0;
                playback.GoblinMotion = (byte)motion;
                playback.ImpactPhase = starting ? 0f : math.saturate(playback.ImpactPhase
                    + DeltaTime / math.max(.01f, samples.Durations[motion]));
                float frame = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount) * (samples.FrameCount - 1);
                int from = (int)frame;
                int to = math.min(from + 1, samples.FrameCount - 1);
                if (profile is EnemyAnimationProfile.Dasher or EnemyAnimationProfile.Dragon or EnemyAnimationProfile.Ninja
                    or EnemyAnimationProfile.Trail or EnemyAnimationProfile.Slime or EnemyAnimationProfile.SlimeSegment
                    or EnemyAnimationProfile.AlienSpike or EnemyAnimationProfile.GoblinArmored || ElitePunches.HasComponent(owner))
                    ApplyDasherFrame(ref skin, ref samples, motion, from, to, math.frac(frame));
                else
                    ApplyFrame(ref skin, ref samples, motion, from, to, math.frac(frame));
            }

            // ENEMY-005..008 / INFO-004: animation follows gameplay clocks and never writes
            // owner transforms, scale, material colour or physics. Roll Forward In Place accelerates
            // through preparation and retains its phase and full speed throughout the dash.
            private void AnimateGoblinDasher(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                const int prepareMotion = 3, dashMotion = 4, riseMotion = 6, dashRecoveryMotion = 8;
                var dash = Dashers.HasComponent(owner) ? Dashers[owner] : default;
                var tuning = DasherTuning.HasComponent(owner) ? DasherTuning[owner] : default;
                int motion;
                float progress = -1f;
                float rollSpeed = 1f;
                bool restart = false;
                bool hit = false;
                bool playerDash = DasherMovementSystem.IsPlayerDash(dash, launch);
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    hit = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.HealthInitialized = 1;
                    playback.PreviousHealth = health;
                }
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    motion = playerDash ? dashMotion : EnemyAnimationSamples.FlyingMotion;
                    if (playerDash) rollSpeed = 3f;
                    restart = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    playback.HitActive = 0;
                }
                else if (launch.Phase == EnemyLaunchPhase.Defeated) motion = EnemyAnimationSamples.ImpactMotion;
                else if (launch.Phase == EnemyLaunchPhase.Recovering && launch.Owner == EnemyLaunchOwner.Player
                    && dash.Phase == DasherPhase.Recovering)
                {
                    motion = dashRecoveryMotion;
                    progress = math.saturate(1 - launch.RecoverySecondsRemaining / math.max(.001f, tuning.RecoveryDuration));
                }
                else if (launch.Phase == EnemyLaunchPhase.Recovering)
                {
                    if (playback.WasRecovering == 0)
                        playback.ImpactDuration = math.max(.001f, launch.RecoverySecondsRemaining);
                    float recovery = math.saturate(1 - launch.RecoverySecondsRemaining / playback.ImpactDuration);
                    motion = recovery < .45f ? EnemyAnimationSamples.ImpactMotion : riseMotion;
                    progress = recovery < .45f ? recovery / .45f : (recovery - .45f) / .55f;
                }
                else if (dash.Phase == DasherPhase.Preparing)
                {
                    motion = prepareMotion;
                    float charge = math.saturate(1 - dash.SecondsRemaining / math.max(.001f, tuning.TelegraphDuration));
                    rollSpeed = math.lerp(1f, 3f, charge);
                }
                else if (dash.Phase == DasherPhase.Dashing)
                {
                    motion = dashMotion;
                    rollSpeed = 3f;
                }
                else if (dash.Phase == DasherPhase.Recovering)
                {
                    motion = dashRecoveryMotion;
                    progress = math.saturate(1 - dash.SecondsRemaining / math.max(.001f, tuning.RecoveryDuration));
                }
                else
                {
                    if (hit) { playback.HitActive = 1; playback.HitPhase = 0; }
                    else if (playback.HitActive != 0)
                    {
                        playback.HitPhase += DeltaTime / math.max(.001f, samples.Durations[5]);
                        if (playback.HitPhase >= 1) playback.HitActive = 0;
                    }
                    motion = playback.HitActive != 0 ? 5 : Movement[owner].Speed <= .01f ? 0
                        : Movement[owner].Speed > Settings[owner].MoveSpeed * .65f ? 2 : 1;
                    if (motion == 5) progress = playback.HitPhase;
                }
                playback.WasRecovering = (byte)(launch.Phase == EnemyLaunchPhase.Recovering ? 1 : 0);
                if (launch.Phase != EnemyLaunchPhase.Launched) playback.WasLaunched = 0;
                bool loop = motion == 0 || motion == 1 || motion == 2 || motion == prepareMotion
                    || motion == dashMotion || motion == EnemyAnimationSamples.FlyingMotion;
                bool continuingRoll = motion == dashMotion && playback.GoblinMotion == prepareMotion;
                if (restart || motion != playback.GoblinMotion && !continuingRoll) playback.Phase = 0;
                else playback.Phase += DeltaTime * rollSpeed / math.max(.001f, samples.Durations[motion]);
                playback.Phase = loop ? math.frac(playback.Phase) : math.saturate(playback.Phase);
                playback.GoblinMotion = (byte)motion;
                if (progress < 0) progress = playback.Phase;
                if (launch.Phase == EnemyLaunchPhase.Defeated)
                    progress = DefeatPhase(owner, progress, samples.FrameCount);
                float frame = progress * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = math.min((int)frame, samples.FrameCount - 1);
                ApplyDasherFrame(ref skin, ref samples, motion, from,
                    loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1), math.frac(frame));
            }

            private void AnimateDasher(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                bool dashing = launch.Phase == EnemyLaunchPhase.Active
                    && Dashers.HasComponent(owner) && Dashers[owner].Phase == DasherPhase.Dashing;
                if (launch.Phase == EnemyLaunchPhase.Launched || dashing)
                {
                    if (dashing)
                    {
                        playback.Landing = 0;
                        playback.WasLaunched = 0;
                        playback.Phase = math.frac(playback.Phase + DeltaTime * 2f / math.max(.01f, samples.Durations[1]));
                        float wingFrame = playback.Phase * samples.FrameCount;
                        int wing = (int)wingFrame;
                        ApplyFrame(ref skin, ref samples, 1, wing, (wing + 1) % samples.FrameCount, math.frac(wingFrame));
                    }
                    else AnimateCreatureFlight(owner, ref playback, ref skin, ref samples, launch, 1, false);
                    return;
                }

                playback.WasLaunched = 0;
                if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    if (playback.Landing == 0)
                    {
                        playback.Landing = 1;
                        playback.ImpactPhase = 0f;
                    }
                    else
                    {
                        playback.ImpactPhase = math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(0.01f, samples.Durations[EnemyAnimationSamples.ImpactMotion]));
                    }
                    float deathFrame = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount) * (samples.FrameCount - 1);
                    int from = (int)deathFrame;
                    ApplyFrame(ref skin, ref samples, EnemyAnimationSamples.ImpactMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(deathFrame));
                    return;
                }

                playback.Landing = 0;
                if (launch.Phase != EnemyLaunchPhase.Active && launch.Phase != EnemyLaunchPhase.Recovering)
                    return;
                int motion = Movement[owner].Speed > 0.01f ? 1 : 0;
                playback.Phase = math.frac(playback.Phase
                    + DeltaTime / math.max(0.01f, samples.Durations[motion]));
                float frame = playback.Phase * samples.FrameCount;
                int a = (int)frame;
                ApplyFrame(ref skin, ref samples, motion, a, (a + 1) % samples.FrameCount, math.frac(frame));
            }

            // NINJA-001/005: authored humanoid poses own body feedback, preserving scale.
            private void AnimateNinja(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                bool damaged = false;
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    damaged = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.PreviousHealth = health;
                    playback.HealthInitialized = 1;
                }
                int motion;
                float phase;
                bool loop = false;
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    bool entering = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                    playback.FlightPhase = entering ? 0 : math.saturate(playback.FlightPhase
                        + DeltaTime / math.max(.01f, samples.Durations[EnemyAnimationSamples.FlyingMotion]));
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    playback.WasRecovering = playback.Landing = playback.HitActive = 0;
                    motion = EnemyAnimationSamples.FlyingMotion;
                    phase = playback.FlightPhase;
                }
                else
                {
                    playback.WasLaunched = 0;
                    if (launch.Phase == EnemyLaunchPhase.Defeated)
                    {
                        motion = EnemyAnimationSamples.ImpactMotion;
                        playback.ImpactPhase = playback.Landing == 0 ? 0 : math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(.01f, samples.Durations[motion]));
                        playback.Landing = 1;
                        playback.HitActive = 0;
                        phase = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount);
                    }
                    else if (launch.Phase == EnemyLaunchPhase.Recovering)
                    {
                        if (playback.WasRecovering == 0)
                            playback.ImpactDuration = math.max(.01f, launch.RecoverySecondsRemaining);
                        playback.WasRecovering = 1;
                        playback.HitActive = 0;
                        motion = 6;
                        phase = math.saturate(1 - launch.RecoverySecondsRemaining / playback.ImpactDuration);
                    }
                    else
                    {
                        playback.WasRecovering = playback.Landing = 0;
                        if (launch.Phase != EnemyLaunchPhase.Active) return;
                        var ninja = Ninjas.HasComponent(owner) ? Ninjas[owner] : default;
                        var tuning = NinjaTuning.HasComponent(owner) ? NinjaTuning[owner] : default;
                        motion = 0;
                        phase = 0;
                        bool committed = ninja.Phase != NinjaPhase.Positioning;
                        if (committed)
                        {
                            playback.HitActive = 0;
                            if (ninja.Phase == NinjaPhase.Preparing || ninja.Phase == NinjaPhase.TeleportPending)
                            {
                                motion = 3;
                                phase = ninja.Phase == NinjaPhase.TeleportPending ? 1 : math.saturate(1
                                    - ninja.SecondsRemaining / math.max(.001f, tuning.PreparationDuration));
                            }
                            else if (ninja.Phase == NinjaPhase.ArrivalWarning) motion = 4;
                            else if (ninja.Phase == NinjaPhase.Dashing)
                            {
                                motion = 4;
                                phase = math.saturate(ninja.DistanceTravelled / math.max(.001f, tuning.MaximumDashDistance));
                            }
                            else if (ninja.Phase == NinjaPhase.Recovering)
                            {
                                motion = 8;
                                phase = math.saturate(1 - ninja.SecondsRemaining / math.max(.001f, tuning.RecoveryDuration));
                            }
                        }
                        else
                        {
                            if (damaged) { playback.HitActive = 1; playback.HitPhase = 0; }
                            if (playback.HitActive != 0)
                            {
                                motion = 5;
                                phase = playback.HitPhase;
                                playback.HitPhase = math.saturate(playback.HitPhase
                                    + DeltaTime / math.max(.01f, samples.Durations[motion]));
                                if (playback.HitPhase >= 1) playback.HitActive = 0;
                            }
                            else
                            {
                                float speed = Velocities.HasComponent(owner) ? math.length(Velocities[owner].Linear.xz)
                                    : Movement[owner].Speed;
                                motion = speed <= .03f ? 0 : speed > Settings[owner].MoveSpeed * .75f ? 2 : 1;
                                if (playback.GoblinMotion != motion) playback.Phase = 0;
                                playback.GoblinMotion = (byte)motion;
                                playback.Phase = math.frac(playback.Phase
                                    + DeltaTime / math.max(.01f, samples.Durations[motion]));
                                phase = playback.Phase;
                                loop = true;
                            }
                        }
                    }
                }
                float frame = phase * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = (int)frame;
                ApplyDasherFrame(ref skin, ref samples, motion, from,
                    loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1), math.frac(frame));
            }

            // TRAIL-001/006: the supplied poses provide feedback without tint, shake,
            // pitch, recovery flips or scale writes. Physics and trail emission keep their clocks.
            private void AnimateTrail(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                bool damaged = false;
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    damaged = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.PreviousHealth = health;
                    playback.HealthInitialized = 1;
                }
                int motion;
                float phase;
                bool loop = false;
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    bool newLaunch = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                    playback.FlightPhase = newLaunch ? 0 : math.saturate(playback.FlightPhase
                        + DeltaTime / math.max(.01f, samples.Durations[EnemyAnimationSamples.FlyingMotion]));
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    playback.WasRecovering = 0;
                    playback.Landing = 0;
                    playback.HitActive = 0;
                    motion = EnemyAnimationSamples.FlyingMotion;
                    phase = playback.FlightPhase;
                }
                else
                {
                    playback.WasLaunched = 0;
                    if (launch.Phase == EnemyLaunchPhase.Defeated)
                    {
                        motion = EnemyAnimationSamples.ImpactMotion;
                        playback.ImpactPhase = playback.Landing == 0 ? 0 : math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(.01f, samples.Durations[motion]));
                        playback.Landing = 1;
                        playback.HitActive = 0;
                        phase = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount);
                    }
                    else if (launch.Phase == EnemyLaunchPhase.Recovering)
                    {
                        if (playback.WasRecovering == 0)
                            playback.ImpactDuration = math.max(.01f, launch.RecoverySecondsRemaining);
                        playback.WasRecovering = 1;
                        playback.HitActive = 0;
                        motion = 6;
                        phase = math.saturate(1 - launch.RecoverySecondsRemaining / playback.ImpactDuration);
                    }
                    else
                    {
                        playback.WasRecovering = 0;
                        playback.Landing = 0;
                        if (launch.Phase != EnemyLaunchPhase.Active) return;
                        if (damaged) { playback.HitActive = 1; playback.HitPhase = 0; }
                        if (playback.HitActive != 0)
                        {
                            motion = 5;
                            phase = playback.HitPhase;
                            playback.HitPhase = math.saturate(playback.HitPhase
                                + DeltaTime / math.max(.01f, samples.Durations[motion]));
                            if (playback.HitPhase >= 1) playback.HitActive = 0;
                        }
                        else
                        {
                            float speed = Movement[owner].Speed;
                            motion = speed <= .01f ? 0 : speed > Settings[owner].MoveSpeed * .75f ? 2 : 1;
                            if (playback.GoblinMotion != motion) playback.Phase = 0;
                            playback.GoblinMotion = (byte)motion;
                            playback.Phase = math.frac(playback.Phase
                                + DeltaTime / math.max(.01f, samples.Durations[motion]));
                            phase = playback.Phase;
                            loop = true;
                        }
                    }
                }
                float frame = phase * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = (int)frame;
                ApplyDasherFrame(ref skin, ref samples, motion, from,
                    loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1), math.frac(frame));
            }

            // SNAKE-001/004/006: the supplied poses provide feedback without tint, shake,
            // pitch, recovery flips or scale writes. Physics and combat keep their clocks.
            private void AnimateSlime(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                bool damaged = false;
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    damaged = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.PreviousHealth = health;
                    playback.HealthInitialized = 1;
                }
                int motion;
                float phase;
                bool loop = false;
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    bool newLaunch = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                    playback.FlightPhase = newLaunch ? 0 : math.frac(playback.FlightPhase
                        + DeltaTime / math.max(.01f, samples.Durations[EnemyAnimationSamples.FlyingMotion]));
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    playback.WasRecovering = 0;
                    playback.Landing = 0;
                    playback.HitActive = 0;
                    motion = EnemyAnimationSamples.FlyingMotion;
                    phase = playback.FlightPhase;
                    loop = true;
                }
                else
                {
                    playback.WasLaunched = 0;
                    if (launch.Phase == EnemyLaunchPhase.Defeated)
                    {
                        motion = EnemyAnimationSamples.ImpactMotion;
                        playback.ImpactPhase = playback.Landing == 0 ? 0 : math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(.01f, samples.Durations[motion]));
                        playback.Landing = 1;
                        playback.HitActive = 0;
                        phase = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount);
                    }
                    else if (launch.Phase == EnemyLaunchPhase.Recovering)
                    {
                        if (playback.WasRecovering == 0)
                            playback.ImpactDuration = math.max(.01f, launch.RecoverySecondsRemaining);
                        playback.WasRecovering = 1;
                        playback.HitActive = 0;
                        motion = 6;
                        phase = math.saturate(1 - launch.RecoverySecondsRemaining / playback.ImpactDuration);
                    }
                    else
                    {
                        playback.WasRecovering = 0;
                        playback.Landing = 0;
                        if (launch.Phase != EnemyLaunchPhase.Active) return;
                        if (damaged) { playback.HitActive = 1; playback.HitPhase = 0; }
                        if (playback.HitActive != 0)
                        {
                            motion = 5;
                            phase = playback.HitPhase;
                            playback.HitPhase = math.saturate(playback.HitPhase
                                + DeltaTime / math.max(.01f, samples.Durations[motion]));
                            if (playback.HitPhase >= 1) playback.HitActive = 0;
                        }
                        else
                        {
                            float speed = Movement[owner].Speed;
                            motion = speed <= .01f ? 0 : 1;
                            if (playback.GoblinMotion != motion) playback.Phase = 0;
                            playback.GoblinMotion = (byte)motion;
                            playback.Phase = math.frac(playback.Phase
                                + DeltaTime / math.max(.01f, samples.Durations[motion]));
                            phase = playback.Phase;
                            loop = true;
                        }
                    }
                }
                float frame = phase * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = (int)frame;
                ApplyDasherFrame(ref skin, ref samples, motion, from,
                    loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1), math.frac(frame));
            }

            private void AnimateExplosive(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                bool damaged = false;
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    damaged = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.PreviousHealth = health;
                    playback.HealthInitialized = 1;
                }
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    playback.HitActive = 0;
                    playback.WasAttacking = 0;
                    playback.WasRecovering = 0;
                    playback.Landing = 0;
                    bool newLaunch = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                    playback.FlightPhase = newLaunch ? 0 : math.saturate(playback.FlightPhase
                        + DeltaTime / math.max(.01f, samples.Durations[EnemyAnimationSamples.FlyingMotion]));
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    float flightFrame = playback.FlightPhase * (samples.FrameCount - 1);
                    int from = (int)flightFrame;
                    ApplyFrame(ref skin, ref samples, EnemyAnimationSamples.FlyingMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(flightFrame));
                    return;
                }

                playback.WasLaunched = 0;
                if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    // ENEMY-013: the gameplay blast has already resolved. Only play its visual here.
                    int deathMotion = Exploders.HasComponent(owner) && Exploders[owner].HasExploded != 0
                        ? EnemyAnimationSamples.ImpactMotion : 8;
                    playback.HitActive = 0;
                    playback.WasAttacking = 0;
                    if (playback.Landing == 0)
                    {
                        playback.Landing = 1;
                        playback.ImpactPhase = 0f;
                    }
                    else
                    {
                        playback.ImpactPhase = math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(0.01f, samples.Durations[deathMotion]));
                    }
                    float deathFrame = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount) * (samples.FrameCount - 1);
                    int from = (int)deathFrame;
                    ApplyFrame(ref skin, ref samples, deathMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(deathFrame));
                    return;
                }

                playback.Landing = 0;
                if (launch.Phase == EnemyLaunchPhase.Recovering)
                {
                    if (playback.WasRecovering == 0)
                        playback.ImpactDuration = math.max(.01f, launch.RecoverySecondsRemaining);
                    playback.WasRecovering = 1;
                    playback.HitActive = 0;
                    playback.WasAttacking = 0;
                    float recoveryFrame = math.saturate(1 - launch.RecoverySecondsRemaining / playback.ImpactDuration)
                        * (samples.FrameCount - 1);
                    int from = (int)recoveryFrame;
                    ApplyFrame(ref skin, ref samples, 6, from, math.min(from + 1, samples.FrameCount - 1), math.frac(recoveryFrame));
                    return;
                }
                playback.WasRecovering = 0;
                if (launch.Phase != EnemyLaunchPhase.Active) return;
                if (damaged) { playback.HitActive = 1; playback.HitPhase = 0; }
                if (playback.HitActive != 0)
                {
                    float hitFrame = playback.HitPhase * (samples.FrameCount - 1);
                    int from = (int)hitFrame;
                    ApplyFrame(ref skin, ref samples, 5, from, math.min(from + 1, samples.FrameCount - 1), math.frac(hitFrame));
                    playback.HitPhase = math.saturate(playback.HitPhase + DeltaTime / math.max(.01f, samples.Durations[5]));
                    if (playback.HitPhase >= 1) playback.HitActive = 0;
                    return;
                }
                bool pursuing = Contacts.HasComponent(owner)
                    && (Contacts[owner].IsAttempting != 0 || Contacts[owner].IsWindingUp != 0);
                int motion = pursuing ? 2 : Movement[owner].Speed > .01f ? 1 : 0;
                if (pursuing != (playback.WasAttacking != 0)) playback.Phase = 0;
                playback.WasAttacking = (byte)(pursuing ? 1 : 0);
                playback.Phase = math.frac(playback.Phase
                    + DeltaTime / math.max(0.01f, samples.Durations[motion]));
                float frame = playback.Phase * samples.FrameCount;
                int a = (int)frame;
                ApplyFrame(ref skin, ref samples, motion, a, (a + 1) % samples.FrameCount, math.frac(frame));
            }

            private void AnimateRanged(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch, bool mushroom)
            {
                const int attackMotion = 2;
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    playback.WasAttacking = 0;
                    AnimateCreatureFlight(owner, ref playback, ref skin, ref samples, launch, EnemyAnimationSamples.FlyingMotion, true);
                    return;
                }

                if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    playback.WasAttacking = 0;
                    if (playback.Landing == 0)
                    {
                        playback.Landing = 1;
                        playback.ImpactPhase = 0f;
                    }
                    else
                    {
                        playback.ImpactPhase = math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(0.01f, samples.Durations[EnemyAnimationSamples.ImpactMotion]));
                    }
                    float deathFrame = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount) * (samples.FrameCount - 1);
                    int from = (int)deathFrame;
                    float deathSeconds = playback.ImpactPhase * samples.Durations[EnemyAnimationSamples.ImpactMotion];
                    playback.DefeatFlightWeight = mushroom && playback.WasLaunched != 0
                        ? 1f - math.smoothstep(0f, .22f, deathSeconds) : 0f;
                    if (playback.DefeatFlightWeight > 0f)
                        BlendFlightIntoDefeat(ref skin, ref samples, playback, deathFrame);
                    else
                    {
                        playback.WasLaunched = 0;
                        ApplyFrame(ref skin, ref samples, EnemyAnimationSamples.ImpactMotion, from,
                            math.min(from + 1, samples.FrameCount - 1), math.frac(deathFrame));
                    }
                    return;
                }

                playback.WasLaunched = 0;
                playback.DefeatFlightWeight = 0f;
                playback.Landing = 0;
                if (launch.Phase != EnemyLaunchPhase.Active && launch.Phase != EnemyLaunchPhase.Recovering)
                    return;
                if (mushroom)
                {
                    AnimateBurstShooter(owner, ref playback, ref skin, ref samples, launch);
                    return;
                }
                bool attacking = RangedAttacks.HasComponent(owner)
                    && RangedAttacks[owner].Phase == RangedAttackPhase.WindUp;
                if (attacking)
                {
                    if (playback.WasAttacking == 0) playback.AttackPhase = 0f;
                    else playback.AttackPhase = math.saturate(playback.AttackPhase
                        + DeltaTime / math.max(0.01f, samples.Durations[attackMotion]));
                    playback.WasAttacking = 1;
                    float attackFrame = playback.AttackPhase * (samples.FrameCount - 1);
                    int from = (int)attackFrame;
                    ApplyFrame(ref skin, ref samples, attackMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(attackFrame));
                    return;
                }

                playback.WasAttacking = 0;
                int motion = Movement[owner].Speed > 0.01f ? 1 : 0;
                playback.Phase = math.frac(playback.Phase
                    + DeltaTime / math.max(0.01f, samples.Durations[motion]));
                float frame = playback.Phase * samples.FrameCount;
                int a = (int)frame;
                ApplyFrame(ref skin, ref samples, motion, a, (a + 1) % samples.FrameCount, math.frac(frame));
            }

            private static void BlendFlightIntoDefeat(ref DynamicBuffer<SkinMatrix> skin,
                ref EnemyAnimationSamples samples, in EnemyAnimationPlayback playback, float deathFrame)
            {
                float flightFrame = playback.FlightPhase * samples.FrameCount;
                int flightFrom = (int)flightFrame;
                int flightTo = (flightFrom + 1) % samples.FrameCount;
                int deathFrom = (int)deathFrame;
                int deathTo = math.min(deathFrom + 1, samples.FrameCount - 1);
                var rotation = new float3x3(quaternion.RotateX(playback.FlightPitch));
                for (int bone = 0; bone < skin.Length; bone++)
                {
                    var flight = Sample(ref samples, EnemyAnimationSamples.FlyingMotion,
                        flightFrom, flightTo, bone, math.frac(flightFrame));
                    flight = RotatePose(flight, rotation, float3.zero);
                    var death = Sample(ref samples, EnemyAnimationSamples.ImpactMotion,
                        deathFrom, deathTo, bone, math.frac(deathFrame));
                    skin[bone] = new SkinMatrix { Value = playback.DefeatFlightWeight >= 1f
                        ? flight : BlendPose(flight, death, 1f - playback.DefeatFlightWeight, true) };
                }
            }

            private void AnimateBurstShooter(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                var attack = RangedAttacks[owner];
                var tuning = RangedTuning[owner];
                bool released = attack.ProjectilesSpawned != playback.ProjectileSequence;
                playback.ProjectileSequence = attack.ProjectilesSpawned;
                float health = Health[owner].Current;
                bool hit = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                playback.HealthInitialized = 1;
                playback.PreviousHealth = health;
                float progress = 0f;
                int motion;
                if (launch.Phase == EnemyLaunchPhase.Recovering)
                {
                    playback.WasAttacking = 0;
                    if (playback.WasRecovering == 0)
                        playback.ImpactDuration = math.max(.01f, launch.RecoverySecondsRemaining);
                    playback.WasRecovering = 1;
                    motion = 3;
                    progress = math.saturate(1f - launch.RecoverySecondsRemaining / playback.ImpactDuration);
                }
                else
                {
                    playback.WasRecovering = 0;
                    if (hit) { playback.HitActive = 1; playback.HitPhase = 0f; }
                    if (released)
                    {
                        playback.AttackPhase = tuning.ProjectileLaunchProgress;
                        playback.WasAttacking = 1;
                    }
                    else if (playback.WasAttacking != 0)
                    {
                        playback.AttackPhase += DeltaTime / math.max(.01f, samples.Durations[2]);
                        if (playback.AttackPhase >= 1f) playback.WasAttacking = 0;
                    }
                    if (attack.Phase == RangedAttackPhase.WindUp)
                    {
                        motion = 2;
                        progress = tuning.ProjectileLaunchProgress * math.saturate(
                            1f - attack.SecondsRemaining / math.max(.01f, tuning.WindUpDuration));
                        playback.WasAttacking = 0;
                        playback.HitActive = 0;
                    }
                    else if (playback.WasAttacking != 0)
                    {
                        motion = 2;
                        progress = playback.AttackPhase;
                        playback.HitActive = 0;
                    }
                    else if (playback.HitActive != 0)
                    {
                        motion = 3;
                        progress = playback.HitPhase;
                        playback.HitPhase += DeltaTime / math.max(.01f, samples.Durations[3]);
                        if (playback.HitPhase >= 1f) playback.HitActive = 0;
                    }
                    else
                    {
                        motion = Movement[owner].Speed > .01f ? 1 : 0;
                        playback.Phase = math.frac(playback.Phase + DeltaTime / math.max(.01f, samples.Durations[motion]));
                        progress = playback.Phase;
                    }
                }
                bool loop = motion < 2;
                float frame = progress * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = (int)frame;
                int next = loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1);
                ApplyFrame(ref skin, ref samples, motion, from, next, math.frac(frame));
            }

            private void AnimateElite(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                const int punchMotion = 2;
                const int hitMotion = 3;
                bool damaged = false;
                if (Health.HasComponent(owner))
                {
                    float currentHealth = Health[owner].Current;
                    damaged = playback.HealthInitialized != 0 && currentHealth < playback.PreviousHealth;
                    playback.PreviousHealth = currentHealth;
                    playback.HealthInitialized = 1;
                }

                if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    playback.HitActive = 0;
                    playback.WasAttacking = 0;
                    if (playback.Landing == 0)
                    {
                        playback.Landing = 1;
                        playback.ImpactPhase = 0f;
                    }
                    else
                    {
                        playback.ImpactPhase = math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(0.01f, samples.Durations[EnemyAnimationSamples.ImpactMotion]));
                    }
                    float deathFrame = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount) * (samples.FrameCount - 1);
                    int from = (int)deathFrame;
                    ApplyFrame(ref skin, ref samples, EnemyAnimationSamples.ImpactMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(deathFrame));
                    playback.DefeatFinished = (byte)(playback.ImpactPhase >= 1f ? 1 : 0);
                    return;
                }

                playback.Landing = 0;
                if (damaged)
                {
                    playback.HitActive = 1;
                    playback.HitPhase = 0f;
                    playback.WasAttacking = 0;
                }
                if (playback.HitActive != 0)
                {
                    float hitFrame = playback.HitPhase * (samples.FrameCount - 1);
                    int from = (int)hitFrame;
                    ApplyFrame(ref skin, ref samples, hitMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(hitFrame));
                    playback.HitPhase = math.saturate(playback.HitPhase
                        + DeltaTime / math.max(0.01f, samples.Durations[hitMotion]));
                    if (playback.HitPhase >= 1f) playback.HitActive = 0;
                    return;
                }

                bool attacking = ElitePunches.HasComponent(owner)
                    && ElitePunches[owner].Phase == ElitePunchPhase.WindUp;
                if (attacking)
                {
                    if (playback.WasAttacking == 0) playback.AttackPhase = 0f;
                    else playback.AttackPhase = math.saturate(playback.AttackPhase
                        + DeltaTime / math.max(0.01f, samples.Durations[punchMotion]));
                    playback.WasAttacking = 1;
                    float punchFrame = playback.AttackPhase * (samples.FrameCount - 1);
                    int from = (int)punchFrame;
                    ApplyFrame(ref skin, ref samples, punchMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(punchFrame));
                    return;
                }

                playback.WasAttacking = 0;
                if (launch.Phase != EnemyLaunchPhase.Active && launch.Phase != EnemyLaunchPhase.Recovering)
                    return;
                int motion = Movement[owner].Speed > 0.01f ? 1 : 0;
                playback.Phase = math.frac(playback.Phase
                    + DeltaTime / math.max(0.01f, samples.Durations[motion]));
                float frame = playback.Phase * samples.FrameCount;
                int a = (int)frame;
                ApplyFrame(ref skin, ref samples, motion, a, (a + 1) % samples.FrameCount, math.frac(frame));
            }

            // Goblin slots: idle, walk, run, anticipation, strike, hit, rise, spawn, idle, flight, fall.
            // All motion comes from authored poses; the physics owner keeps its transform and velocity.
            private void AnimateGoblin(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch, float3 pivot)
            {
                const int strikeMotion = 4;
                bool elite = ElitePunches.TryGetComponent(owner, out var elitePunch);
                bool sweeping = elite && elitePunch.Phase == ElitePunchPhase.CommittedSweep;
                bool releasedSweep = sweeping && elitePunch.SweepLaunched != 0;
                if (!releasedSweep) playback.EliteSweepInterrupted = 0;
                var ranged = RangedAttacks.HasComponent(owner) ? RangedAttacks[owner] : default;
                float release = RangedTuning.HasComponent(owner)
                    ? math.saturate(RangedTuning[owner].ProjectileLaunchProgress) : 0f;
                bool fired = ranged.ProjectilesSpawned != playback.ProjectileSequence;
                playback.ProjectileSequence = ranged.ProjectilesSpawned;
                if (launch.Phase != EnemyLaunchPhase.Active) playback.WasAttacking = 0;
                else if (fired)
                {
                    // Continue the full Cut Attack at the configured release pose only after a real shot.
                    playback.WasAttacking = 1;
                    playback.AttackPhase = release;
                }
                else if (playback.WasAttacking != 0)
                {
                    playback.AttackPhase += DeltaTime / math.max(.01f, samples.Durations[4]);
                    if (playback.AttackPhase >= 1f) playback.WasAttacking = 0;
                }
                bool hit = false;
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    hit = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.HealthInitialized = 1;
                    playback.PreviousHealth = health;
                }
                bool armored = Armors.HasComponent(owner);
                bool shielded = armored && Armors[owner].Stages > 0;
                if (armored && playback.ArmorHitSequence != Armors[owner].HitSequence)
                {
                    playback.ArmorHitSequence = Armors[owner].HitSequence;
                    hit = true;
                }
                int motion;
                float progress = -1f;
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    playback.HitActive = 0;
                    playback.WasRecovering = 0;
                    playback.Landing = 0;
                    playback.Phase = 0;
                    playback.FlightPhase = 0;
                    playback.GoblinMotion = EnemyAnimationSamples.FlyingMotion;
                    // Slot 9 contains the exact Jump In Place frame 6. Tip the model top-first;
                    // owner yaw continues to follow physics velocity without changing the collider.
                    ApplyRotatedFrame(ref skin, ref samples, EnemyAnimationSamples.FlyingMotion,
                        0, 0, 0, quaternion.RotateX(math.PI * .5f), pivot);
                    return;
                }
                else
                {
                    playback.WasLaunched = 0;
                    if (launch.Phase == EnemyLaunchPhase.Defeated)
                    {
                        motion = EnemyAnimationSamples.ImpactMotion;
                        if (elite) playback.HitActive = 0;
                    }
                    else if (launch.Phase == EnemyLaunchPhase.Recovering)
                    {
                        if (playback.WasRecovering == 0)
                            playback.ImpactDuration = math.max(.01f, launch.RecoverySecondsRemaining);
                        float recovery = math.saturate(1f - launch.RecoverySecondsRemaining / playback.ImpactDuration);
                        motion = recovery < .45f ? EnemyAnimationSamples.ImpactMotion : 6;
                        progress = recovery < .45f ? recovery / .45f : (recovery - .45f) / .55f;
                    }
                    else
                    {
                        if (hit) { playback.HitActive = 1; playback.HitPhase = 0; }
                        // ENEMY-009: protect the release pose until the throw has happened.
                        else if (playback.HitActive != 0 && (!sweeping || releasedSweep)
                            && (!elite || playback.GoblinMotion != strikeMotion))
                        {
                            playback.HitPhase += DeltaTime / math.max(.01f, samples.Durations[5]);
                            if (playback.HitPhase >= 1f) playback.HitActive = 0;
                        }
                        if (releasedSweep && playback.HitActive != 0) playback.EliteSweepInterrupted = 1;
                        var contact = Contacts.HasComponent(owner) ? Contacts[owner] : default;
                        if (shielded)
                        {
                            motion = 8; // Block owns the upper body until the shield is removed.
                            if (hit) playback.Phase = 0;
                        }
                        else if (sweeping && playback.EliteSweepInterrupted == 0)
                        {
                            motion = strikeMotion;
                            progress = elitePunch.SweepProgress;
                        }
                        else if (RangedAttacks.HasComponent(owner) && RangedTuning.HasComponent(owner)
                            && ranged.Phase == RangedAttackPhase.WindUp)
                        {
                            motion = 3;
                            progress = release * math.saturate(1f - ranged.SecondsRemaining
                                / math.max(.01f, RangedTuning[owner].WindUpDuration));
                            playback.WasAttacking = 0;
                        }
                        else if (playback.WasAttacking != 0)
                        {
                            motion = strikeMotion;
                            progress = playback.AttackPhase;
                        }
                        else if (contact.IsAttempting != 0 && !armored && !elite)
                        {
                            motion = 2;
                        }
                        else if (playback.HitActive != 0) { motion = 5; progress = playback.HitPhase; }
                        else
                        {
                            float speed = (armored || elite) && Velocities.HasComponent(owner)
                                ? math.length(Velocities[owner].Linear.xz) : Movement[owner].Speed;
                            float idleThreshold = armored || elite ? .03f : .01f;
                            motion = speed <= idleThreshold ? 0 : speed > Settings[owner].MoveSpeed * .65f ? 2 : 1;
                        }
                    }
                }
                playback.WasRecovering = (byte)(launch.Phase == EnemyLaunchPhase.Recovering ? 1 : 0);
                bool oneShot = motion == EnemyAnimationSamples.ImpactMotion;
                bool defeated = launch.Phase == EnemyLaunchPhase.Defeated;
                bool beginningEliteDefeat = elite && defeated && playback.Landing == 0;
                if (elite) playback.Landing = (byte)(defeated ? 1 : 0);
                if (motion != playback.GoblinMotion || beginningEliteDefeat) playback.Phase = 0;
                else playback.Phase += DeltaTime / math.max(.01f, samples.Durations[motion]);
                playback.Phase = oneShot ? math.saturate(playback.Phase) : math.frac(playback.Phase);
                playback.GoblinMotion = (byte)motion;
                if (progress < 0) progress = oneShot ? math.saturate(playback.Phase) : math.frac(playback.Phase);
                if (defeated)
                {
                    progress = DefeatPhase(owner, progress, samples.FrameCount);
                    playback.DefeatFinished = (byte)(progress >= 1f ? 1 : 0);
                }
                float frame = progress * (oneShot || motion == 3 || motion == 4 || motion == 5 || motion == 6
                    ? samples.FrameCount - 1 : samples.FrameCount);
                int from = math.min((int)frame, samples.FrameCount - 1);
                int to = motion == 0 || motion == 1 || motion == 2 || (armored && motion == 8) || motion == EnemyAnimationSamples.FlyingMotion
                    ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1);
                if (armored || elite) ApplyDasherFrame(ref skin, ref samples, motion, from, to, math.frac(frame));
                else ApplyFrame(ref skin, ref samples, motion, from, to, math.frac(frame));
            }

            private float DefeatPhase(Entity owner, float phase, int frameCount)
            {
                if (ElitePunches.HasComponent(owner)) return phase;
                // INFO-004: offset the visible defeat pose without changing gameplay/lifecycle clocks.
                int skip = DefeatOffsets.TryGetComponent(owner, out var offset)
                    ? math.clamp(offset.Frames, 0, frameCount - 1) : 0;
                return math.saturate(phase + skip / (float)math.max(1, frameCount - 1));
            }

            private void AnimateJogLegs(Entity owner, float blendResponse, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyJogSamples samples, bool resolvedMotion, float maxPlaybackSpeed)
            {
                if (samples.BoneCount != skin.Length) return;
                var intent = Movement[owner];
                float3 velocity = resolvedMotion && Velocities.HasComponent(owner)
                    ? new float3(Velocities[owner].Linear.x, 0, Velocities[owner].Linear.z)
                    : math.normalizesafe(intent.Direction) * math.max(0, intent.Speed);
                float3 local = math.rotate(math.inverse(Transforms[owner].Rotation), velocity);
                float speed = math.length(local.xz);
                if (resolvedMotion)
                {
                    // INFO-004 / ENEMY-009: setup intent can stop or reverse before physics
                    // does. Use resolved motion immediately; vector smoothing can cancel
                    // opposite directions and leave a translating Giant with idle legs.
                    playback.Movement = speed > .03f ? local.xz / speed : float2.zero;
                }
                else
                {
                    float2 target = local.xz / math.max(.01f, Settings[owner].MoveSpeed);
                    target /= math.max(1, math.length(target));
                    float blend = blendResponse <= 0 ? 1 : 1 - math.exp(-blendResponse * DeltaTime);
                    playback.Movement = math.lerp(playback.Movement, target, blend);
                }
                float amount = math.saturate(math.length(playback.Movement));
                if (amount < .0001f) return;
                float sector = math.frac(math.atan2(playback.Movement.x, playback.Movement.y) / (2 * math.PI)) * 8;
                int first = (int)math.floor(sector) % EnemyJogSamples.DirectionCount;
                int second = (first + 1) % EnemyJogSamples.DirectionCount;
                float turn = math.frac(sector);
                float duration = math.lerp(samples.Durations[first], samples.Durations[second], turn);
                float cycleDistance = samples.CycleDistances.Length == EnemyJogSamples.DirectionCount
                    ? math.max(.01f, math.lerp(samples.CycleDistances[first], samples.CycleDistances[second], turn)) : 2f;
                float rate = resolvedMotion ? speed / cycleDistance : 1f / math.max(.01f, duration);
                if (maxPlaybackSpeed > 0f) rate = math.min(rate, maxPlaybackSpeed / math.max(.01f, duration));
                float advance = rate * DeltaTime;
                playback.JogPhase = math.frac(playback.JogPhase + advance);
                float phase = playback.JogPhase;
#if UNITY_EDITOR
                if (PreviewJogWeight > 0) phase = PreviewJogPhase(phase, PreviewJogWeight);
#endif
                float frame = phase * samples.FrameCount;
                int a = (int)frame, b = (a + 1) % samples.FrameCount;
                float between = math.frac(frame);
                var hip = ChickenSkinPose.JogHip(ref samples, ref skin, first, second, turn, a, b, between, amount,
                    usePlantHeight: ElitePunches.HasComponent(owner));
                int count = samples.LegBones.Length;
                for (int leg = 0; leg < count; leg++)
                {
                    var left = BlendPose(samples.Matrices[(first * samples.FrameCount + a) * count + leg],
                        samples.Matrices[(first * samples.FrameCount + b) * count + leg], between, resolvedMotion);
                    var right = BlendPose(samples.Matrices[(second * samples.FrameCount + a) * count + leg],
                        samples.Matrices[(second * samples.FrameCount + b) * count + leg], between, resolvedMotion);
                    var relative = BlendPose(left, right, turn, resolvedMotion);
                    var pose = math.mul(hip, new float4x4(new float4(relative.c0, 0), new float4(relative.c1, 0),
                        new float4(relative.c2, 0), new float4(relative.c3, 1)));
                    int bone = samples.LegBones[leg];
                    skin[bone] = new SkinMatrix { Value = BlendPose(skin[bone].Value,
                        new float3x4(pose.c0.xyz, pose.c1.xyz, pose.c2.xyz, pose.c3.xyz), amount, resolvedMotion) };
                }
            }

            private static float3x4 BlendPose(float3x4 a, float3x4 b, float blend, bool preserveScale)
            {
                if (!preserveScale) return a * (1f - blend) + b * blend;
                float3 scaleA = math.max(new float3(.000001f), new float3(math.length(a.c0), math.length(a.c1), math.length(a.c2)));
                float3 scaleB = math.max(new float3(.000001f), new float3(math.length(b.c0), math.length(b.c1), math.length(b.c2)));
                // Mirrored equipment has a negative determinant in its authored bind pose.
                // Keep that reflection in scale before extracting a proper rotation.
                if (math.determinant(new float3x3(a.c0, a.c1, a.c2)) < 0) scaleA.x = -scaleA.x;
                if (math.determinant(new float3x3(b.c0, b.c1, b.c2)) < 0) scaleB.x = -scaleB.x;
                var rotationA = math.normalize(new quaternion(new float3x3(a.c0 / scaleA.x, a.c1 / scaleA.y, a.c2 / scaleA.z)));
                var rotationB = math.normalize(new quaternion(new float3x3(b.c0 / scaleB.x, b.c1 / scaleB.y, b.c2 / scaleB.z)));
                var rotation = new float3x3(math.slerp(rotationA, rotationB, blend));
                float3 scale = math.lerp(scaleA, scaleB, blend);
                return new float3x4(rotation.c0 * scale.x, rotation.c1 * scale.y, rotation.c2 * scale.z, math.lerp(a.c3, b.c3, blend));
            }

            // Bud clips provide all body feedback. Never rotate, squash or recolor the model for readability.
            private void AnimateWizard(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch, float clearance)
            {
                bool damaged = false;
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    damaged = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.HealthInitialized = 1;
                    playback.PreviousHealth = health;
                }
                bool leavingSpawn = launch.Phase == EnemyLaunchPhase.Active && playback.WasRecovering == 2;
                int motion;
                float progress = -1f;
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    playback.WasRecovering = 0;
                    playback.WasAttacking = 0;
                    playback.HitActive = 0;
                    bool entering = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                    playback.FlightPhase = entering ? 0f : math.frac(playback.FlightPhase
                        + DeltaTime / math.max(.01f, samples.Durations[EnemyAnimationSamples.FlyingMotion]));
                    playback.WasLaunched = 1;
                    playback.LaunchSequence = launch.LaunchSequence;
                    motion = EnemyAnimationSamples.FlyingMotion;
                    progress = playback.FlightPhase;
                }
                else if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    if (playback.Landing == 0) playback.ImpactPhase = 0f;
                    else playback.ImpactPhase = math.saturate(playback.ImpactPhase
                        + DeltaTime / math.max(.01f, samples.Durations[EnemyAnimationSamples.ImpactMotion]));
                    playback.Landing = 1;
                    playback.WasAttacking = 0;
                    playback.HitActive = 0;
                    motion = EnemyAnimationSamples.ImpactMotion;
                    progress = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount);
                }
                else if (launch.Phase == EnemyLaunchPhase.Recovering)
                {
                    // Takeoff is authored from ground idle, so hold that pose until recovery ends.
                    playback.WasRecovering = 1;
                    playback.RecoveryAge = 0;
                    playback.WasLaunched = 0;
                    playback.WasAttacking = 0;
                    playback.HitActive = 0;
                    motion = 4;
                }
                else
                {
                    playback.Landing = 0;
                    playback.WasLaunched = 0;
                    bool casting = Wizards.HasComponent(owner) && Wizards[owner].IsCasting;
                    playback.AttackPhase = !casting || playback.WasAttacking == 0 ? 0f
                        : math.frac(playback.AttackPhase + DeltaTime / math.max(.01f, samples.Durations[2]));
                    playback.WasAttacking = (byte)(casting ? 1 : 0);
                    if (damaged) { playback.HitActive = 1; playback.HitPhase = 0; }
                    if (casting)
                    {
                        // Keep a single uninterrupted loop at the Telegraph -> Active boundary.
                        playback.WasRecovering = 0;
                        motion = 2;
                        progress = playback.AttackPhase;
                    }
                    else if (playback.WasRecovering == 1)
                    {
                        motion = 6;
                        progress = math.saturate(playback.RecoveryAge / math.max(.01f, samples.Durations[6]));
                        playback.RecoveryAge += DeltaTime;
                        if (progress >= 1f) playback.WasRecovering = 0;
                    }
                    else motion = Movement[owner].Speed > .01f ? 1 : 0;
                    if (playback.HitActive != 0)
                    {
                        motion = 5;
                        progress = playback.HitPhase;
                        playback.HitPhase = math.saturate(playback.HitPhase
                            + DeltaTime / math.max(.01f, samples.Durations[5]));
                        if (playback.HitPhase >= 1f) playback.HitActive = 0;
                    }
                }
                bool loop = motion == 0 || motion == 1 || motion == 2 || motion == 4
                    || motion == EnemyAnimationSamples.FlyingMotion;
                if (progress < 0f)
                {
                    playback.Phase = math.frac(playback.Phase + DeltaTime / math.max(.01f, samples.Durations[motion]));
                    progress = playback.Phase;
                }
                float frame = progress * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = (int)frame;
                ApplyFrame(ref skin, ref samples, motion, from,
                    loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1), math.frac(frame));
                float spawnBlend = math.smoothstep(0f, 1f, math.saturate(playback.RecoveryAge / .12f));
                for (int bone = 0; bone < skin.Length; bone++)
                {
                    float3x4 pose = skin[bone].Value;
                    pose.c3.y += clearance;
                    if (leavingSpawn)
                    {
                        var origin = samples.Matrices[(7 * samples.FrameCount + samples.FrameCount - 1) * samples.BoneCount + bone];
                        origin.c3.y += clearance;
                        pose = origin * (1f - spawnBlend) + pose * spawnBlend;
                    }
                    skin[bone] = new SkinMatrix { Value = pose };
                }
                if (leavingSpawn)
                {
                    playback.RecoveryAge += DeltaTime;
                    playback.WasRecovering = (byte)(spawnBlend < 1f ? 2 : 0);
                }
            }

            // DRAGON-001/006: the jaw and body consume the same cast clock, including continuous launched flame.
            private void AnimateAlienSpike(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, in EnemyLaunchState launch)
            {
                var volley = AlienSpikes.HasComponent(owner) ? AlienSpikes[owner] : default;
                int motion;
                float progress;
                bool loop = false;
                if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    motion = EnemyAnimationSamples.ImpactMotion;
                    playback.ImpactPhase = playback.Landing == 0 ? 0 : math.saturate(playback.ImpactPhase
                        + DeltaTime / math.max(.01f, samples.Durations[motion]));
                    playback.Landing = 1;
                    progress = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount);
                }
                else if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    playback.Landing = 0;
                    playback.Phase = 0;
                    // Match the idle pose used by the collision-burst sockets.
                    motion = 0;
                    progress = 0;
                }
                else if (launch.Phase == EnemyLaunchPhase.Recovering)
                {
                    playback.Landing = 0;
                    motion = 5;
                    progress = math.saturate(1 - launch.RecoverySecondsRemaining / math.max(.01f, samples.Durations[motion]));
                }
                else if (volley.Phase != AlienSpikeVolleyPhase.Moving)
                {
                    playback.Landing = 0;
                    motion = 2;
                    progress = volley.AnimationPhase;
                }
                else
                {
                    playback.Landing = 0;
                    motion = Movement[owner].Speed > .01f ? 1 : 0;
                    loop = true;
                    playback.Phase = math.frac(playback.Phase + DeltaTime / math.max(.01f, samples.Durations[motion]));
                    progress = playback.Phase;
                }
                float frame = progress * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = (int)frame;
                ApplyDasherFrame(ref skin, ref samples, motion, from,
                    loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1), math.frac(frame));
            }

            private void AnimateDragon(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch)
            {
                bool damaged = false;
                if (Health.HasComponent(owner))
                {
                    float health = Health[owner].Current;
                    damaged = playback.HealthInitialized != 0 && health < playback.PreviousHealth;
                    playback.HealthInitialized = 1;
                    playback.PreviousHealth = health;
                }
                int motion;
                float progress;
                bool loop = false;
                if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    playback.ImpactPhase = playback.Landing == 0 ? 0f : math.saturate(playback.ImpactPhase
                        + DeltaTime / math.max(.01f, samples.Durations[EnemyAnimationSamples.ImpactMotion]));
                    playback.Landing = 1;
                    playback.HitActive = 0;
                    motion = EnemyAnimationSamples.ImpactMotion;
                    progress = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount);
                }
                else if (launch.Phase == EnemyLaunchPhase.Recovering)
                {
                    playback.RecoveryAge = playback.WasRecovering == 0 ? 0f : playback.RecoveryAge + DeltaTime;
                    playback.WasRecovering = 1;
                    playback.HitActive = 0;
                    motion = 6;
                    progress = math.saturate(playback.RecoveryAge / math.max(.01f, samples.Durations[motion]));
                }
                else
                {
                    playback.Landing = 0;
                    playback.WasRecovering = 0;
                    var flame = Dragons.HasComponent(owner) ? Dragons[owner] : default;
                    bool casting = Dragons.HasComponent(owner) && flame.Motion == 2;
                    if (casting)
                    {
                        playback.HitActive = 0;
                        motion = 2;
                        progress = math.saturate(flame.AnimationPhase);
                    }
                    else
                    {
                        if (damaged) { playback.HitActive = 1; playback.HitPhase = 0f; }
                        if (playback.HitActive != 0)
                        {
                            motion = 5;
                            progress = playback.HitPhase;
                            playback.HitPhase = math.saturate(playback.HitPhase
                                + DeltaTime / math.max(.01f, samples.Durations[motion]));
                            if (playback.HitPhase >= 1f) playback.HitActive = 0;
                        }
                        else
                        {
                            motion = Movement[owner].Speed > .01f ? 1 : 0;
                            loop = true;
                            if (Dragons.HasComponent(owner)) progress = flame.AnimationPhase;
                            else
                            {
                                playback.Phase = math.frac(playback.Phase + DeltaTime / math.max(.01f, samples.Durations[motion]));
                                progress = playback.Phase;
                            }
                        }
                    }
                }
                float frame = progress * (loop ? samples.FrameCount : samples.FrameCount - 1);
                int from = (int)frame;
                ApplyDasherFrame(ref skin, ref samples, motion, from,
                    loop ? (from + 1) % samples.FrameCount : math.min(from + 1, samples.FrameCount - 1), math.frac(frame));
            }

            private void AnimateBaseline(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples, EnemyLaunchState launch, float3 pivot)
            {
                if (launch.Phase == EnemyLaunchPhase.Launched)
                {
                    AnimateCreatureFlight(owner, ref playback, ref skin, ref samples, launch, EnemyAnimationSamples.FlyingMotion, true, pivot);
                    return;
                }

                playback.WasLaunched = 0;
                if (launch.Phase == EnemyLaunchPhase.Defeated)
                {
                    if (playback.Landing == 0)
                    {
                        playback.Landing = 1;
                        playback.ImpactPhase = 0f;
                    }
                    else
                    {
                        playback.ImpactPhase = math.saturate(playback.ImpactPhase
                            + DeltaTime / math.max(0.01f, samples.Durations[EnemyAnimationSamples.ImpactMotion]));
                    }
                    float deathFrame = DefeatPhase(owner, playback.ImpactPhase, samples.FrameCount) * (samples.FrameCount - 1);
                    int from = (int)deathFrame;
                    ApplyFrame(ref skin, ref samples, EnemyAnimationSamples.ImpactMotion, from,
                        math.min(from + 1, samples.FrameCount - 1), math.frac(deathFrame));
                    return;
                }

                playback.Landing = 0;
                if (launch.Phase != EnemyLaunchPhase.Active && launch.Phase != EnemyLaunchPhase.Recovering)
                    return;
                int motion = Movement[owner].Speed > 0.01f ? 1 : 0;
                playback.Phase = math.frac(playback.Phase
                    + DeltaTime / math.max(0.01f, samples.Durations[motion]));
                float frame = playback.Phase * samples.FrameCount;
                int a = (int)frame;
                ApplyFrame(ref skin, ref samples, motion, a, (a + 1) % samples.FrameCount, math.frac(frame));
            }

            private void AnimateCreatureFlight(Entity owner, ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples,
                EnemyLaunchState launch, int motion, bool sideways, float3 pivot = default)
            {
                bool entering = playback.WasLaunched == 0 || playback.LaunchSequence != launch.LaunchSequence;
                playback.FlightPhase = entering ? 0 : math.frac(playback.FlightPhase
                    + DeltaTime * .85f / math.max(.01f, samples.Durations[motion]));
                playback.WasLaunched = 1;
                playback.LaunchSequence = launch.LaunchSequence;
                playback.Landing = 0;
                playback.DefeatFlightWeight = 0f;
                float pitch = sideways ? -math.PI * .5f : 0;
                if (Velocities.HasComponent(owner))
                {
                    float3 velocity = Velocities[owner].Linear;
                    if (math.lengthsq(velocity) > .01f)
                        pitch -= math.clamp(math.atan2(velocity.y, math.length(velocity.xz)), -.5f, .5f);
                }
                playback.FlightPitch = pitch;
                float frame = playback.FlightPhase * samples.FrameCount;
                int from = (int)frame;
                ApplyRotatedFrame(ref skin, ref samples, motion, from, (from + 1) % samples.FrameCount,
                    math.frac(frame), quaternion.RotateX(pitch), pivot);
            }

            private void AnimateCreatureRecovery(ref EnemyAnimationPlayback playback,
                ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples,
                EnemyLaunchState launch, bool sideways, float3 pivot)
            {
                if (playback.WasRecovering == 0)
                {
                    playback.RecoveryAge = 0;
                    playback.ImpactDuration = math.max(.01f, launch.RecoverySecondsRemaining);
                }
                else playback.RecoveryAge += DeltaTime;
                playback.WasRecovering = 1;
                playback.WasLaunched = 0;
                playback.Landing = 0;
                playback.WasAttacking = 0;
                playback.Phase = math.frac(playback.Phase + DeltaTime * .45f / math.max(.01f, samples.Durations[0]));
                float frame = playback.Phase * samples.FrameCount;
                int from = (int)frame;
                float rise = math.smoothstep(0, 1, playback.RecoveryAge / math.min(.24f, playback.ImpactDuration));
                ApplyRotatedFrame(ref skin, ref samples, 0, from, (from + 1) % samples.FrameCount,
                    math.frac(frame), quaternion.RotateX(sideways ? -math.PI * .5f * (1 - rise) : 0), pivot);
            }

            private static void ApplyDasherFrame(ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples,
                int motion, int from, int to, float blend)
            {
                int start = motion * samples.FrameCount * samples.BoneCount;
                for (int bone = 0; bone < skin.Length; bone++)
                {
                    float3x4 a = samples.Matrices[start + from * samples.BoneCount + bone];
                    float3x4 b = samples.Matrices[start + to * samples.BoneCount + bone];
                    // Shared rotation interpolation also preserves mirrored equipment bind poses.
                    skin[bone] = new SkinMatrix { Value = BlendPose(a, b, blend, true) };
                }
            }

            private static void ApplyFrame(ref DynamicBuffer<SkinMatrix> skin, ref EnemyAnimationSamples samples,
                int motion, int from, int to, float blend)
            {
                for (int bone = 0; bone < skin.Length; bone++)
                    skin[bone] = new SkinMatrix { Value = Sample(ref samples, motion, from, to, bone, blend) };
            }

            private static void ApplyRotatedFrame(ref DynamicBuffer<SkinMatrix> skin,
                ref EnemyAnimationSamples samples, int motion, int from, int to, float blend, quaternion rotation, float3 pivot = default)
            {
                var matrix = new float3x3(rotation);
                for (int bone = 0; bone < skin.Length; bone++)
                {
                    float3x4 pose = Sample(ref samples, motion, from, to, bone, blend);
                    skin[bone] = new SkinMatrix { Value = RotatePose(pose, matrix, pivot) };
                }
            }

            private static float3x4 RotatePose(float3x4 pose, float3x3 rotation, float3 pivot)
                => new float3x4(math.mul(rotation, pose.c0), math.mul(rotation, pose.c1),
                    math.mul(rotation, pose.c2), pivot + math.mul(rotation, pose.c3 - pivot));

            private static float3x4 Sample(ref EnemyAnimationSamples data, int motion, int a, int b, int bone, float t)
            {
                int start = motion * data.FrameCount * data.BoneCount;
                return data.Matrices[start + a * data.BoneCount + bone] * (1f - t)
                    + data.Matrices[start + b * data.BoneCount + bone] * t;
            }
        }
    }
}
