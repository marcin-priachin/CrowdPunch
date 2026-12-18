using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using UnityEngine;

namespace CrowdPunch.Editor.ArtLab
{
    // VISION-005/006. Reshape the existing impact triangles for this camera only.
    // The originals stay in the pool's CPU buffers, even when toggling on a paused frame.
    internal sealed class HarvestImpacts
    {
        private ComicImpactPool pool;
        private Vector3[] positions;
        private Color[] colors;
        private int changed;

        internal void Bind(ComicImpactPool current)
        {
            if (pool == current) return;
            Restore();
            if (pool != null) pool.PreviewRanges = null;
            pool = current;
            if (pool == null) return;
            pool.PreviewRanges = new(pool.Capacity * 12);
            positions = new Vector3[pool.PreviewPositions.Length];
            colors = new Color[pool.PreviewColors.Length];
        }

        internal void Apply(float weight, Camera camera = null, Vector3? posedFist = null,
            float? punchPadding = null, bool? playerCanObscure = null, float? punchSize = null)
        {
            bool placeFlash = camera != null
                && (posedFist.HasValue || punchPadding.HasValue || playerCanObscure.HasValue || punchSize.HasValue);
            if (pool != null && weight == pool.PreviewWeight && !placeFlash) return;
            if (pool == null || pool.PreviewMesh == null || pool.PreviewRanges.Count == 0) return;
            int count = pool.PreviewMesh.vertexCount;
            if (count == 0) return;
            System.Array.Copy(pool.PreviewPositions, positions, count);
            System.Array.Copy(pool.PreviewColors, colors, count);
            foreach (var range in pool.PreviewRanges)
            {
                bool punch = range.part == ComicImpactPool.Part.Flash && range.kind == CombatImpactKind.Punch;
                var (center, scale) = placeFlash && punch
                    ? pool.PreviewPunchFlash(camera, posedFist, punchPadding, playerCanObscure, punchSize)
                    : (range.center, 1f);
                // Adjust relative to the already styled runtime mesh, including on frozen frames.
                Vector3 target = ComicImpactPool.PartScale(range.kind, range.part, range.age, weight);
                float x = scale * target.x / range.scale.x;
                float y = scale * target.y / range.scale.y;
                float alpha = target.z / range.scale.z;
                for (int i = range.first; i < range.end; i++)
                {
                    Vector3 delta = positions[i] - range.center;
                    Vector3 along = range.axis * Vector3.Dot(delta, range.axis);
                    positions[i] = center + along * x + (delta - along) * y;
                    colors[i].a *= alpha;
                }
            }
            changed = count;
            pool.PreviewMesh.SetVertices(positions, 0, count);
            pool.PreviewMesh.SetColors(colors, 0, count);
        }

        internal void Restore()
        {
            if (changed > 0 && pool.PreviewMesh != null && pool.PreviewMesh.vertexCount == changed)
            {
                pool.PreviewMesh.SetVertices(pool.PreviewPositions, 0, changed);
                pool.PreviewMesh.SetColors(pool.PreviewColors, 0, changed);
            }
            changed = 0;
        }
    }
}
