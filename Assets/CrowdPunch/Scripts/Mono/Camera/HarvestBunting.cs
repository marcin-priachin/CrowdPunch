using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Camera
{
    // VISION-006. Suspend each piece of cloth from the same curve as its cord.
    internal sealed class HarvestBunting
    {
        private static readonly Color Wood = new(.19f, .086f, .061f);
        private static readonly Color Brass = new(1.16f, .56f, .12f);
        private static readonly Color[] Dyes =
        {
            new(1.02f, .097f, .043f), new(1.41f, .72f, .066f), new(.03f, .51f, .56f)
        };
        private Mesh mesh;
        private Vector2 lastExtents;

        internal Mesh ForCourt(Vector2 extents)
        {
            if (mesh != null && extents == lastExtents) return mesh;
            Release();
            lastExtents = extents;
            var yard = new PerimeterMesh();
            Vector2 half = extents + Vector2.one * 2.5f;
            for (int side = 0; side < 4; side++)
            {
                Vector3 normal = side switch
                {
                    0 => Vector3.forward, 1 => Vector3.right,
                    2 => Vector3.back, _ => Vector3.left
                };
                Vector3 along = Vector3.Cross(Vector3.up, normal);
                float width = 2 * (side % 2 == 0 ? half.x : half.y);
                int spans = Mathf.Max(1, Mathf.RoundToInt(width / 15.5f));
                Vector3 start = normal * (side % 2 == 0 ? half.y : half.x) - along * (width * .5f);
                Vector3 span = along * (width / spans);
                for (int i = 0; i < spans; i++)
                {
                    Vector3 origin = start + span * i;
                    Post(yard, origin);
                    Cord(yard, origin, span, normal);
                    for (int flag = 0; flag < 6; flag++)
                        Pennant(yard, origin, span, normal, flag, side * 4.1f + i * 2.3f + flag * 1.35f);
                }
            }
            mesh = yard.Finish("Fairground pennants", Vector3.one);
            return mesh;
        }

        internal void Release()
        {
            if (mesh == null) return;
            CoreUtils.Destroy(mesh);
            mesh = null;
        }

        private static void Post(PerimeterMesh yard, Vector3 origin)
        {
            yard.Lathe(origin, Wood, 8, new(.16f, -1.5f), new(.125f, 5.19f));
            yard.Lathe(origin, Brass, 8, new(.12f, 5.03f), new(.235f, 5.11f),
                new(.235f, 5.29f), new(.16f, 5.39f), new(0, 5.44f));
        }

        private static Vector3 OnCord(Vector3 origin, Vector3 span, float t) =>
            origin + span * t + Vector3.up * (4.9f - 5.6f * t * (1 - t));

        private static void Cord(PerimeterMesh yard, Vector3 origin, Vector3 span, Vector3 normal)
        {
            const int sides = 6;
            for (int i = 0; i <= 24; i++)
            {
                Vector3 center = OnCord(origin, span, i / 24f);
                for (int j = 0; j < sides; j++)
                {
                    float angle = j * 2 * Mathf.PI / sides;
                    yard.Vertex(center + .048f * (normal * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)), Wood);
                }
                if (i > 0) yard.JoinRings(sides);
            }
        }

        private static void Pennant(PerimeterMesh yard, Vector3 origin, Vector3 span,
            Vector3 normal, int flag, float phase)
        {
            const int across = 6, down = 8;
            for (int row = 0; row <= down; row++)
            {
                float v = row / (float)down;
                for (int col = 0; col <= across; col++)
                {
                    float u = col / (float)across - .5f;
                    float t = (flag + .5f + u * (.78f - .74f * v)) / 6f;
                    // A sewn fold remains when wind is paused. The top row is pinned.
                    float pleat = .14f * Mathf.Sin(u * 7 + phase) * Mathf.Sin(v * Mathf.PI);
                    Vector3 p = OnCord(origin, span, t) + normal * pleat - Vector3.up * (1.78f * v);
                    yard.Vertex(p, Dyes[flag % 3], new Vector4(v, u, phase + 1, normal.z));
                    if (col == 0 || row == 0) continue;
                    int end = yard.Count - 1;
                    yard.Quad(end - across - 2, end - across - 1, end, end - 1);
                }
            }
        }
    }
}
