using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    // VISION-006. The north arcade's three outlets feed a single stone-lined channel.
    internal static class QuarrySpillways
    {
        private static readonly Color Chalk = new(.93f, .73f, .46f);
        private static readonly Color Slate = new(.095f, .28f, .30f);
        private static readonly Color Jade = new(.035f, .535f, .53f);
        private static readonly Color Foam = new(.86f, 1.29f, 1.22f);
        private const float WaterY = -.32f;

        internal static Mesh Build(QuarryBanks layout, bool water)
        {
            var mesh = new PerimeterMesh();
            if (water)
            {
                Channel(mesh, layout);
                Outlet(mesh, layout.Left, 1.73f);
                Outlet(mesh, layout.Right, 1.73f);
                if (layout.HasMiddle) Outlet(mesh, layout.Middle, 2.45f);
            }

            // Use the same grass around the court and at the former pine sites.
            for (int i = 0; i < layout.Grass.Count; i++)
                Grove(mesh, layout, layout.Grass[i], i + 36, Vector2.one);

            var c = layout.Center;
            var h = layout.HalfSize;
            int across = Mathf.Max(3, Mathf.RoundToInt(h.x * .18f));
            int down = Mathf.Max(3, Mathf.RoundToInt(h.y * .18f));
            for (int i = 0; i < across; i++)
            {
                float x = c.x + Mathf.Lerp(-h.x + 6, h.x - 6, i / (across - 1f));
                Grove(mesh, layout, new(x, -1.12f, c.y - h.y - 3.28f), i, new(1, .61f));
            }
            for (int i = 0; i < down; i++)
            {
                float z = c.y + Mathf.Lerp(-h.y + 6, h.y - 6, i / (down - 1f));
                Grove(mesh, layout, new(c.x + h.x + 3.3f, -1.12f, z), i + 9, new(.62f, 1));
                Grove(mesh, layout, new(c.x - h.x - 3, -1.12f, z), i + 18, new(.62f, 1));
            }
            foreach (int x in new[] {-46, -23, -11, 12, 24, 46})
                Grove(mesh, layout, new(c.x + x * h.x / 50, -1.12f, c.y + h.y + 2.88f), x, new(1, .40f));
            return mesh.Finish("Jade Falls - channel and banks", Vector3.one);
        }

        private static void Channel(PerimeterMesh mesh, QuarryBanks layout)
        {
            float center = layout.Center.x;
            float half = layout.HalfSize.x + 2;
            float channel = layout.Left.z - 5.5f;
            Box(mesh, new(center, WaterY, channel), new(half * 2, .9f, 6.6f), Jade, 1);
            int blocks = Mathf.RoundToInt((half * 2 + 1) / 5);
            float length = (half * 2 + 1) / blocks;
            foreach (float z in new[] {channel - 3.4f, channel + 3.4f})
            {
                Box(mesh, new(center, -.18f, z), new(half * 2 + 1, 1.1f, .5f), Slate);
                for (int i = 0; i < blocks; i++)
                    Box(mesh, new(center + (i + .5f - blocks * .5f) * length, .04f, z),
                        new(length - .04f, .23f, .68f), Chalk);
            }
            foreach (float x in new[] {center - half - .25f, center + half + .25f})
                Box(mesh, new(x, .04f, channel), new(.55f, 1.3f, 7), Chalk);
        }

        private static void Outlet(PerimeterMesh mesh, Vector3 arch, float width)
        {
            Box(mesh, arch + new Vector3(0, 5.78f, -1.8f), new(width * 2 + 1, .74f, 2.3f), Chalk);
            Box(mesh, arch + new Vector3(0, 5.24f, -1.75f), new(width * 2 + .55f, .37f, 1.72f), Slate);
            foreach (int sign in new[] {-1, 1})
                Box(mesh, arch + new Vector3(sign * (width + .22f), 6.3f, -1.7f),
                    new(.47f, .55f, 2.52f), Slate);
            Cascade(mesh, arch, width);
            for (int i = -3; i <= 3; i++)
                Froth(mesh, new(arch.x + i * width * .44f, WaterY, arch.z - 5.52f + .27f * (i % 2)),
                    .78f + .22f * Mathf.Cos(i * 2 + arch.x), i + arch.x);
        }

        // UV0 carries surface type, local coordinates and animation phase.
        private static void Box(PerimeterMesh mesh, Vector3 top, Vector3 size, Color color, float kind = 0)
        {
            int start = mesh.Count;
            for (int j = 0; j < 8; j++)
            {
                var corner = new Vector3(j % 4 is 0 or 3 ? -.5f : .5f, j < 4 ? -1 : 0, j % 4 < 2 ? -.5f : .5f);
                mesh.Vertex(top + Vector3.Scale(size, corner), color, new(kind, 0, 0, 0));
            }
            mesh.JoinRings(4);
            mesh.Quad(start + 4, start + 5, start + 6, start + 7);
            mesh.Quad(start, start + 3, start + 2, start + 1);
        }

        private static void Cascade(PerimeterMesh mesh, Vector3 arch, float width)
        {
            // Closed cross-sections bend over the lip and stretch under gravity.
            const int sides = 24;
            for (int row = -1; row <= 20; row++)
            {
                float t = Mathf.Max(row, 0) / 20f;
                float top = arch.y + 6.06f;
                float drop = top - WaterY + .39f;
                var center = new Vector3(arch.x, top - drop * t * t, arch.z - (row < 0 ? .66f : 2.88f + 2.3f * t));
                Vector3 normal = new Vector3(0, 2.3f, -2 * drop * t).normalized;
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2 * Mathf.PI * i / sides;
                    float u = Mathf.Cos(angle);
                    float depth = Mathf.Sin(angle) * (.36f - .17f * t);
                    var p = center + normal * depth + Vector3.right * (width * u * (1 - .22f * t + .13f * t * t));
                    mesh.Vertex(p, Jade, new(2, u, t, arch.x));
                }
                if (row >= 0) mesh.JoinRings(sides);
            }
        }

        private static void Froth(PerimeterMesh mesh, Vector3 center, float size, float phase)
        {
            const int sides = 9;
            for (int j = 0; j <= 4; j++)
            {
                float h = j / 4f;
                float r = Mathf.Sqrt(1 - h * h);
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2 * Mathf.PI * i / sides;
                    var delta = new Vector3(Mathf.Cos(angle) * r, h, Mathf.Sin(angle) * r);
                    mesh.Vertex(center + size * delta, Foam, new(3, h, 0, phase));
                }
                if (j > 0) mesh.JoinRings(sides);
            }
        }

        private static void Grove(PerimeterMesh mesh, QuarryBanks layout, Vector3 anchor, int seed, Vector2 spread)
        {
            float scale = 1.15f + .37f * Mathf.Sin(seed * 71);
            // Full blade reach plus the maximum wind displacement and a small gap.
            var radius = new Vector3(1.7f * spread.x + .32f, 1.3f * scale, 1.7f * spread.y + .194f);
            if (!layout.TryPlaceGrass(anchor, radius, out var p)) return;
            for (int i = 0; i < 12; i++)
            {
                float a = i * 2.4f + seed;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var side = Vector3.Cross(dir, Vector3.up);
                dir.x *= spread.x;
                dir.z *= spread.y;
                float height = scale * (1.72f + .88f * Mathf.Sin(i * 1.27f + seed));
                Vector3 root = p + dir * .63f;
                Vector3 mid = root + dir * .41f + Vector3.up * (height * .69f);
                Vector3 tip = root + dir * 1.07f + Vector3.up * height;
                var leaf = Color.Lerp(new(.035f, .27f, .20f), new(.49f, .76f, .17f), (i % 4) / 3f);
                int start = mesh.Count;
                mesh.Vertex(root, leaf * .52f, new(4, 0, 0, a));
                mesh.Vertex(mid - side * .34f, leaf, new(4, .45f, 0, a));
                mesh.Vertex(tip, leaf * 1.42f, new(4, 1, 0, a));
                mesh.Vertex(mid + dir * .18f, leaf * 1.22f, new(4, .45f, 0, a));
                mesh.Vertex(mid + side * .34f, leaf, new(4, .45f, 0, a));
                mesh.Quad(start, start + 1, start + 2, start + 3);
                mesh.Quad(start, start + 3, start + 2, start + 4);
            }
        }
    }
}
