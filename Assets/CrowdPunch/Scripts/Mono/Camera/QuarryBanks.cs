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
        }

        internal void Apply(Material material)
        {
            material.SetVector("_Basin", new Vector4(Center.x, Center.y, HalfSize.x, HalfSize.y));
            material.SetVector("_Arcade", arcade);
            material.SetVector("_Springs", new Vector4(Left.x, HasMiddle ? Middle.x : Left.x, Right.x, Left.z - 5.3f));
        }
    }
}
