using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Mono.Player
{
    /// <summary>Displays punch readiness on the player model's right hand.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(200)]
    public sealed class PlayerPunchCooldownFeedback : MonoBehaviour
    {
        private static readonly int FistHeatProperty = Shader.PropertyToID("_PunchFistHeat");
        private PlayerPunchSettings settings;
        private Transform hand;
        private ParticleSystem cooldownAura;
        private ParticleSystem readyFlash;
        private ParticleSystem contactSmoke;
        private SkinnedMeshRenderer[] tintRenderers;
        private MaterialPropertyBlock tint;
        private bool showContactCooldown;
        private float appliedHeat;
        private Vector3 animatedHandScale;
        private float scaleMultiplier = 1f;
        private float readyPopStartedAt = float.NegativeInfinity;
        private bool hasScaleOverride;
        private bool wasCoolingDown;
        private bool visible;

        public void Initialize(PlayerPunchSettings punchSettings)
        {
            settings = punchSettings;
            hand = FindHand();
            if (hand == null)
            {
                Debug.LogError($"{nameof(PlayerPunchCooldownFeedback)} could not find bone '{settings.CooldownHandBoneName}'.", this);
                enabled = false;
                return;
            }

            cooldownAura = CreateCooldownAura();
            readyFlash = CreateReadyFlash();
            if (settings.EnemyContactSmokeMaterial != null)
                contactSmoke = CreateContactSmoke();
            tintRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            tint = new MaterialPropertyBlock();
        }

        public void ShowReady()
        {
            if (!IsInitialized())
                return;

            visible = true;
            wasCoolingDown = false;
            showContactCooldown = false;
            ClearContactFeedback();
            CancelReadyFeedback();
            ApplyAura(1f, false);
        }

        public void Hide()
        {
            visible = false;
            wasCoolingDown = false;
            showContactCooldown = false;
            ClearContactFeedback();
            CancelReadyFeedback();
            if (cooldownAura != null)
                cooldownAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            RestoreHandScale();
        }

        public void SetCooldownState(float progress, bool coolingDown, bool hitEnemyBody = false)
        {
            if (!visible || !IsInitialized())
                return;

            progress = Mathf.Clamp01(progress);
            showContactCooldown = coolingDown && hitEnemyBody;
            if (!showContactCooldown)
                ClearContactFeedback();
            bool stateChanged = coolingDown != wasCoolingDown;
            if (stateChanged)
            {
                cooldownAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (wasCoolingDown)
                {
                    readyPopStartedAt = Time.time;
                    PlayReadyFlash();
                }
                else
                    CancelReadyFeedback();
            }

            wasCoolingDown = coolingDown;
            ApplyAura(progress, coolingDown);
        }

        private void Update()
        {
            RestoreHandScale();
        }

        private void LateUpdate()
        {
            RestoreHandScale();
            if (!visible || hand == null)
                return;

            animatedHandScale = hand.localScale;
            // PLAYER-008: layer the transient accent over the authored pose; never touch the player root.
            float popProgress = settings.ReadyPopDuration > 0f
                ? (Time.time - readyPopStartedAt) / settings.ReadyPopDuration
                : 1f;
            float popScale = popProgress >= 0f && popProgress < 1f && settings.ReadyPopScale != null
                ? Mathf.Max(0.01f, settings.ReadyPopScale.Evaluate(popProgress))
                : 1f;
            hand.localScale = animatedHandScale * (scaleMultiplier * popScale);
            hasScaleOverride = true;
            if (showContactCooldown && !FeedbackTimeController.IsSuspended)
                ApplyContactFeedback();
            else
                ClearContactFeedback();
        }

        private void OnDisable()
        {
            Hide();
        }

        public void CancelReadyFeedback()
        {
            readyPopStartedAt = float.NegativeInfinity;
            if (readyFlash != null)
                readyFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDestroy()
        {
            RestoreHandScale();
            if (cooldownAura != null)
                Destroy(cooldownAura.gameObject);
            if (readyFlash != null)
                Destroy(readyFlash.gameObject);
            if (contactSmoke != null)
                Destroy(contactSmoke.gameObject);
        }

        private bool IsInitialized()
        {
            return settings != null && hand != null && cooldownAura != null && readyFlash != null;
        }

        private Transform FindHand()
        {
            if (settings == null)
                return null;

            Transform[] descendants = GetComponentsInChildren<Transform>(true);
            foreach (Transform descendant in descendants)
            {
                if (descendant.name == settings.CooldownHandBoneName)
                    return descendant;
            }

            Animator animator = GetComponentInChildren<Animator>(true);
            return animator != null && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.RightHand)
                : null;
        }

        private ParticleSystem CreateCooldownAura()
        {
            ParticleSystem effect = CreateParticleSystem("Punch Cooldown Aura");
            var main = effect.main;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = settings.CooldownAuraLifetime;
            main.startSpeed = 0.05f;
            main.startSize = settings.CooldownAuraParticleSize;
            main.maxParticles = 128;

            var emission = effect.emission;
            emission.enabled = true;
            emission.rateOverTime = settings.CooldownAuraMinimumEmission;

            var shape = effect.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = settings.CooldownAuraRadius;

            var noise = effect.noise;
            noise.enabled = true;
            noise.strength = 0.08f;
            noise.frequency = 1.2f;
            noise.scrollSpeed = 0.35f;

            var size = effect.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.25f, 1f, 1f));
            return effect;
        }

        private ParticleSystem CreateReadyFlash()
        {
            ParticleSystem effect = CreateParticleSystem("Punch Ready Flash");
            var main = effect.main;
            main.loop = false;
            main.duration = 0.25f;
            main.startLifetime = settings.ReadyFlashLifetime;
            main.startSpeed = settings.ReadyFlashSpeed;
            main.startSize = settings.ReadyFlashParticleSize;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = settings.ReadyFlashColor;
            main.maxParticles = settings.ReadyFlashParticleCount;

            var emission = effect.emission;
            emission.enabled = false;

            var shape = effect.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = settings.CooldownAuraRadius;
            shape.radiusThickness = 1f;

            var rotation = effect.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

            var color = effect.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;

            var size = effect.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            effect.GetComponent<ParticleSystemRenderer>().sharedMaterial = settings.ReadyFlashMaterial;
            return effect;
        }

        private ParticleSystem CreateContactSmoke()
        {
            var effect = CreateParticleSystem("Punch Contact Smoke");
            var animator = GetComponentInChildren<Animator>(true);
            Transform knuckle = animator != null && animator.isHuman
                ? animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : null;
            if (knuckle != null && knuckle.IsChildOf(hand))
                effect.transform.SetParent(knuckle, false);

            var main = effect.main;
            main.loop = true;
            main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.34f, .50f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.36f, .51f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 12;

            var shape = effect.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = .075f;

            var velocity = effect.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-.17f, .17f);
            velocity.y = new ParticleSystem.MinMaxCurve(1.05f, 1.55f);
            velocity.z = new ParticleSystem.MinMaxCurve(-.17f, .17f);

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(.58f, 0f), new GradientAlphaKey(1f, .13f), new GradientAlphaKey(0f, 1f) });
            var color = effect.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            var size = effect.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .65f, 1f, 1.55f));
            effect.GetComponent<ParticleSystemRenderer>().sharedMaterial = settings.EnemyContactSmokeMaterial;
            return effect;
        }

        private ParticleSystem CreateParticleSystem(string objectName)
        {
            var effectObject = new GameObject(objectName);
            effectObject.transform.SetParent(hand, false);
            ParticleSystem effect = effectObject.AddComponent<ParticleSystem>();
            effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = effect.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.stopAction = ParticleSystemStopAction.None;

            ParticleSystemRenderer effectRenderer = effect.GetComponent<ParticleSystemRenderer>();
            effectRenderer.sharedMaterial = settings.CooldownParticleMaterial;
            effectRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            effectRenderer.receiveShadows = false;
            return effect;
        }

        private void ApplyAura(float progress, bool coolingDown)
        {
            scaleMultiplier = Mathf.Lerp(settings.CooldownHandScale, settings.ReadyHandScale,
                Mathf.SmoothStep(0f, 1f, progress));

            if (!settings.EnableCooldownAura)
            {
                if (!cooldownAura.isStopped || cooldownAura.particleCount > 0)
                    cooldownAura.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                return;
            }

            var main = cooldownAura.main;
            main.startColor = coolingDown ? settings.CooldownAuraColor : settings.ReadyAuraColor;
            main.startSize = settings.CooldownAuraParticleSize * Mathf.Lerp(0.65f, 1f, progress);

            var emission = cooldownAura.emission;
            emission.rateOverTime = Mathf.Lerp(
                settings.CooldownAuraMinimumEmission,
                settings.CooldownAuraMaximumEmission,
                progress);
            if (!cooldownAura.isPlaying)
                cooldownAura.Play(true);
        }

        private void ApplyContactFeedback()
        {
            SetFistHeat(.88f);
            if (contactSmoke == null)
                return;

            var emitter = contactSmoke.transform;
            emitter.position = emitter.parent.position + Vector3.up * .10f;
            bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            var main = contactSmoke.main;
            main.startColor = new Color(.94f, .92f, .91f, reduced ? .38f : .73f);
            var emission = contactSmoke.emission;
            emission.rateOverTime = reduced ? 6f : 15f;
            if (!contactSmoke.isPlaying)
            {
                contactSmoke.Play();
                contactSmoke.Emit(reduced ? 1 : 2);
            }
        }

        private void ClearContactFeedback()
        {
            SetFistHeat(0f);
            if (contactSmoke != null && (!contactSmoke.isStopped || contactSmoke.particleCount > 0))
                contactSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void SetFistHeat(float heat)
        {
            if (heat == appliedHeat || tintRenderers == null)
                return;

            appliedHeat = heat;
            foreach (var renderer in tintRenderers)
            {
                if (renderer == null)
                    continue;
                renderer.GetPropertyBlock(tint);
                tint.SetFloat(FistHeatProperty, heat);
                renderer.SetPropertyBlock(tint);
            }
        }

        private void PlayReadyFlash()
        {
            readyFlash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = readyFlash.main;
            main.startColor = settings.ReadyFlashColor;
            int count = settings.ReadyFlashParticleCount;
            if (PlayerPreferences.Enabled(PlayerPreference.ReducedEffects)
                || PlayerPreferences.Enabled(PlayerPreference.ReducedFlashes))
                count = Mathf.Min(count, 3);
            readyFlash.Emit(count);
        }

        private void RestoreHandScale()
        {
            if (hasScaleOverride && hand != null)
                hand.localScale = animatedHandScale;
            hasScaleOverride = false;
        }
    }
}
