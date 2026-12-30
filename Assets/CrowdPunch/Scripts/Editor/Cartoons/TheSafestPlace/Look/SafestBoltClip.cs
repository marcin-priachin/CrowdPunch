using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    // One deterministic shot-local arc. The keyed charge follows the animated Orb socket.
    public sealed class SafestBoltClip : PlayableAsset
    {
        public Shader shader;
        public Mesh core;
        public AnimationCurve x, y, z, radius;
        public float release = 28;
        public Vector3 velocity = new(.005f, .039f, -.133f);
        public float gravity = .00355f;
        public bool inFlight;
        public AnimationCurve trailRoll;

        public Vector3 Point(float frame)
        {
            float t = Mathf.Max(frame - release, 0);
            float k = Mathf.Min(release, frame);
            return new Vector3(x.Evaluate(k), y.Evaluate(k), z.Evaluate(k)) +
                t * velocity + Vector3.down * (.5f * gravity * t * t);
        }

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var p = ScriptPlayable<Comet>.Create(graph);
            p.GetBehaviour().Init(this, owner.scene);
            return p;
        }

        // Game view draws the mesh normally. The shaded preview draws the same geometry once,
        // after the cel layers, so the charge can light the face of the jewel.
        internal static void Composite(Scene scene, Camera camera, Texture2D image)
        {
            if (Comet.Active.TryGetValue(scene, out var comet))
                comet.Over(camera, image);
        }

        sealed class Comet : PlayableBehaviour
        {
            internal static readonly Dictionary<Scene, Comet> Active = new();
            readonly List<Vector3> vertices = new();
            readonly List<Color> colors = new();
            readonly List<int> indices = new();
            readonly Color cyan = new(.002f,.75f,1);
            readonly Color ice = new(.35f,1,1);
            SafestBoltClip clip;
            Mesh mesh;
            Material material;
            MeshRenderer view;
            Scene sceneKey;
            Vector3 right, up;
            Vector3[] sphere;
            int[] triangles;

            public void Init(SafestBoltClip data, Scene scene)
            {
                clip = data;
                sphere = data.core.vertices;
                triangles = data.core.triangles;
                sceneKey = scene;
                var go = new GameObject("Cast - cyan comet") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(go, scene);
                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                view = go.AddComponent<MeshRenderer>();
                material = new Material(data.shader) { hideFlags = HideFlags.HideAndDontSave };
                view.sharedMaterial = material;
                view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                view.enabled = false;
                view.forceRenderingOff = EditorSceneManager.IsPreviewScene(scene);
                right = Quaternion.Euler(0,21,0) * Vector3.right;
                up = Vector3.up;
            }

            public override void OnPlayableDestroy(Playable p)
            {
                Hide();
                if (view) Object.DestroyImmediate(view.gameObject);
                if (mesh) Object.DestroyImmediate(mesh);
                if (material) Object.DestroyImmediate(material);
            }

            void Hide()
            {
                if (view) view.enabled = false;
                if (Active.TryGetValue(sceneKey, out var value) && value == this) Active.Remove(sceneKey);
            }

            public override void OnBehaviourPause(Playable p, FrameData info) => Hide();

            public override void ProcessFrame(Playable p, FrameData info, object binding)
            {
                float f = (float)(p.GetTime() * 60);
                float r = clip.radius.Evaluate(f);
                if (info.effectiveWeight <= 0 || r < .001f) { Hide(); return; }
                vertices.Clear();
                indices.Clear();
                colors.Clear();
                float age = f - clip.release;
                Vector3 center = clip.Point(f);
                Disc(center, r * 2.45f, Tint(cyan, .44f), Tint(cyan, 0));
                if (age > 0)
                {
                    Ribbon(f, 0, 1.65f, Tint(cyan,.28f));
                    Ribbon(f, 0, .98f, cyan);
                    Ribbon(f, 0, .64f, ice);
                    Ribbon(f, .28f, .19f, Color.white);
                    Ribbon(f, 1.61f, .085f, ice);
                    Ribbon(f, -1.42f, .09f, cyan);
                }
                Disc(center, r, ice, cyan);
                int start = vertices.Count;
                foreach (var v in sphere) Add(center + v * (1.31f * r), Color.white);
                foreach (int i in triangles) indices.Add(start + i);
                float flash = Mathf.Clamp01(1 - Mathf.Abs(age - 1) / 7);
                if (!clip.inFlight && flash > 0)
                {
                    var origin = clip.Point(clip.release);
                    Disc(origin, .15f * flash, Color.white, Tint(cyan,0));
                    for (int j = 0; j < 11; j++)
                    {
                        float a = j * 2.4f;
                        Vector3 dir = right * Mathf.Cos(a) + up * Mathf.Sin(a);
                        Vector3 width = (right * -Mathf.Sin(a) + up * Mathf.Cos(a)) * .012f * flash;
                        float reach = .118f + .026f * (j % 4) + age * .009f;
                        var root = origin + dir * (reach - .09f * flash);
                        int idx = vertices.Count;
                        Add(root - width, ice); Add(root + width, ice);
                        Add(origin + dir * reach, cyan);
                        Tri(idx, idx + 1, idx + 2);
                    }
                }
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                view.enabled = true;
                Active[sceneKey] = this;
            }

            static Color Tint(Color c, float alpha) => new(c.r, c.g, c.b, alpha);
            void Add(Vector3 point, Color tint)
            {
                vertices.Add(point);
                colors.Add(tint);
            }
            void Tri(int a, int b, int c)
            {
                indices.Add(a); indices.Add(b); indices.Add(c);
            }

            void Disc(Vector3 center, float radius, Color inner, Color outer)
            {
                int start = vertices.Count;
                Add(center, inner);
                for (int i = 0; i <= 48; i++)
                {
                    float a = i * (Mathf.PI / 24);
                    Add(center + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * radius, outer);
                    if (i > 0) Tri(start, start + i, start + i + 1);
                }
            }

            void Ribbon(float f, float offset, float scale, Color tint)
            {
                const int steps = 32;
                float age = f - clip.release;
                float length = Mathf.Min(clip.inFlight ? Mathf.Lerp(3, 10, (age - 6) / 14) : 12, age);
                var normal = (up - right * (clip.inFlight ? .8f : .53f)).normalized;
                // Follow the projected arc through its apex so the ribbon never turns edge-on.
                float taper = 1;
                if (clip.trailRoll != null && clip.trailRoll.length > 0)
                {
                    normal = Quaternion.AngleAxis(clip.trailRoll.Evaluate(f), Vector3.forward) * normal;
                    taper = clip.radius.Evaluate(f) / clip.radius.Evaluate(0);
                    length *= Mathf.Lerp(.32f, 1, taper);
                }
                for (int j = 0; j <= steps; j++)
                {
                    float t = j / (float)steps;
                    float width = .072f * Mathf.Pow(t, .86f) * scale * taper;
                    var pt = clip.Point(f - (1 - t) * length);
                    if (Mathf.Abs(offset) > 1)
                    {
                        pt = clip.Point(f - (1 - t * .87f) * length);
                        width *= Mathf.Sin(t * Mathf.PI);
                    }
                    pt += normal * (.078f * offset * Mathf.Sin(t * 2.2f) * taper);
                    int i = vertices.Count;
                    Add(pt - normal * width, tint);
                    Add(pt + normal * width, tint);
                    if (j > 0) { Tri(i-2, i-1, i); Tri(i-1, i+1, i); }
                }
            }

            internal void Over(Camera camera, Texture2D image)
            {
                var old = RenderTexture.active;
                bool srgb = GL.sRGBWrite;
                var rt = RenderTexture.GetTemporary(image.width, image.height, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                try
                {
                    GL.sRGBWrite = QualitySettings.activeColorSpace == ColorSpace.Linear;
                    Graphics.Blit(image, rt);
                    RenderTexture.active = rt;
                    material.SetMatrix("_ExportVP", GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) *
                        camera.worldToCameraMatrix);
                    material.SetFloat("_Export", 1);
                    material.SetPass(0);
                    Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
                    image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
                    image.Apply(false);
                }
                finally
                {
                    material.SetFloat("_Export", 0);
                    GL.sRGBWrite = srgb;
                    RenderTexture.active = old;
                    RenderTexture.ReleaseTemporary(rt);
                }
            }
        }
    }
}
