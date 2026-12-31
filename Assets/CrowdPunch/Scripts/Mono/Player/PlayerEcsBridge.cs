using System;
using System.Collections.Generic;
using CrowdPunch.Components;
using Unity.Mathematics;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    /// <summary>
    /// Process-local registry for the single hybrid player bridge used by ECS bridge systems.
    /// </summary>
    public static class PlayerBridgeRegistry
    {
        private static PlayerEcsBridge activeBridge;

        /// <summary>
        /// Registers the active player bridge for ECS input bridge systems.
        /// </summary>
        public static void Register(PlayerEcsBridge bridge)
        {
            activeBridge = bridge;
        }

        /// <summary>
        /// Clears the active player bridge when its scene object is destroyed.
        /// </summary>
        public static void Unregister(PlayerEcsBridge bridge)
        {
            if (activeBridge == bridge)
            {
                activeBridge = null;
            }
        }

        /// <summary>
        /// Attempts to read the currently registered player bridge.
        /// </summary>
        public static bool TryGetBridge(out PlayerEcsBridge bridge)
        {
            bridge = activeBridge;
            return bridge != null;
        }
    }

    /// <summary>
    /// Dedicated MonoBehaviour-to-ECS bridge for player state and punch requests.
    /// </summary>
    public sealed class PlayerEcsBridge : MonoBehaviour
    {
        private Transform[] shadowFeet;

        internal int CopyShadowFeet(Span<float3> positions)
        {
            if (shadowFeet == null)
            {
                var animator = GetComponentInChildren<Animator>(true);
                shadowFeet = animator != null && animator.isHuman
                    ? new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                        animator.GetBoneTransform(HumanBodyBones.LeftToes),
                        animator.GetBoneTransform(HumanBodyBones.RightFoot),
                        animator.GetBoneTransform(HumanBodyBones.RightToes) }
                    : Array.Empty<Transform>();
            }

            int count = 0;
            foreach (Transform foot in shadowFeet)
                if (foot != null) positions[count++] = foot.position;
            return count;
        }

        public event Action ProjectileVisualsBegan, ProjectileVisualsEnded;
        public event Action<ProjectileVisualSample> ProjectileVisualReceived;
        public event Action<ProjectileVisualKind, Vector3, Vector3, float, EnemyLaunchOwner> ProjectileBurstReceived;
        internal event Action<ProjectileVisualKind, Vector3> ProjectileImpactSoundReceived;
        public void BeginProjectileVisuals() => ProjectileVisualsBegan?.Invoke();
        public void EndProjectileVisuals() => ProjectileVisualsEnded?.Invoke();
        public void ReceiveProjectileVisual(ProjectileVisualSample sample) => ProjectileVisualReceived?.Invoke(sample);
        public void ReceiveProjectileBurst(ProjectileVisualKind kind, Vector3 position, Vector3 direction, float scale = 1,
            EnemyLaunchOwner owner = EnemyLaunchOwner.None, bool playSound = true)
        {
            ProjectileBurstReceived?.Invoke(kind, position, direction, scale, owner);
            if (playSound) ProjectileImpactSoundReceived?.Invoke(kind, position);
        }
        internal readonly Camera.HarvestCourt Court = new();
        public CrowdPunch.Configuration.CombatFeedbackSettings FeedbackSettings { get; set; }
        internal void ReceiveMushroomBeamEnemyHit(Vector3 point, Vector3 normal, EnemyLaunchOwner owner)
        {
            ReceiveImpact(new CombatFeedbackMessage
            {
                Kind = CombatImpactKind.MushroomBeamHit, Position = point, Direction = normal,
                Intensity = 1f, PlayerOwned = owner == EnemyLaunchOwner.Player
            });
            ProjectileImpactSoundReceived?.Invoke(ProjectileVisualKind.MushroomBeam, point);
        }
        public event Action<CombatFeedbackMessage> ImpactReceived;
        internal GameplaySfx GameplayAudio { get; set; }
        internal event Action FusesBegan, FusesEnded;
        internal event Action<ulong, Vector3> FuseReceived;
        internal void BeginFuses() => FusesBegan?.Invoke();
        internal void ReceiveFuse(ulong id, Vector3 position) => FuseReceived?.Invoke(id, position);
        internal void EndFuses() => FusesEnded?.Invoke();
        internal event Action<GameplaySfxCue, Vector3> GameplaySfxReceived;
        internal void ReceiveGameplaySfx(GameplaySfxCue cue, Vector3 position) => GameplaySfxReceived?.Invoke(cue, position);
        public bool MinimalScoreHud { get; internal set; }
        public int LevelPoints { get; internal set; }
        public event Action<Vector3, int> ScoreAwarded;
        public event Action<uint, int> PunchChainScored;
        public event Action LoveHeartReceived;
        public void ReceiveLoveHeart() => LoveHeartReceived?.Invoke();

        public void ReceiveScoreAward(Vector3 worldPosition, int points) => ScoreAwarded?.Invoke(worldPosition, points);
        public void ReceivePunchChainScore(uint punchSequence, int defeats) => PunchChainScored?.Invoke(punchSequence, defeats);
        public event Action<Vector3, Vector3, float, float, bool> PillarImpactReceived;
        public void ReceivePillarImpact(Vector3 position, Vector3 direction, float width, float length, bool bossHit)
            => PillarImpactReceived?.Invoke(position, direction, width, length, bossHit);
        internal event Action<BossAttack, Vector3, Vector3, bool> GatekeeperStrikeReceived;
        internal void ReceiveGatekeeperStrike(BossAttack attack, Vector3 position, Vector3 direction, bool contact)
            => GatekeeperStrikeReceived?.Invoke(attack, position, direction, contact);
        internal event Action<Vector3, float, Vector3, float> BossAttackReceived;
        internal void ReceiveBossAttack(Vector3 position, float width, Vector3 direction = default, float length = 0f)
            => BossAttackReceived?.Invoke(position, width, direction, length);
        public event Action TrailsBegan, TrailsEnded;
        public event Action<ulong, uint, Vector3, float, int, Vector3, float> TrailReceived;
        public event Action<Vector3, Vector3, Vector3> LaunchReceived;
        public event Action DasherTelegraphsBegan, DasherTelegraphsEnded;
        public event Action<ulong, Vector3, Vector3, float> DasherTelegraphReceived;
        internal event Action<ulong, Vector3, float, float> DasherRollReceived;
        internal event Action RollingBossRollsBegan, RollingBossRollsEnded;
        internal event Action<ulong, Vector3> RollingBossRollReceived;
        internal event Action<Vector3, Vector3, float> RollingBossSpinReceived;
        internal event Action<Vector3, Vector3, float> DinoDashReceived;
        public event Action<Vector3, Vector3> NinjaTeleportReceived;
        public void ReceiveNinjaTeleport(Vector3 departure, Vector3 arrival) => NinjaTeleportReceived?.Invoke(departure, arrival);
        public void ReceiveImpact(CombatFeedbackMessage message) => ImpactReceived?.Invoke(message);
        public void BeginTrails() => TrailsBegan?.Invoke();
        public void EndTrails() => TrailsEnded?.Invoke();
        public void ReceiveTrail(ulong id, uint sequence, Vector3 position, float speed, int depth, Vector3 modelSize,
            float launchAge = float.MaxValue)
            => TrailReceived?.Invoke(id, sequence, position, speed, depth, modelSize, launchAge);
        public void ReceiveLaunch(Vector3 position, Vector3 direction, Vector3 modelSize)
            => LaunchReceived?.Invoke(position, direction, modelSize);
        public void BeginDasherTelegraphs() => DasherTelegraphsBegan?.Invoke();
        public void EndDasherTelegraphs() => DasherTelegraphsEnded?.Invoke();
        public void ReceiveDasherTelegraph(ulong id, Vector3 position, Vector3 direction, float progress)
            => DasherTelegraphReceived?.Invoke(id, position, direction, progress);
        internal void ReceiveDasherRoll(ulong id, Vector3 position, float rollSpeed, float intensity)
            => DasherRollReceived?.Invoke(id, position, rollSpeed, intensity);
        internal void BeginRollingBossRolls() => RollingBossRollsBegan?.Invoke();
        internal void EndRollingBossRolls() => RollingBossRollsEnded?.Invoke();
        internal void ReceiveRollingBossRoll(ulong id, Vector3 position) => RollingBossRollReceived?.Invoke(id, position);
        internal void ReceiveRollingBossSpin(Vector3 groundPosition, Vector3 direction, float radius)
            => RollingBossSpinReceived?.Invoke(groundPosition, direction, radius);
        internal void ReceiveDinoDash(Vector3 groundPosition, Vector3 direction, float radius)
            => DinoDashReceived?.Invoke(groundPosition, direction, radius);

        internal event Action FlowerSporeEmissionsBegan, FlowerSporeEmissionsEnded;
        internal event Action<ulong, Vector3> FlowerSporeEmissionReceived;
        internal void BeginFlowerSporeEmissions() => FlowerSporeEmissionsBegan?.Invoke();
        internal void EndFlowerSporeEmissions() => FlowerSporeEmissionsEnded?.Invoke();
        internal void ReceiveFlowerSporeEmission(ulong id, Vector3 position) => FlowerSporeEmissionReceived?.Invoke(id, position);

        internal event Action DragonFlamesBegan, DragonFlamesEnded;
        internal event Action<ulong, Vector3> DragonFlameAudioReceived;
        internal void BeginDragonFlames() => DragonFlamesBegan?.Invoke();
        internal void EndDragonFlames() => DragonFlamesEnded?.Invoke();
        internal void ReceiveDragonFlameAudio(ulong id, Vector3 position) => DragonFlameAudioReceived?.Invoke(id, position);

        internal event Action<uint, FinaleAttack, Vector3, float> FinaleWarningReceived;
        internal void ReceiveFinaleWarning(uint sequence, FinaleAttack attack, Vector3 position, float progress)
            => FinaleWarningReceived?.Invoke(sequence, attack, position, progress);

        internal event Action<Vector3, float> FinaleFlightReceived;
        internal void ReceiveFinaleFlight(Vector3 position, float gain) => FinaleFlightReceived?.Invoke(position, gain);

        public readonly struct TrajectoryPreviewSegment
        {
            public TrajectoryPreviewSegment(float3 start, float3 end, bool isCollision = false, float opacity = 1f,
                bool isDotted = false, bool startsPath = false)
            {
                Start = start;
                End = end;
                IsCollision = isCollision;
                Opacity = opacity;
                IsDotted = isDotted;
                StartsPath = startsPath;
            }

            public float3 Start { get; }
            public float3 End { get; }
            public bool IsCollision { get; }
            public float Opacity { get; }
            public bool IsDotted { get; }
            public bool StartsPath { get; }
        }

        private readonly List<TrajectoryPreviewSegment> trajectoryPreviewSegments = new List<TrajectoryPreviewSegment>();
        public readonly struct TrajectoryPreviewImpact
        {
            public TrajectoryPreviewImpact(float3 position, float3 direction, bool isLoveHeart = false)
            { Position = position; Direction = direction; IsLoveHeart = isLoveHeart; }
            public bool IsLoveHeart { get; }
            public float3 Position { get; }
            public float3 Direction { get; }
        }

        private readonly List<TrajectoryPreviewImpact> trajectoryPreviewImpacts = new List<TrajectoryPreviewImpact>();
        public IReadOnlyList<TrajectoryPreviewImpact> TrajectoryPreviewImpacts => trajectoryPreviewImpacts;
        public float TrajectoryGroundHeight { get; private set; }
        private readonly List<CrowdPunch.Components.TrajectoryPreviewSurface> trajectoryPreviewSurfaces = new List<CrowdPunch.Components.TrajectoryPreviewSurface>();
        public IReadOnlyList<CrowdPunch.Components.TrajectoryPreviewSurface> TrajectoryPreviewSurfaces => trajectoryPreviewSurfaces;
        public void AddTrajectoryPreviewSurface(CrowdPunch.Components.TrajectoryPreviewSurface surface)
            => trajectoryPreviewSurfaces.Add(surface);
        public CrowdPunch.Components.CollisionPreviewSettings CollisionPreviewTuning { get; private set; }
        public uint CollisionPreviewResetSequence { get; private set; }
        public void ConfigureCollisionPreview(CrowdPunch.Components.CollisionPreviewSettings tuning) => CollisionPreviewTuning = tuning;

        public event Action<float, float, Vector3> EnemyContactHitReceived;
        public event Action<Vector3, float, float, float> ExplosionReceived;
        public event Action<uint, bool, bool> PunchResolved;

        /// <summary>Returns the ECS hit result without exposing enemy entities.</summary>
        public void ReceivePunchResult(uint sequence, bool hitEnemy) => ReceivePunchResult(sequence, hitEnemy, hitEnemy);

        internal event Action PresentationFinished;
        internal void FinishPresentation() => PresentationFinished?.Invoke();

        internal bool ArmorBlockOnly { get; private set; }
        public void ReceivePunchResult(uint sequence, bool hitForCooldown, bool hitEnemyBody, bool armorBlockOnly = false)
        {
            ArmorBlockOnly = armorBlockOnly;
            PunchResolved?.Invoke(sequence, hitForCooldown, hitEnemyBody);
        }

        /// <summary>Latest player position published by MonoBehaviour player code.</summary>
        public float3 Position { get; private set; }

        /// <summary>Latest collision-resolved player velocity.</summary>
        public float3 Velocity { get; private set; }

        /// <summary>Latest player forward direction published by MonoBehaviour player code.</summary>
        public float3 Forward { get; private set; }

        /// <summary>Approximate player radius for ECS distance checks.</summary>
        public float Radius { get; private set; }
        public uint CollisionLayer { get; private set; }
        public bool HasPendingMovement { get; private set; }
        public uint MovementSequence { get; private set; }
        public float3 MovementStart { get; private set; }
        public float3 MovementEnd { get; private set; }
        public float MovementRadius { get; private set; }
        public float MovementDeltaTime { get; private set; }
        public uint ResolvedMovementSequence { get; private set; }
        public float3 ResolvedMovementPosition { get; private set; }

        /// <summary>Latest player health value published by MonoBehaviour player code.</summary>
        public float CurrentHealth { get; private set; }
        public bool PlayerDefeated => MaxHealth > 0f && CurrentHealth <= 0f;

        /// <summary>Latest player max health value published by MonoBehaviour player code.</summary>
        public float MaxHealth { get; private set; }

        /// <summary>Whether a punch request is waiting for ECS consumption.</summary>
        public bool HasPendingPunch { get; private set; }

        /// <summary>Whether ECS should calculate punch trajectory previews.</summary>
        public bool IsPunchPreviewAvailable { get; private set; }

        // PLAYER-003/008/009. The displayed plan is consumed by a click on the
        // following frame. Resume tracing a full maximum frame before readiness.
        internal float PunchReadyAt { get; set; }
        internal bool CanSkipDottedForecast(float now, float maximumFrame) =>
            UseDottedTrajectory && !HasPendingPunch && maximumFrame > 0f && now + maximumFrame < PunchReadyAt;

        public float3 PunchPreviewOrigin { get; private set; }
        public float3 PunchPreviewDirection { get; private set; }
        public float PunchPreviewRadius { get; private set; }
        public float PunchPreviewRange { get; private set; }
        public float PunchPreviewLength { get; private set; }
        public float CollisionPreviewLength { get; private set; }
        public float CollisionPredictionDistance { get; private set; }
        public float PunchPreviewStrength { get; private set; }
        public float PunchPreviewDamage { get; private set; }
        public bool UseDottedTrajectory { get; private set; }
        public bool TrajectoryRenderToFirstContact { get; private set; }
        public float TrajectoryMaximumSeconds { get; private set; }
        public int TrajectorySteps { get; private set; }
        public float PunchPreviewPositionWeight { get; private set; }
        public float PunchPreviewAimAssistRange { get; private set; }
        public float PunchPreviewAimAssistMaximumAngleDegrees { get; private set; }
        public IReadOnlyList<TrajectoryPreviewSegment> TrajectoryPreviewSegments => trajectoryPreviewSegments;

        /// <summary>Monotonic request id used to distinguish repeated punches.</summary>
        public uint PunchSequence { get; private set; }
        internal bool CanApplyPunchApproach { get; set; }
        internal bool HasPunchContactPose { get; private set; }
        internal float3 PunchContactOffset { get; private set; }
        public uint PunchAimRevision { get; private set; }
        public uint TrajectoryPreviewRevision { get; private set; }
        public float PunchPreviewReleaseAngleDegrees { get; private set; }
        public float PunchPreviewSwitchDelay { get; private set; }
        public float PunchPreviewDistanceWeight { get; private set; }
        public float PunchPreviewSwitchScoreMargin { get; private set; }
        public float PunchPreviewIntentAngleDegrees { get; private set; }
        public float PunchPreviewIntentMinimumTurnDegrees { get; private set; }
        public float PunchPreviewIntentMemorySeconds { get; private set; }
        public float PunchPreviewIntentSwitchDelay { get; private set; }

        /// <summary>Accumulated camera orbit commanded by look input, excluding follow motion and shake.</summary>
        public double AimInputRotationDegrees { get; private set; }
        public uint AimInputResetSequence { get; private set; }

        public void PublishAimRotation(float degrees)
        {
            if (isActiveAndEnabled && !FeedbackTimeController.IsSuspended && math.isfinite(degrees))
                AimInputRotationDegrees += degrees;
        }

        /// <summary>Latest punch origin.</summary>
        public float3 PunchOrigin { get; private set; }

        /// <summary>Latest punch direction.</summary>
        public float3 PunchDirection { get; private set; }

        /// <summary>Latest punch radius.</summary>
        public float PunchRadius { get; private set; }

        /// <summary>Latest punch range.</summary>
        public float PunchRange { get; private set; }

        /// <summary>Latest punch strength.</summary>
        public float PunchStrength { get; private set; }

        /// <summary>Multiplier applied only when a player punch hits an elite target.</summary>
        public float PunchEliteKnockbackMultiplier { get; private set; }

        /// <summary>Latest punch damage.</summary>
        public float PunchDamage { get; private set; }

        /// <summary>How much punch impulse direction comes from enemy position relative to the punch origin.</summary>
        public float PunchPushDirectionPositionWeight { get; private set; }

        /// <summary>
        /// Publishes current player transform data for ECS systems.
        /// </summary>
        public void PublishPlayerSnapshot(Vector3 position, Vector3 forward, float radius)
        {
            Position = new float3(position.x, position.y, position.z);
            Forward = new float3(forward.x, forward.y, forward.z);
            Radius = radius;
            CollisionLayer = 1u << gameObject.layer;
        }

        /// <summary>Submits transform-driven movement for resolution against the ECS collision world.</summary>
        public uint PublishMovement(Vector3 start, Vector3 end, float radius, float deltaTime)
        {
            MovementStart = start;
            MovementEnd = end;
            MovementRadius = Mathf.Max(0f, radius);
            MovementDeltaTime = Mathf.Max(0f, deltaTime);
            Velocity = MovementDeltaTime > 0f ? (MovementEnd - MovementStart) / MovementDeltaTime : float3.zero;
            MovementSequence++;
            HasPendingMovement = true;
            return MovementSequence;
        }

        public void ResolveMovement(uint sequence, float3 position)
        {
            if (sequence != MovementSequence)
            {
                return;
            }

            ResolvedMovementSequence = sequence;
            ResolvedMovementPosition = position;
            Position = position;
            Velocity = MovementDeltaTime > 0f ? (position - MovementStart) / MovementDeltaTime : float3.zero;
            HasPendingMovement = false;
        }

        /// <summary>Applies an ECS obstacle correction through the player-owned transform controller.</summary>
        public event System.Action<Vector3> ObstacleDisplacementReceived;

        public void ReceiveObstacleDisplacement(float3 position)
        {
            Position = position;
            MovementStart = MovementEnd = ResolvedMovementPosition = position;
            HasPendingMovement = false;
            ObstacleDisplacementReceived?.Invoke(new Vector3(position.x, position.y, position.z));
        }

        internal event Action<Vector3> PunchApproachApplied;

        internal void ApplyPunchApproach(float3 displacement)
        {
            PunchPreviewOrigin += displacement;
            ReceiveObstacleDisplacement(Position + displacement);
            PunchApproachApplied?.Invoke(displacement);
        }

        public void ClearMovement()
        {
            HasPendingMovement = false;
            ResolvedMovementSequence = MovementSequence;
            ResolvedMovementPosition = Position;
            Velocity = float3.zero;
        }

        /// <summary>
        /// Publishes current player health for ECS presentation or gameplay systems.
        /// </summary>
        public void PublishPlayerHealth(float currentHealth, float maxHealth)
        {
            MaxHealth = Mathf.Max(0f, maxHealth);
            CurrentHealth = Mathf.Clamp(currentHealth, 0f, MaxHealth);
        }

        /// <summary>
        /// Publishes a punch request for ECS systems to consume once.
        /// </summary>
        public void PublishPunch(
            Vector3 origin,
            Vector3 direction,
            float radius,
            float range,
            float strength,
            float eliteKnockbackMultiplier,
            float damage,
            float pushDirectionPositionWeight)
        {
            PunchOrigin = new float3(origin.x, origin.y, origin.z);
            PunchDirection = new float3(direction.x, direction.y, direction.z);
            PunchRadius = radius;
            PunchRange = range;
            PunchStrength = strength;
            PunchEliteKnockbackMultiplier = Mathf.Max(0f, eliteKnockbackMultiplier);
            PunchDamage = Mathf.Max(0f, damage);
            PunchPushDirectionPositionWeight = Mathf.Clamp01(pushDirectionPositionWeight);
            PunchSequence++;
            if (PunchSequence == 0) PunchSequence++;
            PunchAimRevision = TrajectoryPreviewRevision;
            HasPunchContactPose = false;
            HasPendingPunch = true;
        }

        internal void SetPunchContactPose(Vector3 handPosition)
        {
            if (!HasPendingPunch || !CanApplyPunchApproach) return;
            PunchContactOffset = handPosition - transform.position;
            HasPunchContactPose = true;
        }

        public void PublishPunchPreview(
            Vector3 origin,
            Vector3 direction,
            float radius,
            float range,
            float previewLength,
            float pushDirectionPositionWeight,
            float aimAssistRange,
            float aimAssistMaximumAngleDegrees,
            float collisionPreviewLength = 0f,
            float collisionPredictionDistance = 0f,
            float previewStrength = 0f,
            float releaseAngleDegrees = 0f,
            float switchDelay = 0f,
            float distanceWeight = 0f,
            bool useDottedTrajectory = false,
            float trajectoryMaximumSeconds = 8f,
            int trajectorySteps = 160,
            float previewDamage = 0f,
            bool trajectoryRenderToFirstContact = false,
            float switchScoreMargin = 0.2f,
            float intentAngleDegrees = 6f,
            float intentMinimumTurnDegrees = 3f,
            float intentMemorySeconds = 0.2f,
            float intentSwitchDelay = 0.04f)
        {
            PunchPreviewOrigin = new float3(origin.x, origin.y, origin.z);
            PunchPreviewDirection = new float3(direction.x, direction.y, direction.z);
            PunchPreviewRadius = Mathf.Max(0f, radius);
            PunchPreviewRange = Mathf.Max(0f, range);
            PunchPreviewLength = Mathf.Max(0f, previewLength);
            CollisionPreviewLength = Mathf.Max(0f, collisionPreviewLength);
            CollisionPredictionDistance = Mathf.Max(0f, collisionPredictionDistance);
            PunchPreviewStrength = Mathf.Max(0f, previewStrength);
            PunchPreviewDamage = Mathf.Max(0f, previewDamage);
            UseDottedTrajectory = useDottedTrajectory;
            TrajectoryRenderToFirstContact = trajectoryRenderToFirstContact;
            TrajectoryMaximumSeconds = Mathf.Clamp(trajectoryMaximumSeconds, .5f, 20f);
            TrajectorySteps = Mathf.Clamp(trajectorySteps, 16, 400);
            PunchPreviewReleaseAngleDegrees = Mathf.Max(aimAssistMaximumAngleDegrees, releaseAngleDegrees);
            PunchPreviewSwitchDelay = Mathf.Max(0f, switchDelay);
            PunchPreviewDistanceWeight = Mathf.Clamp01(distanceWeight);
            PunchPreviewSwitchScoreMargin = Mathf.Max(0f, switchScoreMargin);
            PunchPreviewIntentAngleDegrees = Mathf.Clamp(intentAngleDegrees, 0f, aimAssistMaximumAngleDegrees);
            PunchPreviewIntentMinimumTurnDegrees = Mathf.Max(0f, intentMinimumTurnDegrees);
            PunchPreviewIntentMemorySeconds = Mathf.Max(0f, intentMemorySeconds);
            PunchPreviewIntentSwitchDelay = Mathf.Clamp(intentSwitchDelay, 0f, PunchPreviewSwitchDelay);
            PunchPreviewPositionWeight = Mathf.Clamp01(pushDirectionPositionWeight);
            PunchPreviewAimAssistRange = Mathf.Max(0f, aimAssistRange);
            PunchPreviewAimAssistMaximumAngleDegrees = Mathf.Clamp(aimAssistMaximumAngleDegrees, 0f, 180f);
            IsPunchPreviewAvailable = isActiveAndEnabled;
        }

        public void ClearPunchPreview()
        {
            AimInputResetSequence++;
            CollisionPreviewResetSequence++;
            IsPunchPreviewAvailable = false;
            BeginTrajectoryPreview();
        }

        public void BeginTrajectoryPreview(float groundHeight = 0f)
        {
            TrajectoryGroundHeight = groundHeight;
            TrajectoryPreviewRevision++;
            if (TrajectoryPreviewRevision == 0) TrajectoryPreviewRevision++;
            trajectoryPreviewSegments.Clear();
            trajectoryPreviewImpacts.Clear();
            trajectoryPreviewSurfaces.Clear();
        }

        public void AddTrajectoryPreview(float3 start, float3 end, bool isCollision = false, float opacity = 1f)
        {
            trajectoryPreviewSegments.Add(new TrajectoryPreviewSegment(start, end, isCollision, Mathf.Clamp01(opacity)));
        }

        public void AddDottedTrajectory(float3 start, float3 end, bool startsPath)
        {
            trajectoryPreviewSegments.Add(new TrajectoryPreviewSegment(start, end, isDotted: true, startsPath: startsPath));
        }

        public void AddTrajectoryImpact(float3 position, float3 direction, bool isLoveHeart = false)
        {
            // Co-punched sources can converge on the same contact. Keep its opacity uniform.
            foreach (var impact in trajectoryPreviewImpacts)
                if (math.distancesq(impact.Position, position) < .01f) return;
            trajectoryPreviewImpacts.Add(new TrajectoryPreviewImpact(position, direction, isLoveHeart));
        }

        /// <summary>
        /// Marks the current punch request as consumed by ECS bridge code.
        /// </summary>
        public void ClearPunch()
        {
            HasPendingPunch = false;
        }

        /// <summary>
        /// Receives an ECS enemy contact hit for MonoBehaviour-owned player systems.
        /// </summary>
        public bool EncounterVictory { get; set; }

        private uint? waveClearRestartSequence;
        internal bool WaveClearProtected => waveClearRestartSequence == UI.GameRestartRegistry.Sequence;
        internal void ProtectWaveClear() => waveClearRestartSequence = UI.GameRestartRegistry.Sequence;
        public void ReceiveEnemyContactHit(float damagePercent, float invincibilitySeconds, float3 pushImpulse)
        {
            if (EncounterVictory) return;
            EnemyContactHitReceived?.Invoke(
                Mathf.Clamp01(damagePercent),
                Mathf.Max(0f, invincibilitySeconds),
                new Vector3(pushImpulse.x, pushImpulse.y, pushImpulse.z));
        }

        /// <summary>Routes configured enemy damage through the existing player health and invulnerability path.</summary>
        public event Action<float, Vector3> WizardHitReceived;
        public event Action<float> TrailDamageReceived;
        public event Action<float, Vector3> LinkedPairDamageReceived;
        public void ReceiveLinkedPairDamage(float amount, Vector3 position)
        {
            if (!EncounterVictory) LinkedPairDamageReceived?.Invoke(amount, position);
        }
        public event Action<float, Vector3> DragonFlameReceived;
        public void ReceiveDragonFlame(float damage, float3 push) { if (!EncounterVictory) DragonFlameReceived?.Invoke(damage, push); }
        public event Action<float> GroundHazardDamageReceived;
        public void ReceiveGroundHazardDamage(float amount) { if (!EncounterVictory) GroundHazardDamageReceived?.Invoke(amount); }
        public void ReceiveTrailDamage(float amount) { if (!EncounterVictory) TrailDamageReceived?.Invoke(amount); }

        /// <summary>Delivers damage already gated by an individual ECS zone's target timer.</summary>
        public void ReceiveWizardHit(float amount, float3 impulse)
            { if (!EncounterVictory) WizardHitReceived?.Invoke(amount, new Vector3(impulse.x, impulse.y, impulse.z)); }

        public void ReceiveEnemyHit(float damageAmount, float invincibilitySeconds, float3 pushImpulse)
        {
            float damagePercent = MaxHealth <= 0f ? 0f : Mathf.Max(0f, damageAmount) / MaxHealth;
            ReceiveEnemyContactHit(damagePercent, invincibilitySeconds, pushImpulse);
        }

        /// <summary>Publishes a transient explosion presentation event without exposing enemy entities.</summary>
        public void ReceiveExplosion(float3 position, float radius, float duration, float sizeMultiplier)
        {
            ExplosionReceived?.Invoke(
                new Vector3(position.x, position.y, position.z),
                Mathf.Max(0f, radius),
                Mathf.Max(0.01f, duration),
                Mathf.Max(0f, sizeMultiplier));
        }
    }
}
