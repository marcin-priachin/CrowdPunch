using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace CrowdPunch.Editor.Marketing
{
    internal sealed class StudioGeometry : IDisposable
    {
        internal readonly struct Part
        {
            public readonly Mesh mesh;
            public readonly Matrix4x4 matrix;
            public readonly Material[] materials;

            public Part(Mesh mesh, Matrix4x4 matrix, Material[] materials)
            {
                this.mesh = mesh;
                this.matrix = matrix;
                this.materials = materials;
            }
        }

        readonly List<Mesh> temporary = new();
        readonly Scene scene;
        readonly GameObject stage;
        public readonly List<Part> parts = new();
        public Bounds bounds;

        public StudioGeometry(bool createStage = true)
        {
            if (!createStage) return;
            scene = EditorSceneManager.NewPreviewScene();
            stage = EditorUtility.CreateGameObjectWithHideFlags("Marketing stage", HideFlags.HideAndDontSave);
            stage.SetActive(false);
            SceneManager.MoveGameObjectToScene(stage, scene);
        }

        public void Dispose()
        {
            Clear();
            if (scene.IsValid()) EditorSceneManager.ClosePreviewScene(scene);
        }

        void Clear()
        {
            foreach (var mesh in temporary) Object.DestroyImmediate(mesh);
            temporary.Clear();
            parts.Clear();
        }

        Mesh NewMesh()
        {
            var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
            temporary.Add(mesh);
            return mesh;
        }

        public void Pose(ArtLayer layer)
        {
            // The inactive parent prevents prefab scripts, cameras and physics from starting.
            var copy = Object.Instantiate(layer.model, stage.transform, false);
            var root = copy.transform;
            root.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (layer.clip)
            {
                var animator = copy.GetComponentInChildren<Animator>(true);
                layer.clip.SampleAnimation(animator ? animator.gameObject : copy, layer.time * layer.clip.length);
            }
            foreach (var edit in layer.bones)
            {
                var joint = root.Find(edit.path);
                if (joint) joint.localRotation *= Quaternion.Euler(edit.offset);
            }

            Capture(layer, root);
        }

        // Snapshot an already posed hierarchy without sampling a clip over the current pose.
        internal void Capture(ArtLayer layer, Transform root)
        {
            Clear();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!renderer.enabled || !Visible(renderer.transform, root)) continue;
                Mesh mesh;
                if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh)
                {
                    mesh = NewMesh();
                    skin.BakeMesh(mesh);
                    if (layer.correctPose) StudioPortrait.Refine(skin, mesh, layer);
                    else if (layer.smoothNormals > 0) SmoothNormals(mesh, layer.smoothNormals);
                    mesh.RecalculateBounds();
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent(out MeshFilter filter))
                    mesh = filter.sharedMesh;
                else continue;
                if (!mesh || mesh.vertexCount == 0) continue;
                // BakeMesh already includes the scene hierarchy scale. Poster models use
                // their existing stage transform and layout-based framing.
                var matrix = !stage && renderer is SkinnedMeshRenderer
                    ? Matrix4x4.TRS(renderer.transform.position, renderer.transform.rotation, Vector3.one)
                    : renderer.localToWorldMatrix;
                var b = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var p = matrix.MultiplyPoint3x4(new Vector3(
                        (i & 1) == 0 ? b.min.x : b.max.x,
                        (i & 2) == 0 ? b.min.y : b.max.y,
                        (i & 4) == 0 ? b.min.z : b.max.z));
                    if (parts.Count == 0 && i == 0) bounds = new Bounds(p, Vector3.zero);
                    else bounds.Encapsulate(p);
                }
                parts.Add(new Part(mesh, matrix, renderer.sharedMaterials));
            }
            if (parts.Count == 0)
                throw new InvalidOperationException(layer.label + " has no visible mesh renderers.");
        }

        // Blend lighting across narrow triangles on the posed copy. Coincident
        // vertices along UV seams share neighbours but retain their own UVs.
        static void SmoothNormals(Mesh mesh, float amount)
        {
            var normals = mesh.normals;
            if (normals.Length == 0) return;
            var points = mesh.vertices;
            var triangles = mesh.triangles;
            var first = new Dictionary<Vector3, int>(points.Length);
            var indices = new int[points.Length];
            var sums = new Vector3[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                if (!first.TryGetValue(points[i], out var index))
                    first.Add(points[i], index = i);
                indices[i] = index;
            }
            for (int pass = 0; pass < 3; pass++)
            {
                Array.Clear(sums, 0, sums.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    var sum = normals[a] + normals[b] + normals[c];
                    sums[indices[a]] += sum;
                    sums[indices[b]] += sum;
                    sums[indices[c]] += sum;
                }
                for (int i = 0; i < normals.Length; i++)
                {
                    var target = sums[indices[i]].normalized;
                    if (Vector3.Dot(target, normals[i]) > .4f)
                        normals[i] = Vector3.Lerp(normals[i], target, amount).normalized;
                }
            }
            mesh.normals = normals;
        }

        static bool Visible(Transform t, Transform root)
        {
            while (t != root)
            {
                if (!t.gameObject.activeSelf) return false;
                t = t.parent;
            }
            return true;
        }

        public Mesh Graphic(ArtLayer layer, int pixels, out Texture texture)
        {
            var mesh = NewMesh();
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var indices = new List<int>();
            void Quad(float x0, float x1, float y0, float y1, Vector2 bl, Vector2 br, Vector2 tl, Vector2 tr)
            {
                int n = vertices.Count;
                vertices.Add(new(x0, y0));
                vertices.Add(new(x1, y0));
                vertices.Add(new(x0, y1));
                vertices.Add(new(x1, y1));
                uv.Add(bl);
                uv.Add(br);
                uv.Add(tl);
                uv.Add(tr);
                indices.AddRange(new[] { n, n+2, n+1, n+1, n+2, n+3 });
            }

            if (layer.kind == LayerKind.Image)
            {
                texture = layer.image;
                Quad(0, texture.width, 0, texture.height, Vector2.zero, Vector2.right, Vector2.up, Vector2.one);
            }
            else
            {
                var font = layer.font;
                if (!font.dynamic) throw new InvalidOperationException("Choose a dynamic project font.");
                int size = Mathf.Clamp(pixels * 2, 96, 512);
                font.RequestCharactersInTexture(layer.text, size);
                texture = font.material.mainTexture;
                float x = 0, y = 0;
                foreach (char c in layer.text)
                {
                    if (c == '\n') { y -= size; x = 0; continue; }
                    if (!font.GetCharacterInfo(c, out var glyph, size))
                        throw new InvalidOperationException($"Missing glyph '{c}' in {font.name}.");
                    if (!char.IsWhiteSpace(c))
                        Quad(x + glyph.minX, x + glyph.maxX, y + glyph.minY, y + glyph.maxY,
                            glyph.uvBottomLeft, glyph.uvBottomRight, glyph.uvTopLeft, glyph.uvTopRight);
                    x += glyph.advance + layer.spacing * size;
                }
            }

            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            bounds = mesh.bounds;
            var ramp = new List<Vector2>();
            foreach (var v in vertices)
                ramp.Add(new Vector2(Mathf.InverseLerp(bounds.min.y, bounds.max.y, v.y), 0));
            mesh.SetUVs(1, ramp);
            return mesh;
        }
    }
}
