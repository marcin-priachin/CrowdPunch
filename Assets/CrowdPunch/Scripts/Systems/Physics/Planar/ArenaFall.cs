using Unity.Collections;
using Unity.Mathematics;
using Unity.Physics;

namespace CrowdPunch.Systems.Physics.Planar
{
    // COMBAT-018. Only allocate height data on steps with a falling spawn.
    // The slot stays stable across geometric sorting and all CCD substeps.
    public partial struct ArenaSolver
    {
        internal struct Fall
        {
            public bool Active;
            public float Speed;
            public float2 Axis;
            public float Drop;
        }

        internal NativeArray<Fall> Falls;
        internal bool RequiresVerticalSolve;

        internal void SetFall(int slot, float speed)
        {
            if (!Falls.IsCreated) Falls = new NativeArray<Fall>(D.Length, Allocator.Temp);
            Falls[slot] = new Fall { Active = true, Speed = speed };
        }

        bool IsFalling(int slot) => Falls.IsCreated && Falls[slot].Active;

        void PrepareHeights()
        {
            foreach (var disc in D)
            {
                var body = Shapes[disc.Slot];
                var bounds = body.CalculateAabb();
                var fall = Falls[disc.Slot];
                // The center segment of an upright capsule (one point for a sphere).
                fall.Axis = new float2(bounds.Min.y + disc.Radius, bounds.Max.y - disc.Radius);
                fall.Drop = -fall.Speed * Dt;
                Falls[disc.Slot] = fall;
            }
        }

        bool LateralPair(in Disc a, in Disc b)
        {
            var x = Falls[a.Slot];
            var y = Falls[b.Slot];
            if (!x.Active && !y.Active) return true;

            // Both axes translate linearly. Overlap at both ends proves the
            // closest normal stays horizontal throughout the whole step.
            float2 gaps = new float2(x.Axis.x - y.Axis.y, y.Axis.x - x.Axis.y);
            float2 end = gaps + new float2(y.Drop - x.Drop, x.Drop - y.Drop);
            if (math.all(math.max(gaps, end) <= Skin)) return true;
            float reach = a.Radius + b.Radius + CastSkin;
            if (math.any(math.min(gaps, end) > reach)) return false;

            // A rounded end may catch another body. Never approximate a
            // vertical impulse by projecting it onto the horizontal plane.
            float2 delta = b.P - a.P;
            float2 v = b.Travel - a.Travel;
            float at = math.clamp(-math.dot(delta, v) / math.max(math.lengthsq(v), 1e-10f), 0, timeLeft);
            if (math.lengthsq(delta + at * v) <= reach * reach) RequiresVerticalSolve = true;
            return false;
        }

        // Check each actual horizontal leg, including a new heading after an
        // airborne crowd hit. A distance query from the original elevation
        // bounds the full vertical interval. Even the actual floor can return
        // a speculative bounce before the landing lock, so keep solid contacts
        // on the native path. A cached ground plane alone is not a collider.
        void CheckAirspace(in Disc a, float duration)
        {
            var body = Shapes[a.Slot];
            var fall = Falls[a.Slot];
            var pose = body.WorldFromBody;
            pose.pos.xz = a.P;
            float2 travel = a.Travel * duration;
            float range = math.sqrt(math.lengthsq(travel) + fall.Drop * fall.Drop) + CastSkin;
            float2 lo = math.min(a.P, a.P + travel) - a.Radius - CastSkin;
            float2 hi = math.max(a.P, a.P + travel) + a.Radius + CastSkin;
            for (int i = 0; i < SurfaceCount; ++i)
            {
                var surface = Surfaces[i];
                if (surface.Enclosure && Rules[a.Slot].Launched) continue;
                if (math.any(surface.Bounds.Max.xz < lo) || math.any(surface.Bounds.Min.xz > hi)
                    || surface.Bounds.Max.y < fall.Axis.x - a.Radius - math.max(0, fall.Drop) - CastSkin
                    || surface.Bounds.Min.y > fall.Axis.y + a.Radius - math.min(0, fall.Drop) + CastSkin) continue;

                var target = surface.Body;
                var local = math.mul(math.inverse(target.WorldFromBody), pose);
                local.pos /= target.Scale;
                Nearby.Clear();
                target.Collider.Value.CalculateDistance(new ColliderDistanceInput(
                    body.Collider, range / target.Scale, local, body.Scale / target.Scale), ref Nearby);
                foreach (var hit in Nearby)
                {
                    if (!Solid(hit.Material)) continue;
                    RequiresVerticalSolve = true;
                    return;
                }
            }
        }
    }
}
