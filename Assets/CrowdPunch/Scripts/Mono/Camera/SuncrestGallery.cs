using UnityEngine;
using UnityEngine.SceneManagement;

namespace CrowdPunch.Mono.Camera
{
    // VISION-004/006. Spring each vault from the real piers, outside the playable wall.
    internal static class SuncrestGallery
    {
        internal static Mesh Build(Scene scene, Material paint)
        {
            var mesh = new PerimeterMesh();
            var towers = new Vector4[12];
            int count = 0;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Chapter Nine - Crown Above the Clouds") continue;
                foreach (var part in root.GetComponentsInChildren<MeshRenderer>())
                {
                    if (part.name != "Royal tower spire") continue;
                    var bounds = part.bounds;
                    var p = bounds.center;
                    if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) < 100 && count < towers.Length)
                        towers[count++] = new Vector4(p.x, p.z, bounds.min.y, bounds.max.y);
                }
                foreach (Transform wing in root.transform)
                {
                    var piers = new System.Collections.Generic.List<Transform>();
                    foreach (Transform child in wing)
                        if (child.name == "Ivory gallery pier") piers.Add(child);
                    piers.Sort((a,b) => a.localPosition.x.CompareTo(b.localPosition.x));
                    for (int i = 1; i < piers.Count; i++)
                    {
                        var a = piers[i-1].GetComponent<MeshRenderer>().bounds;
                        var b = piers[i].GetComponent<MeshRenderer>().bounds;
                        var top = (a.center + b.center) * .5f;
                        top.y = a.max.y;
                        Arch(mesh, top, wing.rotation, Vector3.Distance(a.center, b.center) * .5f - .85f);
                        if (i % 2 == 1) Pendant(mesh, top - Vector3.up * .62f, wing.rotation);
                    }
                }
            }
            paint.SetVectorArray("_Spires", towers);
            paint.SetInt("_SpireCount", count);
            return mesh.Count == 0 ? null : mesh.Finish("Suncrest vaults and pendants", new Vector3(.65f,.1f,.65f));
        }

        private static void Arch(PerimeterMesh mesh, Vector3 origin, Quaternion rotation, float halfSpan)
        {
            const int steps = 18;
            for (int i = 0; i <= steps; i++)
            {
                float angle = Mathf.PI * i / steps;
                float x = -halfSpan * Mathf.Cos(angle);
                float y = -3.64f + 2.98f * Mathf.Sin(angle);
                int n = mesh.Count;
                void Corner(float height, float z) => mesh.Vertex(origin + rotation * new Vector3(x,height,z),
                    Color.white, new Vector4(x, height-y, 0, 0));
                Corner(y, -.86f);
                Corner(0, -.86f);
                Corner(0, .86f);
                Corner(y, .86f);
                if (i == 0) continue;
                for (int j = 0; j < 4; j++)
                {
                    int a = n+j, b = n+(j+1)%4;
                    mesh.Quad(a-4,b-4,b,a);
                }
            }
        }

        // A closed, faceted compass star. All vertices share the suspension point.
        private static void Pendant(PerimeterMesh mesh, Vector3 pivot, Quaternion rotation)
        {
            void Point(float x, float y, float z, float kind) =>
                mesh.Vertex(pivot + rotation * new Vector3(x,y,z), Color.white,
                    new Vector4(pivot.x, pivot.y, pivot.z, kind));
            for (int i = 0; i < 4; i++)
            {
                float a = -i * Mathf.PI * .5f;
                Point(.047f * Mathf.Cos(a), 0, .047f * Mathf.Sin(a), 1);
            }
            for (int i = 0; i < 4; i++)
            {
                float a = -i * Mathf.PI * .5f;
                Point(.047f * Mathf.Cos(a), -1.6f, .047f * Mathf.Sin(a), 1);
            }
            mesh.JoinRings(4);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * .25f;
                float r = i % 2 == 0 ? 1f : .335f;
                Point(.72f*r*Mathf.Cos(a), -2.04f+1.12f*r*Mathf.Sin(a), 0, 2);
            }
            int center = mesh.Count;
            Point(0,-2.04f,-.34f,2);
            Point(0,-2.04f, .34f,2);
            for (int i = 0; i < 8; i++)
                mesh.Quad(center-8+i, center, center-8+(i+1)%8, center+1);
        }
    }
}
