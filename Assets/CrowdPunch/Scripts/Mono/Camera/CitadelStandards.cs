using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // One temporary mesh. The saved hangers, pillars, gatehouses and towers stay in place.
    internal static class CitadelStandards
    {
        internal static Mesh Build(Scene scene, Material paint, List<Renderer> bannerParts)
        {
            bannerParts.Clear();
            var mesh = new PerimeterMesh();
            // Fixed upload lengths across chapter transitions. Levels 75 and 74 have the largest arrays.
            var gates = new Vector4[7];
            var towers = new Vector4[14];
            var throne = Vector4.zero;
            var court = Vector2.zero;
            int doors = 0, keeps = 0, fires = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Chapter Eight - Ashen Crown Citadel") continue;
                foreach (Transform prop in root.transform)
                {
                    // Recover the full dressed floor, including the outer boss route beyond the round wall.
                    if (prop.name == "Continuous fortress curtain")
                        court.y = prop.GetComponent<MeshRenderer>().bounds.extents.z - 14;
                    if (prop.name == "Closed fortress return")
                        court.x = prop.GetComponent<MeshRenderer>().bounds.extents.x - 12;
                    if (prop.name == "Distant crown throne")
                        throne = new Vector4(prop.position.x, prop.position.z, 1, 0);
                    if (prop.Find("Recessed iron doors") is { } door && doors < gates.Length)
                        gates[doors++] = new Vector4(door.position.x, door.position.z,
                            door.localScale.x, prop.eulerAngles.y * Mathf.Deg2Rad);
                    if (prop.name == "tower-square" && keeps < towers.Length)
                    {
                        var bounds = prop.GetComponentInChildren<MeshRenderer>().bounds;
                        towers[keeps++] = new Vector4(bounds.center.x, bounds.center.z,
                            bounds.size.y, prop.eulerAngles.y * Mathf.Deg2Rad);
                    }
                    if (prop.Find("Brass pier cornice") is { } ledge)
                    {
                        var bounds = ledge.GetComponent<MeshRenderer>().bounds;
                        // Leave the low foreground wall clear of the chase camera.
                        if (bounds.max.y < 5) continue;
                        SignalFire(mesh, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
                        fires++;
                    }
                }
                // Includes the larger standards inside each ceremonial gatehouse.
                foreach (var field in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (field.name != "Banner field" || field.forceRenderingOff) continue;
                    var seal = field.transform.parent.Find("Painted banner seal")?.GetComponent<MeshRenderer>();
                    bannerParts.Add(field);
                    if (seal != null && !seal.forceRenderingOff) bannerParts.Add(seal);
                    Banner(mesh, field.transform);
                }
            }
            // Match the spacings and odd/even offsets of the two sets of fortress piers.
            int sides = Mathf.Max(3, Mathf.CeilToInt(court.y * 2 / 23));
            int returns = Mathf.Max(3, Mathf.CeilToInt(court.x * 2 / 20));
            paint.SetVector("_Fortress", new Vector4(court.x, court.y, sides, returns));
            paint.SetVector("_Throne", throne);
            paint.SetVectorArray("_Gates", gates);
            paint.SetVectorArray("_Towers", towers);
            paint.SetVector("_Sites", new Vector4(doors, keeps, fires, bannerParts.Count / 2));
            return mesh.Count == 0 ? null : mesh.Finish("Ember Crown standards", new Vector3(3, 1, 3));
        }

        private static void Banner(PerimeterMesh mesh, Transform field)
        {
            const int columns = 8, rows = 12;
            int first = mesh.Count;
            int Index(int x, int y, int side) => first + ((columns + 1) * y + x) * 2 + side;
            var size = field.lossyScale;
            var top = field.position + Vector3.up * (size.y * .5f);
            float yaw = field.eulerAngles.y * Mathf.Deg2Rad;
            for (int j = 0; j <= rows; j++)
            for (int i = 0; i <= columns; i++)
            {
                float u = (float)i / columns, v = (float)j / rows;
                float drop = v * (1f - .17f * Mathf.Abs(2 * u - 1) * v);
                var center = top + field.right * ((u - .5f) * size.x) - Vector3.up * (size.y * drop);
                var data = new Vector4(u, v, yaw, size.y);
                // Closed cloth volume with an anchored top row and a pointed hem.
                mesh.Vertex(center - field.forward * .026f, Color.white, data);
                mesh.Vertex(center + field.forward * .026f, Color.white, data);
            }

            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                int a = Index(x, y, 0), b = a + 2;
                int d = Index(x, y + 1, 0), c = d + 2;
                mesh.Quad(a, b, c, d);
                mesh.Quad(d + 1, c + 1, b + 1, a + 1);
                if (x == 0) mesh.Quad(a, d, d + 1, a + 1);
                if (x == columns - 1) mesh.Quad(c, b, b + 1, c + 1);
                if (y == 0) mesh.Quad(b, a, a + 1, b + 1);
                if (y == rows - 1) mesh.Quad(d, c, c + 1, d + 1);
            }
        }

        private static void SignalFire(PerimeterMesh mesh, Vector3 origin)
        {
            mesh.Lathe(origin, new Color(.057f, .039f, .079f), 8,
                new Vector2(.76f, 0), new Vector2(.52f, .23f), new Vector2(.94f, .73f));
            mesh.Lathe(origin, new Color(.98f, .411f, .069f), 8,
                new Vector2(.94f, .73f), new Vector2(.94f, .88f), new Vector2(.75f, .88f), new Vector2(0, .74f));
            float phase = origin.x * .27f + origin.z * .16f;
            void Ring(float height, float radius, Color tint)
            {
                for (int i = 0; i < 7; i++)
                {
                    float angle = 2 * Mathf.PI * i / 7;
                    var point = origin + new Vector3(Mathf.Cos(angle) * radius, .78f + height, Mathf.Sin(angle) * radius);
                    mesh.Vertex(point, tint, new Vector4(angle, height / 2.64f, phase, -1));
                }
                if (height > 0) mesh.JoinRings(7);
            }
            Ring(0, .54f, new Color(2.1f, 1.53f, .44f));
            Ring(.6f, .72f, new Color(2f, .75f, .096f));
            Ring(1.48f, .4f, new Color(1.8f, .19f, .016f));
            Ring(2.64f, 0, new Color(1.42f, .054f, .027f));
        }
    }
}
