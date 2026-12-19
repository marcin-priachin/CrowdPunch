using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.UI;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    // Presentation-only endpoint: two copied hand slots, never ECS entities.
    public sealed class BossAttackTelegraphs : MonoBehaviour
    {
        private static BossAttackTelegraphs active;
        private readonly Mesh[] meshes = new Mesh[2];
        private readonly MeshRenderer[] renderers = new MeshRenderer[2];
        private readonly bool[] seen = new bool[2];
        internal const int SliceCount = 65;
        private readonly Vector3[][] outlines = { new Vector3[SliceCount * 2], new Vector3[SliceCount * 2] };
        private readonly uint?[] outlinedAttack = new uint?[2];
        private readonly List<Vector3> vertices = new List<Vector3>(2048);
        private readonly List<Color> colors = new List<Color>(2048);
        private readonly List<int> indices = new List<int>(2048);
        private Matrix4x4 worldToLocal;
        private Material material;
        private GatekeeperAttackParticles particles;
        private uint restart;
        private bool encounterSeen;

        private void OnEnable() { active = this; restart = GameRestartRegistry.Sequence; }
        private void OnDisable()
        {
            if (active == this) active = null;
            Clear();
        }
        private void OnDestroy()
        {
            particles?.Dispose();
            foreach (var mesh in meshes) if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
        private void Clear(bool preserveClearEffects = false)
        {
            foreach (var renderer in renderers) if (renderer != null) renderer.enabled = false;
            particles?.Clear(preserveClearEffects);
        }
        private void LateUpdate()
        {
            bool restarted = restart != GameRestartRegistry.Sequence;
            if (restarted || FeedbackTimeController.IsSuspended || !encounterSeen)
            {
                restart = GameRestartRegistry.Sequence;
                bool preserveHit = encounterSeen && !restarted && FeedbackTimeController.AllowsLaunchTrails;
                Clear(preserveHit);
                if (preserveHit) particles?.Tick(Time.unscaledDeltaTime);
                return;
            }
            for (int i = 0; i < seen.Length; i++) if (!seen[i]) particles?.Cancel(i);
            particles?.Tick(Time.unscaledDeltaTime);
        }
        public static void BeginFrame()
        {
            if (active == null) return;
            active.encounterSeen = false;
            for (int i = 0; i < 2; i++)
            {
                active.seen[i] = false;
                if (active.renderers[i] == null) continue;
                if (!active.renderers[i].enabled) active.outlinedAttack[i] = null;
                active.renderers[i].enabled = false;
            }
        }
        public static void KeepEncounter()
        {
            if (active != null) active.encounterSeen = true;
        }
        internal static void Publish(int slot, Vector3 center, in FixedList512Bytes<float2> path, Vector3 direction,
            Vector3 position, float width, float reach, BossAttack attack, BossHandPhase phase, uint sequence,
            float progress, float groundHeight)
        {
            if (active == null || FeedbackTimeController.IsSuspended || slot < 0 || slot >= 2) return;
            active.EnsureResources();
            active.seen[slot] = true;
            active.particles.ShowHand(slot, position, attack, phase, sequence, groundHeight);
            if (phase == BossHandPhase.Anticipation)
                active.Draw(slot, center, path, direction, width, reach, attack, sequence, progress, groundHeight);
        }
        public static void Strike(BossAttack attack, Vector3 position, Vector3 direction, float width, bool contact)
        {
            if (active == null || FeedbackTimeController.IsSuspended) return;
            active.EnsureResources();
            active.particles.Strike(attack, position, direction, width, contact);
        }
        public static void Hit(Vector3 position, Vector3 direction, BossHitCue cue)
        {
            if (active == null || FeedbackTimeController.IsSuspended &&
                !(cue == BossHitCue.HeadDamage && FeedbackTimeController.AllowsLaunchTrails)) return;
            active.EnsureResources();
            active.particles.Hit(position, direction, cue);
        }
        private void EnsureResources()
        {
            if (material == null) material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            if (particles == null) particles = new GatekeeperAttackParticles(transform, material);
        }
        private void Draw(int slot, Vector3 center, in FixedList512Bytes<float2> path, Vector3 direction, float width, float reach,
            BossAttack attack, uint sequence, float progress, float groundHeight)
        {
            if (meshes[slot] == null)
            {
                var go = new GameObject("Gatekeeper cartoon attack area " + slot);
                go.transform.SetParent(transform, false);
                meshes[slot] = new Mesh { name = "Gatekeeper attack footprint " + slot };
                meshes[slot].MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = meshes[slot];
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderers[slot] = renderer;
            }
            vertices.Clear(); colors.Clear(); indices.Clear();
            worldToLocal = transform.worldToLocalMatrix;
            var outline = outlines[slot];
            center.y = groundHeight + .045f;
            direction.y = 0;
            direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            progress = Mathf.Clamp01(progress);
            float commit = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .96f, progress));
            Color warm = Color.Lerp(new Color(1, .68f, .08f), new Color(1, .18f, .045f), commit);
            Color fill = warm; fill.a = Mathf.Lerp(.18f, .35f, progress);
            int count = attack == BossAttack.Slam ? 48 : outline.Length;
            Vector3 arrowDirection = attack == BossAttack.Sweep ? side : direction;
            Vector3 marker = center;
            if (attack == BossAttack.Slam)
            {
                for (int i = 0; i < count; i++)
                {
                    float a = i * Mathf.PI * 2 / count;
                    outline[i] = center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * width;
                }
                for (int i = 0; i < count; i++) Triangle(center, outline[i], outline[(i + 1) % count], fill);
            }
            else
            {
                // Only urgency changes during a committed wind-up. Keep one outline per hand.
                if (outlinedAttack[slot] != sequence)
                {
                    BuildStrikeOutline(path, arrowDirection, reach, center.y, outline);
                    outlinedAttack[slot] = sequence;
                }
                for (int i = 1; i < SliceCount; i++)
                    Quad(outline[i - 1], outline[i], outline[count - 1 - i], outline[count - i], fill);
                float2 point = path[attack == BossAttack.Lunge ? (path.Length - 1) * 2 / 3 : path.Length / 2];
                marker = new Vector3(point.x, center.y, point.y);
            }
            Color ink = new Color(.095f, .055f, .16f, .9f);
            float winding = 0;
            for (int i = 0; i < count; i++)
            {
                Vector3 a = outline[i], b = outline[(i + 1) % count];
                winding += a.x * b.z - b.x * a.z;
            }
            for (int i = 0; i < count; i++)
            {
                Vector3 a = outline[i], b = outline[(i + 1) % count];
                // Both border bands sit inside the original footprint, so urgency never grows its area.
                Vector3 inward = Vector3.Cross(Vector3.up, b - a).normalized;
                if (winding > 0) inward = -inward;
                Quad(a, b, b + inward * .28f, a + inward * .28f, ink, .004f);
                float stripe = .20f + commit * .045f;
                Quad(a + inward * .065f, b + inward * .065f, b + inward * stripe, a + inward * stripe, warm, .008f);
            }
            // Filled cream chevrons share the chunky initial-trajectory arrow language.
            Vector3 arrowSide = Vector3.Cross(Vector3.up, arrowDirection);
            float size = Mathf.Min(.85f, width * .32f);
            Color cream = new Color(1, .95f, .72f, .76f + .24f * commit);
            if (attack == BossAttack.Slam)
            {
                for (int i = 0; i < 4; i++)
                {
                    Vector3 axis = Quaternion.Euler(0, i * 90, 0) * Vector3.forward;
                    Vector3 cross = Vector3.Cross(Vector3.up, axis);
                    Vector3 tip = center + axis * width * .35f;
                    Triangle(tip, tip + axis * size + cross * size * .55f, tip + axis * size - cross * size * .55f, cream, .012f);
                }
            }
            else
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 tip = marker + arrowDirection * (i * size * 1.5f);
                    Triangle(tip + arrowDirection * size * .5f, tip - arrowDirection * size * .5f + arrowSide * size * .55f,
                        tip - arrowDirection * size * .5f - arrowSide * size * .55f, cream, .012f);
                }
            var mesh = meshes[slot];
            mesh.Clear(false); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices, 0);
            renderers[slot].enabled = true;
        }
        // BOSS-008: slice the swept hand discs along the strike axis. This produces a single
        // translucent strip even when court clamping collapses several path samples together.
        // Paint the physical reach. As with the slam, the player's own disc must clear the edge.
        internal static void BuildStrikeOutline(in FixedList512Bytes<float2> path, Vector3 direction,
            float radius, float height, Vector3[] result)
        {
            float2 axis = new float2(direction.x, direction.z);
            float2 side = new float2(axis.y, -axis.x);
            FixedList512Bytes<float2> local = default;
            float min = float.MaxValue, max = float.MinValue;
            for (int i = 0; i < path.Length; i++)
            {
                float x = math.dot(path[i], axis);
                local.Add(new float2(x, math.dot(path[i], side)));
                min = math.min(min, x - radius);
                max = math.max(max, x + radius);
            }
            for (int i = 0; i < SliceCount; i++)
            {
                // Cosine spacing keeps the rounded caps smooth even on a long lunge.
                float x = math.lerp(min, max, .5f - .5f * math.cos(math.PI * i / (SliceCount - 1)));
                float low = float.MaxValue, high = float.MinValue;
                for (int j = 0; j < local.Length; j++)
                {
                    float2 p = local[j];
                    float dx = x - p.x;
                    if (math.abs(dx) <= radius + .0001f)
                    {
                        float span = math.sqrt(math.max(0, radius * radius - dx * dx));
                        low = math.min(low, p.y - span);
                        high = math.max(high, p.y + span);
                    }
                    if (j == 0) continue;
                    // Include both tangents between adjacent discs, including the long straight sides.
                    float2 delta = local[j - 1] - p;
                    if (math.abs(delta.x) < .00001f) continue;
                    float2 normal = math.normalizesafe(new float2(-delta.y, delta.x)) * radius;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        float t = (dx - sign * normal.x) / delta.x;
                        if (t < 0 || t > 1) continue;
                        float y = p.y + sign * normal.y + delta.y * t;
                        low = math.min(low, y);
                        high = math.max(high, y);
                    }
                }
                float2 a = axis * x + side * low, b = axis * x + side * high;
                result[i] = new Vector3(a.x, height, a.y);
                result[SliceCount * 2 - 1 - i] = new Vector3(b.x, height, b.y);
            }
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float lift = 0)
        { Triangle(a, b, c, color, lift); Triangle(a, c, d, color, lift); }
        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, float lift = 0)
        {
            Vector3 offset = Vector3.up * lift;
            vertices.Add(worldToLocal.MultiplyPoint3x4(a + offset));
            vertices.Add(worldToLocal.MultiplyPoint3x4(b + offset));
            vertices.Add(worldToLocal.MultiplyPoint3x4(c + offset));
            for (int i = 0; i < 3; i++) { colors.Add(color); indices.Add(indices.Count); }
        }
    }
}
