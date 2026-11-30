using CrowdPunch.Configuration;
using CrowdPunch.Components;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    // Reserve enough emitters for all three pillars to land together.
    internal sealed class PillarImpactParticles : System.IDisposable
    {
        private readonly ParticleSystem[] dust = new ParticleSystem[24];
        private readonly Transform root;
        private int nextDust;
        private readonly CombatFeedbackSettings impactSettings;
        private readonly ComicImpactPool impacts;

        public PillarImpactParticles(Transform parent, CombatFeedbackSettings settings, Material material)
        {
            root = new GameObject("Pillar cartoon impacts").transform;
            root.SetParent(parent, false);
            impactSettings = Object.Instantiate(settings);
            impactSettings.ComicImpactScale *= 2.4f;
            impactSettings.ParticlePoolSizePerEffect = 9;
            impacts = new ComicImpactPool(root, impactSettings, material);
            var prefab = Resources.Load<ParticleSystem>("GatekeeperImpact");
            if (prefab == null) return;
            for (int i = 0; i < dust.Length; i++)
            {
                dust[i] = Object.Instantiate(prefab, root);
                dust[i].name = "Pillar cream dust " + i;
                dust[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = dust[i].main;
                main.useUnscaledTime = true;
                main.startLifetimeMultiplier *= 1.25f;
                main.startSpeedMultiplier *= 1.25f;
            }
        }

        public void Show(Vector3 position, Vector3 direction, float width, float length, bool bossHit)
        {
            if (bossHit)
            {
                impacts.Show(CombatImpactKind.PillarBossHit, position, direction, 1f);
                return;
            }

            Vector3 side = Vector3.Cross(Vector3.up, direction);
            bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            int rows = reduced ? 2 : 4;
            for (int puff = 0; puff < rows * 2; puff++)
            {
                float across = (puff & 1) == 0 ? 1f : -1f;
                float along = (puff / 2 + (across > 0f ? .53f : .89f)) / rows;
                // Emit outside each edge so the fallen mesh cannot bury the main cloud.
                Vector3 origin = position + direction * (length * along) + side * (across * width * .73f);
                impacts.Show(CombatImpactKind.PillarDust, origin, side * across, Mathf.InverseLerp(0f, 4f, width));
                var effect = dust[nextDust];
                nextDust = (nextDust + 1) % dust.Length;
                if (effect == null) continue;
                effect.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                effect.transform.SetPositionAndRotation(origin, Quaternion.LookRotation((Vector3.up + side * (across * .55f)).normalized));
                float scale = Mathf.Clamp(width * Mathf.Lerp(.69f, .98f, along), .65f, 3.4f);
                effect.transform.localScale = Vector3.one * (reduced ? scale * .8f : scale);
                effect.Play(false);
            }
        }

        public void Tick(float deltaTime, UnityEngine.Camera camera) => impacts.Tick(deltaTime, camera);
        public void Clear()
        {
            foreach (var effect in dust) if (effect != null) effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            nextDust = 0;
            impacts.Clear();
        }
        public void Dispose()
        {
            Clear(); impacts.Dispose();
            if (root != null) Object.Destroy(root.gameObject);
            Object.Destroy(impactSettings);
        }
    }
}
