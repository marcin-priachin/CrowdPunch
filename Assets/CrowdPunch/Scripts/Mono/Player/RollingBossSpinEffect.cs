using CrowdPunch.Configuration;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    // ROLL-007: short wind strokes and a ground wake sit outside the animated model.
    internal sealed class RollingBossSpinEffect : System.IDisposable
    {
        private const int ArcCount = 2;
        private const int Segments = 20;
        private const int VerticesPerSlice = 5;
        private const int IndicesPerArc = Segments * (VerticesPerSlice - 1) * 6;
        private static readonly float[] CrossSection = { -1f, -.72f, 0f, .72f, 1f };
        private static readonly Color Ink = new Color(.055f, .19f, .33f, .92f);
        private static readonly Color Crest = new Color(.34f, .82f, .95f, .95f);
        private static readonly Color Wind = new Color(.87f, .99f, 1f, .94f);

        private readonly Transform root, windTransform;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly ParticleBurstPool dust;
        private readonly Vector3[] vertices = new Vector3[ArcCount * (Segments + 1) * VerticesPerSlice];
        private readonly Color[] colors = new Color[ArcCount * (Segments + 1) * VerticesPerSlice];
        private readonly int[] indices = new int[ArcCount * IndicesPerArc];
        private Vector3 lastDustPosition;
        private float angle, age, dustSide = 1f;
        private bool emittedDust;
        private int indexCount;

        public RollingBossSpinEffect(Transform parent, Material material)
        {
            root = new GameObject("Rolling Boss effects").transform;
            root.SetParent(parent, false);
            windTransform = new GameObject("Rolling Boss wind streaks").transform;
            windTransform.SetParent(root, false);
            mesh = new Mesh { name = "Rolling Boss wind streaks" };
            mesh.MarkDynamic();
            windTransform.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = windTransform.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;

            var library = Resources.Load<CombatVfxLibrary>("CombatVfxLibrary");
            dust = new ParticleBurstPool(root, library == null ? null : library.LaunchDust, 6);
            int write = 0;
            for (int arc = 0; arc < ArcCount; arc++)
            for (int segment = 0; segment < Segments; segment++)
            for (int across = 0; across < VerticesPerSlice - 1; across++)
            {
                int a = (arc * (Segments + 1) + segment) * VerticesPerSlice + across;
                int b = a + VerticesPerSlice;
                indices[write++] = a;
                indices[write++] = b;
                indices[write++] = a + 1;
                indices[write++] = a + 1;
                indices[write++] = b;
                indices[write++] = b + 1;
            }
        }

        public void Show(Vector3 ground, Vector3 direction, float radius, float deltaTime)
        {
            bool reduced = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            windTransform.position = ground;
            windTransform.localScale = Vector3.one * radius;
            angle = Mathf.Repeat(angle + deltaTime * (reduced ? 7f : 11f), 2f * Mathf.PI);
            age += deltaTime;
            float opacity = Mathf.Lerp(.48f, 1f, MMTween.EaseOutCubic(Mathf.Clamp01(age / .16f)));
            float kick = reduced ? 0f : 1f - Mathf.SmoothStep(0f, 1f, age / .30f);
            WriteArc(0, angle, 2.44f + kick * .55f, 1.24f, .62f, reduced ? .099f : .133f + kick * .035f,
                opacity * (reduced ? .78f : 1f));
            if (!reduced)
                WriteArc(1, angle + Mathf.PI, 1.88f, 1.15f, .94f, .083f, opacity * .83f);

            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            int desiredIndexCount = reduced ? IndicesPerArc : indices.Length;
            if (indexCount != desiredIndexCount)
            {
                mesh.SetIndices(indices, 0, desiredIndexCount, MeshTopology.Triangles, 0, false);
                mesh.bounds = new Bounds(Vector3.up * .55f, new Vector3(3f, 1.45f, 3f));
                indexCount = desiredIndexCount;
            }
            renderer.enabled = true;

            if (reduced || emittedDust && (ground - lastDustPosition).sqrMagnitude < radius * radius * .43f) return;
            lastDustPosition = ground;
            emittedDust = true;
            direction.y = 0f;
            direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, direction) * dustSide;
            dustSide = -dustSide;
            Vector3 origin = ground + (-direction * .84f + side * .56f) * radius + Vector3.up * .13f;
            dust.Show(origin, Vector3.up + side * .40f - direction * .72f, radius * .52f);
        }

        private void WriteArc(int arc, float start, float sweep, float radius, float height, float width, float opacity)
        {
            int vertex = arc * (Segments + 1) * VerticesPerSlice;
            for (int segment = 0; segment <= Segments; segment++)
            {
                float t = (float)segment / Segments;
                float heading = start - t * sweep;
                Vector3 outward = new Vector3(Mathf.Cos(heading), 0f, Mathf.Sin(heading));
                float taper = Mathf.Sin(t * Mathf.PI) * Mathf.Lerp(.52f, 1.40f, t);
                Vector3 center = outward * (radius + t * .075f) + Vector3.up * (height + t * .14f);
                Vector3 cross = (outward + Vector3.up * .75f) * (width * taper);
                for (int across = 0; across < VerticesPerSlice; across++, vertex++)
                {
                    vertices[vertex] = center + cross * CrossSection[across];
                    Color color = across == 0 || across == VerticesPerSlice - 1 ? Ink : across == 1 ? Crest : Wind;
                    color.a *= opacity;
                    colors[vertex] = color;
                }
            }
        }

        public void Hide()
        {
            renderer.enabled = false;
            angle = age = 0f;
            emittedDust = false;
            dustSide = 1f;
        }

        public void Clear()
        {
            Hide();
            dust.Clear();
        }

        public void Dispose()
        {
            Object.Destroy(root.gameObject);
            Object.Destroy(mesh);
        }
    }
}
