using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // One temporary mesh per canyon, fitted to the actual towers and awnings.
    internal static class CanyonWindworks
    {
        private static readonly Color Indigo = new(.028f, .103f, .23f);
        private static readonly Color Blue = new(.034f, .345f, .61f);
        private static readonly Color Linen = new(1f, .77f, .39f);
        private static readonly Color Copper = new(.72f, .242f, .063f);

        internal static Mesh Build(Scene scene, Material paint, List<Renderer> stationary)
        {
            stationary.Clear();
            var mesh = new PerimeterMesh();
            // Fixed upload lengths across scene changes. Clean Break has 26 stores and three towers.
            var towers = new Vector4[3];
            var awnings = new Vector4[26];
            int towerCount = 0, clothCount = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Chapter Six - Sunscarred Canyon Outpost") continue;
                foreach (Transform prop in root.transform)
                {
                    if (prop.name is "Windwheel blue sail" or "Stationary windwheel hub" &&
                        prop.TryGetComponent<Renderer>(out var part) && !part.forceRenderingOff)
                        stationary.Add(part);
                    if (prop.Find("Signal tower masonry") is { } tower && towerCount < towers.Length)
                    {
                        towers[towerCount++] = new Vector4(prop.position.x, prop.position.z,
                            tower.localScale.x, prop.eulerAngles.y * Mathf.Deg2Rad);
                        Pump(mesh, prop, tower.localScale.x);
                    }
                    if (prop.Find("Faded blue canvas awning") is { } cloth && clothCount < awnings.Length)
                    {
                        awnings[clothCount++] = new Vector4(cloth.position.x, cloth.position.z,
                            cloth.localScale.x, prop.eulerAngles.y * Mathf.Deg2Rad);
                        Valance(mesh, cloth);
                    }
                }
            }
            paint.SetVectorArray("_Towers", towers);
            paint.SetVectorArray("_Awnings", awnings);
            paint.SetVector("_Sites", new Vector4(towerCount, clothCount, 0, 0));
            return mesh.Count == 0 ? null : mesh.Finish("High Noon windworks", Vector3.one * 2);
        }

        private static void Pump(PerimeterMesh mesh, Transform tower, float width)
        {
            var center = tower.TransformPoint(0, width * 2.77f, -width * .5f - 1.16f);
            var axis = tower.forward;
            var right = tower.right;
            float yaw = tower.eulerAngles.y * Mathf.Deg2Rad;
            float speed = center.x < 0 ? .81f : .69f;
            // The short wind pumps need smaller sails to clear the ground and parapets.
            float scale = Mathf.Min(width / 3.92f, 1.24f);
            // Each blade has a pitched face, dark neck, broad sail and a linen tip stripe.
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3 + yaw;
                var radial = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                var side = new Vector2(radial.y, -radial.x);
                void Section(float radius, float span, Color color, bool join)
                {
                    for (int j = 0; j < 4; j++)
                    {
                        float x = (j == 0 || j == 3 ? -span : span);
                        var local = (radial * radius + side * (x + .09f * radius)) * scale;
                        var point = center + right * local.x + Vector3.up * local.y +
                            axis * (x * .27f + (j < 2 ? -.065f : .065f));
                        mesh.Vertex(point, color, new Vector4(local.x, local.y, yaw, speed));
                    }
                    if (join) mesh.JoinRings(4);
                }
                Section(.38f, .11f, Indigo, false);
                Section(1.34f, .17f, Indigo, true);
                Section(1.34f, .17f, Blue, false);
                Section(3.43f, .59f, Blue, true);
                Section(3.43f, .59f, Linen, false);
                Section(3.78f, .64f, Linen, true);
                Section(3.78f, .64f, Indigo, false);
                Section(4.09f, .57f, Indigo, true);
                int tip = mesh.Count - 4;
                mesh.Quad(tip, tip + 1, tip + 2, tip + 3);
            }

            // The spindle reaches the real tower face. A stepped brass boss covers the roots.
            void Ring(float z, float radius, Color color, bool join)
            {
                for (int j = 0; j < 12; j++)
                {
                    float a = j * Mathf.PI / 6;
                    mesh.Vertex(center + axis * z + (right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * radius, color);
                }
                if (join) mesh.JoinRings(12);
            }
            Ring(1.17f, .35f, Indigo, false);
            Ring(.32f, .35f, Indigo, true);
            Ring(.25f, .66f, Indigo, true);
            Ring(-.26f, .66f, Copper, true);
            Ring(-.37f, .48f, Linen, true);
            Ring(-.37f, .32f, Indigo, true);
            Ring(-.48f, .28f, Copper, true);
            Ring(-.52f, 0, Linen, true);
        }

        private static void Valance(PerimeterMesh mesh, Transform cloth)
        {
            var lip = cloth.TransformPoint(0, 0, -.5f);
            var outward = -cloth.parent.forward;
            const int panels = 7;
            float step = cloth.localScale.x / panels;
            for (int panel = 0; panel < panels; panel++)
            {
                Color color = panel % 2 == 0 ? Blue : Linen;
                int start = mesh.Count;
                for (int i = 0; i <= 4; i++)
                {
                    float t = i * .25f;
                    float x = (panel + t - panels * .5f) * step;
                    var top = lip + cloth.right * x;
                    var bottom = top - Vector3.up * (.27f + .22f * Mathf.Sin(t * Mathf.PI)) + outward * .07f;
                    var wind = new Vector4(outward.x, outward.z, top.x + top.z, -1);
                    mesh.Vertex(top, color);
                    mesh.Vertex(bottom, color, wind);
                    mesh.Vertex(bottom - outward * .046f, color, wind);
                    mesh.Vertex(top - outward * .046f, color);
                    if (i > 0) mesh.JoinRings(4);
                }
                if (panel == 0) mesh.Quad(start, start + 1, start + 2, start + 3);
                int end = mesh.Count - 4;
                if (panel == panels - 1) mesh.Quad(end, end + 1, end + 2, end + 3);
            }
        }
    }
}
