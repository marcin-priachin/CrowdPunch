using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Editor.Marketing
{
    // All writes target the transient BakeMesh copy. The rig, weights and UVs are read-only.
    internal static class StudioPortrait
    {
        public static bool IsFighter(GameObject model) =>
            AssetDatabase.GetAssetPath(model) == "Assets/CrowdPunch/Prefabs/Models/PlayerModel.prefab";

        public static void Refine(SkinnedMeshRenderer skin, Mesh mesh, ArtLayer layer)
        {
            if (mesh.vertexCount == 0) return;
            for (int i = 0; i < mesh.subMeshCount; i++)
                if (mesh.GetTopology(i) != MeshTopology.Triangles) return;
            var p = mesh.vertices;
            var n = mesh.normals;
            if (n.Length == 0) { mesh.RecalculateNormals(); n = mesh.normals; }
            var triangles = mesh.triangles;
            var region = new float[p.Length];
            RestoreVolume(skin, p, region, layer.volume, IsFighter(layer.model));

            // Use one neighbourhood at UV splits so smoothing never opens a seam.
            var weld = new int[p.Length];
            var first = new Dictionary<Vector3, int>(p.Length);
            for (int i = 0; i < p.Length; i++)
            {
                if (!first.TryGetValue(p[i], out int index))
                {
                    index = i;
                    first.Add(p[i], i);
                }
                weld[i] = index;
            }
            var sum = new Vector3[p.Length];
            var count = new int[p.Length];
            foreach (int i in triangles) count[weld[i]] += 2;
            void Average(Vector3[] source)
            {
                Array.Clear(sum, 0, sum.Length);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                    sum[weld[a]] += source[b] + source[c];
                    sum[weld[b]] += source[c] + source[a];
                    sum[weld[c]] += source[a] + source[b];
                }
            }

            if (layer.foldRepair > 0 && IsFighter(layer.model) && Array.Exists(region, value => value > 0))
            {
                var target = RestOffsets(skin, weld, count, Average, sum);
                // Solve for a smooth deformation, retaining the local shape of the
                // unposed fighter. Keep the face, fingers and lower body anchored.
                for (int pass = 0; pass < 18; pass++)
                {
                    Average(p);
                    for (int i = 0; i < p.Length; i++)
                    {
                        int w = weld[i];
                        if (region[w] <= 0 || count[w] == 0) continue;
                        var relaxed = sum[w] / count[w] + target[w];
                        p[i] = Vector3.Lerp(p[i], relaxed, .78f * region[w] * layer.foldRepair);
                    }
                }
            }
            // Alternate relaxation and expansion to remove pinching without thinning the arms.
            if (layer.relax > 0)
                for (int pass = 0; pass < 8; pass++)
                {
                    Average(p);
                    float step = (pass % 2 == 0 ? .85f : -.44f) * layer.relax;
                    for (int i = 0; i < p.Length; i++)
                    {
                        int w = weld[i];
                        if (count[w] > 0) p[i] += step * region[w] * (sum[w] / count[w] - p[i]);
                    }
                }
            Array.Clear(sum, 0, sum.Length);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 ab = p[b] - p[a], ac = p[c] - p[a], bc = p[c] - p[b];
                var face = Vector3.Cross(ab, ac);
                float area = face.magnitude;
                if (area < 1e-10f) continue;
                face /= area;
                if (Vector3.Dot(face, n[a] + n[b] + n[c]) < 0) face = -face;
                sum[weld[a]] += face * Mathf.Atan2(area, Vector3.Dot(ab, ac));
                sum[weld[b]] += face * Mathf.Atan2(area, Vector3.Dot(-ab, bc));
                sum[weld[c]] += face * Mathf.Atan2(area, Vector3.Dot(ac, bc));
            }
            for (int i = 0; i < n.Length; i++)
            {
                var target = sum[weld[i]].normalized;
                if (Vector3.Dot(target, n[i]) > .3f)
                    n[i] = Vector3.Lerp(n[i], target, .25f + region[i] * .6f).normalized;
            }
            for (int pass = 0; pass < 7; pass++)
            {
                Average(n);
                for (int i = 0; i < n.Length; i++)
                {
                    var target = sum[weld[i]].normalized;
                    if (Vector3.Dot(target, n[i]) > .55f && (pass < 5 || region[i] > 0))
                        n[i] = Vector3.Lerp(n[i], target, layer.smoothNormals * .75f).normalized;
                }
            }
            mesh.vertices = p;
            mesh.normals = n;
            if (layer.subdivide) Subdivide(mesh, p, n, weld);
        }

        // Rotate the bind-pose displacement from each vertex's neighbours using
        // the original rig weights. Translations cancel for these local vectors.
        static Vector3[] RestOffsets(SkinnedMeshRenderer skin, int[] weld, int[] count,
            Action<Vector3[]> average, Vector3[] sum)
        {
            var source = skin.sharedMesh;
            var rest = source.vertices;
            var weights = source.boneWeights;
            var bones = skin.bones;
            var matrices = source.bindposes;
            var space = Matrix4x4.Scale(skin.transform.lossyScale) * skin.transform.worldToLocalMatrix;
            for (int i = 0; i < matrices.Length; i++)
                matrices[i] = space * bones[i].localToWorldMatrix * matrices[i];
            average(rest);
            for (int i = 0; i < rest.Length; i++)
            {
                if (weld[i] != i || count[i] == 0) continue;
                var w = weights[i];
                Vector3 d = rest[i] - sum[i] / count[i];
                rest[i] = matrices[w.boneIndex0].MultiplyVector(d) * w.weight0
                        + matrices[w.boneIndex1].MultiplyVector(d) * w.weight1
                        + matrices[w.boneIndex2].MultiplyVector(d) * w.weight2
                        + matrices[w.boneIndex3].MultiplyVector(d) * w.weight3;
            }
            return rest;
        }

        static void RestoreVolume(SkinnedMeshRenderer skin, Vector3[] posed, float[] region, float amount, bool fighter)
        {
            var bones = skin.bones;
            var source = skin.sharedMesh;
            var bind = source.bindposes;
            var weights = source.boneWeights;
            if (weights.Length != posed.Length || bones.Length != bind.Length || bind.Length == 0) return;
            var rest = source.vertices;
            var matrices = new Matrix4x4[bones.Length];
            var rotations = new Quaternion[bones.Length];
            var arms = new float[bones.Length];
            var torso = new float[bones.Length];
            var scale = skin.transform.lossyScale;
            for (int i = 0; i < bones.Length; i++)
            {
                if (!bones[i]) return;
                var m = skin.transform.worldToLocalMatrix * bones[i].localToWorldMatrix * bind[i];
                matrices[i] = m;
                rotations[i] = m.rotation;
                string name = bones[i].name;
                if (name.EndsWith("Arm") || name.EndsWith("Shoulder")) arms[i] = 1;
                else if (name.EndsWith("Hand")) arms[i] = .45f;
                else if (fighter && name.Contains(":Spine")) torso[i] = .75f;
            }
            for (int i = 0; i < posed.Length; i++)
            {
                var w = weights[i];
                float influence = arms[w.boneIndex0] * w.weight0 + arms[w.boneIndex1] * w.weight1
                    + arms[w.boneIndex2] * w.weight2 + arms[w.boneIndex3] * w.weight3;
                // Smooth the shirt folds without applying an arm correction to the torso.
                float fabric = torso[w.boneIndex0] * w.weight0 + torso[w.boneIndex1] * w.weight1
                    + torso[w.boneIndex2] * w.weight2 + torso[w.boneIndex3] * w.weight3;
                float arm = Mathf.SmoothStep(0, 1, influence * 1.65f);
                region[i] = Mathf.Clamp01(arm + fabric);
                if (influence <= 0 || w.weight1 == 0 || amount <= 0) continue;
                // Rotate around the more distal joint. Blend stretch separately so the
                // authored oversized fists survive a forearm twist.
                int joint = bones[w.boneIndex0].IsChildOf(bones[w.boneIndex1]) ? w.boneIndex0 : w.boneIndex1;
                Vector3 pivot = bind[joint].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 offset = rest[i] - pivot;
                Vector3 stretched = Vector3.zero, linear = Vector3.zero;
                Vector4 blend = Vector4.zero;
                void Accumulate(int index, float weight)
                {
                    if (weight <= 0) return;
                    var q = rotations[index];
                    var delta = matrices[index].MultiplyVector(offset);
                    linear += delta * weight;
                    stretched += Quaternion.Inverse(q) * delta * weight;
                    float sign = Quaternion.Dot(rotations[w.boneIndex0], q) < 0 ? -1 : 1;
                    blend += new Vector4(q.x, q.y, q.z, q.w) * (sign * weight);
                }
                Accumulate(w.boneIndex0, w.weight0);
                Accumulate(w.boneIndex1, w.weight1);
                Accumulate(w.boneIndex2, w.weight2);
                Accumulate(w.boneIndex3, w.weight3);
                var rotation = new Quaternion(blend.x, blend.y, blend.z, blend.w).normalized;
                var correction = Vector3.ClampMagnitude(rotation * stretched - linear, source.bounds.size.y * .022f);
                posed[i] += Vector3.Scale(scale, correction) * (amount * arm);
            }
        }

        // Curved edge midpoints share positions across UV splits. Hard creases stay linear.
        static void Subdivide(Mesh mesh, Vector3[] points, Vector3[] normals, int[] weld)
        {
            var uv = mesh.uv;
            if (uv.Length != points.Length) return;
            var p = new List<Vector3>(points);
            var n = new List<Vector3>(normals);
            var coords = new List<Vector2>(uv);
            var edges = new Dictionary<(int,int), int>();
            int Mid(int a, int b)
            {
                var edge = a < b ? (a,b) : (b,a);
                if (edges.TryGetValue(edge, out int index)) return index;
                index = p.Count;
                edges.Add(edge, index);
                Vector3 ab = points[b] - points[a];
                Vector3 na = normals[weld[a]], nb = normals[weld[b]];
                var mid = (points[a] + points[b]) * .5f;
                if (Vector3.Dot(na, nb) > .72f)
                    mid += .125f * (nb * Vector3.Dot(ab, nb) - na * Vector3.Dot(ab, na));
                p.Add(mid);
                n.Add((normals[a] + normals[b]).normalized);
                coords.Add((uv[a] + uv[b]) * .5f);
                return index;
            }
            var parts = new int[mesh.subMeshCount][];
            for (int s = 0; s < parts.Length; s++)
            {
                var old = mesh.GetTriangles(s);
                var next = parts[s] = new int[old.Length * 4];
                int k = 0;
                void Tri(int x, int y, int z) { next[k++] = x; next[k++] = y; next[k++] = z; }
                for (int i = 0; i < old.Length; i += 3)
                {
                    int a = old[i], b = old[i+1], c = old[i+2];
                    int x = Mid(a,b), y = Mid(b,c), z = Mid(c,a);
                    Tri(a,x,z); Tri(b,y,x); Tri(c,z,y); Tri(x,y,z);
                }
            }
            mesh.Clear(false);
            mesh.indexFormat = p.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(p);
            mesh.SetNormals(n);
            mesh.SetUVs(0, coords);
            mesh.subMeshCount = parts.Length;
            for (int s = 0; s < parts.Length; s++) mesh.SetTriangles(parts[s], s, false);
            mesh.RecalculateTangents();
        }
    }
}
