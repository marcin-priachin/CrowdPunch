using System;
using System.Linq;
using CrowdPunch.Editor.Marketing;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Cartoons
{
    internal sealed class CartoonLookScene : IDisposable
    {
        const string ScenePath = "Assets/CrowdPunch/Marketing/Cartoons/A Little to the Left/A Little to the Left.unity";
        readonly Scene scene;
        readonly Camera[] cameras;
        Camera camera;
        readonly PlayableDirector director;
        readonly Transform[] actors;
        readonly Renderer[] renderers;
        readonly ShadowCastingMode[] modes;
        readonly ArtLayer beads = new() { kind = LayerKind.Model, label = "Startle" };
        readonly StudioGeometry[] poses = new StudioGeometry[6];
        readonly (int frame, float smooth, bool correct, bool divide, float volume, float relax, float repair)[] keys = new (int, float, bool, bool, float, float, float)[6];
        Texture2D plate;
        int plateFrame = -1;

        internal CartoonLookScene()
        {
            scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                T Find<T>() where T : Component => roots.SelectMany(g => g.GetComponentsInChildren<T>(true)).Single();
                Transform Actor(string name) => roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .Single(t => t.name == name);
                cameras = roots.SelectMany(g => g.GetComponentsInChildren<Camera>(true)).ToArray();
                foreach (var lens in cameras)
                {
                    lens.scene = scene;
                    lens.enabled = false;
                    lens.aspect = 9f / 16;
                }
                director = Find<PlayableDirector>();
                director.playOnAwake = false;
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                foreach (var root in roots)
                {
                    foreach (var source in root.GetComponentsInChildren<AudioSource>(true)) source.mute = true;
                    foreach (var listener in root.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                }

                // Back to front. The first slot is the village plate.
                actors = new[] { null, Actor("Skip"), Actor("Pip"), Actor("Lead"), Actor("Hero"), Actor("Startle") };
                renderers = actors.Skip(1).SelectMany(a => a.GetComponentsInChildren<Renderer>(true)).ToArray();
                modes = renderers.Select(r => r.shadowCastingMode).ToArray();
                director.RebuildGraph();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Dispose()
        {
            if (plate) Object.DestroyImmediate(plate);
            foreach (var pose in poses) pose?.Dispose();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        Texture2D Capture(int height, bool original)
        {
            int width = height * 9 / 16;
            var previous = RenderTexture.active;
            bool asyncShaders = ShaderUtil.allowAsyncCompilation;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB, 4);
            Texture2D image = null;
            try
            {
                // Leave contact shadows on the ground while the actor colours are rendered separately.
                if (!original)
                    for (int i = 0; i < renderers.Length; i++)
                        renderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                camera.targetTexture = target;
                ShaderUtil.allowAsyncCompilation = false;
                // URP reads global fog and ambient settings from the active scene by default.
                bool overridden = Unsupported.SetOverrideLightingSettings(scene);
                try { camera.Render(); }
                finally { if (overridden) Unsupported.RestoreOverrideLightingSettings(); }
                RenderTexture.active = target;
                image = new Texture2D(width, height, TextureFormat.RGBA32, !original, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                image.Apply(!original);
                return image;
            }
            catch
            {
                if (image) Object.DestroyImmediate(image);
                throw;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = asyncShaders;
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (!original)
                    for (int i = 0; i < renderers.Length; i++) renderers[i].shadowCastingMode = modes[i];
            }
        }

        internal Texture2D Render(MarketingComposition art, int frame, int height, bool original)
        {
            director.time = Mathf.Clamp(frame, 0, Mathf.RoundToInt((float)director.duration * 60) - 1) / 60d;
            director.Evaluate();
            camera = cameras.Single(c => c.gameObject.activeInHierarchy);
            if (original) return Capture(height, true);
            if (!plate || plateFrame != frame || plate.height != height)
            {
                if (plate) Object.DestroyImmediate(plate);
                plate = Capture(height, false);
                plateFrame = frame;
            }

            var layers = art.layers;
            var village = layers[0];
            var goblin = layers[2];
            try
            {
                village.image = plate;
                art.layers = new() { village, goblin, goblin, goblin, layers[1], beads };
                // Lighting, ink and filter edits reuse the posed geometry for this frame.
                for (int i = 1; i < actors.Length; i++)
                {
                    if (!actors[i].gameObject.activeInHierarchy)
                    {
                        poses[i]?.Dispose();
                        poses[i] = null;
                        continue;
                    }
                    var style = art.layers[i];
                    var key = (frame, style.smoothNormals, style.correctPose, style.subdivide,
                        style.volume, style.relax, style.foldRepair);
                    if (poses[i] != null && keys[i] == key) continue;
                    poses[i] ??= new StudioGeometry(false);
                    poses[i].Capture(style, actors[i]);
                    keys[i] = key;
                }
                return StudioRenderer.Draw(art, Output.Standard.First(o => o.Key == Format.Story),
                    1, false, true, camera, poses);
            }
            finally
            {
                art.layers = layers;
                village.image = null;
            }
        }
    }
}
