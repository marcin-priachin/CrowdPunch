using CrowdPunch.Components;
using CrowdPunch.Utilities;
using Unity.Mathematics;

namespace CrowdPunch.Systems.Movement
{
    internal static class LoveHeartFlight
    {
        // Include the extended wings, independently of the smaller gameplay hit radius.
        internal const float WingClearance = 2.4f;

        internal static bool Clear(NavigationGrid grid, float2 start, float2 end, float radius) =>
            !grid.Data.IsCreated || NavigationGeometry.ObstacleFreeSegment(ref grid.Data.Value, start, end, radius);

        public static void Move(ref LoveHeart heart, in ArenaBounds arena, float2 player, float reach, float dt,
            NavigationGrid grid = default)
        {
            heart.Age += dt;
            float radius = math.max(WingClearance, heart.Radius);
            float2 halfSize = math.max(0, arena.Extents.xz - radius);
            float2 min = arena.Center.xz - halfSize;
            float2 max = arena.Center.xz + halfSize;
            float2 position = heart.Position.xz;
            float2 offset = position - player;
            float distance = math.length(offset);
            float2 away = math.normalizesafe(offset, heart.Heading);
            float clearance = reach + heart.Radius + 1.5f;
            heart.Urgency = 1f - math.smoothstep(clearance, clearance + 9f, distance);
            float speed = math.lerp(heart.CruiseSpeed, heart.EscapeSpeed, heart.Urgency);

            // Circle at throwing distance, varying the radius so the flight crosses lanes.
            float orbit = clearance + 11f + 4f * math.sin(heart.Age * .65f);
            float2 tangent = new float2(away.y, -away.x);
            float2 desired = tangent + away * ((orbit - distance) * .14f + heart.Urgency);
            // Keep steering inward even while travelling parallel to a wall.
            // A heading-only probe can lose both wall normals at a corner.
            float2 inset = math.min(halfSize, 6f + .3f * speed);
            float2 inward = math.clamp(position, min + inset, max - inset) - position;
            desired += inward * .65f;
            if (math.lengthsq(desired) < .25f && math.lengthsq(inward) > .01f)
                desired = new float2(-inward.y, inward.x);
            float2 heading = math.normalizesafe(math.lerp(heart.Heading, math.normalizesafe(desired, tangent),
                math.saturate(dt * (4f + 12f * heart.Urgency))), tangent);
            float step = speed * dt;
            float2 proposed = position + heading * step;
            float2 next = math.clamp(proposed, min, max);
            if (grid.Data.IsCreated)
            {
                // Look ahead enough to turn along a rock before reaching its edge.
                float probe = math.max(step, speed * .22f);
                if (!Clear(grid, position, position + heading * probe, radius) ||
                    math.any(next != proposed) && !Clear(grid, position, next, radius))
                    next = SteerAround(grid, position, heading, away, heart.Urgency, step, probe, radius, min, max);
            }

            // A dash can close the gap in one player update. Slide around the
            // exclusion circle toward open space, even with two adjacent walls.
            if (math.distancesq(next, player) < clearance * clearance)
            {
                float2 radial = math.normalizesafe(next - player, away);
                float2 escape = player + radial * clearance;
                if (math.all(escape >= min & escape <= max) && Clear(grid, position, escape, radius))
                    next = escape;
                else
                {
                    // A dash can require a much longer correction than an ordinary
                    // flight step. Never snap through a rock to reach the far side.
                    float best = float.MaxValue;
                    for (int i = 0; i < 32; i++)
                    {
                        math.sincos(i * (math.PI / 16f), out float s, out float c);
                        float2 candidate = player + new float2(c, s) * clearance;
                        if (math.any(candidate < min | candidate > max)) continue;
                        float cost = math.distancesq(candidate, position + heading * speed * dt);
                        if (cost >= best || !Clear(grid, position, candidate, radius)) continue;
                        best = cost;
                        next = candidate;
                    }
                }
            }
            heart.Heading = math.normalizesafe(next - position, heading);
            heart.Position.xz = next;
        }

        private static float2 SteerAround(NavigationGrid grid, float2 position, float2 heading, float2 away,
            float urgency, float step, float probe, float radius, float2 min, float2 max)
        {
            float2 next = position;
            float best = float.NegativeInfinity;
            float2 side = new(heading.y, -heading.x);
            for (int i = 1; i < 16; i++)
            {
                math.sincos(i * (math.PI / 8f), out float s, out float c);
                float2 direction = c * heading + s * side;
                float score = c + urgency * math.dot(direction, away);
                if (score <= best) continue;
                float2 end = position + direction * step;
                if (math.any(end < min | end > max) || !Clear(grid, position, end, radius)) continue;
                if (probe > step && !Clear(grid, position, position + direction * probe, radius)) score -= 2f;
                if (score <= best) continue;
                best = score;
                next = end;
            }
            return next;
        }
    }
}
