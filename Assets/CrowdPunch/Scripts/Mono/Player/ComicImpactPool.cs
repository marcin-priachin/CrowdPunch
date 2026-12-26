using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Camera;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    // One bounded mesh for the whole crowd. Slots carry copied contact data, never entities.
    internal sealed class ComicImpactPool
    {
        private struct Impact
        {
            public bool Active, IsBlast, BrightFlash, HasDrawn, PreserveDuringClear;
            public CombatImpactKind Kind;
            public Vector3 Position, Direction;
            public Color Tint;
            public float Age, Intensity, ChainAccent;
            public float SizeMultiplier;
            public float BlastRadius;
            public readonly bool IsOrbBlink => Kind is CombatImpactKind.OrbBlinkDeparture or CombatImpactKind.OrbBlinkArrival;
            public readonly float Lifetime => IsBlast ? BlastFlashDuration
                : Kind == CombatImpactKind.Punch ? PunchFlashDuration
                : Kind == CombatImpactKind.MushroomBeamHit ? .17f
                : Kind == CombatImpactKind.PillarDust ? .57f
                : Kind == CombatImpactKind.BossHit ? .44f
                : Kind == CombatImpactKind.OrbReturnHit ? .42f
                : IsOrbBlink ? .36f
                : Kind == CombatImpactKind.GatekeeperSlam ? .52f
                : Kind is CombatImpactKind.GatekeeperWake or CombatImpactKind.DinoDashStreaks ? .19f
                : Kind == CombatImpactKind.GatekeeperHandStun ? .43f
                : Kind == CombatImpactKind.EnemyDefeat ? .37f
                : Kind == CombatImpactKind.DefeatDust ? .25f
                : Kind == CombatImpactKind.PunchBlocked ? .19f
                : Kind == CombatImpactKind.Obstacle ? .30f
                : Kind == CombatImpactKind.EnemyCollision ? .31f + .075f * ChainAccent : Duration;
        }

        private const float Duration = .22f;
        private const float PunchFlashDuration = .145f;
        private const float PunchFlashLift = .20f;
        private const float BlastFlashDuration = .155f;
        private const float FlashReferenceScale = .65f;
        private const int VerticesPerImpact = 768;
        private static readonly Color Ink = new Color(.095f, .055f, .16f);
        private static readonly Vector2[] BurstOutline = MakeOutline(10, .34f);
        private static readonly Vector2[] CoreOutline = MakeOutline(10, .38f);
        private static readonly Vector2[] StarOutline = MakeOutline(4, .3f);
        private static readonly Vector2[] RingOutline = MakeOutline(12, 1f);
        private static readonly Vector2[] PunchFlashOutline = MakeOutline(8, .34f);
        private static readonly Vector2[] BeamImpactOutline = MakeOutline(5, .31f);
        private static readonly Vector2[] BlastFlashOutline = MakeOutline(14, .82f, .10f);
        private static readonly Vector2[] SmokeOutline = MakeOutline(6, .84f, .08f);
        private static readonly Vector2[] DustOutline = MakeOutline(9, .97f, .025f);
        private static readonly Color FlashCentre = new Color(6.8f, 6.4f, 4.6f);
        private static readonly Color FlashInner = new Color(5.6f, 4.8f, 3.1f);
        private static readonly Color PunchFlashEdge = new Color(6f, 2.5f, .40f);
        private static readonly Color CollisionAccent = new Color(.18f, .92f, 1f);
        private static readonly Color CollisionCore = new Color(.72f, .98f, 1f);
        private static readonly Color CollisionFlashCentre = new Color(2.6f, 5.75f, 6.6f);
        private static readonly Color CollisionFlashInner = new Color(1.35f, 4.65f, 5.5f);
        private static readonly Color CollisionFlashEdge = new Color(.55f, 4f, 5.2f);
        private static readonly Color BlastFlashEdge = new Color(7f, 2.36f, .38f);
        private static readonly Color ObstacleAmber = new Color(1f, .50f, .13f);
        private static readonly Color ObstacleGold = new Color(1f, .80f, .36f);
        private static readonly Color ArcaneViolet = new Color(.56f, .22f, 1f);
        private static readonly Color ArcaneLight = new Color(.82f, .72f, 1f);
        private readonly Impact[] impacts;
        private readonly Vector3[] vertices;
        private readonly Color[] colors;
        private readonly int[] indices;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Transform root;
        private readonly Transform punchKnuckle;
        private readonly CombatFeedbackSettings settings;
        private int count;
        private Vector3 centre, right, up;

        internal int ActiveCount { get; private set; }
        internal int Capacity => impacts.Length;

        internal enum Part { Burst, Flash, Star }
        private CombatImpactKind currentKind;
        private float currentAge, cartoonWeight;

        // VISION-005/006. Stretch along the billboard's impact axis, settling into the authored shape.
        internal static Vector3 PartScale(CombatImpactKind kind, Part part, float age, float weight)
        {
            if (part == Part.Star) return new Vector3(1, 1, 1 - .76f * weight);
            float strength = kind switch
            {
                CombatImpactKind.Punch => .48f,
                CombatImpactKind.PlayerDamage => .11f,
                _ => .30f
            };
            float snap = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.045f, .16f, age));
            float stretch = strength * snap * weight;
            return new Vector3(1 + stretch, 1 + .30f * stretch, part == Part.Flash ? 1 - .22f * weight : 1);
        }

        private Vector3 BeginPart(Part part, int vertexCount)
        {
            if (currentKind is not (CombatImpactKind.Punch or CombatImpactKind.EnemyCollision
                or CombatImpactKind.Environment or CombatImpactKind.Obstacle or CombatImpactKind.PlayerDamage))
                return Vector3.one;
            Vector3 scale = PartScale(currentKind, part, currentAge, cartoonWeight);
#if UNITY_EDITOR
            PreviewRanges?.Add((count, count + vertexCount, centre, right.normalized, currentKind, part, currentAge, scale));
#endif
            return scale;
        }

#if UNITY_EDITOR
        // The Art Lab can reshape a rendered frame without replaying or advancing the pool.
        internal System.Collections.Generic.List<(int first, int end, Vector3 center, Vector3 axis,
            CombatImpactKind kind, Part part, float age, Vector3 scale)> PreviewRanges;
        internal float PreviewWeight => cartoonWeight;
        internal Mesh PreviewMesh => mesh;
        internal Vector3[] PreviewPositions => vertices;
        internal Color[] PreviewColors => colors;
        private (Vector3 anchor, float baseWidth, float drawnWidth) previewPunchFlash;

        internal (Vector3 center, float scale) PreviewPunchFlash(UnityEngine.Camera camera, Vector3? posedFist,
            float? padding, bool? playerCanObscure, float? size)
        {
            var flash = previewPunchFlash;
            float width = PunchWidth(flash.baseWidth, size ?? settings.PunchFlashSize, padding ?? settings.PunchFlashPadding);
            Vector3 center = ProjectPunchFlash(camera, posedFist ?? flash.anchor,
                playerCanObscure ?? settings.PlayerCanObscurePunchFlash, ref width);
            return (root.InverseTransformPoint(center), flash.drawnWidth > 0 ? width / flash.drawnWidth : 1f);
        }

#endif

        public ComicImpactPool(Transform parent, CombatFeedbackSettings settings, Material material,
            Transform punchKnuckle = null)
        {
            this.settings = settings;
            this.punchKnuckle = punchKnuckle;
            impacts = new Impact[Mathf.Clamp(settings.ParticlePoolSizePerEffect * 3, 3, 48)];
            vertices = new Vector3[impacts.Length * VerticesPerImpact];
            colors = new Color[vertices.Length];
            indices = new int[vertices.Length];
            for (int i = 0; i < indices.Length; i++) indices[i] = i;
            var go = new GameObject("Comic impacts (batched)");
            root = go.transform;
            root.SetParent(parent, false);
            mesh = new Mesh { name = "Comic impact accents" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
        }

        public void Show(CombatImpactKind kind, Vector3 position, Vector3 direction, float intensity,
            bool brightFlash = false, int playerChainDepth = 0,
            bool preserveDuringClear = false, float sizeMultiplier = 1f, Color tint = default)
        {
            if (settings.ComicImpactScale <= 0f ||
                kind is not (CombatImpactKind.Punch or CombatImpactKind.EnemyCollision
                    or CombatImpactKind.PlayerDamage or CombatImpactKind.Environment or CombatImpactKind.Obstacle
                    or CombatImpactKind.EnemyDefeat or CombatImpactKind.Landing
                    or CombatImpactKind.BossHit or CombatImpactKind.PillarDust or CombatImpactKind.DefeatDust
                    or CombatImpactKind.OrbBlinkDeparture or CombatImpactKind.OrbBlinkArrival or CombatImpactKind.OrbReturnHit
                    or CombatImpactKind.GatekeeperSlam or CombatImpactKind.GatekeeperWake or CombatImpactKind.GatekeeperHandStun
                    or CombatImpactKind.DinoDashStreaks or CombatImpactKind.PunchBlocked
                    or CombatImpactKind.MushroomBeamHit)) return;
            if ((kind is CombatImpactKind.Environment or CombatImpactKind.Landing)
                && PlayerPreferences.Enabled(PlayerPreference.ReducedEffects)) return;
            Queue(new Impact
            {
                Active = true, Kind = kind, Position = position, Direction = direction,
                PreserveDuringClear = preserveDuringClear,
                SizeMultiplier = sizeMultiplier,
                Intensity = Mathf.Clamp01(intensity), BrightFlash = brightFlash, Tint = tint,
                ChainAccent = kind == CombatImpactKind.EnemyCollision ? Mathf.InverseLerp(1f, 4f, playerChainDepth) : 0f
            });
        }

        public void ShowBlast(Vector3 position, float radius)
        {
            if (settings.ComicImpactScale <= 0f || radius <= 0f || settings.UseReducedFlashes) return;
            Queue(new Impact { Active = true, IsBlast = true, Position = position + Vector3.up * .60f,
                BlastRadius = radius, BrightFlash = true });
        }

        private void Queue(Impact impact)
        {
            int slot = -1;
            for (int i = 0; i < impacts.Length; i++)
            {
                // Replace a still-visible punch when the next punch lands.
                if (IsDirectPunch(impact) && impacts[i].Active && IsDirectPunch(impacts[i]))
                {
                    slot = i;
                    break;
                }
                if (slot < 0 && !impacts[i].Active) slot = i;
            }
            // Reserve the important impacts under saturation by replacing the oldest decoration.
            if (slot < 0 && IsPriority(impact))
                for (int i = 0; i < impacts.Length; i++)
                    if (!IsPriority(impacts[i])
                        && (slot < 0 || impacts[i].Age > impacts[slot].Age)) slot = i;
            if (slot < 0) return;
            if (!impacts[slot].Active) ActiveCount++;
            impacts[slot] = impact;
        }

        private static bool IsPriority(Impact impact) =>
            impact.IsBlast || impact.PreserveDuringClear || impact.IsOrbBlink
            || impact.Kind is CombatImpactKind.PunchBlocked or CombatImpactKind.Punch or CombatImpactKind.PlayerDamage or CombatImpactKind.BossHit
                or CombatImpactKind.GatekeeperSlam or CombatImpactKind.GatekeeperHandStun;

        public void Tick(float unscaledDeltaTime, UnityEngine.Camera camera)
        {
#if UNITY_EDITOR
            PreviewRanges?.Clear();
#endif
            count = 0;
            ActiveCount = 0;
            cartoonWeight = settings.CartoonWeight;
            bool canDraw = camera != null && settings.ComicImpactScale > 0f;
            bool reducedEffects = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            float delta = Mathf.Max(0f, unscaledDeltaTime);
            for (int i = 0; i < impacts.Length; i++)
            {
                ref var impact = ref impacts[i];
                if (!impact.Active) continue;
                bool firstFrame = !impact.HasDrawn;
                // Start important contact accents on a rendered frame, even after a hitch.
                if (!firstFrame || !canDraw || (!IsDirectPunch(impact) && !impact.PreserveDuringClear
                    && impact.Kind is not (CombatImpactKind.BossHit or CombatImpactKind.GatekeeperSlam
                        or CombatImpactKind.GatekeeperHandStun or CombatImpactKind.PunchBlocked) && !impact.IsOrbBlink))
                    impact.Age += delta;
                if (impact.Age >= impact.Lifetime) { impact.Active = false; continue; }
                ActiveCount++;
                if (!canDraw) continue;
                currentKind = impact.Kind;
                currentAge = impact.Age;
                if (impact.IsBlast)
                {
                    if (!reducedEffects && !settings.UseReducedFlashes) DrawBlast(impact, camera);
                }
                else if (IsDirectPunch(impact))
                    DrawFlash(impact, camera, impact.Age, settings.UseReducedFlashes);
                else if (impact.Kind == CombatImpactKind.MushroomBeamHit)
                    DrawBeamHit(impact, camera);
                else if (impact.Kind == CombatImpactKind.PunchBlocked)
                    DrawBlock(impact, camera);
                else if (impact.Kind == CombatImpactKind.Obstacle)
                    DrawObstacle(impact, camera, reducedEffects);
                else if (impact.Kind == CombatImpactKind.EnemyDefeat)
                    DrawDefeat(impact, camera, reducedEffects);
                else if (impact.Kind == CombatImpactKind.DefeatDust)
                    DrawDefeatDust(impact, camera, reducedEffects);
                else if (impact.Kind == CombatImpactKind.BossHit)
                    DrawBossHit(impact, camera, reducedEffects);
                else if (impact.Kind == CombatImpactKind.OrbReturnHit)
                    DrawOrbReturnHit(impact, camera, reducedEffects);
                else if (impact.IsOrbBlink)
                    DrawOrbBlink(impact, camera, reducedEffects);
                else if (impact.Kind == CombatImpactKind.GatekeeperSlam)
                    DrawGatekeeperSlam(impact, reducedEffects);
                else if (impact.Kind is CombatImpactKind.GatekeeperWake or CombatImpactKind.DinoDashStreaks)
                    DrawSpeedStreaks(impact, camera, reducedEffects);
                else if (impact.Kind == CombatImpactKind.GatekeeperHandStun)
                    DrawGatekeeperHandStun(impact, camera, reducedEffects);
                else if (impact.Kind == CombatImpactKind.PillarDust)
                    DrawPillarDust(impact, camera);
                else if (impact.Kind == CombatImpactKind.Landing)
                {
                    if (!reducedEffects) DrawLanding(impact, camera);
                }
                else if (!reducedEffects || impact.Kind != CombatImpactKind.Environment)
                    Draw(impact, camera, reducedEffects);
                if (impact.BrightFlash && !IsDirectPunch(impact) && !settings.UseReducedFlashes)
                    DrawFlash(impact, camera, firstFrame ? 0f : impact.Age);
                impact.HasDrawn = true;
            }
            renderer.enabled = count > 0;
            if (count == 0) return;
            mesh.Clear(false);
            mesh.SetVertices(vertices, 0, count);
            mesh.SetColors(colors, 0, count);
            mesh.SetTriangles(indices, 0, count, 0, true);
        }

        private void Draw(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            bool damage = impact.Kind == CombatImpactKind.PlayerDamage;
            bool collision = impact.Kind == CombatImpactKind.EnemyCollision;
            bool environment = impact.Kind == CombatImpactKind.Environment;
            Color accent = damage ? new Color(1f, .22f, .19f)
                : collision ? CollisionAccent
                : environment ? new Color(.97f, .56f, .22f) : new Color(1f, .68f, .045f);
            Color core = settings.UseReducedFlashes ? accent : collision ? CollisionCore : new Color(1f, .95f, .69f);
            float radius = (damage ? 1.05f : collision ? .91f + .23f * impact.ChainAccent : environment ? .44f : .9f)
                * Mathf.Lerp(.65f, 1.15f, impact.Intensity) * settings.ComicImpactScale;
            float fade = 1f - MMTween.EaseInOutCubic(Mathf.InverseLerp(.32f, 1f, t));
            SetBillboard(impact.Position, impact.Direction, camera.transform, .08f);

            // The burst snaps out, overshoots once, then contracts; the ring carries energy outward.
            float pop = 1f + .23f * Mathf.Sin(Mathf.Min(1f, t / .32f) * Mathf.PI);
            float burst = radius * pop * (1f - Smooth(Mathf.InverseLerp(.15f, .62f, t)));
            if (burst > .001f)
            {
                Burst(Vector2.zero, burst, WithAlpha(Ink, fade), BurstOutline, 0f);
                Burst(Vector2.zero, burst * .83f, WithAlpha(accent, fade), BurstOutline, 0f);
                Burst(Vector2.zero, burst * .44f, WithAlpha(core, fade), CoreOutline, .07f);
            }
            float travel = MMTween.EaseOutCubic(t);
            float ringRadius = radius * Mathf.Lerp(.45f, 1.7f, travel);
            float ringWidth = radius * .065f * (1f - t);
            bool collisionRing = collision && impact.Intensity >= Mathf.Lerp(.27f, .12f, impact.ChainAccent);
            if (damage)
            {
                Ring(ringRadius, ringWidth * 1.8f, WithAlpha(Ink, fade * .8f));
                Ring(ringRadius, ringWidth, WithAlpha(accent, fade));
            }
            else if (!reducedEffects && collisionRing)
                Ring(ringRadius, ringWidth * (2.2f + impact.ChainAccent), WithAlpha(accent, fade * .95f), broken: true);

            if (reducedEffects) return;
            int stars = impact.Kind switch
            {
                CombatImpactKind.PlayerDamage => 2,
                CombatImpactKind.EnemyCollision when collisionRing => impact.ChainAccent >= .5f ? 4 : 3,
                _ => 0
            };
            if (collision && GameplayGraphics.HdrHighlights && !settings.UseReducedFlashes)
                accent *= 1f + Mathf.Lerp(.16f, .52f, impact.ChainAccent) * (1f - t);
            for (int i = 0; i < stars; i++)
            {
                float a = .4f + i * (2f * Mathf.PI / stars);
                Vector2 point = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius * Mathf.Lerp(.55f, 1.85f, travel);
                point.x += radius * travel * .22f;
                point.y -= radius * t * t * .5f;
                float size = radius * .17f * fade * (1f + .2f * Mathf.Sin(t * Mathf.PI));
                Burst(point, size, WithAlpha(Ink, fade), StarOutline, a + t * 3f);
                Burst(point, size * .7f, WithAlpha(accent, fade), StarOutline, a + t * 3f);
            }
        }

        private void DrawBeamHit(Impact impact, UnityEngine.Camera camera)
        {
            float t = impact.Age / impact.Lifetime;
            float fade = 1 - Smooth(Mathf.InverseLerp(.28f, 1f, t));
            float radius = settings.ComicImpactScale * Mathf.Lerp(.58f, .83f, MMTween.EaseOutCubic(t));
            Vector3 position = impact.Position + impact.Direction * .12f + Vector3.up * .32f;
            // Pull the spark in front of the glowing crossed quads without lifting it off the target.
            SetBillboard(position, impact.Direction, camera.transform, .62f);
            Burst(Vector2.zero, radius, WithAlpha(Ink, fade), BeamImpactOutline, 0f);
            Burst(Vector2.zero, radius * .87f, WithAlpha(impact.Tint, fade), BeamImpactOutline, 0f);
            Color center = Color.Lerp(impact.Tint, Color.white, .38f);
            Burst(Vector2.zero, radius * .52f, WithAlpha(center, fade), BeamImpactOutline, 0f);
        }

        private void DrawDefeatDust(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float spread = MMTween.EaseOutCubic(t);
            float fade = 1f - Smooth(Mathf.InverseLerp(.30f, 1f, t));
            float scale = settings.ComicImpactScale * Mathf.Lerp(.75f, 1.8f, impact.Intensity);
            float radius = scale * Mathf.Lerp(.37f, .70f, spread);
            SetBillboard(impact.Position + Vector3.up * radius * .44f, Vector3.zero, camera.transform, .05f);
            up *= .64f;

            // Draw the silhouette first, then overlap the cream lobes for a single outlined cloud.
            Color shade = WithAlpha(new Color(.84f, .69f, .52f), fade);
            Color cream = WithAlpha(new Color(1f, .93f, .79f), fade);
            for (int layer = 0; layer < 2; layer++)
            {
                for (int lobe = -1; lobe <= 1; lobe++)
                {
                    bool middle = lobe == 0;
                    var offset = new Vector2(lobe * Mathf.Lerp(.66f, .94f, spread), middle ? .17f : -.19f) * radius;
                    float size = radius * (middle ? 1f : .68f);
                    bool outline = layer == 0;
                    if (!outline) offset.y += radius * .06f;
                    Burst(offset, size * (outline ? 1f : .88f), outline ? WithAlpha(Ink, fade) : middle ? cream : shade,
                        DustOutline, lobe * .6f);
                }
            }
            if (reducedEffects) return;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                var offset = new Vector2(sign * Mathf.Lerp(1.13f, 2.45f, spread), .10f + .24f * spread) * radius;
                Burst(offset, radius * .16f * fade, cream, DustOutline, sign);
            }
        }

        private void DrawPillarDust(Impact impact, UnityEngine.Camera camera)
        {
            float t = impact.Age / impact.Lifetime;
            float spread = MMTween.EaseOutCubic(t);
            float fade = 1f - Smooth(Mathf.InverseLerp(.21f, 1f, t));
            float scale = settings.ComicImpactScale * impact.SizeMultiplier * Mathf.Lerp(.55f, 1.05f, impact.Intensity);
            Vector3 position = impact.Position + impact.Direction * (spread * scale * .95f)
                + Vector3.up * (scale * Mathf.Lerp(.22f, .52f, spread));
            SetBillboard(position, Vector3.zero, camera.transform, .05f);
            up *= .64f;

            var shade = new Color(.53f, .40f, .30f, .72f * fade);
            var dust = new Color(.95f, .81f, .59f, .92f * fade);
            float radius = scale * Mathf.Lerp(.31f, .65f, spread);
            for (int lobe = -1; lobe <= 1; lobe++)
            {
                var offset = new Vector2(lobe * radius * .62f, Mathf.Abs(lobe) * -radius * .38f);
                float size = lobe == 0 ? radius : radius * .74f;
                Burst(offset, size, shade, SmokeOutline, lobe * .45f);
                Burst(offset + Vector2.up * size * .12f, size * .85f, dust, SmokeOutline, lobe * .45f);
            }
        }

        private void DrawBossHit(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float spread = MMTween.EaseOutCubic(t);
            float fade = 1f - Smooth(Mathf.InverseLerp(.30f, 1f, t));
            float radius = settings.ComicImpactScale * impact.SizeMultiplier;
            // Pull toward the camera on the same ray so the burst clears the boss's armour.
            float clearance = Mathf.Max(3.5f, impact.SizeMultiplier * 3.1f);
            Vector3 surface = InFrontOfModel(camera, impact.Position, clearance);
            SetBillboard(surface, impact.Direction, camera.transform, 0f, .23f);

            float snap = radius * Mathf.Lerp(.82f, 1.23f, Smooth(Mathf.Clamp01(t / .19f)))
                * (1f - Smooth(Mathf.InverseLerp(.18f, .67f, t)));
            if (snap > .001f)
            {
                Burst(Vector2.zero, snap, WithAlpha(Ink, fade), BurstOutline, 0f);
                Burst(Vector2.zero, snap * .87f, WithAlpha(ObstacleAmber, fade), BurstOutline, 0f);
                Burst(Vector2.zero, snap * .61f,
                    WithAlpha(settings.UseReducedFlashes ? ObstacleGold : new Color(1f, .96f, .75f), fade), PunchFlashOutline, .12f);
            }
            if (reducedEffects) return;
            Ring(radius * Mathf.Lerp(.52f, 1.85f, spread), radius * .10f * (1f - t),
                WithAlpha(ObstacleGold, fade * .88f), broken: true);
            for (int i = 0; i < 5; i++)
            {
                float angle = (i + .4f) * Mathf.PI * .4f;
                Vector2 point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * Mathf.Lerp(.68f, 2.05f, spread);
                float size = radius * (i % 2 == 0 ? .25f : .16f) * fade;
                Burst(point, size, WithAlpha(Ink, fade), StarOutline, angle + t);
                Burst(point, size * .72f, WithAlpha(ObstacleGold, fade), StarOutline, angle + t);
            }
        }

        private void DrawOrbBlink(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            bool arrival = impact.Kind == CombatImpactKind.OrbBlinkArrival;
            float t = impact.Age / impact.Lifetime;
            float travel = arrival ? MMTween.EaseOutCubic(t) : t * t;
            float fade = 1f - Smooth(Mathf.InverseLerp(.30f, 1f, t));
            float size = settings.ComicImpactScale * impact.SizeMultiplier;
            Vector3 surface = arrival ? InFrontOfModel(camera, impact.Position, 2.1f) : impact.Position;
            SetBillboard(surface, impact.Direction, camera.transform, .04f);

            float radius = size * (arrival ? Mathf.Lerp(.38f, 1.43f, travel) : Mathf.Lerp(1.34f, .28f, travel));
            float thickness = Mathf.Min(radius * .40f, size * .21f) * Mathf.Lerp(1f, .42f, t);
            Ring(radius, thickness, WithAlpha(ArcaneViolet, fade * .93f), broken: true);
            Ring(radius * .97f, thickness * .41f, WithAlpha(ArcaneLight, fade), broken: true);
            float blink = 1f - Smooth(Mathf.InverseLerp(.07f, .60f, t));
            Burst(Vector2.zero, size * .58f * blink, WithAlpha(ArcaneLight, blink), StarOutline, 0f);
            if (!settings.UseReducedFlashes)
                Burst(Vector2.zero, size * .32f * blink, WithAlpha(new Color(1f, .94f, .78f), blink), StarOutline, 0f);
            if (reducedEffects) return;

            for (int i = 0; i < 6; i++)
            {
                float angle = (i + .4f) * Mathf.PI / 3f + (arrival ? travel : -travel) * .46f;
                Vector2 orbit = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float distance = radius * (i % 2 == 0 ? 1.27f : .91f);
                Burst(orbit * distance, size * (.10f + .047f * (i % 3)) * fade,
                    WithAlpha(i % 2 == 0 ? ArcaneLight : ObstacleGold, fade), StarOutline, angle);
            }
        }

        private void DrawOrbReturnHit(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float travel = MMTween.EaseOutCubic(t);
            float fade = 1f - Smooth(Mathf.InverseLerp(.28f, 1f, t));
            float size = settings.ComicImpactScale * impact.SizeMultiplier;
            Vector3 surface = InFrontOfModel(camera, impact.Position, 3.5f);
            SetBillboard(surface, impact.Direction, camera.transform, .06f);

            float snap = size * Mathf.Lerp(.77f, 1.19f, Smooth(Mathf.Clamp01(t / .17f)))
                * (1f - Smooth(Mathf.InverseLerp(.22f, .71f, t)));
            Burst(Vector2.zero, snap, WithAlpha(Ink, fade), BurstOutline, .12f);
            Burst(Vector2.zero, snap * .89f, WithAlpha(ObstacleAmber, fade), BurstOutline, .12f);
            Burst(Vector2.zero, snap * .67f, WithAlpha(settings.UseReducedFlashes ? ObstacleGold
                : new Color(1f, .96f, .74f), fade), PunchFlashOutline, .18f);
            Ring(size * Mathf.Lerp(.57f, 1.72f, travel), size * .13f * fade,
                WithAlpha(ArcaneViolet, fade * .88f), broken: true);
            if (reducedEffects) return;

            for (int i = 0; i < 6; i++)
            {
                float angle = (i + .27f) * Mathf.PI / 3f;
                Vector2 outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = (outward * Mathf.Lerp(.67f, 1.89f, travel) + Vector2.right * travel * .35f) * size;
                float spark = size * (i % 2 == 0 ? .25f : .15f) * fade;
                Burst(point, spark, WithAlpha(Ink, fade), StarOutline, angle);
                Burst(point, spark * .72f, WithAlpha(i % 2 == 0 ? ObstacleGold : ArcaneLight, fade), StarOutline, angle);
            }
        }

        private void DrawGatekeeperSlam(Impact impact, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float spread = MMTween.EaseOutCubic(t);
            float fade = 1f - Smooth(Mathf.InverseLerp(.16f, 1f, t));
            float size = settings.ComicImpactScale * impact.SizeMultiplier;
            float width = size * Mathf.Lerp(.14f, .035f, t);
            float radius = (size - width * .5f) * Mathf.Lerp(.25f, 1f, spread);
            centre = root.InverseTransformPoint(impact.Position);
            right = root.InverseTransformVector(Vector3.right);
            up = root.InverseTransformVector(Vector3.forward);

            Ring(radius, width, WithAlpha(Ink, fade * .88f), broken: true);
            Ring(radius - width * .15f, width * .58f, WithAlpha(ObstacleGold, fade), broken: true);
            if (reducedEffects) return;
            Ring(radius * .77f, width * .48f, WithAlpha(ObstacleAmber, fade * .70f), broken: true);
            for (int i = 0; i < 8; i++)
            {
                float angle = (i + .4f) * Mathf.PI * .25f;
                Vector2 outward = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                Vector2 start = outward * radius * (i % 2 == 0 ? .94f : .82f);
                Vector2 end = outward * (radius + width * (i % 2 == 0 ? 2f : 1f));
                Triangle(start + Vector2.Perpendicular(outward) * width * .35f,
                    start - Vector2.Perpendicular(outward) * width * .35f, end,
                    WithAlpha(ObstacleGold, fade * .82f));
            }
        }

        private void DrawSpeedStreaks(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float fade = 1f - Smooth(t);
            float size = settings.ComicImpactScale * impact.SizeMultiplier;
            float bow = Mathf.Lerp(.55f, 0f, impact.Intensity) * size;
            bool dash = impact.Kind == CombatImpactKind.DinoDashStreaks;
            float extension = MMTween.EaseOutCubic(t);
            SetBillboard(impact.Position, impact.Direction, camera.transform, .18f);
            int sides = reducedEffects ? 0 : 1;
            for (int side = -sides; side <= sides; side++)
            {
                float y = side * size * .29f;
                float length = size * (side == 0 ? 2.15f : 1.38f) * Mathf.Lerp(.68f, dash ? 1.16f : 1f, extension);
                var leading = new Vector2(length * .39f, y);
                var elbow = new Vector2(-length * .24f, y + bow * .29f);
                var trailing = new Vector2(-length, y + bow);
                Vector2 half = Vector2.up * size * (side == 0 ? .125f : .058f) * fade;
                Color ink = WithAlpha(Ink, fade * .88f);
                Triangle(leading, elbow + half, elbow - half, ink);
                Triangle(elbow + half, trailing, elbow - half, ink);
                Color streak = dash
                    ? (side == 0 ? new Color(.93f, .99f, 1f) : new Color(.52f, .81f, 1f))
                    : side == 0 ? new Color(1f, .92f, .54f) : ObstacleAmber;
                streak = WithAlpha(streak, fade * .93f);
                half *= .58f;
                Triangle(leading, elbow + half, elbow - half, streak);
                Triangle(elbow + half, trailing, elbow - half, streak);
            }
        }

        private void DrawGatekeeperHandStun(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float spread = MMTween.EaseOutCubic(t);
            float fade = 1f - Smooth(Mathf.InverseLerp(.25f, 1f, t));
            float size = settings.ComicImpactScale * impact.SizeMultiplier;
            Vector3 surface = InFrontOfModel(camera, impact.Position, 3.8f);
            SetBillboard(surface, impact.Direction, camera.transform, .04f, .22f);
            float snap = size * Mathf.Lerp(.82f, 1.17f, spread) * (1f - Smooth(Mathf.InverseLerp(.18f, .74f, t)));
            Burst(Vector2.zero, snap, WithAlpha(Ink, fade), PunchFlashOutline, 0f);
            Burst(Vector2.zero, snap * .84f, WithAlpha(CollisionAccent, fade), PunchFlashOutline, 0f);
            Burst(Vector2.zero, snap * .48f, WithAlpha(settings.UseReducedFlashes ? CollisionAccent : CollisionCore, fade), StarOutline, 0f);
            Ring(size * Mathf.Lerp(.53f, 1.46f, spread), size * .075f * fade,
                WithAlpha(CollisionAccent, fade * .82f), broken: true);
            if (reducedEffects) return;
            for (int i = 0; i < 5; i++)
            {
                float angle = (i + .3f) * Mathf.PI * .4f;
                Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = ray * (size * Mathf.Lerp(.68f, 1.65f, spread));
                float spark = size * (i % 2 == 0 ? .24f : .14f) * fade;
                Burst(point, spark, WithAlpha(Ink, fade), StarOutline, angle - t);
                Burst(point, spark * .72f, WithAlpha(CollisionCore, fade), StarOutline, angle - t);
            }
        }

        private static Vector3 InFrontOfModel(UnityEngine.Camera camera, Vector3 position, float clearance)
        {
            Ray view = camera.ViewportPointToRay(camera.WorldToViewportPoint(position));
            float depth = Vector3.Dot(position - view.origin, view.direction);
            return position - view.direction * Mathf.Clamp(depth - .1f, 0f, clearance);
        }

        private void DrawLanding(Impact impact, UnityEngine.Camera camera)
        {
            float t = impact.Age / impact.Lifetime;
            float spread = MMTween.EaseOutCubic(t);
            float fade = 1f - t;
            SetBillboard(impact.Position, Vector3.zero, camera.transform, .08f);
            up *= .48f;
            for (int side = -1; side <= 1; side += 2)
            {
                var point = new Vector2(side * (.33f + .65f * spread), .18f + .24f * spread) * settings.ComicImpactScale;
                float radius = .28f * settings.ComicImpactScale * fade;
                Burst(point, radius, WithAlpha(Ink, fade * .8f), SmokeOutline, .2f * side);
                Burst(point, radius * .78f, WithAlpha(ObstacleGold, fade * .8f), SmokeOutline, .2f * side);
            }
        }

        private void DrawDefeat(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float spread = MMTween.EaseOutCubic(t);
            float fade = 1f - Smooth(Mathf.InverseLerp(.45f, 1f, t));
            float scale = settings.ComicImpactScale;
            SetBillboard(impact.Position, Vector3.zero, camera.transform, .12f);
            // An open crown of rising stars leaves the falling body visible in the middle.
            for (int lane = -1; lane <= 1; lane++)
            {
                if (reducedEffects && lane == 0) continue;
                var offset = new Vector2(lane * (.32f + spread * .93f),
                    .28f + spread * (lane == 0 ? 1.28f : .81f) - .38f * t * t) * scale;
                float size = (lane == 0 ? .29f : .21f) * scale * fade;
                float angle = lane * (.24f + .7f * t);
                Burst(offset, size, WithAlpha(Ink, fade), StarOutline, angle);
                Burst(offset, size * .72f, WithAlpha(ObstacleGold, fade), StarOutline, angle);
            }
        }

        private void DrawBlock(Impact impact, UnityEngine.Camera camera)
        {
            // Short metal sparks above the contact. No hit flash, debris, shake or damage ring.
            float t = impact.Age / impact.Lifetime;
            float fade = 1f - Smooth(Mathf.InverseLerp(.4f, 1f, t));
            float scale = settings.ComicImpactScale;
            SetBillboard(impact.Position + impact.Direction * .15f, Vector3.zero, camera.transform, .28f);
            for (int i = -1; i <= 1; i++)
            {
                Vector2 axis = new Vector2(i * .78f, i == 0 ? 1f : .63f);
                Vector2 point = axis * (scale * Mathf.Lerp(.65f, 1.15f, MMTween.EaseOutCubic(t)));
                Vector2 across = new Vector2(axis.y, -axis.x) * (.15f * scale);
                Vector2 along = axis * (scale * (.43f - .23f * t));
                Triangle(point - along, point + along + across, point + along - across, WithAlpha(Ink, fade));
                Triangle(point - along * .55f, point + along * .85f + across * .66f,
                    point + along * .85f - across * .66f, WithAlpha(CollisionCore, fade));
            }
        }

        private void DrawObstacle(Impact impact, UnityEngine.Camera camera, bool reducedEffects)
        {
            float t = impact.Age / impact.Lifetime;
            float travel = MMTween.EaseOutCubic(t);
            float fade = 1f - MMTween.EaseInOutCubic(Mathf.InverseLerp(.28f, 1f, t));
            float radius = settings.ComicImpactScale * Mathf.Lerp(.79f, 1.18f, impact.Intensity);
            Vector3 normal = impact.Direction.normalized;
            Color core = settings.UseReducedFlashes ? ObstacleGold : new Color(1f, .95f, .72f);
            if (!reducedEffects)
            {
                Vector3 alongWall = Vector3.Cross(Vector3.up, normal).normalized;
                right = root.InverseTransformVector(alongWall);
                up = root.InverseTransformVector(Vector3.Cross(normal, alongWall));
                centre = root.InverseTransformPoint(impact.Position + normal * .04f);
                Ring(radius * Mathf.Lerp(.27f, 1.22f, travel), radius * .10f * (1f - t), WithAlpha(ObstacleGold, fade * .8f));
            }

            // Pull the pop and debris away from the surface to keep them visible at grazing angles.
            SetBillboard(impact.Position + normal * Mathf.Lerp(.16f, .43f, travel), normal, camera.transform, 0f);
            float pop = radius * Mathf.Lerp(.72f, .35f, travel) * (1f - Smooth(Mathf.InverseLerp(.36f, .82f, t)));
            if (pop > .001f)
            {
                Burst(Vector2.zero, pop, WithAlpha(Ink, fade), BurstOutline, 0f);
                Burst(Vector2.zero, pop * .84f, WithAlpha(ObstacleAmber, fade), BurstOutline, 0f);
                Burst(Vector2.zero, pop * .46f, WithAlpha(core, fade), CoreOutline, .07f);
            }

            if (reducedEffects) return;
            for (int chip = -2; chip <= 2; chip++)
            {
                float angle = chip * .51f;
                var offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius * Mathf.Lerp(.22f, .99f, travel);
                float size = radius * (.12f - .019f * Mathf.Abs(chip)) * fade;
                Burst(offset, size, WithAlpha(Ink, fade), StarOutline, angle + t * 3f);
                Burst(offset, size * .72f, WithAlpha(ObstacleGold, fade), StarOutline, angle + t * 3f);
            }
        }

        private void DrawBlast(Impact impact, UnityEngine.Camera camera)
        {
            float t = impact.Age / BlastFlashDuration;
            float travel = MMTween.EaseOutCubic(t);
            float fade = 1f - MMTween.EaseInCubic(t);
            float radius = Mathf.Min(impact.BlastRadius * .65f, 2.2f * settings.ComicImpactScale);
            SetBillboard(impact.Position, Vector3.right, camera.transform, .1f);
            for (int i = 0; i < 5; i++)
            {
                float angle = (i + .4f) * Mathf.PI * .4f;
                Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 point = radial * radius * Mathf.Lerp(.21f, .69f, travel);
                float size = radius * Mathf.Lerp(.20f, .31f, travel);
                Color smoke = i % 2 == 0 ? new Color(.86f, .33f, .12f) : new Color(.45f, .18f, .19f);
                Burst(point, size, WithAlpha(smoke, fade * .85f), SmokeOutline, angle + t);
            }
        }

        private void DrawFlash(Impact impact, UnityEngine.Camera camera, float age, bool quietPunch = false)
        {
            bool collision = impact.Kind == CombatImpactKind.EnemyCollision;
            if (!impact.IsBlast && impact.Kind != CombatImpactKind.Punch && (!collision || impact.Intensity < .38f)) return;
            bool directPunch = IsDirectPunch(impact);
            float duration = impact.IsBlast ? BlastFlashDuration : collision ? .09f + .04f * impact.ChainAccent : PunchFlashDuration;
            if (age >= duration) return;

            float peak = impact.IsBlast ? .072f : collision ? .025f : .070f;
            float fade = 1f - Smooth(Mathf.InverseLerp(peak * .77f, duration, age));
            float width = impact.IsBlast ? Mathf.Clamp(impact.BlastRadius * .32f, .78f, 1.7f)
                : collision ? Mathf.Lerp(.31f, .49f, impact.Intensity) * (1f + .28f * impact.ChainAccent)
                : .76f * Mathf.Lerp(.8f, 1.12f, impact.Intensity);
            width *= (settings.ComicImpactScale / FlashReferenceScale) * Mathf.Lerp(.86f, 1.16f, age / duration);
            float gain = collision ? Mathf.Lerp(.38f, .56f, impact.Intensity) : 1f;
            Vector3 position = directPunch && punchKnuckle != null ? punchKnuckle.position : impact.Position;
            if (collision) position += Vector3.up * .18f;
            else if (directPunch && punchKnuckle == null) position += Vector3.up * PunchFlashLift;
            if (directPunch)
            {
                if (camera.WorldToViewportPoint(position).z <= 0f) return;
#if UNITY_EDITOR
                Vector3 anchor = position;
                float baseWidth = width;
#endif
                width = PunchWidth(width, settings.PunchFlashSize, settings.PunchFlashPadding);
                position = ProjectPunchFlash(camera, position, settings.PlayerCanObscurePunchFlash, ref width);
#if UNITY_EDITOR
                if (PreviewRanges != null) previewPunchFlash = (anchor, baseWidth, width);
#endif
            }
            SetBillboard(position, impact.Direction, camera.transform, directPunch ? 0f : .18f,
                impact.IsBlast ? 12f * Mathf.Deg2Rad : 0f);

            // Concentrate the extra light at contact. Leave the outline and opacity curve alone.
            float centerGain = gain, innerGain = gain;
            if (GameplayGraphics.HdrHighlights && !quietPunch)
            {
                float boost = impact.IsBlast ? .48f : collision ? Mathf.Lerp(.10f, .25f, impact.ChainAccent) : .6f;
                float snap = boost * (1f - Smooth(Mathf.Clamp01(age / peak)));
                centerGain *= 1f + snap;
                innerGain *= 1f + .38f * snap;
            }
            Color centerColor = WithAlpha((collision ? CollisionFlashCentre : FlashCentre) * centerGain, fade);
            Color inner = WithAlpha((collision ? CollisionFlashInner : FlashInner) * innerGain, fade);
            Color edge = WithAlpha((impact.IsBlast ? BlastFlashEdge : collision ? CollisionFlashEdge : PunchFlashEdge) * gain, fade);
            if (quietPunch)
            {
                centerColor = WithAlpha(ObstacleGold, fade);
                inner = WithAlpha(ObstacleGold, fade);
                edge = WithAlpha(ObstacleAmber, fade);
            }
            Color fringe = WithAlpha(edge, 0f);
            var outline = impact.IsBlast ? BlastFlashOutline : PunchFlashOutline;
            var scale = impact.IsBlast ? Vector3.one : BeginPart(Part.Flash, outline.Length * 15);
            Vector2 size = new Vector2(width * scale.x, width * (impact.IsBlast ? .82f : .62f) * scale.y);
            centerColor.a *= scale.z;
            inner.a *= scale.z;
            edge.a *= scale.z;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = Vector2.Scale(outline[i], size), b = Vector2.Scale(outline[(i + 1) % outline.Length], size);
                Triangle(Vector2.zero, a * .48f, b * .48f, centerColor, inner, inner);
                Triangle(a * .48f, a * .95f, b * .48f, inner, edge, inner);
                Triangle(b * .48f, a * .95f, b * .95f, inner, edge, edge);
                Triangle(a * .95f, a * 1.1f, b * .95f, edge, fringe, edge);
                Triangle(b * .95f, a * 1.1f, b * 1.1f, edge, fringe, fringe);
            }
        }

        private static bool IsDirectPunch(Impact impact) =>
            !impact.IsBlast && impact.Kind == CombatImpactKind.Punch;

        internal static float PunchFlashDepth(UnityEngine.Camera camera) => camera.nearClipPlane + .005f;

        private static float PunchWidth(float width, float size, float padding) =>
            Mathf.Max(.08f, width * Mathf.Clamp(size, CombatFeedbackSettings.MinPunchFlashSize,
                CombatFeedbackSettings.MaxPunchFlashSize) + padding);

        private static Vector3 ProjectPunchFlash(UnityEngine.Camera camera, Vector3 position,
            bool playerCanObscure, ref float width)
        {
            if (playerCanObscure) return position;
            // Preserve the fist's screen position and the silhouette's apparent size.
            Vector3 screen = camera.WorldToViewportPoint(position);
            float depth = PunchFlashDepth(camera);
            if (!camera.orthographic) width *= depth / Mathf.Max(depth, screen.z);
            screen.z = depth;
            return camera.ViewportToWorldPoint(screen);
        }

        internal static Vector3 PunchFlashOffset(UnityEngine.Camera camera, Vector3 position, Vector3 head, Vector3 hips)
        {
            Vector3 flash = position + Vector3.up * PunchFlashLift;
            Vector3 point = camera.WorldToViewportPoint(flash);
            Vector3 topOfTorso = camera.WorldToViewportPoint(head);
            Vector3 bottomOfTorso = camera.WorldToViewportPoint(hips);
            float torsoDepth = Mathf.Min(topOfTorso.z, bottomOfTorso.z);
            if (torsoDepth <= camera.nearClipPlane || point.z < torsoDepth - .3f) return Vector3.zero;

            // A compact envelope around the live pose avoids the oversized skin-culling bounds.
            Vector3 torso = (head + hips) * .5f;
            float shoulderRadius = Vector3.Distance(head, hips) * .6f;
            float centerX = camera.WorldToViewportPoint(torso).x;
            float shoulderX = camera.WorldToViewportPoint(torso + camera.transform.right * shoulderRadius).x;
            float halfWidth = Mathf.Abs(shoulderX - centerX) + .025f / camera.aspect;
            float left = Mathf.Min(topOfTorso.x, bottomOfTorso.x) - halfWidth;
            float right = Mathf.Max(topOfTorso.x, bottomOfTorso.x) + halfWidth;
            float top = Mathf.Max(topOfTorso.y, bottomOfTorso.y) + .045f;
            float bottom = Mathf.Min(topOfTorso.y, bottomOfTorso.y) - .045f;
            if (point.x < left || point.x > right || point.y < bottom || point.y > top) return Vector3.zero;

            float side = point.x < centerX ? left : right;
            if (Mathf.Abs(side - point.x) * camera.aspect < top - point.y) point.x = side;
            else point.y = top;
            return camera.ViewportToWorldPoint(point) - flash;
        }

        private void SetBillboard(Vector3 position, Vector3 direction, Transform camera, float depthOffset, float rotation = 0f)
        {
            Vector3 screenRight = camera.right, screenUp = camera.up;
            float angle = rotation + Mathf.Atan2(Vector3.Dot(direction, screenUp), Vector3.Dot(direction, screenRight));
            float sine = Mathf.Sin(angle), cosine = Mathf.Cos(angle);
            right = root.InverseTransformVector(screenRight * cosine + screenUp * sine);
            up = root.InverseTransformVector(-screenRight * sine + screenUp * cosine);
            centre = root.InverseTransformPoint(position - camera.forward * depthOffset);
        }

        private void Burst(Vector2 origin, float radius, Color color, Vector2[] outline, float angle)
        {
            Vector3 scale = outline == BurstOutline || outline == CoreOutline || outline == StarOutline
                ? BeginPart(outline == StarOutline ? Part.Star : Part.Burst, outline.Length * 3) : Vector3.one;
            color.a *= scale.z;
            Vector3 originalRight = right, originalUp = up;
            right *= scale.x;
            up *= scale.y;
            int edges = outline.Length;
            float sine = Mathf.Sin(angle) * radius, cosine = Mathf.Cos(angle) * radius;
            for (int i = 0; i < edges; i++)
            {
                Vector2 v = outline[i], w = outline[(i + 1) % edges];
                Vector2 a = new Vector2(v.x * cosine - v.y * sine, v.x * sine + v.y * cosine);
                Vector2 b = new Vector2(w.x * cosine - w.y * sine, w.x * sine + w.y * cosine);
                Triangle(origin, origin + a, origin + b, color);
            }
            right = originalRight;
            up = originalUp;
        }

        private static Vector2[] MakeOutline(int tips, float inset, float variation = 0f)
        {
            var points = new Vector2[tips * 2];
            for (int i = 0; i < points.Length; i++)
            {
                float a = i * 2f * Mathf.PI / points.Length;
                float r = (i & 1) == 0 ? 1f : inset;
                if (tips == 10) r *= 1f + .12f * Mathf.Sin(i * 2.7f);
                r *= 1f + variation * Mathf.Cos(i * 2.41f);
                points[i] = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }
            return points;
        }

        private void Ring(float radius, float width, Color color, bool broken = false)
        {
            const int segments = 24;
            for (int i = 0; i < segments; i++)
            {
                if (broken && i % 8 >= 6) continue;
                Vector2 v = RingOutline[i], w = RingOutline[(i + 1) % segments];
                Triangle(v * (radius - width), v * radius, w * radius, color);
                Triangle(v * (radius - width), w * radius, w * (radius - width), color);
            }
        }

        private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
        {
            Triangle(a, b, c, color, color, color);
        }

        private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
        {
            Vertex(a, ca); Vertex(b, cb); Vertex(c, cc);
        }
        private void Vertex(Vector2 point, Color color)
        {
            vertices[count] = centre + right * point.x + up * point.y;
            colors[count++] = color;
        }
        private static float Smooth(float t) => t * t * (3f - 2f * t);
        private static Color WithAlpha(Color color, float alpha) { color.a = alpha; return color; }

        public void Clear(bool preserveClearEffects = false)
        {
            ActiveCount = 0;
            for (int i = 0; i < impacts.Length; i++)
            {
                if (preserveClearEffects && impacts[i].Active && impacts[i].PreserveDuringClear) ActiveCount++;
                else impacts[i] = default;
            }
            if (renderer != null) renderer.enabled = false;
            if (mesh != null) mesh.Clear(false);
        }
        public void Dispose()
        {
            Clear();
            if (Application.isPlaying)
            {
                Object.Destroy(mesh);
                if (root != null) Object.Destroy(root.gameObject);
            }
            else
            {
                Object.DestroyImmediate(mesh);
                if (root != null) Object.DestroyImmediate(root.gameObject);
            }
        }
    }
}
