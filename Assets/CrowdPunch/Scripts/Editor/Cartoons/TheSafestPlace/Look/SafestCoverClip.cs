using System.Collections.Generic;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    public sealed class SafestCoverClip : PlayableAsset
    {
        public Shader shader;
        public Mesh expression;
        public AnimationCurve droop, shadow;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var p = ScriptPlayable<Cover>.Create(graph);
            p.GetBehaviour().Init(this, owner.scene);
            return p;
        }

        internal static void Composite(Scene scene, Camera camera, Texture2D image)
        {
            if (Cover.Active.TryGetValue(scene, out var value))
                value.Over(camera, image);
        }

        sealed class Cover : PlayableBehaviour
        {
            internal static readonly Dictionary<Scene, Cover> Active = new();
            readonly List<Vector3> vertices = new();
            readonly List<Color> colors = new();
            readonly List<int> indices = new();
            SkinnedMeshRenderer skin;
            Mesh original;
            SafestCoverClip clip;
            Camera lens;
            Mesh mesh;
            Material material;
            MeshRenderer view;
            Scene sceneKey;
            float unit;

            public void Init(SafestCoverClip data, Scene scene)
            {
                clip = data;
                sceneKey = scene;
                lens = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true))
                    .Single(c => c.name == "03 - Just so - 9x16");
                skin = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                    .Single(r => r.name == "Ranged - travel")
                    .GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "Goblin Trooper");
                var go = new GameObject("Incoming shadow") { hideFlags = HideFlags.HideAndDontSave };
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
                    if (skin && original && skin.sharedMesh == clip.expression)
                    {
                        skin.SetBlendShapeWeight(3, 0);
                        skin.sharedMesh = original;
                    }
                    original = null;
                    Active.Remove(sceneKey);
                }
            }

            public override void OnBehaviourPause(Playable p, FrameData info) => Hide();

            public override void ProcessFrame(Playable p, FrameData info, object binding)
            {
                if (info.effectiveWeight <= 0) { Hide(); return; }
                float f = (float)(p.GetTime() * 60);
                Active[sceneKey] = this;
                if (skin.sharedMesh != clip.expression)
                {
                    original = skin.sharedMesh;
                    skin.sharedMesh = clip.expression;
                }
                skin.SetBlendShapeWeight(3, clip.droop.Evaluate(f));
                unit = Mathf.Tan(lens.fieldOfView * Mathf.Deg2Rad * .5f) * .3f / 960;
                vertices.Clear();
                indices.Clear();
                colors.Clear();
                Sweep(clip.shadow.Evaluate(f));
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

            // The broad leading edge passes over the brim, then both eyes.
            void Sweep(float height)
            {
                var shade = new Color(.016f, .012f, .066f, .57f);
                var clear = new Color(shade.r, shade.g, shade.b, 0);
                float Edge(float x) => height + .00046f * (x - 340) * (x - 340);
                for (int i = 0; i < 32; ++i)
                {
                    float x = -20 + 35 * i;
                    var a = new Vector2(x, Edge(x));
                    var b = new Vector2(x + 35, Edge(x + 35));
                    var c = new Vector2(x, 2700);
                    var d = new Vector2(x + 35, 2700);
                    var blur = new Vector2(0, 76);
                    Add(a, shade); Add(b, shade); Add(c, shade);
                    Add(b, shade); Add(d, shade); Add(c, shade);
                    Add(a - blur, clear); Add(b - blur, clear); Add(a, shade);
                    Add(b - blur, clear); Add(b, shade); Add(a, shade);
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
