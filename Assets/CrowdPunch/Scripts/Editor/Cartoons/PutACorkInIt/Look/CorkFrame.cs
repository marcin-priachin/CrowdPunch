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
    internal sealed class CorkFrame : IDisposable
    {
        const string ScenePath = "Assets/CrowdPunch/Marketing/Cartoons/Put a Cork in It!/Put a Cork in It!.unity";
        readonly Scene scene;
        internal Light Sun => scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true))
            .Single(l => l.type == LightType.Directional);
        readonly Camera camera;
        readonly PlayableDirector director;
        readonly ParticleSystem detonation;
        readonly Transform dummy, lane, applause, nudge, hero, charge, plug, pressure, swell, pair, after, effects;
        readonly System.Collections.Generic.List<(SkinnedMeshRenderer source, Mesh mesh, MeshRenderer caster)> shadows = new();
        readonly Renderer[] renderers;
        readonly ShadowCastingMode[] modes;
        readonly StudioGeometry pose = new(false);

        internal CorkFrame()
        {
            scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var roots = scene.GetRootGameObjects();
                T Find<T>() where T : Component => roots.SelectMany(g => g.GetComponentsInChildren<T>(true)).Single();
                camera = Find<Camera>();
                camera.scene = scene;
                camera.enabled = false;
                camera.aspect = 9f / 16;
                director = Find<PlayableDirector>();
                director.playOnAwake = false;
                director.timeUpdateMode = DirectorUpdateMode.Manual;
                Find<AudioListener>().enabled = false;
                foreach (var source in roots.SelectMany(r => r.GetComponentsInChildren<AudioSource>(true)))
                    source.mute = true;
                dummy = roots.Single(g => g.name == "Target").transform;
                lane = roots.Single(g => g.name == "Firing lane").transform;
                applause = roots.Single(g => g.name == "Ovation").transform;
                nudge = roots.Single(g => g.name == "Double take").transform;
                hero = roots.Single(g => g.name == "Passerby").transform;
                charge = roots.Single(g => g.name == "Windup").transform;
                plug = roots.Single(g => g.name == "Just a moment").transform;
                pressure = roots.Single(g => g.name == "Back pressure").transform;
                swell = roots.Single(g => g.name == "Up we go").transform;
                pair = roots.Single(g => g.name == "Look out").transform;
                after = roots.Single(g => g.name == "Still here").transform;
                effects = roots.Single(g => g.name == "Violet").transform;
                // Restore the original soft intersections for the depth-enabled render.
                var blast = roots.Single(g => g.name == "Overload").transform.Find("MonsterExplosion");
                detonation = blast.GetComponent<ParticleSystem>();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/CrowdPunch/Prefabs/Feedback/MonsterExplosion.prefab");
                foreach (var source in prefab.GetComponentsInChildren<ParticleSystemRenderer>(true))
                {
                    var path = AnimationUtility.CalculateTransformPath(source.transform, prefab.transform);
                    var target = path.Length == 0 ? blast : blast.Find(path);
                    target.GetComponent<ParticleSystemRenderer>().sharedMaterials = source.sharedMaterials;
                }
                renderers = new[] { dummy, lane, applause, nudge, hero, charge, plug, pressure, swell, pair, after }
                    .SelectMany(t => t.GetComponentsInChildren<Renderer>(true)).ToArray();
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
            pose.Dispose();
            foreach (var item in shadows) Object.DestroyImmediate(item.mesh);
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

        // Draw the finished ink over the opaque colour buffer, retaining the posed
        // depth buffer for the game's transparent strips, impact and particles.
        Texture2D Composite(Texture2D ink)
        {
            var plate = new GameObject("Ink plate");
            SceneManager.MoveGameObjectToScene(plate, scene);
            var material = new Material(Shader.Find("Hidden/CrowdPunch/Cork plate")) { mainTexture = ink };
            try
            {
                plate.transform.position = camera.transform.position + camera.transform.forward;
                plate.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var renderer = plate.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.sharedMaterial = material;
                return Foundry(true);
            }
            finally
            {
                Object.DestroyImmediate(plate);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(ink);
            }
        }

        Texture2D Foundry(bool transparent = false)
        {
            const int width = 1080, height = 1920;
            var previous = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            bool asyncShaders = ShaderUtil.allowAsyncCompilation;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB, 4);
            Texture2D image = null;
            try
            {
                // Leave contact shadows on the ground while the actor colours are rendered separately.

                if (!transparent)
                {
                    foreach (var fx in effects.GetComponentsInChildren<Renderer>(true)) fx.forceRenderingOff = true;
                    for (int i = 0; i < renderers.Length; i++)
                        renderers[i].shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                PoseShadows();
                foreach (var item in shadows)
                    item.caster.shadowCastingMode = transparent ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
                camera.targetTexture = target;
                ShaderUtil.allowAsyncCompilation = false;
                // URP reads global fog and ambient settings from the active scene by default.
                bool overridden = Unsupported.SetOverrideLightingSettings(scene);
                try { camera.Render(); }
                finally { if (overridden) Unsupported.RestoreOverrideLightingSettings(); }
                RenderTexture.active = target;
                image = new Texture2D(width, height, TextureFormat.RGBA32, true, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Trilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                image.Apply(true);
                return image;
            }
            catch
            {
                if (image) Object.DestroyImmediate(image);
                throw;
            }
            finally
            {
                foreach (var fx in effects.GetComponentsInChildren<Renderer>(true)) fx.forceRenderingOff = false;
                foreach (var item in shadows) item.source.forceRenderingOff = false;
                ShaderUtil.allowAsyncCompilation = asyncShaders;
                camera.targetTexture = previousTarget;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);

                for (int i = 0; i < renderers.Length; i++) renderers[i].shadowCastingMode = modes[i];
            }
        }

        int lastFrame = -1;

        internal Texture2D Render(MarketingComposition art, int frame)
        {
            // After a cut or seek, URP can cull the newly activated arm's
            // shadow with the preceding bounds until the first camera pass.
            if (frame >= 480 && (lastFrame < 480 || frame == 570 || frame == 660 || frame == 744 || lastFrame + 1 != frame))
                Object.DestroyImmediate(RenderPose(art, frame));
            lastFrame = frame;
            return RenderPose(art, frame);
        }

        Texture2D RenderPose(MarketingComposition art, int frame)
        {
            director.time = Mathf.Max(frame - 1, 0) / 60d;
            director.Evaluate();
            director.time = frame / 60d;
            director.Evaluate();
            // The detonation replaces the entire cast. Render the transparent
            // particle systems and ground wave once over the lit foundry.
            if (frame >= 720 && frame < 744)
            {
                // Particle integration differs between a direct seek and a short
                // Timeline advance. Replay the seeded burst to the clip's time.
                // Discard sub-microsecond drift accumulated by incremental seeks.
                float age = Mathf.Round(detonation.time * 1000000f) / 1000000f;
                int steps = Mathf.FloorToInt(age * 60f);
                detonation.Simulate(0, true, true, false);
                for (int i = 0; i < steps; i++)
                    detonation.Simulate(1f / 60f, true, false, false);
                float rest = age - steps / 60f;
                if (rest > .000001f) detonation.Simulate(rest, true, false, false);
                return Foundry(true);
            }
            var layers = art.layers;
            var backdrop = layers[0];
            var wood = layers[1];
            bool portrait = frame >= 288 && frame < 330;
            var saved = (wood.fighterFinish, wood.correctPose, wood.subdivide);
            if (!portrait) wood.fighterFinish = wood.correctPose = wood.subdivide = false;
            // Keep the post, slats and rivets together in one depth and shadow pass.
            try
            {
                backdrop.image = Foundry();
                float reveal = Mathf.InverseLerp(39, 69, frame);
                backdrop.defocus = frame >= 420 ? 2.4f : frame >= 330 ? 1.65f : portrait ? 4.2f :
                    frame >= 270 ? 2.8f : Mathf.SmoothStep(3.3f, 1.15f, reveal);
                art.layers = new() { backdrop, wood };
                pose.Capture(wood, frame < 90 ? dummy : frame < 180 ? lane : frame < 270 ? applause :
                    frame < 288 ? nudge : portrait ? hero : frame < 420 ? charge : frame < 480 ? plug :
                    frame < 570 ? pressure : frame < 660 ? swell : frame < 744 ? pair : after);
                // The concealed base lengthens the bounds before it enters the lens.
                float ink = wood.outline;
                if (frame >= 90)
                {
                    // Flying timber expands the group bounds. Keep line weight steady.
                    var bounds = pose.bounds;
                    var half = Vector3.up * bounds.extents.y;
                    wood.outline *= (portrait ? 1.1f : .465f) / Mathf.Max(.01f, Mathf.Abs(
                        camera.WorldToViewportPoint(bounds.center + half).y -
                        camera.WorldToViewportPoint(bounds.center - half).y));
                }
                else if (frame >= 39) wood.outline *= Mathf.SmoothStep(.71f, 1.2f, reveal);
                try
                {
                    var inked = StudioRenderer.Draw(art, Output.Standard.First(o => o.Key == Format.Story),
                        1, false, true, camera, new StudioGeometry[] { null, pose });
                    return frame >= 141 && frame <= 179 || frame >= 330 ? Composite(inked) : inked;
                }
                finally { wood.outline = ink; }
            }
            finally
            {
                (wood.fighterFinish, wood.correctPose, wood.subdivide) = saved;
                art.layers = layers;
                if (backdrop.image) Object.DestroyImmediate(backdrop.image);
                backdrop.image = null;
            }
        }
    }
}
