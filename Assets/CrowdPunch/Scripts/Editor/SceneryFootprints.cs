using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace CrowdPunch.Editor
{
    // VISION-005/006: reserve whole assemblies, including overhangs, on the XZ plane.
    internal sealed class SceneryFootprints
    {
        private readonly List<Rect> occupied = new();

        internal void Reserve(Bounds bounds)
        {
            occupied.Add(new Rect(bounds.min.x, bounds.min.z, bounds.size.x, bounds.size.z));
        }

        internal bool Overlaps(Bounds bounds)
        {
            var area = new Rect(bounds.min.x, bounds.min.z, bounds.size.x, bounds.size.z);
            return occupied.Any(r => r.Overlaps(area));
        }

        internal static Bounds BoundsOf(Transform item)
        {
            var renderers = item.GetComponentsInChildren<MeshRenderer>();
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        // Try the authored position first. A group moves rigidly so its supports travel with it.
        internal Vector3 Place(Transform[] group, float gap, float limit, Vector3 outward = default, bool reserve = true)
        {
            var bounds = BoundsOf(group[0]);
            for (int i = 1; i < group.Length; i++) bounds.Encapsulate(BoundsOf(group[i]));
            var size = new Vector2(bounds.size.x, bounds.size.z) + 2 * gap * Vector2.one;
            for (float distance = 0; distance <= limit; distance += .25f)
            for (int i = 0; i < (distance == 0 ? 1 : 48); i++)
            {
                float angle = i * Mathf.PI / 24;
                var delta = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                if (Vector3.Dot(delta, outward) < -.001f) continue;
                var center = bounds.center + delta;
                var candidate = new Rect(new Vector2(center.x, center.z) - size * .5f, size);
                if (occupied.Any(r => r.Overlaps(candidate))) continue;
                if (distance > 0)
                    foreach (var t in group) t.position += delta;
                bounds.center = center;
                if (reserve) Reserve(bounds);
                return delta;
            }
            throw new InvalidOperationException("No clear scenery position for " + group[0].name);
        }
    }
}
