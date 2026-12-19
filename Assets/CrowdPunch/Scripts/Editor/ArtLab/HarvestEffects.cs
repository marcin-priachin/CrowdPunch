using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using UnityEngine;

namespace CrowdPunch.Editor.ArtLab
{
    internal enum HarvestMoment { Off, Punch, Collision, Dash, Projectile, PunchApproach }

    // Only borrow live renderers between the gameplay camera's begin/end callbacks.
    internal sealed class HarvestEffects
    {
        private readonly HarvestImpacts impacts = new();
        private readonly List<ParticleSystem> movement = new();
        private readonly List<LineRenderer> ribbons = new();
        private readonly List<(Transform root, Vector3 scale, ParticleSystemRenderer streak, float length)> particles = new();
        private readonly List<(LineRenderer line, float width)> lines = new();
        private PlayerEcsBridge bridge;
        private CombatFeedback feedback;
        private PlayerController player;
        private PlayerPunch punch;
        private ImpactParticlePool pool;
        private ProjectileVfxPresentation projectiles;
        private float hitTime, collisionTime, dashTime, approachTime;
        private Vector3 hit, collision, approach;

        internal bool Reduced => PlayerPreferences.Enabled(PlayerPreference.ReducedEffects)
            || PlayerPreferences.Enabled(PlayerPreference.ReducedFlashes)
            || (bridge != null && bridge.FeedbackSettings != null && bridge.FeedbackSettings.ReduceFlashes);
        internal CombatFeedbackSettings Settings => bridge != null ? bridge.FeedbackSettings : null;

        internal void Bind()
        {
            PlayerBridgeRegistry.TryGetBridge(out var current);
            if (!ReferenceEquals(current, bridge))
            {
                Release();
                if (current == null) return;
                bridge = current;
                feedback = Object.FindAnyObjectByType<CombatFeedback>();
                bridge.ImpactReceived += Impact;
                bridge.PunchApproachApplied += Approach;
                if (bridge.TryGetComponent(out player)) player.DashStarted += Dash;
                if (bridge.TryGetComponent(out punch)) punch.PunchStateReset += Reset;
            }
            if (bridge == null || feedback == null) return;
            impacts.Bind(feedback.PreviewImpacts);
            if (pool == feedback.PreviewParticles) return;
            pool = feedback.PreviewParticles;
            movement.Clear();
            if (pool == null) return;
            for (int i = 0; i < pool.PreviewCapacity; i++)
                movement.Add(pool.PreviewParticle(CombatImpactKind.DashMove, i));
            ribbons.Clear();
            if (bridge.TryGetComponent(out projectiles))
                projectiles.CollectPreviewRibbons(ribbons);
        }

        private void Reset() => hitTime = collisionTime = dashTime = approachTime = float.NegativeInfinity;
        private void Dash() => dashTime = Time.unscaledTime;

        private void Approach(Vector3 displacement)
        {
            if (displacement.sqrMagnitude <= 0) return;
            approachTime = Time.unscaledTime;
            approach = (Vector3)bridge.Position - displacement * .5f;
        }

        private void Impact(CombatFeedbackMessage message)
        {
            switch (message.Kind)
            {
                case CombatImpactKind.Punch:
                    hitTime = Time.unscaledTime;
                    hit = message.Position + Vector3.up * .65f;
                    break;
                case CombatImpactKind.EnemyCollision:
                case CombatImpactKind.InteractiveObject:
                case CombatImpactKind.Environment:
                case CombatImpactKind.Obstacle:
                case CombatImpactKind.MushroomBeamHit:
                    collisionTime = Time.unscaledTime;
                    collision = message.Position;
                    break;
            }
        }

        internal bool Apply(Camera camera, float weight, HarvestMoment freeze, Vector3? posedFist,
            float? punchPadding, bool? playerCanObscure, float? punchSize)
        {
            if (bridge == null || !bridge.isActiveAndEnabled) return false;
            if (Reduced) weight = 0;
            impacts.Apply(weight, camera, posedFist, punchPadding, playerCanObscure, punchSize);
            if (weight <= 0) freeze = HarvestMoment.Off;

            // PLAYER-005/012. OnPunchApproach already puts a DashMove at the resolved midpoint
            // and scales it by actual travel. Keep its path, emission, direction and 280 ms timing.
            for (int i = 0; i < movement.Count; i++)
            {
                var system = movement[i];
                if (system == null || !system.IsAlive(false)) continue;
                Stretch(system, weight, pool.PreviewMovementWeight(i));
            }

            bool projectile = false;
            foreach (var line in ribbons)
            {
                if (line == null || !line.enabled || line.positionCount < 2) continue;
                lines.Add((line, line.widthMultiplier));
                line.widthMultiplier *= ProjectileVfxPresentation.RibbonWidth(weight) / projectiles.PreviewRibbonWidth;
                if (freeze == HarvestMoment.Projectile && line.positionCount >= 4)
                    projectile |= Visible(camera, line.GetPosition(0));
            }

            float now = Time.unscaledTime;
            return freeze switch
            {
                HarvestMoment.Punch => now - hitTime is >= .024f and < .125f && Visible(camera, hit),
                HarvestMoment.Collision => now - collisionTime is >= .024f and < .16f && Visible(camera, collision),
                HarvestMoment.Dash => now - dashTime is >= .11f and < .28f && particles.Count > 0,
                HarvestMoment.PunchApproach => now - approachTime is >= .045f and < .22f
                    && particles.Count > 0 && Visible(camera, approach),
                HarvestMoment.Projectile => projectile,
                _ => false
            };
        }

        internal void Stretch(ParticleSystem system, float weight, float original)
        {
            var root = system.transform;
            var streak = system.GetComponent<ParticleSystemRenderer>();
            if (streak == null || streak.renderMode != ParticleSystemRenderMode.Stretch) return;
            particles.Add((root, root.localScale, streak, streak.lengthScale));
            root.localScale *= ImpactParticlePool.MovementScale(weight) / ImpactParticlePool.MovementScale(original);
            streak.lengthScale *= ImpactParticlePool.MovementLength(weight) / ImpactParticlePool.MovementLength(original);
        }

        internal void Restore()
        {
            impacts.Restore();
            foreach (var p in particles)
            {
                if (p.root != null) p.root.localScale = p.scale;
                if (p.streak != null) p.streak.lengthScale = p.length;
            }
            particles.Clear();
            foreach (var pair in lines)
                if (pair.line != null) pair.line.widthMultiplier = pair.width;
            lines.Clear();
        }

        internal void Release()
        {
            Restore();
            impacts.Bind(null);
            if (bridge != null)
            {
                bridge.ImpactReceived -= Impact;
                bridge.PunchApproachApplied -= Approach;
            }
            if (player != null) player.DashStarted -= Dash;
            if (punch != null) punch.PunchStateReset -= Reset;
            player = null;
            punch = null;
            feedback = null;
            bridge = null;
            pool = null;
            projectiles = null;
            movement.Clear();
            ribbons.Clear();
            Reset();
        }

        private static bool Visible(Camera camera, Vector3 point)
        {
            Vector3 p = camera.WorldToViewportPoint(point);
            return p.z > 0 && p.x > .04f && p.x < .96f && p.y > .05f && p.y < .95f;
        }
    }
}
