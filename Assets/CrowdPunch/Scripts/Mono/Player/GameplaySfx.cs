using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.UI;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(110)]
    public sealed class GameplaySfx : MonoBehaviour
    {
        private const float WorldRange = 30f;
        private const float CrowdImpactRange = 48f;
        private const float CrowdImpactFullVolumeRange = 8f;
        private readonly AudioSource[] worldVoices = new AudioSource[8];
        private readonly float[] worldPriorities = new float[8];
        private readonly AudioSource[] crowdVoices = new AudioSource[2];
        private AudioSource punchVoice, hurtVoice, dashVoice, clearVoice, failureVoice, projectileDischargeVoice;
        private AudioSource heartVoice;
        private WorldLoopAudioPool dasherRolls, wizardProjectiles, rollingBossRolls, flowerSporeEmissions, dragonFlames;
        private WorldLoopAudioPool finaleFlight, finaleWarning, fuses;
        private ExplosionAudio explosions;
        private GameplaySfxPlayback playback;
        private GoblinVoicePool troopers;
        private Vector3 interruptedRanger;
        private Transform audioCamera;
        private int nextCrowdVoice;
        private int accentSlot = -1;
        private double protectAccentUntil;
        private bool showingFailure;
        private AudioSource departureVoice, transferVoice;
        private int confirmedFrame = -1, departureFrame = -1, transferFrame = -1;
        private PlayerEcsBridge bridge;
        private PlayerController controller;
        private PlayerHealth health;
        private GauntletSequence levelSequence;
        private CombatFeedbackSettings feedback;
        private GameplaySfxProfile profile;
        private uint punchSequence, restart, observedClear;
        private double nextImpact, nextChain, nextHurt, nextLaunch;
        private CombatFeedbackMessage collision, chain, bank;
        private float collisionScore, chainScore, bankScore;
        private bool subscribed, suspended, finishing;
        private bool CanPlay => isActiveAndEnabled && bridge.isActiveAndEnabled && !FeedbackTimeController.IsSuspended;

        internal void Configure(PlayerEcsBridge player, CombatFeedbackSettings settings, GauntletSequence sequence)
        {
            if (bridge != null || player == null) return;
            var profiles = Resources.Load<GameplaySfxProfiles>("GameplaySfxProfiles");
            if (profiles == null || profiles.Default == null) return;
            profile = profiles.Default;
            playback = new GameplaySfxPlayback(profile);
            if (profile.Trooper?.Punch?.Length > 0)
                troopers = new GoblinVoicePool(playback, profile.Trooper, MakeVoice("Goblin voice", false),
                    MakeVoice("Goblin voice", false), MakeVoice("Goblin voice", false));
            bridge = player;
            levelSequence = sequence;
            controller = player.GetComponent<PlayerController>();
            health = player.GetComponent<PlayerHealth>();
            feedback = settings;
            bridge.GameplayAudio = this;
            punchVoice = MakeVoice("Punch SFX", false);
            hurtVoice = MakeVoice("Hurt SFX", false);
            heartVoice = MakeVoice("Love Heart SFX", false);
            dashVoice = MakeVoice("Dash SFX", false);
            clearVoice = MakeVoice("Level clear SFX", false);
            failureVoice = MakeVoice("Failure SFX", false);
            explosions = new ExplosionAudio(MakeVoice("Blast SFX", true), MakeVoice("Blast SFX", true),
                playback, profile.ExploderDetonation);
            if (profile.GoblinWizardProjectileDischarge?.Length > 0)
            {
                projectileDischargeVoice = MakeVoice("Wizard Projectile Discharge SFX", false);
                projectileDischargeVoice.priority = 80;
            }
            var camera = UnityEngine.Camera.main;
            audioCamera = camera != null ? camera.transform : null;
            var fuse = playback.Pick(profile.ExploderWarning);
            if (fuse != null)
                fuses = new WorldLoopAudioPool(transform, player.transform, audioCamera, fuse, "Fuse SFX", 2, 12f, 96);
            if (profile.DasherRollLoop != null)
                dasherRolls = new WorldLoopAudioPool(transform, player.transform, audioCamera, profile.DasherRollLoop,
                    "Dasher Roll SFX", 4, 36f, 112);
            if (profile.GoblinWizardProjectileLoop != null)
                wizardProjectiles = new WorldLoopAudioPool(transform, player.transform, audioCamera, profile.GoblinWizardProjectileLoop,
                    "Wizard Projectile SFX", 8, 48f, 176);
            if (profile.SpikedTurtleRollLoop != null)
                rollingBossRolls = new WorldLoopAudioPool(transform, player.transform, audioCamera, profile.SpikedTurtleRollLoop,
                    "Rolling Boss Spin SFX", 1, 48f, 104);
            if (profile.FlowerSporeLoop != null)
                flowerSporeEmissions = new WorldLoopAudioPool(transform, player.transform, audioCamera, profile.FlowerSporeLoop,
                    "Flower Spore SFX", 4, 30f, 164);
            if (profile.DragonFlameLoop != null)
                dragonFlames = new WorldLoopAudioPool(transform, player.transform, audioCamera, profile.DragonFlameLoop,
                    "Dragon Flame SFX", 4, 36f, 168);
            if (profile.FinaleWarningLoop != null)
                finaleWarning = new WorldLoopAudioPool(transform, player.transform, audioCamera, profile.FinaleWarningLoop,
                    "Finale Warning SFX", 1, 56f, 64);
            if (profile.FinaleFlightLoop != null)
                finaleFlight = new WorldLoopAudioPool(transform, player.transform, audioCamera, profile.FinaleFlightLoop,
                    "Finale Flight SFX", 1, 72f, 176);
            for (int i = 0; i < crowdVoices.Length; i++)
            {
                crowdVoices[i] = MakeVoice("Crowd Impact SFX", false);
                crowdVoices[i].priority = 96;
            }
            for (int i = 0; i < worldVoices.Length; i++) worldVoices[i] = MakeVoice("World SFX", true);
            Subscribe();
        }

        private AudioSource MakeVoice(string label, bool spatial)
        {
            var child = new GameObject(label);
            child.transform.SetParent(transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = spatial ? .65f : 0f;
            source.dopplerLevel = 0f;
            source.minDistance = 6f;
            source.maxDistance = WorldRange;
            source.priority = spatial ? 160 : 64;
            return source;
        }

        private void OnEnable() => Subscribe();

        private void Subscribe()
        {
            if (subscribed || bridge == null || !isActiveAndEnabled) return;
            subscribed = true;
            restart = GameRestartRegistry.Sequence;
            observedClear = levelSequence != null ? levelSequence.AcceptedClearSequence : 0;
            punchSequence = bridge.PunchSequence;
            bridge.PunchResolved += OnPunch;
            bridge.PresentationFinished += FinishPresentation;
            bridge.ImpactReceived += OnImpact;
            bridge.LaunchReceived += OnLaunch;
            bridge.NinjaTeleportReceived += OnNinjaTeleport;
            if (finaleWarning != null) bridge.FinaleWarningReceived += OnFinaleWarning;
            if (finaleFlight != null) bridge.FinaleFlightReceived += OnFinaleFlight;
            bridge.PillarImpactReceived += OnPillar;
            bridge.ExplosionReceived += OnExplosion;
            if (fuses != null)
            {
                bridge.FusesBegan += fuses.Begin;
                bridge.FuseReceived += OnFuse;
                bridge.FusesEnded += fuses.End;
            }
            bridge.ProjectileImpactSoundReceived += OnProjectileImpact;
            bridge.GameplaySfxReceived += OnWorldCue;
            if (dasherRolls != null)
            {
                bridge.DasherTelegraphsBegan += dasherRolls.Begin;
                bridge.DasherRollReceived += OnDasherRoll;
                bridge.DasherTelegraphsEnded += dasherRolls.End;
            }
            if (wizardProjectiles != null)
            {
                bridge.ProjectileVisualsBegan += wizardProjectiles.Begin;
                bridge.ProjectileVisualReceived += OnProjectileVisual;
                bridge.ProjectileVisualsEnded += wizardProjectiles.End;
            }
            if (rollingBossRolls != null)
            {
                bridge.RollingBossRollsBegan += rollingBossRolls.Begin;
                bridge.RollingBossRollReceived += OnRollingBossRoll;
                bridge.RollingBossRollsEnded += rollingBossRolls.End;
            }
            if (flowerSporeEmissions != null)
            {
                bridge.FlowerSporeEmissionsBegan += flowerSporeEmissions.Begin;
                bridge.FlowerSporeEmissionReceived += OnFlowerSporeEmission;
                bridge.FlowerSporeEmissionsEnded += flowerSporeEmissions.End;
            }
            if (dragonFlames != null)
            {
                bridge.DragonFlamesBegan += dragonFlames.Begin;
                bridge.DragonFlameAudioReceived += OnDragonFlame;
                bridge.DragonFlamesEnded += dragonFlames.End;
            }
            if (controller != null) controller.DashStarted += OnDash;
            if (health != null)
            {
                health.DamageAccepted += OnHurt;
                health.Restored += OnRestored;
            }
        }

        private void OnDisable()
        {
            if (!subscribed) return;
            subscribed = false;
            if (bridge != null)
            {
                bridge.PunchResolved -= OnPunch;
                bridge.PresentationFinished -= FinishPresentation;
                bridge.ImpactReceived -= OnImpact;
                bridge.LaunchReceived -= OnLaunch;
                bridge.NinjaTeleportReceived -= OnNinjaTeleport;
                if (finaleWarning != null) bridge.FinaleWarningReceived -= OnFinaleWarning;
                if (finaleFlight != null) bridge.FinaleFlightReceived -= OnFinaleFlight;
                bridge.PillarImpactReceived -= OnPillar;
                bridge.ExplosionReceived -= OnExplosion;
                if (fuses != null)
                {
                    bridge.FusesBegan -= fuses.Begin;
                    bridge.FuseReceived -= OnFuse;
                    bridge.FusesEnded -= fuses.End;
                }
                bridge.ProjectileImpactSoundReceived -= OnProjectileImpact;
                bridge.GameplaySfxReceived -= OnWorldCue;
                if (dasherRolls != null)
                {
                    bridge.DasherTelegraphsBegan -= dasherRolls.Begin;
                    bridge.DasherRollReceived -= OnDasherRoll;
                    bridge.DasherTelegraphsEnded -= dasherRolls.End;
                }
                if (wizardProjectiles != null)
                {
                    bridge.ProjectileVisualsBegan -= wizardProjectiles.Begin;
                    bridge.ProjectileVisualReceived -= OnProjectileVisual;
                    bridge.ProjectileVisualsEnded -= wizardProjectiles.End;
                }
                if (rollingBossRolls != null)
                {
                    bridge.RollingBossRollsBegan -= rollingBossRolls.Begin;
                    bridge.RollingBossRollReceived -= OnRollingBossRoll;
                    bridge.RollingBossRollsEnded -= rollingBossRolls.End;
                }
                if (flowerSporeEmissions != null)
                {
                    bridge.FlowerSporeEmissionsBegan -= flowerSporeEmissions.Begin;
                    bridge.FlowerSporeEmissionReceived -= OnFlowerSporeEmission;
                    bridge.FlowerSporeEmissionsEnded -= flowerSporeEmissions.End;
                }
                if (dragonFlames != null)
                {
                    bridge.DragonFlamesBegan -= dragonFlames.Begin;
                    bridge.DragonFlameAudioReceived -= OnDragonFlame;
                    bridge.DragonFlamesEnded -= dragonFlames.End;
                }
            }
            if (controller != null) controller.DashStarted -= OnDash;
            if (health != null)
            {
                health.DamageAccepted -= OnHurt;
                health.Restored -= OnRestored;
            }
            StopCombat();
            clearVoice.Stop();
            failureVoice.Stop();
            showingFailure = false;
        }

        private void LateUpdate()
        {
            if (!subscribed || bridge == null) return;
            if (restart != GameRestartRegistry.Sequence)
            {
                restart = GameRestartRegistry.Sequence;
                StopCombat();
                clearVoice.Stop();
                failureVoice.Stop();
            }
            bool blocked = FeedbackTimeController.IsSuspended || !bridge.isActiveAndEnabled;
            bool accepted = levelSequence != null && observedClear != levelSequence.AcceptedClearSequence;
            bool clearing = FeedbackTimeController.IsLevelClear && FeedbackTimeController.AllowsLaunchTrails
                && !FeedbackTimeController.IsPaused && bridge.isActiveAndEnabled;
            if (blocked && (!suspended || finishing && !clearing))
                StopCombat(preserveDischarge: FeedbackTimeController.IsLevelClear || health != null && health.IsDefeated,
                    finishingFrame: accepted && clearing ? GauntletCompletionRegistry.ReportFrame : -1);
            suspended = blocked;
            bool failed = levelSequence != null && levelSequence.ShowingFailure && !accepted
                && !FeedbackTimeController.IsMenuPreview && bridge.isActiveAndEnabled;
            if (failed != showingFailure)
            {
                showingFailure = failed;
                if (failed)
                {
                    // LOOP-004 / PROTECT-003: wait for the accepted outcome, even on a lethal link hit.
                    bool breach = levelSequence.FailedByBreach;
                    failureVoice.pitch = breach ? .68f : .8f;
                    playback.Play(failureVoice, breach ? profile.BarricadeBreak : profile.PlayerHurt, breach ? .48f : .72f);
                }
                else failureVoice.Stop();
            }
            if (accepted)
            {
                observedClear = levelSequence.AcceptedClearSequence;
                // CampaignMusicPlayer owns the victory cue for campaign clears.
                if (!levelSequence.HasCampaign && !FeedbackTimeController.IsMenuPreview)
                    PlayResults(profile.LevelClear, .62f);
            }
        }

        private void FinishPresentation()
        {
            if (CanPlay)
            {
                explosions.Flush(Time.unscaledTimeAsDouble);
                FlushImpacts();
            }
            collisionScore = chainScore = bankScore = 0f;
        }

        private void StopCombat(bool preserveDischarge = false, int finishingFrame = -1)
        {
            finishing = finishingFrame >= 0 && (confirmedFrame == finishingFrame || transferFrame == finishingFrame);
            if (!finishing || confirmedFrame != finishingFrame) punchVoice.Stop();
            hurtVoice.Stop();
            heartVoice.Stop();
            dashVoice.Stop();
            explosions.Clear();
            troopers?.Clear();
            fuses?.Clear();
            if (!preserveDischarge) projectileDischargeVoice?.Stop();
            dasherRolls?.Clear();
            wizardProjectiles?.Clear();
            rollingBossRolls?.Clear();
            flowerSporeEmissions?.Clear();
            dragonFlames?.Clear();
            finaleWarning?.Clear();
            finaleFlight?.Clear();
            foreach (var voice in crowdVoices)
                if (!finishing || transferFrame != finishingFrame || voice != transferVoice) voice.Stop();
            foreach (var voice in worldVoices)
                if (!finishing || departureFrame != finishingFrame || voice != departureVoice) voice.Stop();
            playback.Reset();
            accentSlot = -1;
            protectAccentUntil = 0;
            departureVoice = transferVoice = null;
            confirmedFrame = departureFrame = transferFrame = -1;
            nextCrowdVoice = 0;
            nextImpact = nextChain = nextHurt = nextLaunch = 0;
            System.Array.Clear(nextCue, 0, nextCue.Length);
            collisionScore = chainScore = bankScore = 0f;
        }

        private void OnPunch(uint sequence, bool hit, bool hitEnemyBody)
        {
            if (sequence != bridge.PunchSequence || sequence == punchSequence) return;
            punchSequence = sequence;
            if (!CanPlay) return;
            float gain = !hit ? .43f : bridge.ArmorBlockOnly ? .18f : GameplaySfxPlayback.PunchGain;
            if (playback.Play(punchVoice, hit ? profile.PunchConfirmed : profile.PunchMiss, gain))
                confirmedFrame = hit && !bridge.ArmorBlockOnly ? Time.frameCount : -1;
        }

        private void OnNinjaTeleport(Vector3 _, Vector3 arrival) =>
            OnWorldCue(GameplaySfxCue.NinjaTeleport, arrival);

        private void OnDash()
        {
            if (CanPlay) playback.Play(dashVoice, profile.PlayerDash, .58f);
        }

        private void OnRestored(float amount)
        {
            if (!CanPlay) return;
            heartVoice.panStereo = 0f;
            heartVoice.pitch = 1.17f;
            playback.Play(heartVoice, profile.HealthRestored, .46f);
        }

        private void OnHurt(Vector3 _)
        {
            double now = Time.unscaledTimeAsDouble;
            if (!CanPlay || now < nextHurt || health.IsDefeated && levelSequence != null) return;
            nextHurt = now + .25;
            playback.Play(hurtVoice, profile.PlayerHurt, .68f);
        }

        private void OnLaunch(Vector3 position, Vector3 direction, Vector3 size)
        {
            double now = Time.unscaledTimeAsDouble;
            if (!CanPlay || now < nextLaunch) return;
            if (PlayWorld(profile.LaunchDeparture, position, .24f, .5f)) nextLaunch = now + .085;
        }

        private void OnImpact(CombatFeedbackMessage message)
        {
            if (!CanPlay) return;
            if (message.Kind != CombatImpactKind.EnemyCollision)
            {
                if (profile.EnableWallBank && IsAudibleBank(message))
                {
                    float strength = message.Intensity * CrowdImpactGain(message.Position);
                    if (strength > bankScore) { bank = message; bankScore = strength; }
                }
                return;
            }
            float score = Mathf.Lerp(.25f, 1f, message.Intensity) * CrowdImpactGain(message.Position);
            if (score > collisionScore) { collisionScore = score; collision = message; }
            if (message.PlayerOwned && message.ChainDepth >= feedback.ExceptionalChainDepth
                && message.Intensity >= feedback.CollisionCameraThreshold && score > chainScore)
            {
                chainScore = score;
                chain = message;
            }
        }

        internal static bool IsAudibleBank(CombatFeedbackMessage message) =>
            message.Kind == CombatImpactKind.Obstacle && message.PlayerOwned && message.FirstWallBank
            && message.Intensity >= .55f;

        private void FlushImpacts()
        {
            double now = Time.unscaledTimeAsDouble;
            if (chainScore > 0f && now >= nextChain && PlayCrowdImpact(profile.ExceptionalChain, chain, .76f))
            {
                nextChain = now + feedback.ExceptionalCooldown;
                nextImpact = now + .085;
            }
            if (collisionScore > 0f && now >= nextImpact
                && PlayCrowdImpact(profile.CrowdCollision, collision,
                    Mathf.Lerp(.51f, GameplaySfxPlayback.TransferGain, collision.Intensity),
                    Mathf.Lerp(1.16f, .91f, collision.Intensity)))
                nextImpact = now + .085;
            // A wall return can use an idle impact slot, never displace a transfer this frame.
            if (bankScore > 0f && collisionScore == 0f && now >= nextImpact
                && PlayCrowdImpact(profile.WallBank, bank, .38f))
                nextImpact = now + .085;
        }

        private float CrowdImpactGain(Vector3 position)
        {
            Vector3 offset = position - bridge.transform.position;
            offset.y = 0f;
            return Mathf.InverseLerp(CrowdImpactRange, CrowdImpactFullVolumeRange, offset.magnitude);
        }

        private bool PlayCrowdImpact(AudioClip[] clips, in CombatFeedbackMessage impact, float volume, float pitch = 1f)
        {
            Vector3 position = impact.Position;
            float gain = CrowdImpactGain(position);
            if (gain <= 0f) return false;
            int slot = nextCrowdVoice;
            if (slot == accentSlot && Time.unscaledTimeAsDouble < protectAccentUntil)
                slot = 1 - slot;
            if (clips == profile.WallBank && crowdVoices[slot].isPlaying)
            {
                slot = 1 - slot;
                if (crowdVoices[slot].isPlaying) return false;
            }
            var voice = crowdVoices[slot];
            // Pan relative to the view while applying distance falloff only from the player.
            voice.panStereo = PlayerRelativePan(position);
            voice.pitch = pitch;
            if (!playback.Play(voice, clips, volume * gain * PlayerPreferences.Gain(PlayerPreference.CrowdImpacts))) return false;
            if (clips == profile.ExceptionalChain)
            {
                accentSlot = slot;
                protectAccentUntil = Time.unscaledTimeAsDouble + .28;
            }
            if (impact.Kind == CombatImpactKind.EnemyCollision && impact.PlayerOwned)
            {
                transferVoice = voice;
                transferFrame = Time.frameCount;
            }
            nextCrowdVoice = 1 - slot;
            return true;
        }

        private float PlayerRelativePan(Vector3 position)
        {
            Vector3 offset = position - bridge.transform.position;
            offset.y = 0f;
            return audioCamera != null ? .45f * Vector3.Dot(audioCamera.right, offset.normalized) : 0f;
        }

        private void OnPillar(Vector3 position, Vector3 direction, float width, float length, bool bossHit)
        {
            if (!CanPlay) return;
            Vector3 source = bossHit ? position : position + direction * (length * .5f);
            PlayWorld(bossHit ? profile.PillarBossHit : profile.PillarLanding, source, .7f, 2f);
        }

        private void OnFuse(ulong id, Vector3 position) => fuses.Show(id, position, 1f, .36f);

        private void OnExplosion(Vector3 position, float radius, float duration, float sizeMultiplier)
        {
            if (CanPlay) explosions.Offer(position, radius, Attenuation(position));
        }

        private void OnProjectileImpact(ProjectileVisualKind kind, Vector3 position)
        {
            switch (kind)
            {
                case ProjectileVisualKind.Ranged:
                    OnWorldCue(GameplaySfxCue.RangerImpact, position);
                    break;
                case ProjectileVisualKind.AlienSpike:
                    OnWorldCue(GameplaySfxCue.AlienSpikeImpact, position);
                    break;
                case ProjectileVisualKind.MushroomBeam:
                case ProjectileVisualKind.SporellaEnemy:
                case ProjectileVisualKind.SporellaPlayer:
                    OnWorldCue(GameplaySfxCue.FungalShotImpact, position);
                    break;
            }
        }

        private void OnDasherRoll(ulong id, Vector3 position, float rollSpeed, float intensity) =>
            dasherRolls.Show(id, position, .65f * rollSpeed, Mathf.Lerp(.16f, .42f, intensity));

        private void OnRollingBossRoll(ulong id, Vector3 position)
        {
            if (CanPlay) rollingBossRolls.Show(id, position, 1f, .48f);
        }

        private void OnFlowerSporeEmission(ulong id, Vector3 position)
        {
            if (CanPlay) flowerSporeEmissions.Show(id, position, 1f, .48f);
        }

        private void OnDragonFlame(ulong id, Vector3 position)
        {
            if (CanPlay) dragonFlames.Show(id, position, 1f, .18f);
        }

        private void OnFinaleFlight(Vector3 position, float gain)
        {
            finaleFlight.Begin();
            if (gain > 0f && CanPlay) finaleFlight.Show(1, position, 1f, .16f * gain);
            finaleFlight.End();
        }

        private void OnFinaleWarning(uint sequence, FinaleAttack attack, Vector3 position, float progress)
        {
            finaleWarning.Begin();
            if (sequence != 0 && CanPlay)
            {
                float pitch = attack switch
                {
                    FinaleAttack.Strike => 1.03f,
                    FinaleAttack.Shockwave => .89f,
                    FinaleAttack.Landing => .66f,
                    _ => .78f
                };
                finaleWarning.Show(sequence, position, pitch + progress * .43f, Mathf.Lerp(.19f, .49f, progress));
            }
            finaleWarning.End();
        }

        private void OnProjectileVisual(ProjectileVisualSample sample)
        {
            if (sample.Kind == ProjectileVisualKind.Boss)
                wizardProjectiles.Show(sample.Key, sample.Position, sample.Redirected ? 1.12f : 1f, .14f);
        }

        private readonly double[] nextCue = new double[(int)GameplaySfxCue.Count];

        private void PlayTrooperCue(GameplaySfxCue cue, Vector3 position, double now)
        {
            float gain = CrowdImpactGain(position);
            if (gain <= 0f) return;
            // The interruption is observed before the punch mailbox in the same presentation pass.
            if (cue == GameplaySfxCue.RangerInterrupted) interruptedRanger = position;
            if (cue == GameplaySfxCue.RangerHit && now < nextCue[(int)GameplaySfxCue.RangerInterrupted]
                && (position - interruptedRanger).sqrMagnitude < 1f) return;
            if (cue is GameplaySfxCue.TrooperBump or GameplaySfxCue.TrooperBank
                or GameplaySfxCue.TrooperLaunch or GameplaySfxCue.TrooperLongLaunch)
                gain *= PlayerPreferences.Gain(PlayerPreference.CrowdImpacts);
            if (cue == GameplaySfxCue.RangerWindup)
                PlayWorld(profile.RangerCharge, position, .40f, 3f, playerRelative: true);
            troopers.React(cue, now, gain, PlayerRelativePan(position));
            var s = profile.Trooper;
            var effect = cue switch
            {
                GameplaySfxCue.RangerCast => profile.RangerCast,
                GameplaySfxCue.RangerImpact => profile.RangerImpact,
                GameplaySfxCue.TrooperBlock => s.ShieldKnock,
                GameplaySfxCue.HelmetLost => s.HelmetDrop,
                GameplaySfxCue.ShieldLost => s.ShieldSplit,
                GameplaySfxCue.PairSwingA or GameplaySfxCue.PairSwingB => s.Taut,
                GameplaySfxCue.LinkedPairEnemyShock => s.Shock,
                GameplaySfxCue.PairSurvivor or GameplaySfxCue.PairSevered => s.Snap,
                _ => null
            };
            if (effect != null) PlayWorld(effect, position, .59f, 2f, playerRelative: true);
            nextCue[(int)cue] = now + (cue == GameplaySfxCue.TrooperBump ? .08 : .17);
        }

        private void OnWorldCue(GameplaySfxCue cue, Vector3 position)
        {
            double now = Time.unscaledTimeAsDouble;
            if (cue == GameplaySfxCue.RangerInterrupted && profile.RangerCharge?.Length > 0)
            {
                foreach (var voice in worldVoices)
                    if (voice.clip != null && System.Array.IndexOf(profile.RangerCharge, voice.clip) >= 0
                        && (voice.transform.position - position).sqrMagnitude < 1f)
                        voice.Stop();
            }
            if (troopers == null)
                cue = cue switch
                {
                    GameplaySfxCue.TrooperBlock => GameplaySfxCue.ArmorBlock,
                    GameplaySfxCue.HelmetLost or GameplaySfxCue.ShieldLost => GameplaySfxCue.ArmorBreak,
                    GameplaySfxCue.TrooperPunch or GameplaySfxCue.TrooperBump or GameplaySfxCue.PairHitA
                        or GameplaySfxCue.PairHitB or GameplaySfxCue.RangerHit => GameplaySfxCue.GoblinGrunt,
                    _ => cue
                };
            if (!CanPlay || now < nextCue[(int)cue]) return;
            if (troopers != null && (cue is >= GameplaySfxCue.TrooperPunch and <= GameplaySfxCue.PairSurvivor
                or GameplaySfxCue.RangerCast
                or GameplaySfxCue.RangerImpact or GameplaySfxCue.LinkedPairEnemyShock))
            {
                PlayTrooperCue(cue, position, now);
                return;
            }
            if (cue == GameplaySfxCue.LoveHeartSpawn)
            {
                heartVoice.panStereo = PlayerRelativePan(position);
                heartVoice.pitch = 1f;
                playback.Play(heartVoice, profile.LoveHeartSpawn, 1f);
                return;
            }
            if (TryHandleEnemyShotCue(cue, position, now) || TryHandleFinaleCue(cue, position, now)) return;
            if (cue == GameplaySfxCue.LinkedPairPlayerShock)
            {
                if (health != null && health.IsDefeated && levelSequence != null) return;
                if (playback.Play(hurtVoice, profile.LinkedPairShock, .77f))
                {
                    nextHurt = now + .25;
                    nextCue[(int)cue] = now + .12;
                }
                return;
            }
            if (cue == GameplaySfxCue.GoblinWizardProjectileDischarge)
            {
                float gain = CrowdImpactGain(position);
                if (projectileDischargeVoice == null || gain <= 0f) return;
                projectileDischargeVoice.panStereo = PlayerRelativePan(position);
                if (playback.Play(projectileDischargeVoice, profile.GoblinWizardProjectileDischarge, .72f * gain))
                    nextCue[(int)cue] = now + .08;
                return;
            }
            if (cue == GameplaySfxCue.GatekeeperDefeat)
            {
                // The regular world voices stop when the results camera takes over.
                PlayResults(profile.GatekeeperDefeat, .9f);
                return;
            }
            if (cue == GameplaySfxCue.GiantGoblinDefeat)
            {
                PlayResults(profile.GoblinWizardHit, .65f);
                return;
            }
            var clips = cue switch
            {
                GameplaySfxCue.GoblinGrunt => profile.GoblinGrunt,
                GameplaySfxCue.LinkedPairEnemyShock => profile.LinkedPairShock,
                GameplaySfxCue.EliteLaunch => profile.EliteLaunch,
                GameplaySfxCue.ArmorBlock => profile.ArmorBlock,
                GameplaySfxCue.ArmorBreak => profile.ArmorBreak,
                GameplaySfxCue.RangerCast => profile.RangerCast,
                GameplaySfxCue.RangerImpact => profile.RangerImpact,
                GameplaySfxCue.FlowerWindup => profile.FlowerWindup,
                GameplaySfxCue.FlowerSporeBurst => profile.FlowerSporeBurst,
                GameplaySfxCue.SquidInk => profile.SquidInk,
                GameplaySfxCue.DragonFlameBurst => profile.DragonFlameBurst,
                GameplaySfxCue.DragonHit => profile.DragonHit,
                GameplaySfxCue.NinjaTeleport => profile.NinjaTeleport,
                GameplaySfxCue.NinjaDash => profile.NinjaDash,
                GameplaySfxCue.BlobDetach => profile.BlobDetach,
                GameplaySfxCue.BlobBounce => profile.BlobBounce,
                GameplaySfxCue.GoblinWizardCharge => profile.GoblinWizardCharge,
                GameplaySfxCue.GoblinWizardCast => profile.GoblinWizardCast,
                GameplaySfxCue.GiantGoblinHit => profile.GoblinWizardHit,
                GameplaySfxCue.GoblinWizardTeleport => profile.GoblinWizardTeleport,
                GameplaySfxCue.GoblinWizardTeleportArrival => profile.GoblinWizardTeleportArrival,
                GameplaySfxCue.GoblinWizardProjectileRedirect => profile.GoblinWizardProjectileRedirect,
                GameplaySfxCue.GoblinWizardProjectileImpact => profile.GoblinWizardProjectileImpact,
                GameplaySfxCue.ArmoredBossMovement => profile.ArmoredBossMovement,
                GameplaySfxCue.ArmoredBossClang => profile.ArmoredBossClang,
                GameplaySfxCue.SpikedTurtleWallHit => profile.SpikedTurtleWallHit,
                GameplaySfxCue.BarricadeHit => profile.BarricadeHit,
                GameplaySfxCue.BarricadeBreak => profile.BarricadeBreak,
                GameplaySfxCue.GatekeeperWindup => profile.GatekeeperWindup,
                GameplaySfxCue.GatekeeperSlam => profile.GatekeeperSlam,
                GameplaySfxCue.GatekeeperLunge => profile.GatekeeperLunge,
                GameplaySfxCue.GatekeeperSweep => profile.GatekeeperSweep,
                GameplaySfxCue.GatekeeperStrikeImpact => profile.GatekeeperStrikeImpact,
                GameplaySfxCue.GatekeeperMove => profile.GatekeeperMove,
                GameplaySfxCue.GatekeeperHeadHit => profile.GatekeeperHeadHit,
                GameplaySfxCue.GatekeeperHandHit => profile.GatekeeperHandHit,
                _ => null
            };
            bool gatekeeper = cue is GameplaySfxCue.GatekeeperWindup or GameplaySfxCue.GatekeeperSlam
                or GameplaySfxCue.GatekeeperLunge or GameplaySfxCue.GatekeeperSweep or GameplaySfxCue.GatekeeperMove
                or GameplaySfxCue.GatekeeperHeadHit or GameplaySfxCue.GatekeeperHandHit or GameplaySfxCue.GatekeeperStrikeImpact;
            bool giantGoblin = cue is GameplaySfxCue.GiantGoblinHit or GameplaySfxCue.GoblinWizardTeleport
                or GameplaySfxCue.GoblinWizardTeleportArrival or GameplaySfxCue.GoblinWizardProjectileRedirect
                or GameplaySfxCue.GoblinWizardProjectileImpact or GameplaySfxCue.ArmoredBossClang;
            float volume = cue switch
            {
                GameplaySfxCue.GoblinWizardCharge => .9f,
                GameplaySfxCue.GoblinWizardCast => .7f,
                GameplaySfxCue.GoblinGrunt => now < nextHurt ? .23f : .35f,
                GameplaySfxCue.GatekeeperMove => .58f,
                GameplaySfxCue.GatekeeperSlam or GameplaySfxCue.GatekeeperStrikeImpact => .68f,
                GameplaySfxCue.GiantGoblinHit => .75f,
                GameplaySfxCue.GoblinWizardTeleport => .8f,
                GameplaySfxCue.GoblinWizardTeleportArrival => .58f,
                GameplaySfxCue.GoblinWizardProjectileRedirect => .68f,
                GameplaySfxCue.GoblinWizardProjectileImpact => .64f,
                GameplaySfxCue.ArmoredBossClang => .8f,
                GameplaySfxCue.LinkedPairEnemyShock => .66f,
                GameplaySfxCue.DragonFlameBurst => .74f,
                GameplaySfxCue.DragonHit => .6f,
                GameplaySfxCue.NinjaTeleport => .7f,
                GameplaySfxCue.NinjaDash => .54f,
                GameplaySfxCue.BlobDetach => .68f,
                GameplaySfxCue.BlobBounce => .64f,
                _ => gatekeeper ? .9f : .46f
            };
            bool chickenAttack = cue is GameplaySfxCue.GoblinWizardCharge or GameplaySfxCue.GoblinWizardCast;
            bool playerRelative = gatekeeper || giantGoblin || chickenAttack
                || cue is GameplaySfxCue.LinkedPairEnemyShock or GameplaySfxCue.DragonFlameBurst or GameplaySfxCue.DragonHit
                    or GameplaySfxCue.BlobDetach or GameplaySfxCue.BlobBounce
                    or GameplaySfxCue.NinjaTeleport or GameplaySfxCue.NinjaDash;
            bool played = PlayWorld(clips, position, volume, chickenAttack ? 4f : playerRelative ? 2.5f : 1f,
                playerRelative: playerRelative, pitch: cue == GameplaySfxCue.GiantGoblinHit ? .76f : 1f);
            switch (cue)
            {
                case GameplaySfxCue.ArmoredBossMovement:
                    played |= PlayWorld(profile.GoblinWizardHit, position, .75f, 2.5f, playerRelative: true, pitch: .76f);
                    break;
                case GameplaySfxCue.GatekeeperWindup:
                    played |= PlayWorld(profile.GatekeeperWindupGrunt, position, .72f, 3f, playerRelative: true, pitch: .82f);
                    break;
                case GameplaySfxCue.GatekeeperHeadHit:
                    played |= PlayWorld(profile.GatekeeperHitGrunt, position, .65f, 3f, playerRelative: true, pitch: .74f);
                    break;
                case GameplaySfxCue.GatekeeperSlam:
                    played |= PlayWorld(profile.GatekeeperStrikeImpact, position, .60f, 3f, playerRelative: true);
                    break;
            }
            if (played) nextCue[(int)cue] = now + (cue == GameplaySfxCue.BlobBounce ? .08 : .17);
        }

        private float Attenuation(Vector3 position) =>
            Mathf.Clamp01(1f - Vector3.Distance(position, bridge.transform.position) / WorldRange);

        private bool TryHandleEnemyShotCue(GameplaySfxCue cue, Vector3 position, double now)
        {
            var (clips, volume, priority) = cue switch
            {
                GameplaySfxCue.AlienSpikeWindup => (profile.AlienSpikeWindup, .52f, 2.5f),
                GameplaySfxCue.AlienSpikeVolley => (profile.AlienSpikeVolley, .74f, 3f),
                GameplaySfxCue.AlienSpikeBurst => (profile.AlienSpikeBurst, .78f, 3f),
                GameplaySfxCue.AlienSpikeImpact => (profile.AlienSpikeImpact, .34f, 1f),
                GameplaySfxCue.MushroomWindup => (profile.MushroomWindup, .53f, 2.5f),
                GameplaySfxCue.MushroomFire => (profile.MushroomFire, .72f, 3f),
                GameplaySfxCue.SporellaWindup => (profile.SporellaWindup, .54f, 2.5f),
                GameplaySfxCue.SporellaFire => (profile.SporellaFire, .48f, 2f),
                GameplaySfxCue.SporellaImpactFire => (profile.SporellaImpactFire, .54f, 2f),
                GameplaySfxCue.FungalShotImpact => (profile.FungalShotImpact, .38f, 1f),
                _ => (null, 0f, 0f)
            };
            if (clips == null) return false;
            if (PlayWorld(clips, position, volume, priority, playerRelative: true))
                nextCue[(int)cue] = now + (cue is GameplaySfxCue.SporellaFire or GameplaySfxCue.SporellaImpactFire ? .10 : .17);
            return true;
        }

        private bool TryHandleFinaleCue(GameplaySfxCue cue, Vector3 position, double now)
        {
            if (cue == GameplaySfxCue.FinaleDefeat)
            {
                PlayResults(profile.FinaleDefeat, .96f);
                return true;
            }

            var (clips, volume, priority) = cue switch
            {
                GameplaySfxCue.FinaleLightningStrike => (profile.FinaleLightningStrike, .91f, 6f),
                GameplaySfxCue.FinaleAirSweep => (profile.FinaleAirSweep, .82f, 5f),
                GameplaySfxCue.FinaleWingSweep => (profile.FinaleWingSweep, .86f, 5f),
                GameplaySfxCue.FinaleShockwave => (profile.FinaleShockwave, .94f, 6f),
                GameplaySfxCue.FinaleAnchorOverload => (profile.FinaleAnchorOverload, .83f, 5f),
                GameplaySfxCue.FinaleLanding => (profile.FinaleLanding, 1f, 7f),
                GameplaySfxCue.FinaleTakeoff => (profile.FinaleTakeoff, .77f, 4f),
                GameplaySfxCue.FinaleHit => (profile.FinaleHit, .74f, 4f),
                _ => (null, 0f, 0f)
            };
            if (volume == 0f) return false;
            if (PlayWorld(clips, position, volume, priority, playerRelative: true))
                nextCue[(int)cue] = now + .17;
            return true;
        }

        private bool PlayWorld(AudioClip[] clips, Vector3 position, float volume, float priority,
            bool playerRelative = false, float pitch = 1f)
        {
            float gain = playerRelative ? CrowdImpactGain(position) : Attenuation(position);
            if (gain <= 0f || clips == null || clips.Length == 0) return false;
            priority *= gain;
            int slot = -1;
            for (int i = 0; i < worldVoices.Length; i++)
            {
                if (!worldVoices[i].isPlaying) { slot = i; break; }
                if (worldPriorities[i] < priority && (slot < 0 || worldPriorities[i] < worldPriorities[slot])) slot = i;
            }
            if (slot < 0) return false;
            var source = worldVoices[slot];
            source.transform.position = position;
            source.spatialBlend = playerRelative ? 0f : .65f;
            source.panStereo = playerRelative ? PlayerRelativePan(position) : 0f;
            source.pitch = pitch;
            worldPriorities[slot] = priority;
            if (!playback.Play(source, clips, volume * gain)) return false;
            if (clips == profile.LaunchDeparture)
            {
                departureVoice = source;
                departureFrame = Time.frameCount;
            }
            else if (source == departureVoice) departureVoice = null;
            return true;
        }

        private void PlayResults(AudioClip[] clips, float volume)
        {
            var clip = playback.Pick(clips);
            if (clip != null) clearVoice.PlayOneShot(clip, volume * PlayerPreferences.Gain(PlayerPreference.Effects));
        }

        private static readonly System.Random AudioRandom = new();

        internal static AudioClip SelectClip(AudioClip[] clips, AudioClip previous = null)
        {
            if (clips == null || clips.Length == 0) return null;
            int start = AudioRandom.Next(clips.Length);
            AudioClip fallback = null;
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips[(start + i) % clips.Length];
                if (clip == null) continue;
                if (clip != previous) return clip;
                fallback = clip;
            }
            return fallback;
        }
    }
}
