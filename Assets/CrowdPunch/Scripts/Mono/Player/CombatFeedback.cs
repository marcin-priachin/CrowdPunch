using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Presentation;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    /// <summary>Scene presentation endpoint. Owns bounded pools and consumes bridge/player events only.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class CombatFeedback : MonoBehaviour
    {
        private const float DashTakeoffIntensity = .9f;
        private const float DashTravelIntensity = .55f;
        private const float NearbyImpactRadius = 9f;
        private const float BossHapticMargin = 6f;
        private const float RecoveryDuration = .42f;
        private static readonly Color RecoveryColor = new Color32(90, 255, 142, 255);
        private readonly CombatHaptics haptics = new();

        private PlayerEcsBridge bridge;
        private PlayerHealth health;
        private PlayerController controller;
        private PlayerPunch punch;
        private PlayerPunchAnimation punchAnimation;
        private Transform playerHead, playerHips, punchKnuckle;
        private CombatFeedbackSettings settings;
        private CombatCameraFeedback cameraFeedback;
        private ImpactParticlePool particles;
        private ComicImpactPool comicImpacts;
        private LaunchDeparturePool launchDepartures;
        private PillarImpactParticles pillarImpacts;
        private RollingBossSpinEffect rollingSpin;
        private UnityEngine.Camera feedbackCamera;
        private DasherTelegraphParticlePool dasherTelegraphs;
        private LaunchedTrailPool trails;
        private PlayerDamageFlash flash;
        private ExplosionFeedback explosions;
        private Material particleMaterial, flashMaterial;
        private Transform poolRoot;
        private float flashRemaining, dashRemaining, recoveryRemaining;
        private Vector3 dashDirection;
        private bool dashEndPending;
        private bool dinoDashing, dinoDustRight;
        private Vector3 lastDinoDashPosition;
        private float nextDinoDashEffect;
        private double nextCameraTime, nextExceptionalTime, nextExplosionCameraTime, nextDamageTime;
        private uint restart, observedPunch;
        private uint? displayedPunch;
        private CombatVfxLibrary vfxLibrary;
        private bool bound;

#if UNITY_EDITOR
        internal ComicImpactPool PreviewImpacts => comicImpacts;
        internal ImpactParticlePool PreviewParticles => particles;
#endif

        public void Configure(PlayerEcsBridge player, CombatFeedbackSettings configuration)
        {
            if (bound || player == null || configuration == null) return;
            bridge = player;
            settings = configuration;
            vfxLibrary = Resources.Load<CombatVfxLibrary>("CombatVfxLibrary");
            bridge.FeedbackSettings = settings;
            health = player.GetComponent<PlayerHealth>();
            controller = player.GetComponent<PlayerController>();
            punch = player.GetComponent<PlayerPunch>();
            punchAnimation = player.GetComponentInChildren<PlayerPunchAnimation>(true);
            var animator = player.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.isHuman)
            {
                playerHead = animator.GetBoneTransform(HumanBodyBones.Head);
                playerHips = animator.GetBoneTransform(HumanBodyBones.Hips);
                punchKnuckle = PlayerPunchAnimation.ResolveStrikeAnchor(animator);
            }
            var camera = UnityEngine.Camera.main;
            feedbackCamera = camera;
            if (camera != null)
            {
                cameraFeedback = camera.GetComponent<CombatCameraFeedback>();
                if (cameraFeedback == null) cameraFeedback = camera.gameObject.AddComponent<CombatCameraFeedback>();
                cameraFeedback.Configure(settings);
            }
            poolRoot = new GameObject("Combat feedback pool").transform;
            poolRoot.SetParent(transform, false);
            particleMaterial = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            flashMaterial = new Material(Resources.Load<Shader>("Shaders/ExplosionFeedback"));
            particles = new ImpactParticlePool(poolRoot, settings, particleMaterial);
            comicImpacts = new ComicImpactPool(poolRoot, settings, particleMaterial, punchKnuckle);
            launchDepartures = new LaunchDeparturePool(poolRoot, settings, particleMaterial);
            pillarImpacts = new PillarImpactParticles(poolRoot, settings, particleMaterial);
            dasherTelegraphs = new DasherTelegraphParticlePool(poolRoot, settings, particleMaterial);
            trails = new LaunchedTrailPool(poolRoot, settings, particleMaterial);
            flash = new PlayerDamageFlash(player.transform, flashMaterial);
            bridge.ImpactReceived += OnImpact;
            bridge.PresentationFinished += DrawImpacts;
            bridge.ExplosionReceived += OnExplosion;
            bridge.PillarImpactReceived += OnPillarImpact;
            bridge.GatekeeperStrikeReceived += OnGatekeeperStrike;
            bridge.BossAttackReceived += OnBossAttack;
            bridge.RollingBossSpinReceived += OnRollingBossSpin;
            bridge.DinoDashReceived += OnDinoDash;
            bridge.LaunchReceived += OnLaunch;
            bridge.PunchApproachApplied += OnPunchApproach;
            bridge.PunchResolved += OnPunchResolved;
            bridge.TrailsBegan += trails.Begin;
            bridge.TrailReceived += trails.Show;
            bridge.TrailsEnded += trails.End;
            bridge.DasherTelegraphsBegan += dasherTelegraphs.Begin;
            bridge.DasherTelegraphReceived += dasherTelegraphs.Show;
            bridge.DasherTelegraphsEnded += dasherTelegraphs.End;
            if (health != null)
            {
                health.DamageAccepted += OnDamage;
                health.Restored += OnRecovery;
            }
            if (controller != null)
            {
                controller.DashStarted += OnDashStart;
                controller.DashEnded += OnDashEnd;
            }
            if (punch != null) punch.PunchStateReset += ResetFeedback;
            observedPunch = bridge.PunchSequence;
            bound = true;
        }

        private void OnPunchApproach(Vector3 displacement)
        {
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended || !bridge.gameObject.activeInHierarchy) return;
            float distance = displacement.magnitude;
            if (distance <= 0f) return;

            Vector3 backward = -displacement / distance;
            Vector3 end = bridge.Position;
            Vector3 start = end - displacement;
            const float fullWakeDistance = 1.5f;
            float scale = Mathf.Clamp01(distance / fullWakeDistance);
            // The dash's 200 ms travel streaks play for 280 ms on a punch approach.
            const float playbackSpeed = .20f / .28f;
            particles.Show(CombatImpactKind.DashStart, start, backward, DashTakeoffIntensity, scale, playbackSpeed);
            particles.Show(CombatImpactKind.DashMove, Vector3.Lerp(start, end, .5f), backward, DashTravelIntensity, scale, playbackSpeed);
            particles.Show(CombatImpactKind.DashEnd, end, backward, DashTravelIntensity, scale, playbackSpeed);
        }

        private void OnPunchResolved(uint sequence, bool hit, bool hitEnemyBody)
        {
            if (!isActiveAndEnabled || sequence != bridge.PunchSequence || sequence == observedPunch) return;
            observedPunch = sequence;
            if (!hit || FeedbackTimeController.IsSuspended || !bridge.gameObject.activeInHierarchy) return;
            haptics.Request(CombatHapticCue.Punch);
            punchAnimation?.ConfirmContactPose();
            cameraFeedback?.Impulse(bridge.PunchDirection, settings.PunchKick, 1f);
            FeedbackTimeController.Freeze(settings.PunchHitStop);
        }
        private void OnPillarImpact(Vector3 position, Vector3 direction, float width, float length, bool bossHit)
        {
            bool resolvingClear = FeedbackTimeController.IsLevelClear && !FeedbackTimeController.IsTransitioning;
            if (!isActiveAndEnabled || (FeedbackTimeController.IsSuspended && !resolvingClear)
                || !bridge.gameObject.activeInHierarchy) return;
            pillarImpacts?.Show(position, direction, width, length, bossHit);
            haptics.Request(bossHit ? CombatHapticCue.BossDamage : CombatHapticCue.PillarLanding);
            if (bossHit || cameraFeedback == null) return;

            Vector3 fromHinge = Vector3.ProjectOnPlane((Vector3)bridge.Position - position, Vector3.up);
            Vector3 away = fromHinge - direction * Mathf.Clamp(Vector3.Dot(fromHinge, direction), 0f, length);
            float attenuation = 1f - Mathf.InverseLerp(width, Mathf.Max(width + 1f, settings.CameraImpactRange), away.magnitude);
            cameraFeedback.PillarLanding(Vector3.up + away.normalized * .24f, attenuation);
        }
        private void OnExplosion(Vector3 position, float radius, float duration, float sizeMultiplier)
        {
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended || !bridge.gameObject.activeInHierarchy) return;
            comicImpacts?.ShowBlast(position, radius);
            if (radius <= 0f) return;
            Vector3 away = Vector3.ProjectOnPlane(bridge.transform.position - position, Vector3.up);
            float range = Mathf.Min(settings.CameraImpactRange, Mathf.Max(radius * 3f, 6f));
            if (range <= 0f) return;
            float attenuation = 1f - Mathf.Clamp01(away.magnitude / range);
            if (attenuation >= .55f) haptics.Request(CombatHapticCue.Blast);
            double now = Time.unscaledTimeAsDouble;
            if (cameraFeedback == null || settings.ExplosionKick <= 0f || attenuation <= 0f || now < nextExplosionCameraTime)
                return;
            Vector3 direction = away.normalized + Vector3.up * .45f;
            cameraFeedback.Impulse(direction, settings.ExplosionKick * attenuation, attenuation);
            nextExplosionCameraTime = now + settings.CollisionCameraInterval;
        }

        private void OnGatekeeperStrike(BossAttack attack, Vector3 position, Vector3 direction, bool contact)
        {
            if (!isActiveAndEnabled || cameraFeedback == null || FeedbackTimeController.IsSuspended
                || !bridge.gameObject.activeInHierarchy) return;
            bool slam = attack == BossAttack.Slam;
            Vector3 away = Vector3.ProjectOnPlane((Vector3)bridge.Position - position, Vector3.up);
            float range = settings.CameraImpactRange * (slam ? 1f : .76f);
            float attenuation = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, Mathf.Max(3f, range), away.magnitude));
            if (attenuation <= 0f) return;

            Vector3 axis = slam ? Vector3.up + away.normalized * .24f : direction + Vector3.up * .32f;
            float strength = slam ? .60f : attack == BossAttack.Lunge ? .44f : .35f;
            float trauma = slam ? 1.55f : attack == BossAttack.Lunge ? 1.12f : .93f;
            float weight = attenuation * (slam || contact ? 1f : .62f);
            cameraFeedback.Impulse(axis, strength * weight, trauma * weight);
        }

        private void OnBossAttack(Vector3 position, float width, Vector3 direction, float length)
        {
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended || !bridge.gameObject.activeInHierarchy) return;

            Vector3 offset = (Vector3)bridge.Position - position;
            offset.y = 0f;
            if (length > 0f)
            {
                float along = Vector3.Dot(offset, direction);
                float across = Vector3.Dot(offset, Vector3.Cross(Vector3.up, direction));
                offset = new Vector3(Mathf.Max(0f, Mathf.Abs(along) - length * .5f), 0f,
                    Mathf.Max(0f, Mathf.Abs(across) - width * .5f));
                width = 0f;
            }
            float range = width + BossHapticMargin;
            if (offset.sqrMagnitude <= range * range) haptics.Request(CombatHapticCue.BossAttack);
        }

        private void OnRollingBossSpin(Vector3 groundPosition, Vector3 direction, float radius)
        {
            if (radius <= 0f || !isActiveAndEnabled || !bridge.gameObject.activeInHierarchy
                || FeedbackTimeController.IsSuspended)
            {
                rollingSpin?.Hide();
                return;
            }
            rollingSpin ??= new RollingBossSpinEffect(poolRoot, particleMaterial);
            rollingSpin.Show(groundPosition, direction, radius, Time.deltaTime);
        }

        private void OnDinoDash(Vector3 ground, Vector3 direction, float radius)
        {
            if (radius <= 0f || !isActiveAndEnabled || !bridge.gameObject.activeInHierarchy
                || FeedbackTimeController.IsSuspended)
            {
                dinoDashing = false;
                return;
            }

            bool takeoff = !dinoDashing;
            if (!takeoff && (Time.time < nextDinoDashEffect
                || (ground - lastDinoDashPosition).sqrMagnitude < radius * radius * .55f)) return;

            dinoDashing = true;
            lastDinoDashPosition = ground;
            bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            nextDinoDashEffect = Time.time + (reduced ? .18f : .095f);
            Vector3 side = Vector3.Cross(Vector3.up, direction) * (dinoDustRight ? 1f : -1f);
            dinoDustRight = !dinoDustRight;

            Vector3 wake = ground - direction * (radius * .48f);
            if (takeoff || !reduced)
                comicImpacts.Show(CombatImpactKind.PillarDust, wake + side * (radius * .35f),
                    -direction + side * .45f, .9f, sizeMultiplier: radius * (takeoff ? .86f : .57f));
            if (takeoff && !reduced)
                comicImpacts.Show(CombatImpactKind.PillarDust, wake - side * (radius * .35f),
                    -direction - side * .45f, .85f, sizeMultiplier: radius * .76f);

            Vector3 flank = ground + Vector3.up * (radius * .69f);
            comicImpacts.Show(CombatImpactKind.DinoDashStreaks, flank + side * (radius * .72f),
                direction, 1f, sizeMultiplier: radius * .70f);
            if (!reduced)
                comicImpacts.Show(CombatImpactKind.DinoDashStreaks, flank - side * (radius * .83f),
                    direction, 1f, sizeMultiplier: radius * .64f);
        }

        private void OnImpact(CombatFeedbackMessage message)
        {
            bool objectImpact = message.Kind == CombatImpactKind.InteractiveObject;
            bool defeatDust = message.Kind == CombatImpactKind.DefeatDust;
            bool bossHit = message.Kind is CombatImpactKind.BossHit or CombatImpactKind.OrbReturnHit;
            bool beamHit = message.Kind == CombatImpactKind.MushroomBeamHit;
            bool resolvingClear = (objectImpact || defeatDust || bossHit || beamHit) && FeedbackTimeController.AllowsLaunchTrails;
            if (!isActiveAndEnabled || (FeedbackTimeController.IsSuspended && !resolvingClear)
                || !bridge.gameObject.activeInHierarchy) return;
            if (message.Kind == CombatImpactKind.Punch)
            {
                if (displayedPunch == bridge.PunchSequence) return;
                displayedPunch = bridge.PunchSequence;
                // This contact is a fallback for models without an animated fist.
                comicImpacts.Show(CombatImpactKind.Punch, message.Position + Vector3.up * .65f,
                    message.Direction, message.Intensity,
                    preserveDuringClear: Levels.GauntletCompletionRegistry.ReportFrame == Time.frameCount);
                return;
            }
            if (beamHit)
            {
                Color tint = message.PlayerOwned ? CombatOwnershipTint.PlayerProjectileColor(vfxLibrary)
                    : ProjectileVfxPresentation.NormalMushroomBeamColor;
                comicImpacts.Show(message.Kind, message.Position, message.Direction, message.Intensity,
                    preserveDuringClear: true, tint: tint);
                return;
            }
            if (message.Kind == CombatImpactKind.PunchBlocked)
            {
                Vector3 contact = message.Position;
                if (feedbackCamera != null && playerHead != null && playerHips != null)
                    contact += ComicImpactPool.PunchFlashOffset(feedbackCamera, contact, playerHead.position, playerHips.position);
                comicImpacts.Show(message.Kind, contact, message.Direction, message.Intensity);
                return;
            }
            if (message.Kind == CombatImpactKind.OrbBossContact)
            {
                haptics.Request(CombatHapticCue.ObjectiveImpact);
                return;
            }
            if (message.Kind == CombatImpactKind.OrbReturnHit)
                haptics.Request(CombatHapticCue.BossDamage);
            else if (bossHit || (objectImpact && (message.PlayerOwned || IsNearbyImpact(message.Position))))
                haptics.Request(CombatHapticCue.ObjectiveImpact);
            else if (message.Kind == CombatImpactKind.EnemyCollision && (message.PlayerOwned || IsNearbyImpact(message.Position)))
                haptics.Request(CombatHapticCue.CrowdImpact);
            if (bossHit)
            {
                comicImpacts.Show(message.Kind, message.Position, message.Direction, message.Intensity,
                    preserveDuringClear: true, sizeMultiplier: message.Kind == CombatImpactKind.BossHit ? 2.15f : 1.45f);
                return;
            }
            if (message.Kind is CombatImpactKind.OrbBlinkDeparture or CombatImpactKind.OrbBlinkArrival)
            {
                comicImpacts.Show(message.Kind, message.Position + Vector3.up * .32f, Vector3.up,
                    message.Intensity, sizeMultiplier: 1.55f);
                return;
            }
            if (defeatDust)
            {
                comicImpacts.Show(message.Kind, message.Position, Vector3.zero, message.Intensity, preserveDuringClear: true);
                return;
            }
            if (message.Kind is CombatImpactKind.EnemyDefeat or CombatImpactKind.Landing)
            {
                Vector3 origin = message.Kind == CombatImpactKind.EnemyDefeat ? message.Position + Vector3.up * .55f : message.Position;
                comicImpacts.Show(message.Kind, origin, Vector3.zero, 1f);
                return;
            }
            CombatImpactKind visualKind = objectImpact ? CombatImpactKind.EnemyCollision : message.Kind;
            bool finishingContact = Levels.GauntletCompletionRegistry.ReportFrame == Time.frameCount
                && message.PlayerOwned && message.Kind == CombatImpactKind.EnemyCollision;
            particles.Show(visualKind, message.Position, message.Direction, message.Intensity,
                preserveDuringClear: objectImpact || finishingContact);
            comicImpacts.Show(visualKind, message.Position, message.Direction, message.Intensity,
                brightFlash: true, playerChainDepth: message.PlayerOwned ? message.ChainDepth : 0,
                preserveDuringClear: objectImpact || finishingContact);
            if (message.Kind != CombatImpactKind.EnemyCollision || cameraFeedback == null) return;
            float distance = Vector3.Distance(message.Position, bridge.transform.position);
            float attenuation = Mathf.Clamp01(1f - distance / Mathf.Max(1f, settings.CameraImpactRange));
            bool exceptional = message.PlayerOwned && message.ChainDepth >= settings.ExceptionalChainDepth
                && message.Intensity >= settings.CollisionCameraThreshold && Time.unscaledTimeAsDouble >= nextExceptionalTime;
            if (exceptional && attenuation > 0f)
            {
                nextExceptionalTime = Time.unscaledTimeAsDouble + settings.ExceptionalCooldown;
                cameraFeedback.Impulse(message.Direction, settings.ExceptionalKick * attenuation, message.Intensity);
                if (settings.ExceptionalSlowMotion) FeedbackTimeController.Slow(settings.SlowMotionScale, settings.SlowMotionDuration);
            }
            else if (message.Intensity >= settings.CollisionCameraThreshold && Time.unscaledTimeAsDouble >= nextCameraTime)
                cameraFeedback.Impulse(message.Direction, settings.CollisionKick * message.Intensity * attenuation, message.Intensity * attenuation);
            else return;
            nextCameraTime = Time.unscaledTimeAsDouble + settings.CollisionCameraInterval;
        }

        private bool IsNearbyImpact(Vector3 position)
        {
            Vector3 offset = (Vector3)bridge.Position - position;
            offset.y = 0f;
            return offset.sqrMagnitude <= NearbyImpactRadius * NearbyImpactRadius;
        }

        private void OnLaunch(Vector3 position, Vector3 direction, Vector3 size)
        {
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended || !bridge.gameObject.activeInHierarchy) return;
            if (settings.LaunchDeparturePuff) launchDepartures?.Show(position, direction, size);
        }
        private void OnRecovery(float amount)
        {
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended || !bridge.gameObject.activeInHierarchy ||
                settings.UseReducedFlashes) return;
            flashRemaining = 0f;
            recoveryRemaining = RecoveryDuration;
            flash.Show(RecoveryColor, .85f);
        }

        private void OnDamage(Vector3 impulse)
        {
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended || !bridge.gameObject.activeInHierarchy) return;
            recoveryRemaining = 0f;
            Vector3 direction = impulse.sqrMagnitude > .001f ? impulse.normalized : -bridge.transform.forward;
            // Repeated hazard ticks still deal damage; their strongest feedback cannot prolong a freeze.
            if (Time.unscaledTimeAsDouble < nextDamageTime) return;
            nextDamageTime = Time.unscaledTimeAsDouble + .25;
            haptics.Request(CombatHapticCue.Damage);
            Vector3 contact = bridge.transform.position - direction * bridge.Radius + Vector3.up * .65f;
            particles.Show(CombatImpactKind.PlayerDamage, contact, -direction, 1f);
            comicImpacts.Show(CombatImpactKind.PlayerDamage, contact, direction, 1f);
            cameraFeedback?.Impulse(direction, settings.DamageKick, 1.4f);
            FeedbackTimeController.Freeze(settings.DamageHitStop);
            if (!settings.UseReducedFlashes)
            {
                flashRemaining = settings.FlashDuration;
                flash.Show(settings.PlayerFlashColor, settings.PlayerFlashIntensity);
            }
        }
        private void OnDashStart()
        {
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended) return;
            haptics.Request(CombatHapticCue.Dash);
            dashDirection = controller.DashDirection;
            dashEndPending = false;
            dashRemaining = settings.DashMovementInterval;
            if (cameraFeedback != null)
            {
                cameraFeedback.Dashing = true;
                cameraFeedback.DashTug(-dashDirection);
            }
            particles.Show(CombatImpactKind.DashStart, bridge.transform.position, -dashDirection, DashTakeoffIntensity);
        }
        private void OnDashEnd()
        {
            if (!isActiveAndEnabled) return;
            if (cameraFeedback != null) cameraFeedback.Dashing = false;
            // The controller ends its timer before applying the last displacement.
            // Present the stop puff after movement/collision resolution in LateUpdate.
            dashEndPending = bridge.gameObject.activeInHierarchy && !FeedbackTimeController.IsSuspended;
        }
        private void Update()
        {
            if (!bound || bridge == null || flash == null) return;
            bool restarted = restart != GameRestartRegistry.Sequence;
            if (restarted || FeedbackTimeController.IsSuspended)
            {
                restart = GameRestartRegistry.Sequence;
                ResetFeedback(preserveClearEffects: !restarted && FeedbackTimeController.AllowsLaunchTrails);
                return;
            }
            if (cameraFeedback != null) cameraFeedback.Dashing = controller != null && controller.isActiveAndEnabled && controller.IsDashing;
            flashRemaining -= Time.unscaledDeltaTime;
            recoveryRemaining -= Time.unscaledDeltaTime;
            if (settings.UseReducedFlashes || !bridge.gameObject.activeInHierarchy) flash.Clear();
            else if (recoveryRemaining > 0f)
                flash.Show(RecoveryColor, .85f * Mathf.SmoothStep(0f, 1f, recoveryRemaining / RecoveryDuration));
            else if (flashRemaining <= 0f) flash.Clear();
            else flash.Show(settings.PlayerFlashColor, settings.PlayerFlashIntensity * flashRemaining / Mathf.Max(.001f, settings.FlashDuration));
        }
        private void LateUpdate()
        {
            if (!bound) return;
            if (feedbackCamera == null) feedbackCamera = UnityEngine.Camera.main;
            if (bridge != null && bridge.gameObject.activeInHierarchy && !FeedbackTimeController.IsSuspended)
            {
                haptics.PlayPending();
                ShowDashParticles();
            }
            else if (bridge != null && bridge.gameObject.activeInHierarchy && CanFinishObjectiveHaptics)
            {
                haptics.Stop(keepObjectiveImpact: true);
                haptics.PlayPending();
            }
            else haptics.Stop();
            launchDepartures?.Tick(Time.unscaledDeltaTime, feedbackCamera);
            pillarImpacts?.Tick(Time.unscaledDeltaTime, feedbackCamera);
        }

        private void DrawImpacts() => comicImpacts?.Tick(Time.unscaledDeltaTime, feedbackCamera);

        private void ShowDashParticles()
        {
            if (dashEndPending)
            {
                dashEndPending = false;
                particles.Show(CombatImpactKind.DashEnd, bridge.transform.position, -dashDirection, DashTakeoffIntensity);
            }
            if (controller != null && controller.isActiveAndEnabled && controller.IsDashing && Time.deltaTime > 0f
                && controller.LocomotionVelocity.sqrMagnitude > .0025f)
            {
                dashRemaining -= Time.deltaTime;
                if (dashRemaining <= 0f)
                {
                    dashRemaining = settings.DashMovementInterval;
                    particles.Show(CombatImpactKind.DashMove, bridge.transform.position,
                        -dashDirection, DashTravelIntensity);
                }
            }
        }
        public void ResetFeedback() => ResetFeedback(preserveClearEffects: false);

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) haptics.Stop();
        }

        private void ResetFeedback(bool preserveClearEffects)
        {
            haptics.Stop(keepObjectiveImpact: preserveClearEffects && CanFinishObjectiveHaptics);
            if (bridge != null) observedPunch = bridge.PunchSequence;
            if (explosions == null && bridge != null) explosions = bridge.GetComponent<ExplosionFeedback>();
            explosions?.Clear();
            flashRemaining = dashRemaining = recoveryRemaining = 0f;
            dashEndPending = false;
            dashDirection = Vector3.zero;
            nextCameraTime = nextExceptionalTime = nextExplosionCameraTime = nextDamageTime = 0;
            particles?.Clear(preserveClearEffects);
            comicImpacts?.Clear(preserveClearEffects);
            dasherTelegraphs?.Clear();
            rollingSpin?.Clear();
            dinoDashing = false;
            flash?.Clear();
            launchDepartures?.Clear();
            if (!preserveClearEffects)
            {
                trails?.Clear();
                pillarImpacts?.Clear();
            }
            if (cameraFeedback != null)
            {
                cameraFeedback.Dashing = false;
                if (!preserveClearEffects || !cameraFeedback.HasPillarLandingShake) cameraFeedback.ResetFeedback();
            }
            FeedbackTimeController.CancelEffects();
        }

        private static bool CanFinishObjectiveHaptics => FeedbackTimeController.IsLevelClearSlowMotion
            && FeedbackTimeController.AllowsLaunchTrails && !FeedbackTimeController.IsPaused;
        private void OnEnable()
        {
            // Unity retains object references during script reload but not the managed pools.
            if (bridge != null && settings != null && particles == null)
            {
                bound = false;
                if (poolRoot != null) Destroy(poolRoot.gameObject);
                if (particleMaterial != null) Destroy(particleMaterial);
                if (flashMaterial != null) Destroy(flashMaterial);
                Configure(bridge, settings);
            }
            else if (bound && bridge != null)
            {
                bridge.FeedbackSettings = settings;
                if (comicImpacts == null) comicImpacts = new ComicImpactPool(poolRoot, settings, particleMaterial, punchKnuckle);
                if (launchDepartures == null) launchDepartures = new LaunchDeparturePool(poolRoot, settings, particleMaterial);
                if (pillarImpacts == null) pillarImpacts = new PillarImpactParticles(poolRoot, settings, particleMaterial);
            }
        }
        private void OnDisable()
        {
            if (bridge != null) bridge.FeedbackSettings = null;
            ResetFeedback();
            comicImpacts?.Dispose();
            comicImpacts = null;
            launchDepartures?.Dispose();
            launchDepartures = null;
            pillarImpacts?.Dispose();
            pillarImpacts = null;
            rollingSpin?.Dispose();
            rollingSpin = null;
        }
        private void OnDestroy()
        {
            ResetFeedback();
            if (bridge != null)
            {
                bridge.ImpactReceived -= OnImpact;
                bridge.PresentationFinished -= DrawImpacts;
                bridge.ExplosionReceived -= OnExplosion;
                bridge.PillarImpactReceived -= OnPillarImpact;
                bridge.GatekeeperStrikeReceived -= OnGatekeeperStrike;
                bridge.BossAttackReceived -= OnBossAttack;
                bridge.RollingBossSpinReceived -= OnRollingBossSpin;
                bridge.DinoDashReceived -= OnDinoDash;
                bridge.LaunchReceived -= OnLaunch;
                bridge.PunchApproachApplied -= OnPunchApproach;
                bridge.PunchResolved -= OnPunchResolved;
                if (trails != null) { bridge.TrailsBegan -= trails.Begin; bridge.TrailReceived -= trails.Show; bridge.TrailsEnded -= trails.End; }
                if (dasherTelegraphs != null)
                {
                    bridge.DasherTelegraphsBegan -= dasherTelegraphs.Begin;
                    bridge.DasherTelegraphReceived -= dasherTelegraphs.Show;
                    bridge.DasherTelegraphsEnded -= dasherTelegraphs.End;
                }
                bridge.FeedbackSettings = null;
            }
            if (health != null)
            {
                health.DamageAccepted -= OnDamage;
                health.Restored -= OnRecovery;
            }
            if (controller != null)
            {
                controller.DashStarted -= OnDashStart;
                controller.DashEnded -= OnDashEnd;
            }
            if (punch != null) punch.PunchStateReset -= ResetFeedback;
            if (particleMaterial != null) Destroy(particleMaterial);
            if (flashMaterial != null) Destroy(flashMaterial);
            comicImpacts?.Dispose();
            launchDepartures?.Dispose();
            pillarImpacts?.Dispose();
            if (poolRoot != null) Destroy(poolRoot.gameObject);
            trails?.Dispose();
        }
    }
}
