using System.Linq;
using CrowdPunch.Configuration;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class CombatVfxTests
    {
        [TestCase("Assets/CrowdPunch/Prefabs/RangedProjectile.prefab")]
        [TestCase("Assets/CrowdPunch/Data/ChickenBoss/ChickenProjectile.prefab")]
        public void Vision005ProjectileMaterialsRetainHdrEmissionOnImport(string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var core = prefab.GetComponent<MeshRenderer>().sharedMaterial;
            Assert.That(core.IsKeywordEnabled("_PROJECTILE_EMISSION"), Is.True);
            Assert.That(core.GetColor("_EmissionColor").maxColorComponent, Is.GreaterThan(1f));
            Assert.That(core.globalIlluminationFlags, Is.EqualTo(MaterialGlobalIlluminationFlags.None));
        }

        [Test]
        public void Enemy007DasherBridgeUsesSameRollForBothDashesAndAddsOwnership()
        {
            using var world = new World("Dasher effect phases");
            var em = world.EntityManager;
            var go = new GameObject("Dasher effect bridge");
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var bridge = go.AddComponent<PlayerEcsBridge>(); bridge.FeedbackSettings = settings;
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            int samples = 0; float progress = -1;
            bool playerOwned = false;
            float rollSpeed = 0, rollIntensity = 0;
            bridge.DasherTelegraphReceived += (_, __, ___, value, owned) => { samples++; progress = value; playerOwned = owned; };
            bridge.DasherRollReceived += (_, __, speed, intensity) => { rollSpeed = speed; rollIntensity = intensity; };
            try
            {
                var enemy = em.CreateEntity(typeof(Enemy), typeof(DasherState), typeof(DasherSettings),
                    typeof(EnemyLaunchState), typeof(LocalTransform), typeof(RespawnRequest));
                em.SetComponentEnabled<RespawnRequest>(enemy, false);
                em.SetComponentData(enemy, LocalTransform.Identity);
                em.SetComponentData(enemy, new DasherSettings { TelegraphDuration = 2 });
                var system = world.GetOrCreateSystem<DasherTelegraphBridgeSystem>();
                foreach (var phase in new[] { DasherPhase.Preparing, DasherPhase.Dashing, DasherPhase.Recovering })
                {
                    em.SetComponentData(enemy, new DasherState { Phase = phase, SecondsRemaining = 1, LockedDirection = math.forward() });
                    system.Update(world.Unmanaged);
                    if (phase == DasherPhase.Preparing) { Assert.That(samples, Is.EqualTo(1)); Assert.That(progress, Is.EqualTo(.5f)); }
                    else if (phase == DasherPhase.Dashing) { Assert.That(samples, Is.EqualTo(2)); Assert.That(progress, Is.EqualTo(1)); }
                    else Assert.That(samples, Is.EqualTo(2));
                }
                em.SetComponentData(enemy, new DasherState { Phase = DasherPhase.Dashing });
                em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched });
                system.Update(world.Unmanaged);
                Assert.That(samples, Is.EqualTo(2), "Shared launch effects take over on interruption.");
                Assert.That(rollSpeed, Is.EqualTo(1));
                em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched, Owner = EnemyLaunchOwner.Player });
                system.Update(world.Unmanaged);
                Assert.That(samples, Is.EqualTo(3));
                Assert.That(playerOwned, Is.True);
                Assert.That(progress, Is.EqualTo(1));
                Assert.That(rollSpeed, Is.EqualTo(3));
                Assert.That(rollIntensity, Is.EqualTo(1));
                em.SetComponentData(enemy, new DasherState { Phase = DasherPhase.Recovering });
                system.Update(world.Unmanaged);
                Assert.That(samples, Is.EqualTo(3));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(go); Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Info004DasherCartoonEffectsRampFollowDashAndClearBeforePoolReuse()
        {
            var settings = Object.Instantiate(Resources.Load<CombatFeedbackSettings>("CombatFeedbackSettings"));
            settings.ParticlePoolSizePerEffect = 1;
            var go = new GameObject("Dasher particles test");
            try
            {
                Assert.That(settings.DasherTelegraphParticles, Is.Not.Null);
                var pool = new DasherTelegraphParticlePool(go.transform, settings, null);
                pool.Begin(); pool.Show(1, Vector3.up, Vector3.forward, 0); pool.End();
                var effect = go.GetComponentInChildren<ParticleSystem>();
                var layers = effect.GetComponentsInChildren<ParticleSystem>();
                Assert.That(layers.Length, Is.EqualTo(2));
                float initialRate = effect.emission.rateOverTimeMultiplier;
                Color original = layers[1].main.startColor.color;
                pool.Begin(); pool.Show(1, new Vector3(4, 1, 2), Vector3.right, 1, playerOwned: true); pool.End();
                Color owned = layers[1].main.startColor.color;
                Assert.That(owned, Is.Not.EqualTo(original));
                Assert.That(owned.a, Is.EqualTo(original.a));
                Assert.That(effect.emission.rateOverTimeMultiplier, Is.GreaterThan(initialRate));
                Assert.That(Vector3.Distance(effect.transform.position, new Vector3(4, .1f, 2)), Is.LessThan(.0001f));
                Assert.That(effect.transform.localScale, Is.EqualTo(Vector3.one));
                foreach (var layer in layers)
                {
                    Assert.That(layer.isPlaying, Is.True);
                    Assert.That(layer.main.loop, Is.True);
                    Assert.That(layer.main.maxParticles, Is.LessThanOrEqualTo(24));
                    Assert.That(layer.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World));
                    Assert.That(layer.GetComponent<ParticleSystemRenderer>().sharedMaterial, Is.Not.Null);
                }
                pool.Begin(); pool.End();
                Assert.That(effect.IsAlive(true), Is.False, "Recovery or interruption clears every layer.");
                pool.Begin(); pool.Show(2, Vector3.up, Vector3.forward, 0); pool.End();
                Assert.That(go.transform.childCount, Is.EqualTo(1));
                Assert.That(effect.emission.rateOverTimeMultiplier, Is.EqualTo(initialRate));
                Assert.That(layers[1].main.startColor.color, Is.EqualTo(original));
                pool.Clear();
                Assert.That(effect.IsAlive(true), Is.False);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(settings); }
        }

        [Test]
        public void Vision005ProjectileSaturationRetainsBossBudgetAndReusesAfterDespawn()
        {
            var library = Resources.Load<CombatVfxLibrary>("CombatVfxLibrary");
            Assert.That(library, Is.Not.Null);
            var go = new GameObject("Projectile VFX lifecycle test");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            var presentation = go.AddComponent<ProjectileVfxPresentation>();
            typeof(ProjectileVfxPresentation).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(presentation, null);
            try
            {
                var root = (Transform)typeof(ProjectileVfxPresentation)
                    .GetField("root", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .GetValue(presentation);
                var cometTint = new Color(.16f, .8f, 1f);
                bridge.BeginProjectileVisuals();
                for (ulong i = 1; i <= 500; i++)
                    bridge.ReceiveProjectileVisual(new ProjectileVisualSample { Key = i,
                        Kind = ProjectileVisualKind.Ranged, Position = Vector3.right, Radius = .3f, CoreTint = cometTint });
                bridge.ReceiveProjectileVisual(new ProjectileVisualSample { Key = 1000,
                    Kind = ProjectileVisualKind.Boss, Radius = .6f });
                bridge.EndProjectileVisuals();
                var cometTrail = root.Find("Arcane comet streak").GetComponent<LineRenderer>();
                Assert.That(cometTrail.widthMultiplier * cometTrail.widthCurve.Evaluate(0), Is.EqualTo(.6f).Within(.0001f),
                    "The comet trail head must match the projectile diameter on release.");
                var expectedCometTint = new Vector4(cometTint.r, cometTint.g, cometTint.b, .94f);
                Assert.That(Vector4.Distance(cometTrail.startColor, expectedCometTint), Is.LessThan(.008f));
                Assert.That(presentation.ActiveFlightCount, Is.EqualTo(library.RangedCapacity + 1),
                    "Crowd projectiles must not consume the boss's reserved visual budget.");
                for (ulong i = 2000; i < 2500; i++)
                    bridge.ReceiveProjectileVisual(new ProjectileVisualSample { Key = i,
                        Kind = ProjectileVisualKind.RangedCharge, Position = Vector3.up, Radius = .13f, ChargeProgress = .8f });
                Assert.That(presentation.ActiveFlightCount, Is.EqualTo(library.RangedCapacity * 2 + 1),
                    "Charging enemies have their own bounded budget and cannot displace flying shots.");
                int capacity = presentation.FlightCapacity;
                bridge.BeginProjectileVisuals(); bridge.EndProjectileVisuals();
                Assert.That(presentation.ActiveFlightCount, Is.Zero);
                var returnedTint = new Color(1f, .42f, .08f);
                bridge.BeginProjectileVisuals();
                bridge.ReceiveProjectileVisual(new ProjectileVisualSample { Key = 2000,
                    Kind = ProjectileVisualKind.Boss, Radius = .04f, Sequence = 2, Redirected = true, CoreTint = returnedTint });
                bridge.EndProjectileVisuals();
                var orbTrail = root.Find("Archmage orb streak").GetComponent<LineRenderer>();
                Assert.That(orbTrail.widthMultiplier * orbTrail.widthCurve.Evaluate(0), Is.EqualTo(.08f).Within(.0001f),
                    "Redirecting a small shot must preserve its diameter without a minimum trail width.");
                var expectedReturnTint = new Vector4(returnedTint.r, returnedTint.g, returnedTint.b, .94f);
                Assert.That(Vector4.Distance(orbTrail.startColor, expectedReturnTint), Is.LessThan(.008f),
                    "A returned orb trail must carry the same warm danger tint as the orb.");
                Assert.That(presentation.ActiveFlightCount, Is.EqualTo(1));
                Assert.That(presentation.FlightCapacity, Is.EqualTo(capacity));
                presentation.enabled = false;
                typeof(ProjectileVfxPresentation).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(presentation, null);
                Assert.That(presentation.ActiveFlightCount, Is.Zero);
                presentation.enabled = true;
                typeof(ProjectileVfxPresentation).GetMethod("OnEnable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(presentation, null);
                Assert.That(presentation.FlightCapacity, Is.EqualTo(capacity));
            }
            finally
            {
                typeof(ProjectileVfxPresentation).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(presentation, null);
                typeof(ProjectileVfxPresentation).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(presentation, null);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Vision005MixedVolleyCompletesWhileEnemyColorJobIsScheduled()
        {
            using var world = new World("Mixed projectile presentation");
            var em = world.EntityManager;
            var go = new GameObject("Mixed projectile bridge");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            try
            {
                var comet = em.CreateEntity(typeof(RangedProjectile), typeof(LocalTransform), typeof(URPMaterialPropertyBaseColor));
                em.SetComponentData(comet, new URPMaterialPropertyBaseColor { Value = new float4(.2f, .7f, 1f, 1f) });
                var seed = em.CreateEntity(typeof(SporellaProjectile), typeof(LocalTransform));
                em.CreateEntity(typeof(AlienSpikeProjectile), typeof(LocalTransform));
                var beam = em.CreateEntity(typeof(MushroomBeam));
                em.SetComponentData(beam, new MushroomBeam { Length = 8f, Direction = math.forward(), Radius = .2f });
                em.CreateEntity(typeof(EnemyVisualOwner), typeof(URPMaterialPropertyBaseColor));
                var readability = world.GetOrCreateSystem<EnemyReadabilitySystem>();
                var visuals = world.GetOrCreateSystem<ProjectileVisualBridgeSystem>();
                var samples = new System.Collections.Generic.Dictionary<ProjectileVisualKind, ProjectileVisualSample>();
                int completed = 0;
                bridge.ProjectileVisualsBegan += samples.Clear;
                bridge.ProjectileVisualReceived += sample => samples.Add(sample.Kind, sample);
                bridge.ProjectileVisualsEnded += () => completed++;

                for (int frame = 0; frame < 3; frame++)
                {
                    em.SetComponentData(comet, LocalTransform.FromPosition(new float3(frame, 2, 5)));
                    if (frame == 2) { em.DestroyEntity(seed); em.DestroyEntity(beam); }
                    readability.Update(world.Unmanaged);
                    visuals.Update(world.Unmanaged);
                    Assert.That(completed, Is.EqualTo(frame + 1));
                    Assert.That(samples[ProjectileVisualKind.Ranged].Position.x, Is.EqualTo(frame));
                    Assert.That(samples[ProjectileVisualKind.Ranged].CoreTint, Is.EqualTo(new Color(.2f, .7f, 1f)));
                    Assert.That(samples.ContainsKey(ProjectileVisualKind.AlienSpike), Is.True);
                    Assert.That(samples.ContainsKey(ProjectileVisualKind.MushroomBeam), Is.EqualTo(frame < 2));
                    Assert.That(samples.ContainsKey(ProjectileVisualKind.SporellaEnemy), Is.EqualTo(frame < 2));
                }
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(ProjectileVisualKind.AlienSpike, 128, "Alien spike projectile", "Alien spike streak")]
        [TestCase(ProjectileVisualKind.SporellaEnemy, 48, "Sporella shot core", "Sporella shot streak")]
        public void Vision005ProjectileCoresSurviveOverloadAndTrailsFollowSamples(
            ProjectileVisualKind kind, int shotCount, string coreName, string trailName)
        {
            const System.Reflection.BindingFlags lifecycle =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            var go = new GameObject("Projectile visibility test");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            var presentation = go.AddComponent<ProjectileVfxPresentation>();
            var type = typeof(ProjectileVfxPresentation);
            type.GetMethod("OnEnable", lifecycle).Invoke(presentation, null);
            var bakedTrail = new Mesh();
            try
            {
                var root = (Transform)type.GetField("root", lifecycle).GetValue(presentation);
                void Send(ulong key, Vector3 position, uint sequence = 0)
                {
                    bridge.ReceiveProjectileVisual(new ProjectileVisualSample
                    {
                        Key = key, Kind = kind, Position = position,
                        Velocity = Vector3.right, Radius = .3f, Sequence = sequence
                    });
                }
                void Volley()
                {
                    bridge.BeginProjectileVisuals();
                    for (int i = 1; i <= shotCount; i++)
                        Send((ulong)i, Vector3.right * i);
                    bridge.EndProjectileVisuals();
                }

                Volley();
                Assert.That(presentation.ActiveFlightCount, Is.EqualTo(shotCount));
                var cores = root.GetComponentsInChildren<MeshRenderer>()
                    .Where(renderer => renderer.name == coreName).ToArray();
                var trails = root.GetComponentsInChildren<LineRenderer>()
                    .Where(renderer => renderer.name == trailName).ToArray();
                Assert.That(cores.Count(renderer => renderer.enabled), Is.EqualTo(shotCount),
                    "An effects budget must never hide a live projectile core.");
                Assert.That(trails.Count(renderer => renderer.enabled), Is.EqualTo(shotCount));
                if (kind == ProjectileVisualKind.SporellaEnemy)
                    Assert.That(cores[0].bounds.size.x, Is.LessThanOrEqualTo(.601f),
                        "Even at release, the seed must fit within its authored diameter.");

                var firstTrail = trails[0];
                var moved = Vector3.right * 1.025f;
                bridge.BeginProjectileVisuals();
                Send((ulong)shotCount + 1, Vector3.forward);
                Send(1, moved);
                bridge.EndProjectileVisuals();
                Assert.That(firstTrail.positionCount, Is.EqualTo(2));
                Assert.That(firstTrail.GetPosition(0), Is.EqualTo(moved),
                    "The trail head must reach the latest pose even between Unity renderer updates.");
                Assert.That(trails.Count(renderer => renderer.enabled), Is.EqualTo(2),
                    "The new shot must get a trail from a slot released in the same frame.");
                var view = go.AddComponent<UnityEngine.Camera>();
                view.enabled = false;
                view.transform.position = new Vector3(0f, 2f, -5f);
                firstTrail.BakeMesh(bakedTrail, view, false);
                var vertices = bakedTrail.vertices;
                Assert.That(vertices.Length, Is.GreaterThanOrEqualTo(4));
                Assert.That(Vector3.Distance(vertices[0], vertices[1]), Is.EqualTo(.6f).Within(.001f),
                    "The rendered ribbon must retain the projectile diameter at the trail head.");

                bridge.BeginProjectileVisuals();
                Send(1, Vector3.forward, 1);
                bridge.EndProjectileVisuals();
                Assert.That(firstTrail.positionCount, Is.EqualTo(1));
                Assert.That(firstTrail.GetPosition(0), Is.EqualTo(Vector3.forward));

                presentation.Clear();
                Assert.That(trails.All(renderer => !renderer.enabled && renderer.positionCount == 0), Is.True);
                Volley();
                Assert.That(cores.All(renderer => renderer.enabled), Is.True,
                    "Cleared overflow cores must be reusable on the next volley.");
            }
            finally
            {
                type.GetMethod("OnDisable", lifecycle).Invoke(presentation, null);
                type.GetMethod("OnDestroy", lifecycle).Invoke(presentation, null);
                Object.DestroyImmediate(bakedTrail);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Vision005BurstOverloadIsBoundedAndClearAllowsImmediateReuse()
        {
            var library = Resources.Load<CombatVfxLibrary>("CombatVfxLibrary");
            var go = new GameObject("Burst overload test");
            try
            {
                var pool = new ParticleBurstPool(go.transform, library.RangedImpact, 3);
                for (int i = 0; i < 500; i++) pool.Show(Vector3.zero, Vector3.forward);
                Assert.That(go.transform.childCount, Is.EqualTo(3));
                foreach (Transform child in go.transform)
                    Assert.That(child.GetComponent<ParticleSystem>().isPlaying, Is.True);
                pool.Clear();
                foreach (Transform child in go.transform)
                    Assert.That(child.GetComponent<ParticleSystem>().IsAlive(true), Is.False);
                pool.Show(Vector3.one, Vector3.right);
                Assert.That(go.transform.GetChild(0).GetComponent<ParticleSystem>().isPlaying, Is.True);
                Assert.That(go.transform.GetChild(0).position, Is.EqualTo(Vector3.one));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}

