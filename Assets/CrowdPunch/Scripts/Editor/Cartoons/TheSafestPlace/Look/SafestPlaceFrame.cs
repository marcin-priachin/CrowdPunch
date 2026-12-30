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
    internal sealed class SafestPlaceFrame : IDisposable
    {
        const string ScenePath = "Assets/CrowdPunch/Marketing/Cartoons/The Safest Place/The Safest Place.unity";
        readonly Scene scene;
        internal Light Sun => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true))
            .Single(l => l.type == LightType.Directional);
        readonly Camera[] cameras;
        Camera camera;
        readonly PlayableDirector director;
        readonly Transform[] actors;
        readonly Renderer[] renderers;
        readonly ShadowCastingMode[] modes;
        readonly System.Collections.Generic.List<(SkinnedMeshRenderer source, Mesh mesh, MeshRenderer caster)> shadows = new();
        readonly StudioGeometry[] poses = new StudioGeometry[6];
        readonly (int frame, float smooth, bool correct, bool divide, float volume, float relax, float repair)[] keys = new (int, float, bool, bool, float, float, float)[6];
        Texture2D plate;
        int plateFrame = -1;

        internal SafestPlaceFrame()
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
                actors = new[] { null, Actor("Moss"), Actor("Skip"), Actor("Pip"), Actor("Ranged"), Actor("Hero") };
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
            foreach (var shadow in shadows)
            {
                if (shadow.caster) Object.DestroyImmediate(shadow.caster.gameObject);
                if (shadow.mesh) Object.DestroyImmediate(shadow.mesh);
            }
            shadows.Clear();
            if (plate) Object.DestroyImmediate(plate);
            foreach (var pose in poses) pose?.Dispose();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        // A manual Timeline seek can leave GPU skinning on a previous pose at the cut.
        // Match the overhead shadow pass to the evaluated bones used for the ink pass.
        void PoseShadows()
        {
            if (shadows.Count == 0)
            {
                foreach (var source in renderers.OfType<SkinnedMeshRenderer>())
                {
                    if (!source.enabled || source.forceRenderingOff) continue;
                    var go = new GameObject("Overhead shadow") { layer = source.gameObject.layer };
                    SceneManager.MoveGameObjectToScene(go, scene);
                    var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var caster = go.AddComponent<MeshRenderer>();
                    shadows.Add((source, mesh, caster));
                    caster.sharedMaterials = source.sharedMaterials;
                    caster.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
            }
            foreach (var (source, mesh, caster) in shadows)
            {
                caster.enabled = source.enabled && source.gameObject.activeInHierarchy;
                if (!caster.enabled) continue;
                source.BakeMesh(mesh);
                caster.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                source.forceRenderingOff = true;
            }
        }

        Texture2D Capture(int height, bool original, bool overhead = false)
        {
            int width = height * 9 / 16;
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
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
                if (overhead) PoseShadows();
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
                if (overhead)
                {
                    foreach (var shadow in shadows)
                    {
                        shadow.source.forceRenderingOff = false;
                        shadow.caster.enabled = false;
                    }
                }
                ShaderUtil.allowAsyncCompilation = asyncShaders;
                camera.targetTexture = previousTarget;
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
                plate = Capture(height, false, frame >= 330 && frame <= 827);
                plateFrame = frame;
            }

            var layers = art.layers;
            var village = layers[0];
            var goblin = layers[2];
            try
            {
                village.image = plate;
                // In the caster's POV the fighter is behind the entire chain.
                bool pov = frame >= 642 && frame <= 689;
                art.layers = pov
                    ? new() { village, layers[1], goblin, goblin, goblin, goblin }
                    : new() { village, goblin, goblin, goblin, goblin, layers[1] };
                // During the tracking shot the troopers pass one another. Each layer has
                // its own depth buffer, so composite the four goblins far to near.
                {
                    var lens = camera.transform;
                    float Depth(Transform t) => Vector3.Dot(lens.forward, t.position - lens.position);
                    Array.Sort(actors, 1, 4, System.Collections.Generic.Comparer<Transform>.Create(
                        (a, b) => Depth(b).CompareTo(Depth(a))));
                }

                // Lighting, ink and filter edits reuse the posed geometry for this frame.
                for (int i = 1; i < actors.Length; i++)
                {
                    var actor = pov ? actors[i == 1 ? 5 : i - 1] : actors[i];
                    if (!actor.gameObject.activeInHierarchy)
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
                    poses[i].Capture(style, actor);
                    keys[i] = key;
                }
                var image = StudioRenderer.Draw(art, Output.Standard.First(o => o.Key == Format.Story),
                    1, false, true, camera, poses);
                if (frame >= 390 && frame <= 533) SafestBoltClip.Composite(scene, camera, image);
                if (pov || (frame >= 750 && frame <= 827)) SafestImpactClip.Composite(scene, camera, image);
                if (frame >= 690 && frame <= 749) SafestCoverClip.Composite(scene, camera, image);
                return image;
            }
            finally
            {
                art.layers = layers;
                village.image = null;
            }
        }
    }
}


