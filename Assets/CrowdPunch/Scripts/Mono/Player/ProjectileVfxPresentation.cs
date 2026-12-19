using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Presentation;
using MoreMountains.Tools;
using UnityEngine;
using UnityEngine.Rendering;

namespace CrowdPunch.Mono.Player
{
    [RequireComponent(typeof(PlayerEcsBridge))]
    public sealed class ProjectileVfxPresentation : MonoBehaviour
    {
        private sealed class Slot
        {
            public ParticleSystem Flight;
            public MeshRenderer Spike;
            public ProjectileRibbon Trail;
            public MeshRenderer Core;
            public ProjectileVisualKind Kind;
            public ulong Key;
            public uint Sequence;
            public Color FlightTint;
            public bool Active, Seen, Overflow;
        }
        private Slot[] slots;
        private CombatVfxLibrary library;
        private readonly Dictionary<ulong, Slot> assigned = new Dictionary<ulong, Slot>();
        private readonly List<ProjectileVisualSample> waitingForSlot = new();
        private readonly List<Slot> overflowSlots = new();
        private readonly Stack<Slot> freeSpikeSlots = new();
        private readonly Stack<Slot> freeSeedSlots = new();
        private Dictionary<ProjectileVisualKind, ParticleBurstPool> bursts;
        private Transform root;
        private Mesh spikeMesh, seedMesh;
        private float seedScalePerMetre;
        private Material spikeMaterial;
        private MaterialPropertyBlock spikeTint;
        private readonly Dictionary<Hash128, Texture2D> spikeGradients = new();
        private PlayerEcsBridge bridge;
        private MushroomLanePresentation mushroomLanes;
        private ProjectileHaloPresentation projectileHalos;
        private Material mushroomCore;
        private MaterialPropertyBlock tint;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int HighlightColor = Shader.PropertyToID("_HighlightColor");
        private static readonly int Glow = Shader.PropertyToID("_Glow");
        internal static readonly Color NormalMushroomBeamColor = new(.69838f, 0f, 1f);
        private static readonly Color NormalSporellaSeedColor = new(.69838f, 0f, 1f);
        private const float LaunchAccentSeconds = .14f;
        private const float ReturnAccentSeconds = .18f;
        private uint restart;
        private bool reducedEffects;
        private float rangedWidth = 1f;
        internal static float RibbonWidth(float weight) => 1 + .56f * weight;
        private double trailTime;
        internal int ActiveFlightCount => assigned.Count;
        internal int FlightCapacity => slots?.Length ?? 0;

#if UNITY_EDITOR
        internal float PreviewRibbonWidth => rangedWidth;
        internal void CollectPreviewRibbons(List<LineRenderer> ribbons)
        {
            if (slots == null) return;
            foreach (var slot in slots)
                if (slot.Kind == ProjectileVisualKind.Ranged && slot.Trail != null)
                    ribbons.Add(slot.Trail.PreviewLine);
        }
#endif

        private void OnEnable()
        {
            bridge = GetComponent<PlayerEcsBridge>();
            EnsurePool();
            bridge.ProjectileVisualsBegan += Begin;
            bridge.ProjectileVisualReceived += Show;
            bridge.ProjectileVisualsEnded += End;
            bridge.ProjectileBurstReceived += Burst;
            restart = GameRestartRegistry.Sequence;
        }
        private void EnsurePool()
        {
            if (slots != null) return;
            if (root != null) Destroy(root.gameObject);
            library = Resources.Load<CombatVfxLibrary>("CombatVfxLibrary");
            if (library == null) return;
            root = new GameObject("Arcane projectile VFX pool").transform;
            var prefabs = new[] { library.RangedFlight, library.BossFlight, library.SnakeFlight, library.RangedCharge, null };
            int[] counts = { Mathf.Clamp(library.RangedCapacity, 1, 128), Mathf.Clamp(library.BossCapacity, 1, 64),
                Mathf.Clamp(library.SnakeCapacity, 1, 64), Mathf.Clamp(library.RangedCapacity, 1, 128), 32 };
            const int spikeCapacity = 96;
            const int spikeSplashCapacity = 24; // Two full twelve-shot volleys can land together.
            slots = new Slot[counts[0] + counts[1] + counts[2] + counts[3] + counts[4] + spikeCapacity];
            mushroomLanes = new MushroomLanePresentation(root);
            var projectileGlow = Resources.Load<Shader>("Shaders/ProjectileGlow");
            if (projectileGlow != null) projectileHalos = new ProjectileHaloPresentation(root, projectileGlow);
            mushroomCore = new Material(Resources.Load<Shader>("Shaders/MushroomProjectile"));
            tint = new MaterialPropertyBlock();
            var snakeEmission = new MaterialPropertyBlock();
            snakeEmission.SetFloat(Glow, 2.4f);
            int index = 0;
            for (int kind = 0; kind < counts.Length; kind++)
            for (int i = 0; i < counts[kind]; i++)
            {
                var slot = new Slot { Kind = kind == 4 ? ProjectileVisualKind.SporellaEnemy : (ProjectileVisualKind)kind };
                if (prefabs[kind] != null)
                {
                    slot.Flight = Instantiate(prefabs[kind], root);
                    slot.Flight.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    if (slot.Kind == ProjectileVisualKind.Snake)
                        slot.Flight.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(snakeEmission);
                }
                if (kind < 2)
                    slot.Trail = new ProjectileRibbon(root, kind == 0 ? "Arcane comet streak" : "Archmage orb streak",
                        kind == 0 ? library.ArcaneTrail : library.BossTrail, kind == 0 ? .25f : .32f,
                        blendIntoOrb: slot.Kind == ProjectileVisualKind.Boss);
                slots[index++] = slot;
            }
            for (int i = 0; i < spikeCapacity; i++) slots[index++] = new Slot { Kind = ProjectileVisualKind.AlienSpike };
            bursts = new Dictionary<ProjectileVisualKind, ParticleBurstPool>
            {
                { ProjectileVisualKind.Ranged, new ParticleBurstPool(root, library.RangedImpact, library.BurstCapacity) },
                { ProjectileVisualKind.Boss, new ParticleBurstPool(root, library.BossImpact, library.BurstCapacity, true) },
                { ProjectileVisualKind.Snake, new ParticleBurstPool(root, library.SnakeSever, library.BurstCapacity) },
                { ProjectileVisualKind.AlienSpike, new ParticleBurstPool(root, library.AlienSpikeImpact,
                    Mathf.Max(library.BurstCapacity, spikeSplashCapacity), true, perFrameLimit: spikeSplashCapacity) },
                { ProjectileVisualKind.MushroomBeam, new ParticleBurstPool(root, library.MushroomBeamImpact, library.BurstCapacity, true) },
                { ProjectileVisualKind.SporellaEnemy, new ParticleBurstPool(root, library.SporellaImpact, library.BurstCapacity, true) }
            };
        }
        private void CreateSeedCore(Slot slot)
        {
            if (seedMesh == null)
            {
                seedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
                seedScalePerMetre = 1f / seedMesh.bounds.size.z;
            }
            var sphere = new GameObject("Sporella shot core");
            sphere.transform.SetParent(root, false);
            sphere.AddComponent<MeshFilter>().sharedMesh = seedMesh;
            slot.Core = sphere.AddComponent<MeshRenderer>();
            slot.Core.sharedMaterial = mushroomCore;
            slot.Core.shadowCastingMode = ShadowCastingMode.Off;
            slot.Core.enabled = false;
        }

        private MeshRenderer CreateSpikeRenderer()
        {
            spikeTint ??= new MaterialPropertyBlock();
            if (spikeMesh == null) spikeMesh = CreateSpikeMesh();
            if (spikeMaterial == null)
                spikeMaterial = new Material(Resources.Load<Shader>("Shaders/AlienSpikeProjectile")) { name = "Alien Spike Projectile" };
            var spike = new GameObject("Alien spike projectile");
            spike.transform.SetParent(root, false);
            spike.AddComponent<MeshFilter>().sharedMesh = spikeMesh;
            var renderer = spike.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.sharedMaterial = spikeMaterial;
            return renderer;
        }

        private static Mesh CreateSpikeMesh()
        {
            var mesh = new Mesh { name = "Alien Spike Tip" };
            mesh.vertices = new[] { new Vector3(0, 0, .9f), new Vector3(0, 0, -.65f),
                new Vector3(.45f, 0, -.25f), new Vector3(0, .45f, -.25f),
                new Vector3(-.45f, 0, -.25f), new Vector3(0, -.45f, -.25f) };
            mesh.triangles = new[] { 0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5,
                1, 2, 3, 1, 3, 4, 1, 4, 5, 1, 5, 2 };
            const float shoulder = (0.9f + 0.25f) / (0.9f + 0.65f);
            mesh.uv = new[] { Vector2.zero, Vector2.right, new Vector2(shoulder, 0),
                new Vector2(shoulder, 0), new Vector2(shoulder, 0), new Vector2(shoulder, 0) };
            mesh.RecalculateNormals();
            return mesh;
        }

        private Texture2D SpikeGradient(in ProjectileVisualSample sample)
        {
            if (!sample.SpikeColorGradient.IsCreated) return Texture2D.whiteTexture;
            ref var ramp = ref sample.SpikeColorGradient.Value;
            if (spikeGradients.TryGetValue(ramp.Hash, out var texture)) return texture;

            texture = new Texture2D(ramp.Colors.Length, 1, TextureFormat.RGBA32, false)
            {
                name = "Alien Spike Color Gradient", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            var pixels = texture.GetRawTextureData<Color32>();
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = UnpackSpikeColor(ramp.Colors[i]);
            }
            texture.Apply(false, true);
            spikeGradients.Add(ramp.Hash, texture);
            return texture;
        }

        private static Color32 UnpackSpikeColor(uint color)
            => new((byte)color, (byte)(color >> 8), (byte)(color >> 16), 255);

        private static Color AuthoredFlightTint(in ProjectileVisualSample sample) => sample.Kind switch
        {
            ProjectileVisualKind.AlienSpike when sample.SpikeColorGradient.IsCreated
                => UnpackSpikeColor(sample.SpikeColorGradient.Value.Colors[0]),
            ProjectileVisualKind.SporellaEnemy => NormalSporellaSeedColor,
            ProjectileVisualKind.Boss => (Color)(Vector4)ChickenPresentationSystem.OrbColor,
            ProjectileVisualKind.Ranged => new Color(.3f, .92f, 1f),
            _ => Color.white
        };

        private void Begin()
        {
            waitingForSlot.Clear();
            trailTime = Time.timeAsDouble;
            reducedEffects = PlayerPreferences.Enabled(PlayerPreference.ReducedEffects);
            rangedWidth = RibbonWidth(bridge.FeedbackSettings != null ? bridge.FeedbackSettings.CartoonWeight : 0f);
            projectileHalos?.Begin(reducedEffects ? null : UnityEngine.Camera.main?.transform);
            mushroomLanes?.Begin();
            if (slots != null) foreach (var slot in slots) slot.Seen = false;
            foreach (var slot in overflowSlots) slot.Seen = false;
        }

        private void Show(ProjectileVisualSample sample) => Show(sample, deferIfFull: true);

        private void Show(ProjectileVisualSample sample, bool deferIfFull)
        {
            if (slots == null || FeedbackTimeController.IsSuspended) return;
            if (sample.Kind == ProjectileVisualKind.MushroomLane)
            {
                mushroomLanes.Add(sample);
                return;
            }
            if (sample.Kind == ProjectileVisualKind.MushroomBeam)
            {
                Color color = sample.Redirected
                    ? CombatOwnershipTint.PlayerProjectileColor(library) : NormalMushroomBeamColor;
                mushroomLanes.AddBeam(sample, color, reducedEffects);
                return;
            }
            bool fresh = !assigned.TryGetValue(sample.Key, out var slot);
            if (fresh)
            {
                foreach (var candidate in slots)
                    if (!candidate.Active && candidate.Kind == sample.Kind) { slot = candidate; break; }
                if (slot == null)
                {
                    if (deferIfFull)
                    {
                        waitingForSlot.Add(sample);
                        return;
                    }
                    if (sample.Kind is not (ProjectileVisualKind.AlienSpike or ProjectileVisualKind.SporellaEnemy))
                        return;
                    slot = RentOverflowSlot(sample.Kind);
                }
                slot.Active = true; slot.Key = sample.Key; slot.Sequence = sample.Sequence;
                assigned.Add(sample.Key, slot);
            }
            bool newLaunch = fresh || slot.Sequence != sample.Sequence;
            slot.Sequence = sample.Sequence; slot.Seen = true;
            float projectileDiameter = Mathf.Max(0f, sample.Radius * 2f);
            float diameter = Mathf.Max(.15f, projectileDiameter);
            if (sample.Kind == ProjectileVisualKind.SporellaEnemy && slot.Core == null)
            {
                CreateSeedCore(slot);
                slot.Trail = new ProjectileRibbon(root, "Sporella shot streak", library.BossTrail, .12f);
            }
            bool spike = sample.Kind == ProjectileVisualKind.AlienSpike;
            if (spike && slot.Spike == null)
            {
                slot.Spike = CreateSpikeRenderer();
                slot.Trail = new ProjectileRibbon(root, "Alien spike streak", library.BossTrail, .24f);
            }
            // Simulated launch age keeps an in-flight shot from pulsing again after pause or pool reuse.
            float accentDuration = sample.Redirected ? ReturnAccentSeconds : LaunchAccentSeconds;
            float accentProgress = Mathf.Clamp01(sample.LaunchAge / accentDuration);
            float accent = !reducedEffects && accentProgress < 1f
                ? (1f - MMTween.EaseOutQuadratic(accentProgress)) * (sample.Redirected ? .44f : .24f)
                : 0f;
            Quaternion rotation = Quaternion.LookRotation(
                sample.Velocity.sqrMagnitude > .001f ? sample.Velocity : Vector3.forward);
            Color flightTint = sample.CoreTint ?? (sample.Redirected
                ? CombatOwnershipTint.PlayerProjectileColor(library) : AuthoredFlightTint(sample));
            bool tintChanged = slot.FlightTint != flightTint;
            slot.FlightTint = flightTint;
            if (slot.Core != null)
            {
                slot.Core.transform.SetPositionAndRotation(sample.Position, rotation);
                slot.Core.transform.localScale = new Vector3(.85f, .85f, 1f) * (projectileDiameter * seedScalePerMetre);
                tint.SetColor(BaseColor, flightTint);
                tint.SetColor(HighlightColor, Color.Lerp(flightTint, Color.white, .65f));
                slot.Core.SetPropertyBlock(tint);
                slot.Core.enabled = true;
            }
            if (sample.Kind == ProjectileVisualKind.RangedCharge)
            {
                float progress = Mathf.SmoothStep(0, 1, sample.ChargeProgress);
                // Gather, draw in for the last beat, then snap to full size at release.
                float gather = Mathf.Lerp(.25f, 1.15f, progress);
                float anticipation = Mathf.Sin(Mathf.InverseLerp(.65f, 1f, progress) * Mathf.PI);
                diameter *= gather * (reducedEffects ? 1f : 1f - .28f * anticipation);
            }
            if (spike)
            {
                slot.Spike.enabled = true;
                slot.Spike.transform.SetPositionAndRotation(sample.Position, rotation);
                float side = 1f - accent * .30f;
                slot.Spike.transform.localScale = new Vector3(side, side, 1f + accent) * (diameter * 1.45f);
                if (newLaunch || tintChanged)
                {
                    spikeTint.SetColor(BaseColor, sample.Redirected ? flightTint : Color.white);
                    spikeTint.SetFloat("_PlayerOwned", sample.Redirected ? 1f : 0f);
                    spikeTint.SetTexture("_Gradient", SpikeGradient(sample));
                    slot.Spike.SetPropertyBlock(spikeTint);
                }
            }
            if (slot.Flight != null)
            {
                slot.Flight.transform.SetPositionAndRotation(sample.Position, rotation);
                bool comet = sample.Kind is ProjectileVisualKind.Ranged or ProjectileVisualKind.Boss;
                slot.Flight.transform.localScale = comet
                    ? new Vector3(1f - accent * .25f, 1f - accent * .25f, 1f + accent) * diameter
                    : Vector3.one * diameter;
                if (sample.Kind == ProjectileVisualKind.Boss && (newLaunch || tintChanged))
                {
                    var particles = slot.Flight.main;
                    var emberTint = new Color(flightTint.r, flightTint.g, flightTint.b, .7f);
                    particles.startColor = sample.Redirected
                        ? new ParticleSystem.MinMaxGradient(emberTint) : library.BossFlight.main.startColor;
                }
                if (newLaunch)
                {
                    slot.Flight.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    slot.Flight.Play(true);
                }
            }
            if (slot.Trail != null)
            {
                Color color = flightTint;
                color.a = .94f;
                float width = sample.Kind == ProjectileVisualKind.Ranged ? projectileDiameter * rangedWidth : projectileDiameter;
                slot.Trail.Show(sample.Position, trailTime, width, color, newLaunch);
                bool bossOrb = sample.Kind == ProjectileVisualKind.Boss;
                if (!reducedEffects || bossOrb)
                {
                    color.a = bossOrb ? (reducedEffects ? .22f : .34f) : .43f;
                    float haloRadius = slot.Core != null ? sample.Radius * 1.18f : diameter * (spike ? 1.26f : 1.12f);
                    projectileHalos?.Add(sample.Position, haloRadius * (1f + .4f * accent), color);
                }
            }
            if (fresh && sample.Kind == ProjectileVisualKind.Snake)
                Burst(sample.Kind, sample.Position, sample.Velocity, .7f);
            if (newLaunch && sample.Kind == ProjectileVisualKind.Boss && sample.Redirected
                && sample.LaunchAge < ReturnAccentSeconds && !reducedEffects)
                Burst(sample.Kind, sample.Position, sample.Velocity, .9f, EnemyLaunchOwner.Player);
        }

        private Slot RentOverflowSlot(ProjectileVisualKind kind)
        {
            var free = kind == ProjectileVisualKind.AlienSpike ? freeSpikeSlots : freeSeedSlots;
            if (free.Count > 0) return free.Pop();
            var slot = new Slot { Kind = kind, Overflow = true };
            overflowSlots.Add(slot);
            return slot;
        }

        private void End()
        {
            if (slots != null)
            {
                foreach (var slot in slots) ReleaseUnseen(slot);
                foreach (var slot in overflowSlots) ReleaseUnseen(slot);
                // A new shot can take a slot released by a shot that disappeared this frame.
                foreach (var sample in waitingForSlot) Show(sample, deferIfFull: false);
                waitingForSlot.Clear();
            }
            mushroomLanes?.End();
            projectileHalos?.End();
        }

        private void ReleaseUnseen(Slot slot)
        {
            if (!slot.Active || slot.Seen) return;
            assigned.Remove(slot.Key);
            slot.Active = false;
            if (slot.Spike != null) slot.Spike.enabled = false;
            if (slot.Flight != null) slot.Flight.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (slot.Core != null) slot.Core.enabled = false;
            slot.Trail?.Clear();
            if (slot.Overflow)
                (slot.Kind == ProjectileVisualKind.AlienSpike ? freeSpikeSlots : freeSeedSlots).Push(slot);
        }
        private void Burst(ProjectileVisualKind kind, Vector3 position, Vector3 direction, float scale,
            EnemyLaunchOwner owner = EnemyLaunchOwner.None)
        {
            if (kind == ProjectileVisualKind.SporellaPlayer) kind = ProjectileVisualKind.SporellaEnemy;
            if (!isActiveAndEnabled || FeedbackTimeController.IsSuspended || bursts == null
                || !bursts.TryGetValue(kind, out var pool)) return;

            if (kind is ProjectileVisualKind.AlienSpike or ProjectileVisualKind.SporellaEnemy)
                position += direction.normalized * .08f; // Keep the splash ring in front of the struck surface.
            Color accent = CombatOwnershipTint.AttackAccent(owner, library);
            pool.Show(position, direction, scale, accent.a > 0f ? accent : null);
        }
        private void Update()
        {
            if (restart == GameRestartRegistry.Sequence && !FeedbackTimeController.IsSuspended) return;
            restart = GameRestartRegistry.Sequence; Clear();
        }
        public void Clear()
        {
            Begin(); End();
            if (bursts != null) foreach (var pool in bursts.Values) pool.Clear();
        }
        private void OnDisable()
        {
            if (bridge != null)
            {
                bridge.ProjectileVisualsBegan -= Begin; bridge.ProjectileVisualReceived -= Show;
                bridge.ProjectileVisualsEnded -= End; bridge.ProjectileBurstReceived -= Burst;
            }
            Clear();
        }
        private void OnDestroy()
        {
            mushroomLanes?.Dispose();
            projectileHalos?.Dispose();
            foreach (var gradient in spikeGradients.Values)
            {
                if (Application.isPlaying) Destroy(gradient);
                else DestroyImmediate(gradient);
            }
            if (Application.isPlaying)
            {
                if (root != null) Destroy(root.gameObject);
                if (spikeMesh != null) Destroy(spikeMesh);
                if (spikeMaterial != null) Destroy(spikeMaterial);
                if (mushroomCore != null) Destroy(mushroomCore);
            }
            else
            {
                if (root != null) DestroyImmediate(root.gameObject);
                if (spikeMesh != null) DestroyImmediate(spikeMesh);
                if (spikeMaterial != null) DestroyImmediate(spikeMaterial);
                if (mushroomCore != null) DestroyImmediate(mushroomCore);
            }
        }
    }
}
