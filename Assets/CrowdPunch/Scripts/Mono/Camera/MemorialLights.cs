using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // One world-space mesh on the existing cemetery enclosure. No scene objects or colliders.
    internal static class MemorialLights
    {
        private static readonly Color Iron = new(.037f, .046f, .105f);
        private static readonly Color Copper = new(.65f, .26f, .105f);

        internal static Mesh Build(Scene scene, Material paint)
        {
            var mesh = new PerimeterMesh();
            // Upload fixed capacities even when the first scene has fewer buildings.
            var crypts = new Vector4[16];
            var towers = new Vector4[2];
            var caps = new Vector4[6];
            int cryptCount = 0, towerCount = 0, capCount = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Chapter Five - Twilight Necropolis") continue;
                foreach (Transform prop in root.transform)
                {
                    if (prop.name == "Connected memorial enclosure")
                    {
                        foreach (Transform cap in prop)
                        {
                            if (cap.name != "Side wall capping" && cap.name != "Returning wall capping") continue;
                            var bounds = cap.GetComponent<MeshRenderer>().bounds;
                            var center = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                            bool side = bounds.size.z > bounds.size.x;
                            Vector3 axis = side ? Vector3.forward : Vector3.right;
                            float length = Mathf.Max(bounds.size.x, bounds.size.z);
                            int count = Mathf.Max(1, Mathf.RoundToInt(length / 16));
                            // Signed spacing identifies the wall axis for the flame glow.
                            if (capCount < caps.Length)
                                caps[capCount++] = new Vector4(center.x, center.z, (side ? -length : length) / count, count);
                            for (int i = 0; i < count; i++)
                                Brazier(mesh, center + axis * (length * ((i + .5f) / count - .5f)));
                        }
                    }
                    else if (prop.name == "Necropolis bell tower" && towerCount < towers.Length)
                    {
                        var masonry = prop.Find("Bell tower masonry");
                        if (masonry == null) continue;
                        towers[towerCount++] = new Vector4(prop.position.x, prop.position.z,
                            masonry.localScale.y / .66f, prop.eulerAngles.y * Mathf.Deg2Rad);
                    }
                    else if (prop.name.EndsWith("mausoleum", System.StringComparison.Ordinal) && cryptCount < crypts.Length)
                    {
                        var chamber = prop.Find("Weathered stone chamber");
                        if (chamber == null) continue;
                        crypts[cryptCount++] = new Vector4(prop.position.x, prop.position.z,
                            chamber.localScale.x, prop.eulerAngles.y * Mathf.Deg2Rad);
                    }
                }
            }
            paint.SetVectorArray("_Crypts", crypts);
            paint.SetVectorArray("_Towers", towers);
            paint.SetVectorArray("_Caps", caps);
            paint.SetVector("_Buildings", new Vector4(cryptCount, towerCount, capCount, 0));
            return mesh.Count == 0 ? null : mesh.Finish("Ghostlight - memorial braziers", Vector3.one * .55f);
        }

        private static void Brazier(PerimeterMesh mesh, Vector3 foot)
        {
            mesh.Lathe(foot, Iron, 8, new(.35f, 0), new(.35f, .26f), new(.21f, .42f),
                new(.15f, 1.57f), new(.31f, 1.75f), new(.31f, 1.96f),
                new(.66f, 2.26f), new(.72f, 2.44f), new(.55f, 2.44f), new(.44f, 2.26f), new(0, 2.26f));
            mesh.Lathe(foot, Copper, 8, new(.235f, .43f), new(.235f, .59f), new(.19f, .64f));
            mesh.Lathe(foot, Copper, 8, new(.34f, 1.76f), new(.34f, 1.93f), new(.31f, 1.98f));
            mesh.Lathe(foot, Copper, 8, new(.68f, 2.28f), new(.75f, 2.43f), new(.72f, 2.46f), new(.52f, 2.46f));

            // Curved closed flame. Height weights let the tip follow through while the root stays seated.
            const int sides = 9;
            float phase = foot.x * .31f + foot.z * .57f;
            void Row(float t, float radius, float offset, Color color)
            {
                for (int j = 0; j < sides; j++)
                {
                    float a = j * (2 * Mathf.PI / sides);
                    var p = new Vector3(offset + radius * Mathf.Cos(a), 2.29f + 2.05f * t, radius * Mathf.Sin(a));
                    mesh.Vertex(foot + p, color, new(t, phase, 1, 0));
                }
                if (t > 0) mesh.JoinRings(sides);
            }
            Row(0, .28f, 0, new(.03f, .49f, .74f));
            Row(.17f, .53f, 0, new(.74f, 1.64f, 1.25f));
            Row(.39f, .45f, .06f, new(.21f, 1.33f, .96f));
            Row(.65f, .23f, -.09f, new(.025f, .86f, .74f));
            Row(.84f, .13f, -.05f, new(.04f, .71f, .88f));
            Row(1, 0, .22f, new(.16f, 1.15f, .95f));
        }
    }
}
