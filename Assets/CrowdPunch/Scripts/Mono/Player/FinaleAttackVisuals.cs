using System.Collections.Generic;
using CrowdPunch.Components;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    // One dynamic mesh and a fixed dust pool for the finale. Snapshots contain no entity identities.
    internal sealed class FinaleAttackVisuals : System.IDisposable
    {
        private static readonly Color Ink = new Color(.12f, .045f, .19f, .94f);
        private static readonly Color Violet = new Color(.64f, .22f, 1, .2f);
        private static readonly Color Cream = new Color(1, .94f, .67f);
        private readonly Transform root;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Material material;
        private readonly Configuration.CombatFeedbackSettings feedback;
        private readonly List<Vector3> vertices = new List<Vector3>(16384);
        private readonly List<Color> colors = new List<Color>(16384);
        private readonly List<int> indices = new List<int>(16384);
        private readonly ParticleSystem[] dust = new ParticleSystem[12];
        private Vector3 center, direction, origin, hitCenter, hitDirection;
        private float length, width, progress, hitLength, hitWidth, hitTime = -10;
        private int attack, hitAttack;
        private const float Floor = -.845f, Duration = .70f;

        public FinaleAttackVisuals(Transform parent)
        {
            root = new GameObject("Finale cartoon attack effects").transform;
            root.SetParent(parent, false);
            mesh = new Mesh { name = "Finale warning and impact shapes" };
            mesh.MarkDynamic();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            feedback = Resources.Load<Configuration.CombatFeedbackSettings>("CombatFeedbackSettings");
            renderer = root.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            var prefab = Resources.Load<ParticleSystem>("GatekeeperImpact");
            if (prefab != null)
                for (int i = 0; i < dust.Length; i++)
                {
                    dust[i] = Object.Instantiate(prefab, root);
                    dust[i].name = "Finale cream impact puff " + i;
                    dust[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }
        }

        public void Present(int attack, Vector3 center, Vector3 direction, float length, float width, float progress, Vector3 origin)
        {
            this.attack = attack; this.center = center; this.center.y = Floor;
            direction.y = 0;
            this.direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector3.forward;
            this.length = length; this.width = width; this.progress = Mathf.Clamp01(progress); this.origin = origin;
        }

        public void Resolve(int resolvedAttack, Vector3 center, Vector3 direction, float length, float width)
        {
            // Impact placement comes from the resolved footprint, even if the warning has changed.
            center.y = Floor;
            hitAttack = resolvedAttack; hitCenter = center; hitDirection = direction;
            hitLength = length; hitWidth = width; hitTime = Time.time;
            bool lane = hitAttack == (int)FinaleAttack.Sweep;
            bool landing = hitAttack == (int)FinaleAttack.Landing;
            int count = lane || landing ? 12 : hitAttack == (int)FinaleAttack.Strike ? 7 : 10;
            Vector3 side = Vector3.Cross(Vector3.up, hitDirection);
            float scale = landing ? 2.45f : hitAttack == (int)FinaleAttack.Shockwave ? 1.8f : 1.55f;
            for (int i = 0; i < count; i++)
            {
                Vector3 position;
                if (lane)
                {
                    Vector3 start = hitCenter - hitDirection * hitLength * .5f;
                    position = start + hitDirection * (hitLength * (i + .5f) / count)
                        + side * (i % 2 == 0 ? -.33f : .33f) * hitWidth;
                }
                else
                {
                    float angle = i * Mathf.PI * 2 / count;
                    position = hitCenter + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * hitWidth * .72f;
                }
                Puff(position + Vector3.up * .12f, scale * (i % 3 == 0 ? 1.2f : .91f));
            }
        }

        public void Tick()
        {
            vertices.Clear(); colors.Clear(); indices.Clear();
            if (attack != 0) Warning();
            float age = Time.time - hitTime;
            if (age < Duration) Impact(age / Duration);
            renderer.enabled = vertices.Count > 0;
            if (!renderer.enabled) return;
            mesh.Clear(false); mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices, 0);
        }

        private void Warning()
        {
            float commit = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, .97f, progress));
            Color warm = Color.Lerp(new Color(1, .76f, .22f), new Color(1, .24f, .19f), commit);
            Color fill = Violet; fill.a = Mathf.Lerp(.17f, .34f, progress * progress);
            if (length > 0)
            {
                Vector3 side = Vector3.Cross(Vector3.up, direction);
                Vector3 start = center - (attack == 2 ? direction * length * .5f : Vector3.zero);
                Vector3 end = start + direction * length;
                float half = width * .5f;
                Quad(start - side * half, end - side * half, end + side * half, start + side * half, fill);
                // Borders lie inside the true damage rectangle, including both end caps.
                LaneBorder(start, end, side, half, .32f, Ink, .01f);
                LaneBorder(start + direction * .09f, end - direction * .09f, side, half - .09f, .14f, warm, .02f);
                int count = Mathf.Max(2, Mathf.FloorToInt(length / 3));
                for (int i = 0; i < count; i++)
                {
                    float p = (i + .5f) / count;
                    Color mark = Cream; mark.a = p <= progress ? .95f : .24f;
                    Chevron(start + direction * (p * length), direction, Mathf.Min(.8f, width * .18f), mark);
                }
            }
            else
            {
                Disc(center, width, fill);
                Ring(center, width - .18f, .36f, Ink, .01f);
                Ring(center, width - .17f, .15f, warm, .02f);
                // A segmented countdown sits just inside the constant danger boundary.
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI * 2 / 16;
                    Vector3 axis = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    Vector3 side = Vector3.Cross(Vector3.up, axis) * Mathf.Min(.13f, width * .025f);
                    Color tick = Cream; tick.a = (i + 1) / 16f <= progress ? 1 : .18f;
                    Vector3 p = center + axis * (width - .58f);
                    Quad(p - side, p + side, p + side - axis * .32f, p - side - axis * .32f, tick, .03f);
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 axis = Quaternion.Euler(0, i * 90, 0) * Vector3.forward;
                    Chevron(center + axis * width * .5f, attack == 4 || attack == 3 ? axis : -axis, Mathf.Min(.8f, width * .16f), Cream);
                }
                // A chunky four-point spell/impact mark, consistent with the comic contact bursts.
                Star(center, Mathf.Min(1.05f, width * .23f), Ink, .035f);
                Star(center, Mathf.Min(.77f, width * .17f), warm, .04f);
            }
            // Energy gathers at the body, visually connecting the authored attack pose to its destination.
            if (attack != (int)FinaleAttack.Landing)
            {
                bool wing = attack == (int)FinaleAttack.Sweep || attack == (int)FinaleAttack.Slam;
                // Match the gathered wing and spell poses, then snap the charge closed at release.
                float gather = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, wing ? .68f : .79f, progress));
                float size = Mathf.Lerp(.25f, wing ? 1.05f : 1.7f, gather)
                    * (1f - .32f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.88f, 1f, progress)));
                Vector3 charge = origin + direction * 2.35f;
                StarFacingCamera(charge, size, Ink);
                StarFacingCamera(charge, size * .77f, warm);
                var view = UnityEngine.Camera.main;
                if (view == null) return;
                for (int i = 0; i < 6; i++)
                {
                    float angle = i * Mathf.PI / 3 + progress * 1.9f;
                    Vector3 radial = view.transform.right * Mathf.Cos(angle) + view.transform.up * Mathf.Sin(angle);
                    Vector3 at = charge + radial * Mathf.Lerp(4.5f, size * 1.15f, progress * .45f + commit * .55f);
                    Vector3 side = Vector3.Cross(radial, view.transform.forward);
                    Triangle(at - side * .14f, at + side * .14f, at - radial * (.45f + size * .24f), warm);
                }
            }
        }

        private void Impact(float t)
        {
            float fade = 1 - Mathf.SmoothStep(0, 1, t);
            Color purple = new Color(.68f, .3f, 1, fade * .85f);
            Color cream = Cream; cream.a = fade;
            Color ink = Ink; ink.a *= fade;
            float pop = MMTween.Tween(t, 0, 1, 0, 1, MMTween.MMTweenCurve.EaseOutCubic);
            float flash = Mathf.Clamp01(1 - t / .23f);
            bool reduced = feedback != null && feedback.UseReducedFlashes;
            Color flashColor = reduced ? new Color(.25f, .48f, 1, flash * .06f)
                : new Color(.65f, .86f, 1, flash * .23f);
            if (hitAttack == 2)
            {
                Vector3 start = hitCenter - hitDirection * hitLength * .5f;
                Vector3 side = Vector3.Cross(Vector3.up, hitDirection);
                Quad(start - side * hitWidth * .5f, start + hitDirection * hitLength - side * hitWidth * .5f,
                    start + hitDirection * hitLength + side * hitWidth * .5f, start + side * hitWidth * .5f, flashColor, .035f);
                LaneSlash(start, side, pop, fade, ink, cream);
            }
            else
            {
                // The flash covers the exact committed circle; it is a single fading impact, not a strobe.
                Disc(hitCenter + Vector3.up * .035f, hitWidth, flashColor);
                // The outer ring confirms the entire instantaneous resolved footprint.
                Ring(hitCenter, hitWidth - .37f, .70f * fade, purple, .06f);
                float radius = Mathf.Lerp(hitWidth * .22f, hitWidth - .25f, pop);
                Ring(hitCenter, radius, Mathf.Lerp(.83f, .12f, t), ink, .07f);
                Ring(hitCenter, radius, Mathf.Lerp(.42f, .05f, t), cream, .08f);
                if (hitAttack == (int)FinaleAttack.Landing || hitAttack == (int)FinaleAttack.Shockwave)
                    PressureBurst(pop, fade, ink, cream, hitAttack == (int)FinaleAttack.Landing);
                if (hitAttack == (int)FinaleAttack.Slam) GroundWingSlash(t, reduced);
                if (hitAttack == 1 || hitAttack == 4)
                {
                    Lightning(t, reduced);
                }
                Star(hitCenter, hitWidth * .28f * (1 - t), ink, .1f);
                Star(hitCenter, hitWidth * .22f * (1 - t), reduced ? purple : cream, .11f);
            }
        }

        private void Lightning(float t, bool reduced)
        {
            var camera = UnityEngine.Camera.main;
            if (camera == null) return;
            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .82f, t));
            if (fade <= 0) return;
            Ray skyEdge = camera.ViewportPointToRay(new Vector3(.5f, 1.15f));
            Vector3 skyNormal = Vector3.Cross(camera.transform.right, skyEdge.direction);
            var skyPlane = new Plane(skyNormal, skyEdge.origin);
            // Larger circles get a bounded ring of strikes as well as the central discharge.
            int satellites = reduced ? 2 : Mathf.Clamp(Mathf.CeilToInt(hitWidth * .38f), 3, 6);
            for (int bolt = 0; bolt <= satellites; bolt++)
            {
                float angle = bolt * Mathf.PI * 2 / satellites + .3f;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 bottom = hitCenter + Vector3.up * .12f;
                if (bolt > 0) bottom += radial * hitWidth * .78f;
                Vector3 skyBase = bottom + radial * .75f;
                // Intersect a vertical line with the padded top of the view at this bolt's depth.
                // For a near-vertical view, extend above the camera so the near plane clips the lead.
                float height = Mathf.Max(24f, camera.transform.position.y - skyBase.y + 6f);
                if (skyPlane.normal.y < -.001f)
                    height = Mathf.Max(height, skyPlane.GetDistanceToPoint(skyBase) / -skyPlane.normal.y);
                Vector3 top = skyBase + Vector3.up * height;
                float seed = bolt * 3.17f + hitAttack * 1.91f;
                float stroke = Mathf.Clamp(hitWidth * .013f, .055f, .21f) * (bolt == 0 ? 1.62f : .72f);
                Bolt(top, bottom, stroke, seed, fade, t, reduced, camera);
                ElectricSplash(bottom, hitWidth * (bolt == 0 ? .25f : .14f), fade, t, reduced, camera);
            }
        }

        private void GroundWingSlash(float t, bool reduced)
        {
            float travel = Mathf.Clamp01(t / .53f);
            float turn = MMTween.Tween(travel, 0, 1, -.65f, 3.65f, MMTween.MMTweenCurve.EaseOutQuadratic);
            float reach = MMTween.Tween(travel, 0, 1, .41f, .94f, MMTween.MMTweenCurve.EaseOutCubic);
            float fade = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.22f, .67f, t));
            if (fade <= 0) return;
            float heading = Mathf.Atan2(hitDirection.z, hitDirection.x);
            float radius = hitWidth * reach;
            float width = Mathf.Min(hitWidth * .13f, 3.2f);
            Color edge = new Color(.50f, .20f, .85f, fade);
            Color steel = reduced ? new Color(.83f, .73f, 1, fade) : new Color(1, .96f, .80f, fade);
            for (int wing = 0; wing < 2; wing++)
            {
                float tip = heading + turn + wing * Mathf.PI;
                WingBlade(tip - .32f, 1.75f, radius * .89f, width * .73f, fade * .56f,
                    new Color(.75f, .40f, 1, fade * .48f), new Color(.60f, .27f, .90f, fade * .20f));
                WingBlade(tip, 2.05f, radius, width * 1.15f, fade, edge, steel);

                // Short cuts trail the tip tangentially and make its direction readable in a single frame.
                for (int streak = 0; streak < 3; streak++)
                {
                    float angle = tip - .34f - streak * .33f;
                    Vector3 radial = Radial(angle);
                    Vector3 tangent = Vector3.Cross(radial, Vector3.up);
                    Vector3 point = hitCenter + radial * (radius - width * (.72f + streak * .55f))
                        + Vector3.up * (.9f + streak * .27f);
                    Triangle(point - tangent * (2.4f + streak * .42f), point + radial * .25f,
                        point + tangent * .85f, new Color(.88f, .70f, 1, fade * .67f));
                }
            }
        }

        private void WingBlade(float tip, float arc, float radius, float width, float fade, Color edge, Color face)
        {
            const int segments = 22;
            Vector3 high = Vector3.up * 1.15f;
            Color bevel = new Color(Ink.r, Ink.g, Ink.b, fade);
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments, b = (i + 1) / (float)segments;
                Vector3 u = Radial(tip - arc * (1 - a)), v = Radial(tip - arc * (1 - b));
                float depthA = Mathf.Sin(a * Mathf.PI) * (1 - a * .40f);
                float depthB = Mathf.Sin(b * Mathf.PI) * (1 - b * .40f);
                Vector3 outerA = hitCenter + u * (radius - width * .48f * (1 - a)) + high;
                Vector3 outerB = hitCenter + v * (radius - width * .48f * (1 - b)) + high;
                Vector3 bladeA = (Vector3.up * .88f - u * width) * depthA;
                Vector3 bladeB = (Vector3.up * .88f - v * width) * depthB;
                Vector3 lightA = outerA + bladeA * .29f, lightB = outerB + bladeB * .29f;
                Vector3 darkA = outerA + bladeA * .84f, darkB = outerB + bladeB * .84f;
                Quad(outerA, outerB, lightB, lightA, face);
                Quad(lightA, lightB, darkB, darkA, edge);
                Quad(darkA, darkB, outerB + bladeB, outerA + bladeA, bevel);
            }
        }

        private void LaneSlash(Vector3 start, Vector3 side, float pop, float fade, Color ink, Color cream)
        {
            // Arced blade silhouettes span the full lane at release and then open sideways.
            Color lilac = new Color(.71f, .38f, 1, fade);
            for (int blade = -1; blade <= 1; blade++)
                for (int segment = 0; segment < 20; segment++)
                {
                    float a = segment / 20f, b = (segment + 1) / 20f;
                    float taperA = Mathf.Sin(a * Mathf.PI), taperB = Mathf.Sin(b * Mathf.PI);
                    float offset = blade * hitWidth * Mathf.Lerp(.14f, .27f, pop);
                    Vector3 x = start + hitDirection * (a * hitLength) + side * (offset + taperA * hitWidth * .10f)
                        + Vector3.up * ((.32f + 1.12f * taperA) * fade);
                    Vector3 y = start + hitDirection * (b * hitLength) + side * (offset + taperB * hitWidth * .10f)
                        + Vector3.up * ((.32f + 1.12f * taperB) * fade);
                    Vector3 edgeA = side * ((.04f + taperA * .99f) * fade);
                    Vector3 edgeB = side * ((.04f + taperB * .99f) * fade);
                    Quad(x - edgeA, y - edgeB, y + edgeB, x + edgeA, ink);
                    Quad(x - edgeA * .64f, y - edgeB * .64f, y + edgeB * .64f,
                        x + edgeA * .64f, blade == 0 ? cream : lilac, .03f);
                }
            for (int i = 0; i < 5; i++)
                Star(start + hitDirection * (hitLength * (i + .5f) / 5), fade * (i == 2 ? 1.6f : .9f), cream, .12f);
        }

        private void PressureBurst(float pop, float fade, Color ink, Color cream, bool landing)
        {
            Color rim = landing ? new Color(.96f, .63f, .23f, fade) : new Color(.46f, .80f, 1, fade);
            float radius = hitWidth * Mathf.Lerp(.20f, .84f, pop);
            Ring(hitCenter, radius, .43f * fade, rim, .17f);
            for (int i = 0; i < 14; i++)
            {
                float angle = i * Mathf.PI * 2 / 14;
                Vector3 axis = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 side = Vector3.Cross(Vector3.up, axis);
                Vector3 point = hitCenter + axis * radius;
                float height = (i % 3 == 0 ? 2.5f : 1.4f) * fade;
                Vector3 tip = point + axis * (height * .65f) + Vector3.up * height;
                Vector3 tail = point - axis * (height * .8f);
                Triangle(tail - side * height * .37f, tip, tail + side * height * .37f, ink, .18f);
                Triangle(tail - side * height * .16f, tip - Vector3.up * height * .17f, tail + side * height * .18f, rim, .22f);
                Triangle(tail, tip - Vector3.up * height * .23f, tail + side * height * .09f, cream, .26f);
            }
        }

        private void Bolt(Vector3 top, Vector3 bottom, float width, float seed, float fade, float age,
            bool reduced, UnityEngine.Camera camera)
        {
            Vector3 right = camera.transform.right;
            float length = Vector3.Distance(top, bottom);
            float spread = Mathf.Min(1.2f, length * .13f);
            int segments = Mathf.Clamp(Mathf.CeilToInt(length * 1.15f), 16, 36);
            float frequency = Mathf.Clamp(length / 18f, 1f, 2.5f);
            for (int i = 0; i < segments; i++)
            {
                Vector3 a = BoltPoint(top, bottom, right, i / (float)segments, spread, seed, age, frequency);
                Vector3 b = BoltPoint(top, bottom, right, (i + 1) / (float)segments, spread, seed, age, frequency);
                ElectricStroke(a, b, width * Mathf.Lerp(.7f, 1, (i + .5f) / segments), fade, reduced, camera);
            }
            if (reduced) return;
            for (int branch = 0; branch < 2; branch++)
            {
                float p = .22f + branch * .24f;
                Vector3 start = BoltPoint(top, bottom, right, p, spread, seed, age, frequency);
                Vector3 end = start + right * ((branch % 2 == 0 ? 1 : -1) * spread * 2.2f)
                    + (bottom - top) * .22f;
                for (int i = 0; i < 5; i++)
                {
                    Vector3 a = BoltPoint(start, end, right, i / 5f, spread * .4f, seed + branch + 5, age);
                    Vector3 b = BoltPoint(start, end, right, (i + 1) / 5f, spread * .4f, seed + branch + 5, age);
                    ElectricStroke(a, b, width * .46f * (1 - i / 6f), fade * .75f, reduced, camera);
                }
            }
        }

        private static Vector3 BoltPoint(Vector3 top, Vector3 bottom, Vector3 right, float p, float spread, float seed, float age, float frequency = 1)
        {
            // Fixed knots keep the silhouette readable. A small continuous drift adds life without frame-random flicker.
            float kink = Mathf.Sin(p * 39 * frequency + seed) * .62f + Mathf.Sin(p * 73 * frequency + seed * 2) * .38f;
            float drift = Mathf.Sin(p * 18 + seed + age * 6) * .12f;
            return Vector3.Lerp(top, bottom, p) + right * ((kink + drift) * Mathf.Sin(p * Mathf.PI) * spread);
        }

        private void ElectricStroke(Vector3 a, Vector3 b, float width, float fade, bool reduced, UnityEngine.Camera camera)
        {
            Vector3 side = Vector3.Cross(b - a, camera.transform.forward).normalized;
            // Soft blue silhouette, cyan inner glow and a fine white-hot core, following the reference.
            Ribbon(a, b, side, width * 4.5f, new Color(.06f, .3f, 1, fade * .09f));
            Ribbon(a, b, side, width * 2.8f, new Color(.12f, .52f, 1, fade * .18f));
            Ribbon(a, b, side, width * 1.35f, new Color(.28f, .85f, 1, fade * .75f));
            Ribbon(a, b, side, width * .48f, reduced ? new Color(.4f, .8f, 1, fade) : new Color(.92f, 1, 1, fade));
        }

        private void ElectricSplash(Vector3 p, float radius, float fade, float age, bool reduced, UnityEngine.Camera camera)
        {
            // Low flared splinters, like the drawn blue crown at the base of the supplied lightning.
            for (int i = 0; i < 9; i++)
            {
                float angle = i * Mathf.PI * 2 / 9;
                Vector3 axis = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                float length = radius * Mathf.Lerp(.5f, 1, (Mathf.Sin(i * 7.1f) + 1) * .5f);
                Vector3 tip = p + axis * length * Mathf.Lerp(.65f, 1, age)
                    + Vector3.up * length * Mathf.Lerp(.3f, .8f, (Mathf.Sin(i * 4.7f) + 1) * .5f);
                Vector3 side = Vector3.Cross(tip - p, camera.transform.forward).normalized;
                Quad(p - side * radius * .08f, tip, p + axis * length * .4f, p + side * radius * .08f,
                    new Color(.15f, .55f, 1, fade * .65f));
                Triangle(p, tip * .72f + p * .28f, p + axis * length * .35f,
                    reduced ? new Color(.4f, .8f, 1, fade) : new Color(1, .94f, .69f, fade));
            }
        }

        private void LaneBorder(Vector3 start, Vector3 end, Vector3 side, float half, float stroke, Color color, float lift)
        {
            Quad(start - side * half, end - side * half, end - side * (half - stroke), start - side * (half - stroke), color, lift);
            Quad(start + side * half, end + side * half, end + side * (half - stroke), start + side * (half - stroke), color, lift);
            Quad(start - side * half, start + side * half, start + side * half + direction * stroke, start - side * half + direction * stroke, color, lift);
            Quad(end - side * half, end + side * half, end + side * half - direction * stroke, end - side * half - direction * stroke, color, lift);
        }
        private void Chevron(Vector3 p, Vector3 axis, float size, Color color)
        {
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            Vector3 tip = p + axis * size * .55f, notch = p - axis * size * .1f;
            Triangle(tip, p - axis * size * .55f + side * size * .65f, notch, color, .04f);
            Triangle(tip, notch, p - axis * size * .55f - side * size * .65f, color, .04f);
        }
        private void Disc(Vector3 p, float radius, Color color)
        {
            for (int i = 0; i < 64; i++) Triangle(p, p + Radial(i) * radius, p + Radial(i + 1) * radius, color);
        }
        private void Ring(Vector3 p, float radius, float stroke, Color color, float lift)
        {
            for (int i = 0; i < 64; i++)
            {
                Vector3 a = Radial(i), b = Radial(i + 1);
                Quad(p + a * (radius - stroke * .5f), p + b * (radius - stroke * .5f),
                    p + b * (radius + stroke * .5f), p + a * (radius + stroke * .5f), color, lift);
            }
        }
        private static Vector3 Radial(int i) => Radial(i * Mathf.PI / 32);
        private static Vector3 Radial(float angle) => new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
        private void Star(Vector3 p, float size, Color color, float lift)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4, b = (i + 1) * Mathf.PI / 4;
                Vector3 v = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * size * (i % 2 == 0 ? 1 : .28f);
                Vector3 w = new Vector3(Mathf.Cos(b), 0, Mathf.Sin(b)) * size * (i % 2 == 0 ? .28f : 1);
                Triangle(p, p + v, p + w, color, lift);
            }
        }
        private void StarFacingCamera(Vector3 p, float size, Color color)
        {
            var camera = UnityEngine.Camera.main;
            if (camera == null) return;
            Vector3 right = camera.transform.right, up = camera.transform.up;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4, b = (i + 1) * Mathf.PI / 4;
                Triangle(p, p + (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * size * (i % 2 == 0 ? 1 : .28f),
                    p + (right * Mathf.Cos(b) + up * Mathf.Sin(b)) * size * (i % 2 == 0 ? .28f : 1), color);
            }
        }
        private void Ribbon(Vector3 a, Vector3 b, Vector3 side, float width, Color color)
            => Quad(a - side * width, b - side * width, b + side * width, a + side * width, color);
        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float lift = 0)
        { Triangle(a, b, c, color, lift); Triangle(a, c, d, color, lift); }
        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color, float lift = 0)
        {
            Vector3 offset = Vector3.up * lift;
            vertices.Add(root.InverseTransformPoint(a + offset)); vertices.Add(root.InverseTransformPoint(b + offset));
            vertices.Add(root.InverseTransformPoint(c + offset));
            for (int i = 0; i < 3; i++) { colors.Add(color); indices.Add(indices.Count); }
        }
        private void Puff(Vector3 p, float scale)
        {
            foreach (var effect in dust)
            {
                if (effect == null || effect.IsAlive(true)) continue;
                effect.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.up));
                effect.transform.localScale = Vector3.one * scale; effect.Play(true); return;
            }
        }
        public void Clear()
        {
            attack = 0; hitTime = -10; renderer.enabled = false;
            foreach (var effect in dust) if (effect != null) effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        public void Dispose()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                Object.DestroyImmediate(mesh); Object.DestroyImmediate(material);
                if (root != null) Object.DestroyImmediate(root.gameObject);
                return;
            }
#endif
            Object.Destroy(mesh); Object.Destroy(material);
            if (root != null) Object.Destroy(root.gameObject);
        }
    }
}
