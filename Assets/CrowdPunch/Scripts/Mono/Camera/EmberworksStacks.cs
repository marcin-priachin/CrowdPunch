using UnityEngine;

namespace CrowdPunch.Mono.Camera
{
    internal static class EmberworksStacks
    {
        private static readonly Color Copper = new(.83f, .29f, .087f);
        private static readonly Color Iron = new(.075f, .13f, .18f);
        private static readonly Color Lip = new(1.11f, .53f, .17f);
        private static readonly Color Soot = new(.058f, .038f, .046f);

        internal static Mesh Build(Vector2 extents)
        {
            var yard = new PerimeterMesh();
            for (int side = 0; side < 4; side++)
            {
                float span = (side % 2 == 0 ? extents.x : extents.y) + 3;
                int count = Mathf.Clamp(Mathf.RoundToInt(span / 12.5f), 2, 4);
                for (int i = 0; i < count; i++)
                {
                    float seed = Mathf.Repeat((side * 4 + i + 1) * .618034f, 1);
                    float offset = span * ((2 * i + 1 + (seed - .5f) * .4f) / count - 1);
                    // Keep the south ends of the service lanes open for loading bays and fuel.
                    if (side % 2 == 1 && i == 0)
                    {
                        // On short lanes the tank apron begins just south of the midpoint.
                        float clearance = count == 4 ? 13 : 11;
                        offset = Mathf.Max(offset, Mathf.Min(-7, clearance - extents.y));
                    }
                    // The large yard has a second boiler on the east lane.
                    if (side == 1 && count == 4 && i == 2) offset = 18;
                    Vector3 origin = side switch
                    {
                        0 => new Vector3(offset, 0, extents.y + 3),
                        1 => new Vector3(extents.x + 3, 0, offset),
                        2 => new Vector3(offset, 0, -extents.y - 3),
                        _ => new Vector3(-extents.x - 3, 0, offset)
                    };
                    Stack(yard, origin, 1.74f + seed * 1.03f, seed);
                }
            }
            return yard.Finish("Emberworks vent pipes", new Vector3(6, 8, 3));
        }

        private static void Stack(PerimeterMesh yard, Vector3 origin, float top, float seed)
        {
            const int sides = 16;
            yard.Lathe(origin, Copper, sides, new(.48f, -1.25f), new(.48f, -.72f),
                new(.41f, -.61f), new(.41f, top));
            yard.Lathe(origin, Iron, sides, new(.40f, top - 1.52f), new(.54f, top - 1.48f),
                new(.54f, top - 1.32f), new(.40f, top - 1.28f));
            yard.Lathe(origin, Iron, sides, new(.40f, top - .44f), new(.59f, top - .39f),
                new(.59f, top - .15f), new(.40f, top - .11f));
            yard.Lathe(origin, Lip, sides, new(.41f, top), new(.37f, top + .04f), new(.29f, top));
            yard.Lathe(origin, Soot, sides, new(.29f, top), new(.29f, top - .72f), new(0, top - .72f));

            for (int puff = 0; puff < 4; puff++)
                Steam(yard, origin + Vector3.up * top, 1 + seed + puff * .25f);
        }

        private static void Steam(PerimeterMesh yard, Vector3 center, float phase)
        {
            // Store each rolling cloud as a closed, lobed volume relative to the vent mouth.
            const int sides = 14, rows = 9;
            for (int row = 0; row <= rows; row++)
            {
                float latitude = Mathf.PI * (row / (float)rows - .5f);
                float r = Mathf.Cos(latitude);
                for (int i = 0; i < sides; i++)
                {
                    float angle = 2 * Mathf.PI * i / sides;
                    float radius = r * (1 + r * .19f * Mathf.Cos(3 * angle + phase + latitude * 2));
                    var delta = new Vector3(radius * Mathf.Cos(angle), .81f * Mathf.Sin(latitude),
                        radius * Mathf.Sin(angle));
                    yard.Vertex(center + delta, Color.white, new Vector4(delta.x, delta.y, delta.z, phase));
                }
                if (row > 0) yard.JoinRings(sides);
            }
        }
    }
}
