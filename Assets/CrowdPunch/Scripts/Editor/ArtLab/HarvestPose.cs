using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Presentation;
using Unity.Entities;
using UnityEngine;

namespace CrowdPunch.Editor.ArtLab
{
    // PLAYER-005/008/009: pose the rendered skeleton after contact and cooldown have been evaluated.
    // Restore the locals immediately after sampling, before rendering or another gameplay tick.
    internal sealed class HarvestPose
    {
        private PlayerController player;
        private PlayerPunch punch;
        private PlayerHealth health;
        private Animator animator;
        private Transform spine, head, left, right, strikeAnchor;
        private HarvestPlayerMesh model;
        private float punchTime, dashTime, landingTime, hitTime;
        private World world;
        private float lastWeight = -1;

        internal void Bind()
        {
            if (player != null) return;
            if (model != null) Release();
            player = Object.FindAnyObjectByType<PlayerController>();
            if (player == null) return;
            animator = player.GetComponentInChildren<Animator>(true);
            punch = player.GetComponent<PlayerPunch>();
            health = player.GetComponent<PlayerHealth>();
            if (animator == null || !animator.isHuman || punch == null || health == null) return;
            spine = animator.GetBoneTransform(HumanBodyBones.Spine);
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            left = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            right = animator.GetBoneTransform(HumanBodyBones.RightHand);
            strikeAnchor = PlayerPunchAnimation.ResolveStrikeAnchor(animator);
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin == null) return;
            model = new HarvestPlayerMesh(skin);
            ResetEvents();
            punch.PunchStarted += Strike;
            punch.PunchStateReset += ResetEvents;
            player.DashStarted += Dash;
            player.DashEnded += Land;
            health.DamageAccepted += Hit;
        }

        private void ResetEvents() => punchTime = dashTime = landingTime = hitTime = float.NegativeInfinity;
        private void Strike() { punchTime = Time.time; hitTime = float.NegativeInfinity; }
        private void Dash() => dashTime = Time.time;
        private void Land() => landingTime = Time.time;
        private void Hit(Vector3 direction) => hitTime = Time.time;

        // A quick attack, a held extreme and an eased release. Ages use the game's
        // scaled clock so the silhouette holds through a freeze and pauses with the scene.
        internal static float Accent(float age, float peak, float hold, float end)
        {
            if (age < 0 || age >= end) return 0;
            if (age < peak) return Mathf.SmoothStep(0, 1, age / peak);
            return Mathf.SmoothStep(1, 0, Mathf.InverseLerp(hold, end, age));
        }

        internal Vector3? Apply(float weight)
        {
            if (model == null || weight <= 0 || player == null || spine == null || left == null || right == null ||
                head == null || health == null || health.IsDefeated || !animator.isActiveAndEnabled) return null;
            float t = Time.time;
            float strike = Accent(t - punchTime, 0, .055f, .19f);
            float recoil = Accent(t - punchTime - .075f, .085f, .10f, .26f);
            float dash = player.IsDashing ? Accent(t - dashTime, .036f, .30f, .40f) : 0;
            float land = Accent(t - landingTime, .026f, .052f, .15f);
            float hit = Accent(t - hitTime, .025f, .05f, .19f);
            float moving = Mathf.Clamp01(player.LocomotionVelocity.magnitude * .15f) * (1 - dash);
            float stride = animator.GetCurrentAnimatorStateInfo(0).normalizedTime * (2 * Mathf.PI);
            float breath = Mathf.Sin(t * 3.9f) * (1 - moving);
            float plant = Mathf.Cos(stride * 2) * moving;
            float squash = weight * (.14f * land + .10f * hit + .08f * dash + .05f * recoil
                + .043f * plant - .023f * breath - .055f * strike);

            var torsoScale = spine.localScale;
            var torsoRotation = spine.localRotation;
            var headScale = head.localScale;
            var leftScale = left.localScale;
            var rightScale = right.localScale;
            try
            {
                float width = 1 + .11f * weight + squash * .5f;
                spine.localScale = Vector3.Scale(torsoScale, new Vector3(width, 1 - squash, width));
                float pitch = 13 * dash + 7 * strike - 5 * recoil - 9 * hit + 3 * land + 1.8f * breath;
                float twist = -9 * strike + 5 * recoil + 4 * Mathf.Sin(stride) * moving;
                spine.rotation = Quaternion.AngleAxis(weight * pitch, player.transform.right)
                    * Quaternion.AngleAxis(weight * twist, Vector3.up) * spine.rotation;
                head.localScale = headScale * (1 + .14f * weight);
                left.localScale = leftScale * (1 + .19f * weight);
                right.localScale = rightScale * (1 + (.20f + .46f * strike - .09f * recoil) * weight);
                model.Show();
                return strikeAnchor != null ? strikeAnchor.position : null;
            }
            finally
            {
                spine.localScale = torsoScale;
                spine.localRotation = torsoRotation;
                left.localScale = leftScale;
                right.localScale = rightScale;
                head.localScale = headScale;
            }
        }

        internal void Restore() => model?.Hide();

        internal void SetStride(float weight)
        {
            var current = World.DefaultGameObjectInjectionWorld;
            if (world == current && lastWeight == weight) return;
            if (world != current) SetWeight(world, 0);
            world = current;
            lastWeight = SetWeight(world, weight) ? weight : -1;
        }

        private static bool SetWeight(World target, float weight)
        {
            if (target == null || !target.IsCreated) return false;
            var handle = target.Unmanaged.GetExistingUnmanagedSystem<EnemyAnimationSystem>();
            if (handle == SystemHandle.Null) return false;
            // Only the system's next job sees this value. Never retain a system ref across frames.
            target.Unmanaged.GetUnsafeSystemRef<EnemyAnimationSystem>(handle).PreviewJogWeight = weight;
            return true;
        }

        internal void Release()
        {
            model?.Release();
            model = null;
            SetWeight(world, 0);
            world = null;
            lastWeight = -1;
            if (punch != null)
            {
                punch.PunchStarted -= Strike;
                punch.PunchStateReset -= ResetEvents;
            }
            if (player != null)
            {
                player.DashStarted -= Dash;
                player.DashEnded -= Land;
            }
            if (health != null) health.DamageAccepted -= Hit;
            player = null;
        }
    }
}
