using System.Collections.Generic;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    // Pixel coordinates use the lower left of the portrait.
    public sealed class SafestImpactClip : PlayableAsset
    {
        public Shader shader;
        public AnimationCurve fieldOfView, rush;
        public Vector2 first, second;
        public float firstFrame = 9, secondFrame = 27;
        public bool launch;
        public bool settling;
        public AnimationCurve dust;
        public Vector2[] clubTips;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var p = ScriptPlayable<Impact>.Create(graph);
            p.GetBehaviour().Init(this, owner.scene);
            return p;
        }

        internal static void Composite(Scene scene, Camera camera, Texture2D image)
        {
            if (Impact.Active.TryGetValue(scene, out var value))
                value.Over(camera, image);
        }

        sealed class Impact : PlayableBehaviour
        {
            internal static readonly Dictionary<Scene, Impact> Active = new();
            readonly List<Vector3> vertices = new();
            readonly List<Color> colors = new();
            readonly List<int> indices = new();
            readonly Color ink = new(.028f, .008f, .011f);
            SafestImpactClip clip;
            Camera lens;
            Mesh mesh;
            Material material;
            MeshRenderer view;
            Scene sceneKey;
            float original, unit;

            public void Init(SafestImpactClip data, Scene scene)
            {
                clip = data;
                sceneKey = scene;
                lens = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true))
                    .Single(c => c.name == "03 - Just so - 9x16");
                original = lens.fieldOfView;
                var go = new GameObject("Chain - ink") { hideFlags = HideFlags.HideAndDontSave };
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.SetParent(lens.transform, false);
                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                view = go.AddComponent<MeshRenderer>();
                material = new Material(data.shader) { hideFlags = HideFlags.HideAndDontSave };
                view.sharedMaterial = material;
                view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                view.enabled = false;
                view.forceRenderingOff = EditorSceneManager.IsPreviewScene(scene);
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
                if (Active.TryGetValue(sceneKey, out var value) && value == this)
                {
                    if (lens) lens.fieldOfView = original;
                    Active.Remove(sceneKey);
                }
            }

            public override void OnBehaviourPause(Playable p, FrameData info) => Hide();

            public override void ProcessFrame(Playable p, FrameData info, object binding)
            {
                if (info.effectiveWeight <= 0) { Hide(); return; }
                float f = (float)(p.GetTime() * 60);
                Active[sceneKey] = this;
                lens.fieldOfView = clip.fieldOfView.Evaluate(f);
                unit = Mathf.Tan(lens.fieldOfView * Mathf.Deg2Rad * .5f) * .3f / 960;
                vertices.Clear();
                indices.Clear();
                colors.Clear();
                if (clip.settling)
                    Settle(f, clip.dust.Evaluate(f), clip.rush.Evaluate(f));
                else if (clip.launch)
                    SafestCrashInk.Draw(f, clip.first, clip.rush.Evaluate(f), clip.dust.Evaluate(f), clip.clubTips, Add);
                else
                {
                    Lines(f, clip.rush.Evaluate(f));
                    Flash(f - clip.firstFrame, clip.first, 1);
                    Flash(f - clip.secondFrame, clip.second, 1.24f);
                }
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                view.enabled = vertices.Count > 0;
            }

            void Add(Vector2 point, Color tint)
            {
                vertices.Add(new Vector3((point.x - 540) * unit, (point.y - 960) * unit, .3f));
                colors.Add(tint);
                indices.Add(indices.Count);
            }

            void Settle(float f, float dust, float accent)
            {
                if (dust > 0)
                {
                    for (int layer = 0; layer < 3; layer++)
                    for (int i = 0; i < 16; i++)
                    {
                        float dir = i % 2 == 0 ? -1 : 1;
                        var center = new Vector2(540 + dir * (345 + i / 2 * 37 + 4 * f),
                            (dir > 0 ? 640 : 334) + 52 * Mathf.Cos(i * 5) - 2.4f * f);
                        var tint = layer == 0 ? new Color(.21f, .08f, .034f, dust) :
                            layer == 1 ? new Color(.76f, .44f, .24f, dust) : new Color(1, .84f, .6f, dust);
                        float radius = (60 + 22 * Mathf.Sin(i * 1.8f)) * Mathf.Sqrt(dust);
                        if (layer == 0) radius += 3;
                        if (layer == 2) { center.y += .18f * radius; radius *= .82f; }
                        Vector2 Point(int j) => center + radius * new Vector2(
                            Mathf.Cos(j * Mathf.PI / 10), .89f * Mathf.Sin(j * Mathf.PI / 10));
                        for (int j = 0; j < 20; j++)
                        {
                            Add(center, tint);
                            Add(Point(j), tint);
                            Add(Point(j + 1), tint);
                        }
                    }
                }
                if (accent <= 0) return;
                for (int i = 0; i < 3; i++)
                {
                    var direction = new Vector2(Mathf.Sin(i * .49f + .14f), Mathf.Cos(i * .49f + .14f));
                    var across = new Vector2(-direction.y, direction.x);
                    var start = clip.first + direction * (40 + 1.9f * f);
                    for (int layer = 0; layer < 2; layer++)
                    {
                        var color = layer == 0 ? ink : Color.white;
                        var p = start + direction * (layer * 9 * accent);
                        var end = start + direction * ((i == 1 ? 80 : 54) * accent);
                        float r = (14 - layer * 4) * accent;
                        Vector2 Point(int j) => end + r * (Mathf.Cos(j * Mathf.PI / 10) * across
                            + Mathf.Sin(j * Mathf.PI / 10) * direction);
                        for (int j = 0; j < 10; j++)
                        {
                            Add(p, color);
                            Add(Point(j), color);
                            Add(Point(j + 1), color);
                        }
                    }
                }
            }

            void Lines(float f, float strength)
            {
                if (strength < .01f) return;
                var center = new Vector2(540, 940);
                for (int i = 0; i < 54; i++)
                {
                    float a = i * 2.4f;
                    var dir = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                    float edge = Mathf.Min(542 / Mathf.Abs(dir.x), 993 / Mathf.Abs(dir.y));
                    float k = Mathf.Repeat(i * .619f + f * .093f, 1);
                    float len = (.14f + .27f * k) * strength;
                    var cross = new Vector2(dir.y, -dir.x) * (3f + i % 6) * strength;
                    var start = center + dir * (edge + 12);
                    var color = i % 4 == 0 ? new Color(1,1,.91f,.89f) : new Color(.02f,.009f,.009f,.85f);
                    Add(start - cross, color);
                    Add(start + cross, color);
                    Add(center + dir * (edge * (1 - len)), color);
                }
            }

            void Flash(float age, Vector2 center, float scale)
            {
                if (age < -.01f || age >= 5) return;
                age = Mathf.Max(0, age);
                var r = scale * Mathf.Lerp(118, 0, Mathf.Pow(age / 5, 1.4f));
                center.y += 7 * age;
                for (int layer = 0; layer < 4; layer++)
                {
                    var color = layer switch { 0 => ink, 1 => new Color(1,.19f,.008f),
                        2 => new Color(1,.73f,.022f), _ => new Color(1,1,.76f) };
                    float size = r * (layer switch { 0 => 1, 1 => .89f, 2 => .69f, _ => .39f });
                    Vector2 Point(int j)
                    {
                        float a = j * Mathf.PI / 8 + .17f + age * .054f;
                        float length = j % 2 == 0 ? (j % 4 == 0 ? 1 : .79f) : .39f;
                        return center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (length * size);
                    }
                    for (int j = 0; j < 16; j++)
                    {
                        Add(center, color);
                        Add(Point(j), color);
                        Add(Point(j + 1), color);
                    }
                }
            }

            internal void Over(Camera camera, Texture2D image)
            {
                if (!view.enabled) return;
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
                        camera.worldToCameraMatrix * view.transform.localToWorldMatrix);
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
