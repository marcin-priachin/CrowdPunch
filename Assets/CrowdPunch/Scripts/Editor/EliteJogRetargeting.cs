using UnityEngine;

namespace CrowdPunch.Editor
{
    // INFO-004: retarget human footwork once at export. The Giant has short
    // shins and long, rigid boots, so copying human ankle roll folds the toes under.
    internal sealed class EliteJogRetargeting
    {
        private readonly Transform hip, model;
        private readonly Quaternion idleHip;
        private readonly Vector3 idlePosition;
        private readonly Leg left, right;
        private float meanHeight, extent;

        public EliteJogRetargeting(Animator animator)
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            animator.Rebind();
            animator.Play("Base Layer.Motion0", 0, 0f);
            animator.Update(0f);
            model = animator.transform;
            hip = animator.GetBoneTransform(HumanBodyBones.Hips);
            idleHip = hip.rotation;
            idlePosition = hip.position;
            left = new Leg(animator, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
                HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes);
            right = new Leg(animator, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
                HumanBodyBones.RightFoot, HumanBodyBones.RightToes);
        }

        // Mirrored clips start on different feet. Align maximum left lead before
        // blending directions, including the wrap from forward-left to forward.
        public float MeasureStride(Animator animator, Vector3 direction, int frames)
        {
            float contact = 0, best = float.NegativeInfinity;
            meanHeight = 0;
            left.Reset();
            right.Reset();
            for (int i = 0; i < frames; i++)
            {
                float phase = i / (float)frames;
                animator.Play("Base Layer.Locomotion", 0, phase);
                animator.Update(0f);
                meanHeight += hip.position.y / frames;
                float lead = left.Measure(hip, direction) - right.Measure(hip, direction);
                if (lead <= best) continue;
                best = lead;
                contact = phase;
            }
            // Equal travel for both legs keeps the planted foot moving at the
            // measured stride speed. Leave room for both boots on lateral steps.
            float halfTravel = (left.Travel + right.Travel) * .25f;
            extent = Mathf.Min(.31f, halfTravel, .15f / Mathf.Max(.01f, Mathf.Abs(direction.x)));
            return contact;
        }

        public void PlantFeet(float phase, Vector3 direction)
        {
            Vector3 l = left.Target(hip, direction, phase, extent, -1);
            Vector3 r = right.Target(hip, direction, Mathf.Repeat(phase + .5f, 1f), extent, 1);
            hip.rotation = Quaternion.Slerp(idleHip, hip.rotation, .45f);
            // Preserve the jog's weight transfer while leaving some flex in both knees.
            float height = .88f + (hip.position.y - meanHeight) * .5f;
            height = Mathf.Min(height, left.Reach(hip, l), right.Reach(hip, r));
            Vector3 origin = new Vector3(hip.position.x, model.position.y, hip.position.z);
            hip.position = origin + Vector3.up * height;
            left.Solve(origin + l);
            right.Solve(origin + r);
        }

        public void PlantTurn()
        {
            // Keep the shared turn's ankle paths in pelvis space. Anchor the
            // supporting boot to the same idle reference used at playback.
            hip.SetPositionAndRotation(idlePosition, idleHip);
            float support = Mathf.Min(left.Ankle.y, right.Ankle.y);
            left.PlantTurn(model.position.y, support);
            right.PlantTurn(model.position.y, support);
        }

        private sealed class Leg
        {
            private readonly Transform thigh, shin, foot, toes;
            private readonly Quaternion thighRotation, shinRotation, footRotation, toeRotation;
            private readonly Vector3 upper, lower;
            private readonly float soleHeight;
            private float min, max;

            public Leg(Animator animator, HumanBodyBones upperBone, HumanBodyBones lowerBone,
                HumanBodyBones ankle, HumanBodyBones toe)
            {
                thigh = animator.GetBoneTransform(upperBone);
                shin = animator.GetBoneTransform(lowerBone);
                foot = animator.GetBoneTransform(ankle);
                toes = animator.GetBoneTransform(toe);
                thighRotation = thigh.rotation;
                shinRotation = shin.rotation;
                footRotation = foot.rotation;
                toeRotation = toes.rotation;
                upper = shin.position - thigh.position;
                lower = foot.position - shin.position;
                soleHeight = foot.position.y - animator.transform.position.y;
            }

            public float Travel => max - min;
            public Vector3 Ankle => foot.position;

            public void PlantTurn(float floor, float support)
            {
                var target = Ankle;
                target.y = floor + soleHeight + (target.y - support);
                Solve(target);
            }

            public void Reset() { min = float.PositiveInfinity; max = float.NegativeInfinity; }

            public float Measure(Transform hip, Vector3 direction)
            {
                float distance = Vector3.Dot(foot.position - hip.position, direction);
                min = Mathf.Min(min, distance);
                max = Mathf.Max(max, distance);
                return distance;
            }

            public Vector3 Target(Transform hip, Vector3 direction, float phase, float extent, int side)
            {
                float travel = Vector3.Dot(foot.position - hip.position, direction) - (max + min) * .5f;
                float swing = Mathf.Max(0, phase * 2 - 1);
                float progress = phase < .5f ? 1 - 4 * phase : Mathf.SmoothStep(-1, 1, swing);
                float lift = Mathf.Sin(Mathf.PI * swing);
                float stride = Mathf.Lerp(progress * extent, Mathf.Clamp(travel, -extent, extent), .5f * lift * lift);
                return new Vector3(side * .42f, soleHeight + .105f * lift * lift, 0) + direction * stride;
            }

            public float Reach(Transform hip, Vector3 target)
            {
                Vector3 delta = target - (thigh.position - hip.position);
                float reach = (upper.magnitude + lower.magnitude) * .97f;
                return delta.y + Mathf.Sqrt(Mathf.Max(0, reach * reach - delta.x * delta.x - delta.z * delta.z));
            }

            public void Solve(Vector3 target)
            {
                Vector3 delta = target - thigh.position;
                float along = (upper.sqrMagnitude - lower.sqrMagnitude + delta.sqrMagnitude) / (2 * delta.magnitude);
                float bend = Mathf.Sqrt(Mathf.Max(0, upper.sqrMagnitude - along * along));
                Vector3 knee = delta.normalized * along + Vector3.ProjectOnPlane(Vector3.forward, delta).normalized * bend;
                thigh.rotation = Quaternion.FromToRotation(upper, knee) * thighRotation;
                shin.rotation = Quaternion.FromToRotation(lower, delta - knee) * shinRotation;
                foot.rotation = footRotation;
                toes.rotation = toeRotation;
            }
        }
    }
}
