using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // One world-space mesh for the gallery. The gate and towers retain their original meshes.
    internal static class VaultPrisms
    {
        private static readonly Color Slate = new(.035f, .059f, .177f);
        private static readonly Color Brass = new(.96f, .414f, .104f);

        internal static Mesh Build(Scene scene, Material paint)
        {
            var mesh = new PerimeterMesh();
            // Use fixed upload sizes so one material can follow every court, including
            // the 25 doors in Side Door and the three towers in Three Approaches.
            var gates = new Vector4[25];
            var towers = new Vector4[3];
            var spires = new Vector4[2];
            int gateCount = 0, towerCount = 0, spireCount = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Chapter Seven - Frostbound Vault") continue;
                foreach (Transform prop in root.transform)
                {
                    if (prop.Find("Buttress frost crown") is { } crown)
                    {
                        var bounds = crown.GetComponent<MeshRenderer>().bounds;
                        Beacon(mesh, new Vector3(bounds.center.x, bounds.max.y, bounds.center.z));
                    }
                    else if (prop.Find("Dark inset vault doors") is { } doors && gateCount < gates.Length)
                    {
                        gates[gateCount++] = new Vector4(doors.position.x, doors.position.z,
                            doors.localScale.x, prop.eulerAngles.y * Mathf.Deg2Rad);
                    }
                    else if (prop.name == "tower-square" && towerCount < towers.Length)
                    {
                        var bounds = prop.GetComponentInChildren<MeshRenderer>().bounds;
                        towers[towerCount++] = new Vector4(bounds.center.x, bounds.center.z,
                            bounds.size.y, prop.eulerAngles.y * Mathf.Deg2Rad);
                    }
                    // The small shards in the north clusters are almost buried in the cliffs.
                    // Keep them in the mountain palette and pick out the two exposed spires.
                    else if (prop.name == "Margin ice crystal" && prop.localScale.y > 15 && spireCount < spires.Length)
                    {
                        spires[spireCount++] = new Vector4(prop.position.x, prop.position.z,
                            prop.localScale.y, prop.eulerAngles.y * Mathf.Deg2Rad);
                    }
                }
            }
            paint.SetVectorArray("_Gates", gates);
            paint.SetVectorArray("_Towers", towers);
            paint.SetVectorArray("_Spires", spires);
            paint.SetVector("_Sites", new Vector4(gateCount, towerCount, spireCount, 0));
            return mesh.Count == 0 ? null : mesh.Finish("Polar Light gallery", new Vector3(.1f, .22f, .1f));
        }

        private static void Beacon(PerimeterMesh mesh, Vector3 origin)
        {
            mesh.Lathe(origin, Slate, 8, new Vector2(.67f, 0), new Vector2(.57f, .17f),
                new Vector2(.37f, .2f), new Vector2(.37f, .36f));
            mesh.Lathe(origin, Brass, 8, new Vector2(.37f, .36f), new Vector2(.65f, .46f),
                new Vector2(.65f, .55f), new Vector2(.46f, .56f), new Vector2(0, .39f));

            // Keep vertices relative to the spin axis in UV0. The socket never moves.
            float phase = origin.x * .27f + origin.z * .13f;
            void Ring(float height, float radius, Color tint, bool join)
            {
                for (int i = 0; i < 6; i++)
                {
                    float angle = Mathf.PI * i / 3;
                    float x = radius * Mathf.Cos(angle), z = radius * Mathf.Sin(angle);
                    mesh.Vertex(origin + new Vector3(x, height, z), tint, new Vector4(x, z, phase, 1));
                }
                if (join) mesh.JoinRings(6);
            }
            Ring(.96f, 0, new Color(.36f, 1.28f, 1.24f), false);
            Ring(1.84f, .62f, new Color(.04f, .72f, .98f), true);
            Ring(2.64f, .44f, new Color(.28f, .43f, 1.3f), true);
            Ring(3.42f, 0, new Color(1.17f, 1.2f, 1.55f), true);
        }
    }
}
