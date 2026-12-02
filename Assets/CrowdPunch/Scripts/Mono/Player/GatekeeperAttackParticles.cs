using CrowdPunch.Components;
using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    // Bounded cartoon dust pool. All clocks and hand snapshots are presentation-only.
    internal sealed class GatekeeperAttackParticles
    {
        private readonly ParticleSystem[] dust = new ParticleSystem[12];
        private readonly Vector3[] wakePosition = new Vector3[2];
        private readonly uint[] sequences = new uint[2];
        private readonly float[] nextDust = new float[2];
        private readonly bool[] tracked = new bool[2];
        private readonly Transform root;
        private readonly ComicImpactPool impacts;
        private readonly CombatFeedbackSettings settings;
        private readonly bool ownsSettings;

        public GatekeeperAttackParticles(Transform parent, Material material)
        {
            root = new GameObject("Gatekeeper cartoon impacts").transform;
            root.SetParent(parent, false);
            settings = Resources.Load<CombatFeedbackSettings>("CombatFeedbackSettings");
            if (settings == null) { settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>(); ownsSettings = true; }
            impacts = new ComicImpactPool(root, settings, material);
            var prefab = Resources.Load<ParticleSystem>("GatekeeperImpact");
            if (prefab != null)
                for (int i = 0; i < dust.Length; i++)
                {
                    dust[i] = Object.Instantiate(prefab, root);
                    dust[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
        }
        public void ShowHand(int slot, Vector3 position, BossAttack attack, BossHandPhase phase, uint sequence, float groundHeight)
        {
            if (phase != BossHandPhase.Active || attack == BossAttack.Slam)
            {
                Cancel(slot);
                return;
            }
            if (!tracked[slot] || sequences[slot] != sequence)
            {
                tracked[slot] = true;
                sequences[slot] = sequence;
                wakePosition[slot] = position;
                return;
            }

            Vector3 movement = Vector3.ProjectOnPlane(position - wakePosition[slot], Vector3.up);
            if (movement.sqrMagnitude < .35f * .35f || Time.time < nextDust[slot]) return;
            bool lunge = attack == BossAttack.Lunge;
            Vector3 forward = movement.normalized;
            wakePosition[slot] = position;
            nextDust[slot] = Time.time + (lunge ? .075f : .10f);
            var floor = new Vector3(position.x, groundHeight + .12f, position.z);
            Puff(floor - forward * .9f, Vector3.up - forward * .7f, lunge ? .96f : 1.18f);
            impacts.Show(CombatImpactKind.GatekeeperWake, position + Vector3.up * .65f, forward,
                lunge ? 1f : .42f, sizeMultiplier: lunge ? 1.85f : 2.14f);
        }

        public void Strike(BossAttack attack, Vector3 position, Vector3 direction, float width, bool contact)
        {
            bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            if (attack == BossAttack.Slam)
            {
                Puff(position, Vector3.up, 2.7f);
                if (!reduced)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 outward = Quaternion.Euler(0, 40f + i * 90f, 0) * Vector3.forward;
                        Puff(position + outward * (width * .53f), Vector3.up + outward * .85f, 1.48f);
                    }
                }
                impacts.Show(CombatImpactKind.GatekeeperSlam, position, direction, 1f, sizeMultiplier: width);
                return;
            }

            bool lunge = attack == BossAttack.Lunge;
            Puff(position, Vector3.up + direction * .72f, contact ? 1.85f : 1.45f);
            impacts.Show(CombatImpactKind.GatekeeperWake, position + Vector3.up * .84f, direction,
                lunge ? 1f : .42f, sizeMultiplier: contact ? 2.9f : 2.2f);
        }

        public void Hit(Vector3 position, Vector3 direction, BossHitCue cue)
        {
            if (cue == BossHitCue.HeadDamage)
            {
                if (!FeedbackTimeController.IsSuspended) Puff(position, direction + Vector3.up * .3f, 1.62f);
                impacts.Show(CombatImpactKind.BossHit, position + Vector3.up * .62f, direction, 1f,
                    preserveDuringClear: true, sizeMultiplier: 2.35f);
            }
            else if (cue == BossHitCue.HandStun)
            {
                impacts.Show(CombatImpactKind.GatekeeperHandStun, position + Vector3.up * .52f, direction, 1f, sizeMultiplier: 1.94f);
            }
            else
            {
                Puff(position, direction, .66f);
                impacts.Show(CombatImpactKind.EnemyCollision, position, direction, .25f);
            }
        }
        private void Puff(Vector3 position, Vector3 direction, float scale)
        {
            foreach (var effect in dust)
            {
                if (effect == null || effect.IsAlive(true)) continue;
                effect.transform.SetPositionAndRotation(position, Quaternion.LookRotation(
                    direction.sqrMagnitude > .001f ? direction.normalized : Vector3.up));
                effect.transform.localScale = Vector3.one * scale;
                effect.Play(true);
                return;
            }
        }
        public void Cancel(int slot) { tracked[slot] = false; nextDust[slot] = 0; }
        public void Tick(float deltaTime) => impacts.Tick(deltaTime, UnityEngine.Camera.main);
        public void Clear(bool preserveClearEffects = false)
        {
            for (int i = 0; i < 2; i++) Cancel(i);
            foreach (var effect in dust) if (effect != null) effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            impacts.Clear(preserveClearEffects);
        }
        public void Dispose()
        {
            impacts.Dispose();
            if (root != null) Object.Destroy(root.gameObject);
            if (ownsSettings) Object.Destroy(settings);
        }
    }
}
