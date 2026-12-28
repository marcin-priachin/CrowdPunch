using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Marketing
{
    public static class StudioRenderer
    {
        public static Texture2D Render(MarketingComposition art, Output output, int scale = 1, bool transparent = false,
            bool uploadForPreview = true)
        {
            output = output.Resolve(art);
            if (output.IsIcon)
            {
                // Render large enough to retain fine outlines and text on small desktop icons.
                var master = Draw(art, output, output.Width == 512 ? 2 : 4,
                    transparent && output.Key != Format.AppIcon, false);
                try { return SteamIcon.Reduce(master, output.Width, uploadForPreview); }
                finally { Object.DestroyImmediate(master); }
            }
            return Draw(art, output, scale, transparent, uploadForPreview);
        }

        // A live shot supplies one posed hierarchy per model layer and a camera-rendered plate.
        internal static Texture2D Draw(MarketingComposition art, Output output, int scale, bool transparent,
            bool uploadForPreview, Camera camera = null, StudioGeometry[] poses = null)
        {
            bool logo = output.Key == Format.LibraryLogo;
            if (output.IsLibrary) transparent = logo;
            int width = output.Width * scale, height = output.Height * scale;
            if (camera)
            {
                width = art.layers[0].image.width;
                height = art.layers[0].image.height;
            }
            if (scale < 1 || scale > 4 || Mathf.Max(width, height) > SystemInfo.maxTextureSize)
                throw new ArgumentOutOfRangeException(nameof(scale), "Unsupported output resolution.");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(MarketingComposition.Folder + "/Studio.shader");
            if (!shader || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("The Marketing Studio shader is unavailable.");

            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            RenderTexture canvas = null, layer = null, resolved = null, shadowMap = null, accumulated = null;
            Texture2D image = null;
            try
            {
                GL.sRGBWrite = false;
                canvas = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                int samples = (long)width * height > 9000000 ? 1 : 4;
                layer = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear, samples);
                resolved = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                if (!logo && art.supersample)
                {
                    accumulated = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
                    accumulated.wrapMode = TextureWrapMode.Clamp;
                }
                layer.wrapMode = TextureWrapMode.Clamp;
                RenderTexture.active = canvas;
                GL.Clear(false, true, Color.clear);
                if (!transparent)
                {
                    material.SetVector("_Top", art.core);
                    material.SetVector("_Bottom", art.edge);
                    material.SetVector("_Focus", new Vector4(art.focus.x, 1 - art.focus.y, (float)width / height, Mathf.Min(85, height / (5f * scale))));
                    material.SetVector("_Style", new Vector4(art.rays, art.dots, 0, 0));
                    Graphics.Blit(null, canvas, material, 0);
                }

                using var stage = new StudioGeometry(!camera);
                var frame = art.Frame(output.Key);
                var light = Quaternion.Euler(art.lightAngle.x, -art.lightAngle.y, 0) * Vector3.back;
                material.SetFloat("_Crisp", art.crispLighting ? 1 : 0);
                material.SetFloat("_Detail", art.textureDetail);
                material.SetFloat("_ShadowStrength", art.shadowStrength);
                bool portrait = art.crispLighting && art.portraitLighting;
                material.SetFloat("_Portrait", portrait ? 1 : 0);
                material.SetFloat("_Matte", portrait && art.matteCartoon ? 1 : 0);
                material.SetVector("_FillDir", Quaternion.Euler(art.fillAngle.x, -art.fillAngle.y, 0) * Vector3.back);
                material.SetVector("_RimDir", Quaternion.Euler(art.rimAngle.x, -art.rimAngle.y, 0) * Vector3.back);
                material.SetFloat("_Softness", art.softness);
                material.SetFloat("_Highlights", art.highlights);
                if (!logo && art.crispLighting && art.shadowStrength > 0)
                {
                    int side = portrait ? Mathf.Min(4096, SystemInfo.maxTextureSize) : 2048;
                    if (camera && height < 1920) side = Mathf.Min(side, 1024);
                    shadowMap = RenderTexture.GetTemporary(side, side, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
                    shadowMap.filterMode = FilterMode.Point;
                    shadowMap.wrapMode = TextureWrapMode.Clamp;
                }
                material.SetVector("_Direction", light);
                material.SetVector("_Key", art.keyColor * art.power);
                material.SetVector("_Fill", (portrait ? art.fillColor : Color.white) * art.fill);
                material.SetVector("_Rim", art.rimColor * art.rim);
                for (int index = 0; index < art.layers.Count; index++)
                {
                    var item = art.layers[index];
                    var geometry = camera && item.kind == LayerKind.Model ? poses[index] : stage;
                    if (!SteamLibrary.Includes(item, output)) continue;
                    var p = item.At(output);
                    if (!p.visible || item.tint.a <= 0) continue;
                    bool model = item.kind == LayerKind.Model;
                    var center = model ? (p.center - Vector2.one * .5f) * frame.zoom + Vector2.one * .5f + frame.pan : p.center;
                    if (output.Key == Format.LibraryHero) center += art.heroOffset;
                    float size = height * p.height * (model ? frame.zoom : 1);
                    RenderTexture.active = layer;
                    GL.Clear(true, true, Color.clear);
                    material.SetVector("_Top", item.tint);
                    material.SetVector("_Bottom", item.bottom);
                    material.SetVector("_Ink", item.ink);
                    material.SetVector("_Style", new Vector4(item.outline * size, item.shadow * size, 0, 0));
                    if (model)
                    {
                        Quaternion rotation;
                        Matrix4x4 projection;
                        if (camera)
                        {
                            if (geometry == null) continue;
                            rotation = Quaternion.Inverse(camera.transform.rotation);
                            projection = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix;
                            // Keep ink proportional to the on-screen height of each character.
                            var b = geometry.bounds;
                            var half = Vector3.up * b.extents.y;
                            size = height * Mathf.Abs(camera.WorldToViewportPoint(b.center + half).y
                                - camera.WorldToViewportPoint(b.center - half).y);
                            material.SetVector("_Style", new Vector4(item.outline * size, item.shadow * size, 0, 0));
                        }
                        else
                        {
                            RequireProjectAsset(item.model, item.label);
                            if (item.clip) RequireProjectAsset(item.clip, item.label);
                            geometry.Pose(item);
                            rotation = Quaternion.Inverse(Quaternion.Euler(frame.angle.x, frame.angle.y, 0)) * Quaternion.Euler(p.rotation);
                            projection = Project(geometry.bounds, center, size, p.tilt, width, height, rotation, frame.fieldOfView);
                            if (art.crispLighting)
                                rotation = Quaternion.Euler(0, 0, p.tilt) * rotation;
                        }
                        bool fighter = item.fighterFinish && StudioPortrait.IsFighter(item.model);
                        material.SetFloat("_Fighter", fighter ? 1 : 0);
                        bool useSourceAtlas = portrait && art.matteCartoon && fighter;
                        material.SetVector("_Eyes", new Vector4(item.gaze.x, item.gaze.y, item.eyeLight, 0));
                        if (shadowMap)
                        {
                            // Fit the light to the posed mesh, independently of the canvas crop.
                            var bounds = geometry.bounds;
                            float radius = Mathf.Max(.001f, bounds.extents.magnitude);
                            var lightView = Matrix4x4.TRS(Vector3.zero,
                                Quaternion.Inverse(Quaternion.LookRotation(-light)) * rotation, Vector3.one / radius)
                                * Matrix4x4.Translate(-bounds.center);
                            RenderTexture.active = shadowMap;
                            GL.Clear(false, true, Color.white);
                            material.SetMatrix("_LightView", lightView);
                            foreach (var part in geometry.parts)
                                DrawPart(material, part, projection, rotation, true);
                            RenderTexture.active = layer;
                            material.SetTexture("_ShadowMap", shadowMap);
                        }
                        if (accumulated)
                        {
                            // Accumulate four jittered views in premultiplied colour. Keeping
                            // them at output size also permits supersampling a 4x export.
                            RenderTexture.active = accumulated;
                            GL.Clear(false, true, Color.clear);
                            for (int j = 0; j < 4; j++)
                            {
                                RenderTexture.active = layer;
                                GL.Clear(true, true, Color.clear);
                                var offset = new Vector3(((j & 1) - .5f) / width, ((j >> 1) - .5f) / height, 0);
                                var shifted = Matrix4x4.Translate(offset) * projection;
                                foreach (var part in geometry.parts)
                                    DrawPart(material, part, shifted, rotation, useSourceAtlas: useSourceAtlas);
                                Graphics.Blit(layer, accumulated, material, 6);
                            }
                            Graphics.Blit(accumulated, canvas, material, 3);
                            continue;
                        }
                        foreach (var part in geometry.parts) DrawPart(material, part, projection, rotation, useSourceAtlas: useSourceAtlas);
                    }
                    else
                    {
                        if (item.kind == LayerKind.Text && string.IsNullOrWhiteSpace(item.text)) continue;
                        if (!camera) RequireProjectAsset(item.kind == LayerKind.Text ? item.font : (Object)item.image, item.label);
                        var mesh = geometry.Graphic(item, Mathf.RoundToInt(size), out var map);
                        material.SetTexture("_MainTex", map);
                        material.SetFloat("_Glyph", item.kind == LayerKind.Text ? 1 : 0);
                        // Unlike a fixed poster image the shot plate shrinks with the preview.
                        float bias = camera ? Mathf.Log((float)height / output.Height, 2) : 0;
                        material.SetFloat("_Defocus", item.kind == LayerKind.Image ? item.defocus + bias : 0);
                        material.SetFloat("_RedAsAlpha", item.kind == LayerKind.Image && item.redAsAlpha ? 1 : 0);
                        material.SetMatrix("_Clip", Project(geometry.bounds, center, size, p.tilt, width, height,
                            Quaternion.identity, 0, item.stretch));
                        material.SetPass(2);
                        Graphics.DrawMeshNow(mesh, Matrix4x4.identity);
                    }
                    Graphics.Blit(layer, canvas, material, 3);
                }
                material.SetVector("_Wash", logo ? Color.clear : frame.wash);
                Graphics.Blit(canvas, resolved, material, 4);
                RenderTexture.active = resolved;
                image = new Texture2D(width, height, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                // PNG encoding reads the CPU copy. Uploading a 4K or 8K batch back to the GPU
                // can exhaust the editor's per-frame upload buffer.
                if (uploadForPreview) image.Apply(false);
                return image;
            }
            catch
            {
                if (image) Object.DestroyImmediate(image);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
                if (canvas) RenderTexture.ReleaseTemporary(canvas);
                if (layer) RenderTexture.ReleaseTemporary(layer);
                if (resolved) RenderTexture.ReleaseTemporary(resolved);
                if (shadowMap) RenderTexture.ReleaseTemporary(shadowMap);
                if (accumulated) RenderTexture.ReleaseTemporary(accumulated);
                Object.DestroyImmediate(material);
            }
        }

        static void RequireProjectAsset(Object obj, string label)
        {
            if (!obj || !AssetDatabase.GetAssetPath(obj).StartsWith("Assets/", StringComparison.Ordinal))
                throw new InvalidOperationException($"Assign a project asset to {label}.");
        }

        // Each layer has its own depth buffer and optical centre. This lets a poster layout
        // move a character without changing its perspective or intersecting another layer.
        static Matrix4x4 Project(Bounds bounds, Vector2 center, float size, float tilt,
            int width, int height, Quaternion rotation, float fov, float stretch = 1)
        {
            float h = Mathf.Max(.00001f, bounds.size.y);
            float distance = fov > 0 ? .5f / Mathf.Tan(fov * Mathf.Deg2Rad * .5f) : 100;
            var projection = fov > 0 ? Matrix4x4.Perspective(fov, 1, .01f, 1000)
                : Matrix4x4.Ortho(-.5f, .5f, -.5f, .5f, .01f, 1000);
            var view = Matrix4x4.TRS(Vector3.back * distance, Quaternion.identity, new Vector3(1, 1, -1) / h);
            var pose = Matrix4x4.Rotate(Quaternion.Euler(0, 0, tilt) * rotation)
                       * Matrix4x4.Scale(new Vector3(stretch, 1, 1)) * Matrix4x4.Translate(-bounds.center);
            var layout = Matrix4x4.TRS(new Vector3(2 * center.x - 1, 1 - 2 * center.y, 0),
                Quaternion.identity, new Vector3(size / width, size / height, 1));
            return GL.GetGPUProjectionMatrix(layout * projection, true) * view * pose;
        }

        static void DrawPart(Material material, StudioGeometry.Part part, Matrix4x4 projection, Quaternion rotation,
            bool cast = false, bool useSourceAtlas = false)
        {
            material.SetMatrix("_Model", part.matrix);
            material.SetMatrix("_Clip", projection * part.matrix);
            material.SetMatrix("_Normal", Matrix4x4.Rotate(rotation) * part.matrix.inverse.transpose);
            for (int i = 0; i < part.mesh.subMeshCount; i++)
            {
                var source = i < part.materials.Length ? part.materials[i] : null;
                string tex = source && source.HasProperty("_ColorMap") && source.GetTexture("_ColorMap")
                    ? "_ColorMap" : source && source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                var map = source && source.HasProperty(tex) ? source.GetTexture(tex) : null;
                if (useSourceAtlas) map = StudioFighterAtlas.Resolve(map);
                var scale = map ? source.GetTextureScale(tex) : Vector2.one;
                var offset = map ? source.GetTextureOffset(tex) : Vector2.zero;
                material.SetVector("_TexTransform", new Vector4(scale.x, scale.y, offset.x, offset.y));
                material.SetTexture("_MainTex", map ? map : Texture2D.whiteTexture);
                if (cast)
                {
                    material.SetPass(5);
                    Graphics.DrawMeshNow(part.mesh, Matrix4x4.identity, i);
                    continue;
                }
                var normal = source && source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
                material.SetTexture("_BumpMap", normal ? normal : Texture2D.normalTexture);
                var tint = material.GetVector("_Top");
                string color = source && source.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                if (source && source.HasProperty(color)) material.SetVector("_Top", (Color)tint * source.GetColor(color));
                material.SetPass(1);
                Graphics.DrawMeshNow(part.mesh, Matrix4x4.identity, i);
                material.SetVector("_Top", tint);
            }
        }
    }
}
