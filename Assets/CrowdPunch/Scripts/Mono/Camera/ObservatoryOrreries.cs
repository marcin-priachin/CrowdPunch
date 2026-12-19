using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // One world-space mesh. UV0 carries a rotation pivot and angular speed.
    internal static class ObservatoryOrreries
    {
        private static readonly Color Brass = new(1.13f, .52f, .109f);
        private static readonly Color Bronze = new(.39f, .16f, .088f);
        private static readonly Color Enamel = new(.057f, .182f, .26f);
        private static readonly Color Sun = new(1.6f, .95f, .27f);
        private static readonly Color Moon = new(.21f, 1.12f, .91f);

        internal static Mesh Build(Scene scene, Material paint)
        {
            var mesh = new PerimeterMesh();
            // Fixed upload sizes match Starbloom.shader even when a smaller level loads first.
            var domes = new Vector4[4];
            var galleries = new Vector4[5];
            int domeCount = 0, galleryCount = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Chapter Four - Overgrown Observatory") continue;
                foreach (Transform gallery in root.transform)
                {
                    if (gallery.name == "Ruined planetarium" || gallery.name == "Watchkeeper observatory tower")
                    {
                        var dome = gallery.Find("Patinated closed observatory dome");
                        if (dome != null && domeCount < domes.Length) domes[domeCount++] = dome.position;
                        continue;
                    }
                    if (gallery.name != "Root-framed survey cloister") continue;
                    var cap = gallery.Find("Gallery capping course");
                    if (cap == null || !cap.TryGetComponent(out MeshRenderer roof)) continue;
                    var bounds = roof.bounds;
                    var center = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                    float length = Mathf.Max(bounds.size.x, bounds.size.z);
                    if (galleryCount < galleries.Length)
                    {
                        float span = bounds.size.x > bounds.size.z ? length : -length;
                        int bays = Mathf.FloorToInt(length / 5.7f);
                        galleries[galleryCount++] = new Vector4(center.x, center.z, span * .5f, (bays % 2) * .5f);
                    }
                    // Leave a clear view of the existing armillary behind the west gallery.
                    if (length > 40)
                    {
                        float offset = length * .35f;
                        Instrument(mesh, center - gallery.right * offset, gallery.rotation, 1.95f, -.47f);
                        Instrument(mesh, center + gallery.right * offset, gallery.rotation, 1.95f, .47f);
                    }
                    if (length > 70 || length < 40)
                        Instrument(mesh, center, gallery.rotation, 2.65f, .34f);
                }
            }
            paint.SetVectorArray("_Domes", domes);
            paint.SetVectorArray("_Galleries", galleries);
            paint.SetVector("_Landmarks", new Vector4(domeCount, galleryCount, 0, 0));
            return mesh.Count == 0 ? null : mesh.Finish("Starbloom - rooftop orreries", Vector3.one * 3);
        }

        private static void Instrument(PerimeterMesh mesh, Vector3 foot, Quaternion orientation, float radius, float speed)
        {
            mesh.Lathe(foot, Enamel, 8, new(1.28f, 0), new(1.28f, .46f), new(.77f, .83f),
                new(.46f, .83f), new(.31f, 1.25f), new(0, 1.25f));
            mesh.Lathe(foot, Brass, 8, new(1.31f, .36f), new(1.31f, .52f), new(1.14f, .59f));
            mesh.Lathe(foot, Bronze, 8, new(.39f, 1.16f), new(.39f, 1.65f), new(0, 1.65f));
            Vector3 center = foot + Vector3.up * (1.51f + radius);
            Hoop(mesh, center, orientation, radius, .127f, Brass, 0);
            Hoop(mesh, center, orientation * Quaternion.Euler(68, 0, 0), radius * .77f, .082f, Brass, speed);
            Globe(mesh, center, Vector3.zero, radius * .39f, Sun, 0);
            Globe(mesh, center, orientation * Vector3.right * (radius * .77f), radius * .135f, Moon, speed);
            Globe(mesh, center, Vector3.up * radius, .25f, Moon, 0);
        }

        private static void Hoop(PerimeterMesh mesh, Vector3 center, Quaternion rotation, float radius,
            float tube, Color color, float speed)
        {
            const int segments = 36;
            const int sides = 6;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (i % segments) * (2 * Mathf.PI / segments);
                var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * (2 * Mathf.PI / sides);
                    var point = radial * (radius + tube * Mathf.Cos(a)) + Vector3.forward * (tube * Mathf.Sin(a));
                    mesh.Vertex(center + rotation * point, color, new(center.x, center.y, center.z, speed));
                }
                if (i > 0) mesh.JoinRings(sides);
            }
        }

        private static void Globe(PerimeterMesh mesh, Vector3 center, Vector3 offset, float radius, Color color, float speed)
        {
            const int sides = 12;
            for (int row = -3; row <= 3; row++)
            {
                float elevation = row * Mathf.PI / 6;
                for (int i = 0; i < sides; i++)
                {
                    float a = i * 2 * Mathf.PI / sides;
                    var radial = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var point = Mathf.Cos(elevation) * radial + Mathf.Sin(elevation) * Vector3.up;
                    mesh.Vertex(center + offset + radius * point, color, new(center.x, center.y, center.z, speed));
                }
                if (row > -3) mesh.JoinRings(sides);
            }
        }
    }
}
