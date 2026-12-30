using System;
using UnityEngine;

namespace CrowdPunch.Editor.Cartoons
{
    internal static class SafestCrashInk
    {
        static readonly Color Line = new(.13f, .036f, .018f);
        static readonly Color Cream = new(1, .84f, .60f);

        public static void Draw(float f, Vector2 center, float flash, float dust,
            Vector2[] tips, Action<Vector2, Color> add)
        {
            void Triangle(Vector2 a, Vector2 b, Vector2 c, Color tint)
            {
                add(a, tint);
                add(b, tint);
                add(c, tint);
            }
            void Oval(Vector2 p, float w, float h, Color tint)
            {
                Vector2 Point(int j) => p + new Vector2(w * Mathf.Cos(j * Mathf.PI / 10),
                    h * Mathf.Sin(j * Mathf.PI / 10));
                for (int j = 0; j < 20; j++) Triangle(p, Point(j), Point(j + 1), tint);
            }

            // Roll the outer puffs apart first. Stroke the whole silhouette before filling.
            float spread = 1 - Mathf.Pow(1 - Mathf.Clamp01(f / 33), 2);
            for (int layer = 0; layer < 3; layer++)
            for (int i = 0; i < 26; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float k = i / 2 / 12f;
                float size = (42 + 34 * Mathf.Abs(Mathf.Sin(i * 3.93f))) * (.72f + .44f * k);
                float rise = .5f + .5f * Mathf.Cos(i * 4.12f);
                float r = size * (.52f + spread * 1.1f) * (1 - .4f * spread);
                var p = center + new Vector2(side * (29 + k * 316 + 208 * spread + 15 * rise),
                    8 + r * .65f + spread * (rise * 49 + k * 68));
                var tint = layer == 0 ? Line : layer == 1 ? new Color(.73f, .40f, .21f) : Cream;
                tint.a = Mathf.Lerp(.15f, 1, dust);
                r *= dust;
                if (layer == 0) r += 4 * dust;
                if (layer == 2) { p.y += r * .17f; r *= .82f; }
                Oval(p, r * 1.15f, r, tint);
            }

            for (int i = 0; i < 16; ++i)
            {
                float t = Mathf.Clamp01((f - i % 4) / 26);
                float vx = (i % 2 == 0 ? -1 : 1) * (290 + i * 22);
                float vy = 600 + 340 * Mathf.Sin(i * 7.3f);
                var pos = center + new Vector2(vx * t, 14 + vy * t * (1 - t));
                float r = (8 + 6 * Mathf.Cos(i * 4)) * (1 - t);
                Oval(pos, r * 1.5f, r, Line);
                Oval(pos, r * 1.18f, r * .72f, Cream);
            }

            if (flash > 0)
            {
                for (int layer = 0; layer < 4; layer++)
                {
                    Color tint = layer switch { 0 => Line, 1 => Color.white,
                        2 => new Color(1, .40f, .01f), _ => new Color(1, .93f, .45f) };
                    float s = layer switch { 0 => 1, 1 => .97f, 2 => .81f, _ => .63f };
                    Vector2 Point(int i)
                    {
                        float a = i * Mathf.PI / 24;
                        float length = i % 2 == 0 ? .78f + .22f * Mathf.Cos(i * 4.24f) : .42f;
                        return center + new Vector2(525 * Mathf.Cos(a), 835 * Mathf.Sin(a)) * length * flash * s;
                    }
                    for (int j = 0; j < 24; j++) Triangle(center, Point(j), Point(j + 1), tint);
                }
            }

            // Two tapered swishes follow each spinning club head.
            if (tips != null && tips.Length == 90 && f >= 9)
            {
                for (int club = 0; club < 3; club++)
                {
                    float age = Mathf.Clamp(f, 0, 29);
                    int n = Mathf.Min(28, (int)age);
                    Vector2 At(int j) => tips[club * 30 + j];
                    Vector2 p = Vector2.Lerp(At(n), At(n + 1), age - n);
                    Vector2 motion = (At(n + 1) - At(n)).normalized;
                    if (motion.sqrMagnitude < .1f) continue;
                    Vector2 normal = new(-motion.y, motion.x);
                    if (club != 1) normal *= -1;
                    float alpha = Mathf.SmoothStep(0, .94f, (f - 9) / 5);
                    for (int stroke = 0; stroke < 2; stroke++)
                    {
                        float radius = 32 + 11 * stroke;
                        Vector2 Point(float t) => p + normal * (radius - 34 * t * t)
                            - motion * (10 + t * (stroke == 0 ? 85 : 55));
                        for (int j = 0; j < 8; j++)
                        {
                            float t = j / 8f;
                            float u = (j + 1) / 8f;
                            Vector2 start = Point(t), end = Point(u);
                            Vector2 a = 4 * (1 - t) * normal, b = 4 * (1 - u) * normal;
                            var tint = new Color(1, 1, 1, alpha);
                            Triangle(start, end, start + a, tint);
                            Triangle(end, start + a, end + b, tint);
                        }
                    }
                }
            }

            // Broken tapered trails emphasize the lift without obscuring the frozen hat.
            for (int i = 0; i < 11; i++)
            {
                float t = (f - 3 - i % 5) / 22;
                if (t <= 0 || t >= 1) continue;
                float dx = Mathf.Sin(4.3f * i) * 188 + 75;
                var tail = center + new Vector2(dx * t, 68 + t * t * 781);
                float width = (2 + i % 4) * Mathf.Sin(t * Mathf.PI);
                var tip = tail + new Vector2(dx * .35f, 180 + i * 13);
                Triangle(tail, tip - Vector2.right * width, tip + Vector2.right * width,
                    new Color(1, 1, 1, .84f * Mathf.Sin(t * Mathf.PI)));
            }
        }
    }
}
