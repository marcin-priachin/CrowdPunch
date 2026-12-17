using System.Linq;
using UnityEngine;
using static CrowdPunch.Editor.SceneryFootprints;

namespace CrowdPunch.Editor
{
    // VISION-005/006: resolve the complete village after both landmark and household dressing.
    internal static class ChapterOneVillageClearance
    {
        internal static void Apply(Transform root, Bounds floor)
        {
            var layout = new SceneryFootprints();
            var terrain = new ChapterOneVillageGrounding(root);
            var scenery = root.Cast<Transform>().Where(t => t.gameObject.activeSelf && t.GetComponentInChildren<MeshRenderer>() != null).ToArray();
            var details = root.Find("Planted verges and village life").Cast<Transform>()
                .Where(t => t.gameObject.activeSelf && t.GetComponentInChildren<MeshRenderer>() != null).ToArray();
            var court = floor;
            court.Expand(new Vector3(3, 0, 3));
            layout.Reserve(court);
            foreach (var t in scenery)
            {
                if (t.name == "Terracotta village house") layout.Reserve(BoundsOf(t.Find("Stone footing")));
                if (t.name is "tower-square-base" or "gate" or "wall" or "Prop_WoodenFence_Single" or
                    "Waypost" or "Anvil_Log" or "Prop_Wagon" or "Mill annex passage")
                    layout.Reserve(BoundsOf(t));
            }
            foreach (var t in details)
                if (t.name is "Limestone doorstep" or "Stored oak beams" or "Prop_Vine2")
                    layout.Reserve(BoundsOf(t));

            void Place(params Transform[] group)
            {
                var offset = layout.Place(group, .14f, 16);
                if (offset == Vector3.zero) return;
                // The distant ring sits on slopes. Seat relocated bases on the rendered terrain.
                float dy = -terrain.Gap(group[0]) - .025f;
                foreach (var part in group) part.position += Vector3.up * dy;
            }

            var shrubs = scenery.Where(t => t.name == "Bush_Common").ToList();
            foreach (var bed in scenery.Where(t => t.name == "Raised garden stone bed"))
            {
                var shrub = shrubs.First(t => Vector3.Distance(BoundsOf(t).center, bed.position) < 1.5f);
                shrubs.Remove(shrub);
                Place(bed, shrub);
            }

            // The cart origin is the centre of its tray. Its handles extend past that centre.
            var crates = scenery.Where(t => t.name == "FarmCrate_Carrot").ToList();
            foreach (var cart in scenery.Where(t => t.name == "Stall_Cart_Empty"))
            {
                var center = BoundsOf(cart).center;
                var crate = crates.FirstOrDefault(t => Vector3.Distance(BoundsOf(t).center, center) < 1.25f);
                if (crate == null) { Place(cart); continue; }
                crates.Remove(crate);
                var tray = cart.position;
                tray.y = BoundsOf(cart).min.y + 1.09f;
                var box = BoundsOf(crate);
                crate.position += tray - new Vector3(box.center.x, box.min.y, box.center.z);
                Place(cart, crate);
            }
            foreach (var crate in crates)
            {
                crate.position -= Vector3.up * terrain.Gap(crate);
                Place(crate);
            }
            foreach (var t in details.Concat(scenery))
                if (t.name is "Barrel" or "Bench" or "FarmCrate_Apple" or "Prop_Crate" ||
                    (t.name == "FarmCrate_Carrot" && t.parent != root)) Place(t);

            foreach (var rock in scenery.Where(t => t.name.StartsWith("Rock_"))) Place(rock);
            foreach (var path in ChapterOneVillagePlanting.ProtectedGround(floor))
                layout.Reserve(new Bounds(new Vector3(path.center.x, 0, path.center.y), new Vector3(path.width, 0, path.height)));
            foreach (var shrub in shrubs.Concat(details.Where(t => t.name == "Bush_Common_Flowers")))
            {
                var bounds = BoundsOf(shrub);
                // Only move the dense centre. Leaves can brush a wall, but not grow through props.
                bounds.size *= .55f;
                if (!layout.Overlaps(bounds)) continue;
                Place(shrub);
            }
        }
    }
}
