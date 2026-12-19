using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // The side crossing and broken spans have no outlet. Read the actual north
    // arch centers once on entry so the spillways stay attached to intact stone.
    internal sealed class QuarryBanks
    {
        internal const string GrassMarker = "Quarry grass";
        internal readonly List<Vector3> Grass = new();
        internal readonly Vector2 Center, HalfSize;
        internal readonly Vector3 Left, Right, Middle;
        internal readonly bool HasMiddle;
        private readonly Vector4 arcade;
        private readonly List<Bounds> grassObstacles = new();
        private readonly List<Plane> cliffFaces = new();

        internal static QuarryBanks Read(Scene scene, Vector2 center, Vector2 halfSize)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Chapter Three - Highland Quarry and Aqueduct") continue;
                foreach (Transform t in root.transform)
                {
                    if (t.name != "Aqueduct arcade" || Vector3.Dot(t.forward, Vector3.forward) < .99f) continue;
                    var layout = new QuarryBanks(root.transform, t, center, halfSize);
                    return layout.Left.x < layout.Right.x ? layout : null;
                }
            }
            return null;
        }

        private QuarryBanks(Transform root, Transform north, Vector2 center, Vector2 halfSize)
        {
            Center = center;
            HalfSize = halfSize;
            foreach (Transform plant in root)
                if (plant.name == GrassMarker) Grass.Add(plant.position);

            float left = float.PositiveInfinity, right = float.PositiveInfinity, middle = float.PositiveInfinity;
            float end = 0;
            foreach (Transform t in north)
            {
                if (t.name != "Limestone voussoir arch") continue;
                float x = t.position.x - center.x;
                end = Mathf.Max(end, Mathf.Abs(x));
                float a = Mathf.Abs(x + halfSize.x * .72f);
                float b = Mathf.Abs(x - halfSize.x * .72f);
                if (a < left) { Left = t.position; left = a; }
                if (b < right) { Right = t.position; right = b; }
                if (Mathf.Abs(x) < middle) { Middle = t.position; middle = Mathf.Abs(x); }
            }
            HasMiddle = middle < .1f && halfSize.x >= 24;
            arcade = new Vector4(north.position.z, Left.y, end, north.position.x);

            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                // The near cliff curves inward at the corners. The bounds of its
                // entire ring would also block the open gravel it surrounds.
                if (renderer.enabled && renderer.name == "Continuous quarry escarpment")
                    ReadCliffFaces(renderer.GetComponent<MeshFilter>());
                if (!renderer.enabled || renderer.name is "Continuous quarry gravel"
                    or "Continuous quarry escarpment" or "Distant highland ridge") continue;
                grassObstacles.Add(renderer.bounds);
            }

            // Reserve the spillway even with Reduced Effects so grass doesn't move
            // when the quality setting changes.
            grassObstacles.Add(new Bounds(new Vector3(center.x, -.58f, Left.z - 5.5f),
                new Vector3(halfSize.x * 2 + 5.1f, 1.7f, 7.5f)));
        }

        private void ReadCliffFaces(MeshFilter cliff)
        {
            if (cliff == null || cliff.sharedMesh == null || !cliff.sharedMesh.isReadable) return;
            var vertices = cliff.sharedMesh.vertices;
            var triangles = cliff.sharedMesh.triangles;
            var localToWorld = cliff.transform.localToWorldMatrix;
            var court = new Vector3(Center.x, 0, Center.y);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = localToWorld.MultiplyPoint3x4(vertices[triangles[i]]);
                var b = localToWorld.MultiplyPoint3x4(vertices[triangles[i + 1]]);
                var c = localToWorld.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                var normal = Vector3.Cross(b - a, c - a).normalized;
                // The convex cliff's vertical interior faces bound the planting area.
                if (Mathf.Abs(normal.y) < .001f && Vector3.Dot(normal, court - a) > 0)
                    cliffFaces.Add(new Plane(normal, a));
            }
        }

        internal bool TryPlaceGrass(Vector3 anchor, Vector3 radius, out Vector3 position)
        {
            if (GrassFits(anchor, radius))
            {
                position = anchor;
                return true;
            }

            // Search nearby gravel before dropping a tuft. Leave space behind
            // the perimeter and keep all bases at the authored ground height.
            for (float distance = .5f; distance <= 4.5f; distance += .5f)
            {
                for (int step = 0; step < 8; step++)
                {
                    float angle = step * Mathf.PI / 4;
                    var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                    position = anchor + offset;
                    if (GrassFits(position, radius)) return true;
                }
            }
            position = default;
            return false;
        }

        private bool GrassFits(Vector3 position, Vector3 radius)
        {
            var outside = new Vector2(Mathf.Abs(position.x - Center.x), Mathf.Abs(position.z - Center.y))
                - HalfSize - new Vector2(radius.x, radius.z);
            if (Mathf.Max(outside.x, outside.y) < 1.51f) return false;
            if (Mathf.Max(outside.x + 2 * radius.x, outside.y + 2 * radius.z) > 20f) return false;
            foreach (var face in cliffFaces)
            {
                var normal = face.normal;
                float reach = Mathf.Abs(normal.x) * radius.x + Mathf.Abs(normal.z) * radius.z;
                if (face.GetDistanceToPoint(position) < reach) return false;
            }

            var volume = new Bounds(position + Vector3.up * radius.y, radius * 2);
            foreach (var obstacle in grassObstacles)
                if (volume.Intersects(obstacle)) return false;
            return true;
        }

        internal void Apply(Material material)
        {
            material.SetVector("_Basin", new Vector4(Center.x, Center.y, HalfSize.x, HalfSize.y));
            material.SetVector("_Arcade", arcade);
            material.SetVector("_Springs", new Vector4(Left.x, HasMiddle ? Middle.x : Left.x, Right.x, Left.z - 5.3f));
        }
    }
}
