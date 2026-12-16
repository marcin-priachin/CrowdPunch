using CrowdPunch.Configuration;
using CrowdPunch.Systems.Combat;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Systems.Presentation
{
    // DRAGON-002: a mouth-attached volume, rebuilt from solid-cover reaches rather than free particles.
    internal sealed class DragonFlameStreamMesh
    {
        internal const int AngularSteps = 80;
        private const int LengthSteps = 24;
        private const int ColumnSize = LengthSteps + 1;
        private const int ShellSize = (AngularSteps + 1) * ColumnSize;
        private const int ConeSize = ShellSize * 2;
        private const int ConeIndexCount = AngularSteps * (LengthSteps * 2 + 1) * 6;
        private readonly Mesh mesh = new Mesh { name = "Connected cover-clipped dragon fire", indexFormat = IndexFormat.UInt32 };
        private NativeList<float3> vertices = new NativeList<float3>(8192, Allocator.Persistent);
        private NativeList<float4> uv = new NativeList<float4>(8192, Allocator.Persistent);
        private readonly MaterialPropertyBlock colors = new();
        private NativeList<int> triangles = new NativeList<int>(32768, Allocator.Persistent);

        internal DragonFlameStreamMesh() => mesh.MarkDynamic();

        internal void Clear()
        {
            vertices.Clear(); uv.Clear();
            mesh.Clear();
        }

        internal void Append(in DragonCone cone, NativeArray<float> reaches, NativeArray<float2> directions, float time, float outletLift)
        {
            if (cone.Profile.Length <= .001f) return;
            int first = vertices.Length;
            vertices.ResizeUninitialized(first + ConeSize); uv.ResizeUninitialized(first + ConeSize);
            // Pack the tint weight per source into the existing UV stream to batch all sources.
            new BuildStreamJob {
                Cone = cone, Reaches = reaches, Directions = directions, Time = time, First = first, OutletLift = outletLift,
                Accent = CombatOwnershipTint.PlayerTintWeight(cone.Launch.Owner),
                Vertices = vertices.AsArray(), Uv = uv.AsArray()
            }.Run();
        }

        [BurstCompile]
        private struct BuildStreamJob : IJob
        {
            public DragonCone Cone;
            [ReadOnly] public NativeArray<float> Reaches;
            [ReadOnly] public NativeArray<float2> Directions;
            public float Time, Accent, OutletLift;
            public int First;
            public NativeArray<float3> Vertices;
            public NativeArray<float4> Uv;

            public void Execute()
            {
                float length = Cone.Profile.Length;
                float clearance = math.max(0f, Cone.Mouth.y - (Cone.Tuning.GroundY + .06f));
                for (int column = 0; column <= AngularSteps; column++)
                {
                    // This edge belongs to both neighboring cells. Close the skin with one
                    // shared edge while respecting the shortest sweep in either cell.
                    int ray = column * 2;
                    float reach = Reaches[ray];
                    for (int sample = math.max(0, ray - 2); sample <= math.min(AngularSteps * 2, ray + 2); sample++)
                        reach = math.min(reach, Reaches[sample]);

                    float across = column / (float)AngularSteps;
                    float lateral = across * 2f - 1f;
                    float arch = math.sqrt(math.max(0f, 1f - lateral * lateral));
                    for (int step = 0; step <= LengthSteps; step++)
                    {
                        // Keep the distance stations and flow UVs in full-cone metres. Cover
                        // collapses distant rows without rescaling the moving fire texture.
                        float distance = math.min(length * step / LengthSteps, reach);
                        float along = distance / length;
                        float opening = math.smoothstep(0f, .20f, along);
                        float roll = .5f + .5f * math.sin(along * 24f - Time * 12f + lateral * lateral * 3.8f);
                        float curl = .5f + .5f * math.sin(lateral * 10f + along * 7f + Time * 4f);
                        float crest = roll * math.lerp(.55f, 1f, curl);
                        float tip = math.lerp(1f, .08f, math.smoothstep(.72f, 1f, along));
                        // Roll inside the mouth-to-floor space so the crests stay clear of the face.
                        float roof = Cone.Mouth.y - clearance * opening * (math.lerp(.44f, .16f, crest) + .08f * along);
                        roof += OutletLift * (1f - math.smoothstep(0f, .9f, distance));
                        float depth = clearance * opening * arch * tip * math.lerp(.32f, .68f, crest);
                        float2 point = Cone.Mouth.xz + Directions[ray] * distance;
                        int top = First + column * ColumnSize + step;
                        int bottom = top + ShellSize;
                        Vertices[top] = new float3(point.x, roof, point.y);
                        Vertices[bottom] = new float3(point.x, roof - depth, point.y);
                        Uv[top] = Uv[bottom] = new float4(step == 0 ? .5f : across, along, Accent, crest);
                    }
                }
            }
        }

        internal void Draw(Material material, Material silhouette, CombatVfxLibrary library)
        {
            if (vertices.Length == 0 || material == null) return;
            int indexCount = vertices.Length / ConeSize * ConeIndexCount;
            // Topology is identical for every source, even when cover collapses distant rows.
            // Grow once and reuse the index prefix as the number of emitting Dragons changes.
            for (int first = triangles.Length / ConeIndexCount * ConeSize; first < vertices.Length; first += ConeSize)
            {
                for (int column = 0; column < AngularSteps; column++)
                {
                    int left = first + column * ColumnSize;
                    int right = left + ColumnSize;
                    int lowerLeft = column == 0 ? left : left + ShellSize;
                    int lowerRight = column + 1 == AngularSteps ? right : right + ShellSize;
                    for (int step = 0; step < LengthSteps; step++)
                    {
                        // Roof and underside share the mouth and the two outside edges.
                        int backLeft = step == 0 ? first : left + step;
                        int backRight = step == 0 ? first : right + step;
                        AddQuad(backLeft, left + step + 1, right + step + 1, backRight);
                        AddQuad(step == 0 ? first : lowerLeft + step, step == 0 ? first : lowerRight + step,
                            lowerRight + step + 1, lowerLeft + step + 1);
                    }
                    AddQuad(left + LengthSteps, lowerLeft + LengthSteps, lowerRight + LengthSteps, right + LengthSteps);
                }
            }
            mesh.SetVertices(vertices.AsArray()); mesh.SetUVs(0, uv.AsArray());
            mesh.SetIndices(triangles.AsArray().GetSubArray(0, indexCount), MeshTopology.Triangles, 0, false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            CombatOwnershipTint.SetShaderTint(colors, library);
            Graphics.DrawMesh(mesh, Matrix4x4.identity, material, 0, null, 0, colors, ShadowCastingMode.Off, false);
            // Reuse the clipped cone for every character, including deformed ECS skins.
            Graphics.DrawMesh(mesh, Matrix4x4.identity, silhouette, 0, null, 0, null, ShadowCastingMode.Off, false);
        }

        private void AddQuad(int a, int b, int c, int d)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(a); triangles.Add(c); triangles.Add(d);
        }

        internal void Dispose()
        {
            vertices.Dispose(); uv.Dispose(); triangles.Dispose();
            if (Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
    }
}
