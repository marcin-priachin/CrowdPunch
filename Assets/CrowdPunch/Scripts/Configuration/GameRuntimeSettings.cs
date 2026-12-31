using UnityEngine;
using UnityEngine.Serialization;
using CrowdPunch.Components;

namespace CrowdPunch.Configuration
{
    public enum ControllerInputMode { Automatic, ForceUnity, ForceSteam }

    /// <summary>Reusable match bootstrap and enemy-launch tuning.</summary>
    [CreateAssetMenu(fileName = "GameRuntimeSettings", menuName = "Crowd Punch/Game Runtime Settings")]
    public sealed class GameRuntimeSettings : ScriptableObject
    {
        [SerializeField] private bool startRunning = true;
        [Header("Input")]
        [Tooltip("Automatic uses available Steam action layouts. Force Steam loads the bundled manifest for local testing. Force Unity skips native actions. Restart after changing.")]
        [SerializeField] private ControllerInputMode controllerInput;
        internal ControllerInputMode ControllerInput => controllerInput;
        [Header("Debugging")]
        [Tooltip("Enable before launch in the Editor or a development build. F7 opens the panel in an isolated campaign without Steam awards.")]
        [SerializeField] private bool enableDebugPanel;
        [Header("Level Clear Presentation")]
        [Tooltip("Real-time seconds between clearing a gauntlet and opening its results. Zero opens them immediately.")]
        [SerializeField, Min(0f)] private float gauntletEndScreenDelaySeconds;
        [Tooltip("Real-time seconds between completing an objective and opening its results. Zero opens them immediately.")]
        [SerializeField, Min(0f)] private float objectiveEndScreenDelaySeconds;
        [Tooltip("Real-time seconds between defeating a boss and opening its results. Zero opens them immediately.")]
        [SerializeField, Min(0f)] private float bossEndScreenDelaySeconds;
        [Tooltip("Real-time seconds of slow motion before the results pause. Zero skips the slowdown.")]
        [SerializeField, Min(0f)] private float levelClearSlowSeconds = 1.25f;
        [Tooltip("Fraction of normal gameplay speed during the clear shot.")]
        [SerializeField, Range(.05f, 1f)] private float levelClearTimeScale = .25f;
        [SerializeField] private bool levelClearCameraEnabled = true;
        [Tooltip("Orbit the finishing subject at the configured shot distance to bring the player into the exposed arena.")]
        [SerializeField] private bool levelClearCameraIncludePlayer;
        [Tooltip("Real-time seconds for the camera to ease into the clear shot. Zero cuts immediately.")]
        [SerializeField, Min(0f)] private float levelClearCameraBlendSeconds = .45f;
        [Tooltip("Clear shot distance relative to the regular gameplay camera offset.")]
        [SerializeField, Min(.1f)] private float levelClearCameraDistance = .9f;
        [Tooltip("Real-time smoothing for a moving subject during the shot. Zero follows immediately.")]
        [SerializeField, Min(0f)] private float levelClearCameraTrackingSeconds = .06f;
        [Tooltip("Horizontal position within the exposed arena area, and vertical position within the viewport, measured from the bottom.")]
        [SerializeField] private Vector2 levelClearCameraFraming = new Vector2(.5f, .55f);
        [Tooltip("Vertical framing offset in world metres above the finishing subject's origin.")]
        [SerializeField] private float levelClearCameraSubjectHeight = 1f;
        [Header("Player")]
        [Tooltip("Allow player-colored projectiles, beams, trails, spore zones, flames and tethers to hurt the player.")]
        [SerializeField] private bool playerOwnedAttacksDamagePlayer;
        [Header("Destructible Objectives")]
        [Tooltip("Gameplay seconds of invincibility after a damaging hit to a gate, rotating-cover target, shell or core. Zero disables it.")]
        [SerializeField, Min(0f)] private float objectiveHitInvincibilitySeconds = ObjectiveDamageSettings.DefaultHitInvincibilitySeconds;
        [Header("Baseline Crowd Tactics (Provisional)")]
        [Tooltip("Regional engages nearby groups; Whole Arena involves every eligible Baseline. Settings are baked: restart/rebake after editing.")]
        [SerializeField] private CrowdParticipation crowdParticipation = CrowdParticipation.Regional;
        [SerializeField, Range(0f, 1f)] private float pursuitShare = 0.6f;
        [Tooltip("Regional participation radius in metres. The closest participating Baselines form the pursuit group.")]
        [SerializeField, Min(0f)] private float crowdEngagementRadius = 45f;
        [Tooltip("Extra distance engaged enemies may travel before returning to reserve at the next plan.")]
        [SerializeField, Min(0f)] private float crowdDisengagementMargin = 10f;
        [SerializeField, Min(0f)] private float interceptionPredictionSeconds = 1.25f;
        [Tooltip("Caps prediction from fast movement, including dashes, in metres.")]
        [SerializeField, Min(0f)] private float maximumInterceptionPredictionDistance = 16f;
        [SerializeField, Min(0f)] private float interceptionFlankDistance = 10f;
        [Tooltip("Seconds to commit to fixed flank/interception destinations before closing in. No continuous retargeting.")]
        [SerializeField, Min(0.1f)] private float interceptionCommitmentSeconds = 4f;
        [Tooltip("Minimum closing-in period before the next crowd plan; opened gaps are not immediately refilled.")]
        [SerializeField, Min(0.1f)] private float interceptionCloseInSeconds = 2f;
        [SerializeField, Min(0f)] private float crowdGroupRadius = 4f;
        [Tooltip("Number of concentrated reserve areas across each arena/room.")]
        [SerializeField, Min(1)] private int reserveGroupCount = 6;
        [Tooltip("Smaller populations pursue together instead of producing ineffective interception groups.")]
        [SerializeField, Min(1)] private int minimumInterceptionGroupSize = 4;
        [Header("Baseline Direct Contact Pursuit")]
        [Tooltip("Inclusive minimum/maximum number of Baselines that pursue the player directly between contact attempts. Set both to zero to disable this extra pressure.")]
        [SerializeField, Min(0)] private int minimumDirectContactPursuers = 2;
        [SerializeField, Min(0)] private int maximumDirectContactPursuers = 4;
        [Tooltip("Seconds between drawing a new count from the inclusive range. The closest eligible Baselines are selected continuously; distance changes and vacancies do not reroll the count.")]
        [SerializeField, Min(.1f)] private float directContactPursuerResampleSeconds = 3f;
        [Header("Baseline Surround Positions")]
        [Tooltip("Seconds between occupancy checks. Player movement and territory changes can refresh positions sooner.")]
        [SerializeField, Min(0.1f)] private float surroundReassignmentSeconds = .5f;
        [FormerlySerializedAs("surroundArrivalDistance")]
        [Tooltip("Player movement in metres that refreshes surround occupancy before the normal reassignment interval. This does not restrict contact attempts.")]
        [SerializeField, Min(0.1f)] private float surroundMovementRefreshDistance = 1.25f;
        [Header("Explosive Pressure (Provisional)")]
        [FormerlySerializedAs("maximumApproachingEnemies")]
        [Tooltip("Existing Explosive pressure limit outside contact range. Baselines do not use this cap.")]
        [SerializeField, Min(0)] private int maximumApproachingExplosives = 8;
        [Header("Crowd Physics")]
        [Tooltip("Use the planar solver for grounded crowds. Special physics steps use Unity Physics. Rebuild the subscene after editing.")]
        [SerializeField] private bool usePlanarCrowdPhysics = true;
        [Header("Arcade launch physics")]
        [SerializeField, Tooltip("Use finite first-contact commitment, pool-style transfers and mirrored banks.")]
        private bool arcadeFlight = true;
        [SerializeField, Range(0f, .5f), Tooltip("Fraction of the incoming normal speed kept by the source on a clean hit.")]
        private float launchRetention = .25f;
        [SerializeField, Range(.5f, 1f), Tooltip("Fraction of incoming normal speed passed to the struck enemy.")]
        private float launchTransfer = .90f;
        [SerializeField, Range(0f, 1f), Tooltip("Speed retained after a bank off a stationary arena wall.")]
        private float launchBank = .90f;
        [SerializeField, Min(0f), Tooltip("Horizontal speed lost each second during ordinary flight, in metres per second squared.")]
        private float launchDeceleration = 25f;
        [SerializeField, Range(0f, 1f), Tooltip("Walking velocity retained by the recipient during a fast, solid impact.")]
        private float launchWalkingInfluence = .25f;
        [SerializeField, Min(0f), Tooltip("Maximum enemy search distance after a fast ordinary bank or transfer. Additional range permits gentle steering only. Zero keeps the close search radius.")]
        private float launchGuidanceRange = 14f;
        [Header("Enemy Launch (Provisional)")]
        [Tooltip("Minimum solver-estimated contact impulse required for a launched enemy to launch another enemy.")]
        [SerializeField, Min(0f)] private float minimumPropagationImpulse = 1.5f;
        [Tooltip("How many ordinary enemy-to-enemy launches copy the hitter's current horizontal direction after a player punch. 0 keeps normal angles, 1 affects the first transfer, 2 the first two. Speed and later steering are unchanged.")]
        [SerializeField, Min(0)] private int launchDirectionInheritanceDepth = 0;
        [Tooltip("Search radius for follow-up targets after propagation or a player-owned ricochet. Set to 0 to preserve the physical outgoing direction.")]
        [SerializeField, Min(0f)] private float propagationAimCorrectionRadius = 6f;
        [Tooltip("Maximum horizontal homing turn rate, in degrees per second, while a launched enemy has an aim-assist or propagation target. Set to 0 to disable homing.")]
        [SerializeField, Min(0f)] private float launchHomingDegreesPerSecond = 45f;
        [SerializeField, Range(0f, 180f), Tooltip("Maximum correction from the outgoing direction for a chain or ricochet target. Zero disables correction.")]
        private float propagationAimMaximumAngleDegrees = 20f;
        [SerializeField, Min(0f), Tooltip("Maximum homing seconds per launch or assisted ricochet. Contact or obstruction ends the current window sooner. Zero disables homing.")]
        private float launchHomingDuration = 0.25f;
        [SerializeField, Range(0f, 180f), Tooltip("Drop homing when the target leaves this cone around current flight.")]
        private float launchHomingMaximumAngleDegrees = 20f;
        [SerializeField, Min(0f), Tooltip("Maximum movement prediction seconds for punch aim, homing and collision arrows. Zero disables lead.")]
        private float aimLeadSeconds = 0.2f;
        [SerializeField, Min(0f), Tooltip("Maximum predicted target displacement in world metres.")]
        private float aimLeadMaximumDistance = 2f;
        [Tooltip("Minimum solver-estimated contact impulse required for a launched enemy to damage another enemy.")]
        [SerializeField, Min(0f)] private float minimumDamageImpulse = 2f;
        [Tooltip("Fraction of the originating punch damage dealt at the minimum damaging impulse.")]
        [SerializeField, Min(0f)] private float baseCollisionDamageMultiplier = 0.25f;
        [SerializeField, Min(0f)] private float damageMultiplierPerExcessImpulse = 0.05f;
        [SerializeField, Min(0f)] private float maximumCollisionDamageMultiplier = 0.75f;
        [Tooltip("Fraction of launched-body damage prevented when the current launch is player-owned, including propagated chains. 0 = full damage, 1 = no damage. Elite and boss launches are unaffected.")]
        [SerializeField, Range(0f, 1f)] private float playerOwnedLaunchDamageReduction = 0.5f;
        [Tooltip("Maximum health points dealt to the player by one launched-body impact, after the player-owned damage reduction. Applies to every launch owner; does not limit enemy damage or explosion splash. 0 prevents launched-body damage to the player.")]
        [SerializeField, Min(0f)] private float maximumPlayerImpactDamage = 25f;
        [SerializeField, Min(0f)] private float usefulMomentumSpeed = 2f;
        [SerializeField, Min(0f)] private float lowMomentumPeriod = 0.25f;
        [SerializeField, Min(0f)] private float recoveryDuration = 0.6f;

        public bool StartRunning => startRunning;
        public bool EnableDebugPanel => enableDebugPanel && (Application.isEditor || Debug.isDebugBuild);
        public float GauntletEndScreenDelaySeconds => Mathf.Max(0f, gauntletEndScreenDelaySeconds);
        public float ObjectiveEndScreenDelaySeconds => Mathf.Max(0f, objectiveEndScreenDelaySeconds);
        public float BossEndScreenDelaySeconds => Mathf.Max(0f, bossEndScreenDelaySeconds);
        public float LevelClearSlowSeconds => Mathf.Max(0f, levelClearSlowSeconds);
        public float LevelClearTimeScale => Mathf.Clamp(levelClearTimeScale, .05f, 1f);
        public bool LevelClearCameraEnabled => levelClearCameraEnabled;
        public bool LevelClearCameraIncludePlayer => levelClearCameraIncludePlayer;
        public float LevelClearCameraBlendSeconds => Mathf.Max(0f, levelClearCameraBlendSeconds);
        public float LevelClearCameraDistance => Mathf.Max(.1f, levelClearCameraDistance);
        public float LevelClearCameraTrackingSeconds => Mathf.Max(0f, levelClearCameraTrackingSeconds);
        public Vector2 LevelClearCameraFraming => new Vector2(Mathf.Clamp01(levelClearCameraFraming.x), Mathf.Clamp01(levelClearCameraFraming.y));
        public float LevelClearCameraSubjectHeight => levelClearCameraSubjectHeight;
        public bool PlayerOwnedAttacksDamagePlayer => playerOwnedAttacksDamagePlayer;
        public float ObjectiveHitInvincibilitySeconds => Mathf.Max(0f, objectiveHitInvincibilitySeconds);
        public EnemyCrowdPressureSettings CrowdPressure => new EnemyCrowdPressureSettings
        {
            Participation = crowdParticipation,
            PursuitShare = Mathf.Clamp01(pursuitShare),
            EngagementRadius = Mathf.Max(0f, crowdEngagementRadius),
            DisengagementMargin = Mathf.Max(0f, crowdDisengagementMargin),
            PredictionSeconds = Mathf.Max(0f, interceptionPredictionSeconds),
            MaximumPredictionDistance = Mathf.Max(0f, maximumInterceptionPredictionDistance),
            FlankDistance = Mathf.Max(0f, interceptionFlankDistance),
            CommitmentSeconds = Mathf.Max(0.1f, interceptionCommitmentSeconds),
            CloseInSeconds = Mathf.Max(0.1f, interceptionCloseInSeconds),
            GroupRadius = Mathf.Max(0f, crowdGroupRadius),
            ReserveGroupCount = Mathf.Clamp(reserveGroupCount, 1, 32),
            MinimumInterceptionGroupSize = Mathf.Max(1, minimumInterceptionGroupSize),
            MaximumApproachingExplosives = Mathf.Max(0, maximumApproachingExplosives),
            SurroundReassignmentSeconds = Mathf.Max(.1f, surroundReassignmentSeconds),
            SurroundMovementRefreshDistance = Mathf.Max(.1f, surroundMovementRefreshDistance),
            MinimumDirectContactPursuers = Mathf.Max(0, minimumDirectContactPursuers),
            MaximumDirectContactPursuers = Mathf.Max(0, maximumDirectContactPursuers),
            DirectContactPursuerResampleSeconds = Mathf.Max(.1f, directContactPursuerResampleSeconds)
        };
        public bool UsePlanarCrowdPhysics => usePlanarCrowdPhysics;
        public ArcadeFlight Arcade => new ArcadeFlight
        {
            Enabled = arcadeFlight,
            Retain = Mathf.Clamp(launchRetention, 0f, .5f),
            Transfer = Mathf.Clamp(launchTransfer, .5f, 1f),
            Bank = Mathf.Clamp01(launchBank),
            Deceleration = Mathf.Max(0f, launchDeceleration),
            WalkingInfluence = Mathf.Clamp01(launchWalkingInfluence),
            GuidanceRange = Mathf.Max(0f, launchGuidanceRange)
        };
        public int LaunchDirectionInheritanceDepth => Mathf.Max(0, launchDirectionInheritanceDepth);
        public float MinimumPropagationImpulse => minimumPropagationImpulse;
        public float PropagationAimCorrectionRadius => propagationAimCorrectionRadius;
        public float LaunchHomingDegreesPerSecond => launchHomingDegreesPerSecond;
        public float PropagationAimMaximumAngleDegrees => propagationAimMaximumAngleDegrees;
        public float LaunchHomingDuration => launchHomingDuration;
        public float LaunchHomingMaximumAngleDegrees => launchHomingMaximumAngleDegrees;
        public float AimLeadSeconds => aimLeadSeconds;
        public float AimLeadMaximumDistance => aimLeadMaximumDistance;
        public float MinimumDamageImpulse => minimumDamageImpulse;
        public float BaseCollisionDamageMultiplier => baseCollisionDamageMultiplier;
        public float DamageMultiplierPerExcessImpulse => damageMultiplierPerExcessImpulse;
        public float MaximumCollisionDamageMultiplier => maximumCollisionDamageMultiplier;
        public float PlayerOwnedLaunchDamageReduction => Mathf.Clamp01(playerOwnedLaunchDamageReduction);
        public float MaximumPlayerImpactDamage => Mathf.Max(0f, maximumPlayerImpactDamage);
        public float UsefulMomentumSpeed => usefulMomentumSpeed;
        public float LowMomentumPeriod => lowMomentumPeriod;
        public float RecoveryDuration => recoveryDuration;
    }
}
