using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using CrowdPunch.Mono.Audio;
using CrowdPunch.Mono.Camera;
using CrowdPunch.Mono.UI;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class CombatFeedbackTests
    {
        [Test]
        public void Vision005_VariationLimitsRunsAcrossAlternatingEvents()
        {
            var profile = Resources.Load<GameplaySfxProfiles>("GameplaySfxProfiles").Default;
            var playback = new GameplaySfxPlayback(profile);
            AudioClip last = null, previous = null, transfer = null;
            for (int i = 0; i < 128; i++)
            {
                var miss = playback.Pick(profile.PunchMiss);
                Assert.That(miss, Is.Not.Null);
                Assert.That(miss == last && miss == previous, Is.False);
                previous = last;
                last = miss;
                var next = playback.Pick(i % 2 == 0 ? profile.LaunchDeparture : profile.CrowdCollision);
                Assert.That(next, Is.Not.Null.And.Not.EqualTo(transfer));
                transfer = next;
            }
            Assert.That(GameplaySfx.SelectClip(new[] { null, last, null }, last), Is.EqualTo(last));
        }

        [Test]
        public void Vision005_ElasticProfileHasUniqueEditsAndValidOnsets()
        {
            var profile = Resources.Load<GameplaySfxProfiles>("GameplaySfxProfiles").Default;
            Assert.That(profile.EnableWallBank && profile.WallBank[0] != null, Is.True);
            Assert.That(profile.GatekeeperStrikeImpact, Is.Unique);
            var edits = new System.Collections.Generic.HashSet<AudioClip>();
            foreach (var adjustment in profile.Adjustments)
            {
                Assert.That(adjustment.Clip, Is.Not.Null);
                Assert.That(edits.Add(adjustment.Clip), Is.True);
                Assert.That(adjustment.TrimDb, Is.InRange(-12f, 0f));
                Assert.That(adjustment.SkipSeconds, Is.GreaterThanOrEqualTo(0f).And.LessThan(adjustment.Clip.length));
                if (adjustment.Clip == profile.PlayerDash[0])
                    Assert.That(adjustment.SkipSeconds, Is.InRange(.04f, .045f));
            }
            Assert.That(edits.Contains(profile.PlayerDash[0]), Is.True);
        }

        [Test]
        public void Vision005_PeaksStayLinkedAndRecoverAcrossBuffersWithoutDelayingTheSignal()
        {
            var limiter = new PeakEnvelope(48000);
            var quiet = new[] { -.25f, .5f };
            limiter.Limit(quiet, 2);
            Assert.That(quiet, Is.EqualTo(new[] { -.25f, .5f }));
            var burst = new float[4100];
            burst[4096] = .8f;
            burst[4097] = -1.6f;
            limiter.Limit(burst, 2);
            Assert.That(burst[4096], Is.EqualTo(PeakEnvelope.Ceiling / 2f).Within(.0001f));
            Assert.That(burst[4097], Is.EqualTo(-PeakEnvelope.Ceiling).Within(.0001f));
            var recovery = new float[9600];
            recovery[0] = recovery[9598] = .5f;
            limiter.Limit(recovery, 2);
            Assert.That(recovery[0], Is.InRange(.25f, .3f));
            Assert.That(recovery[9598], Is.EqualTo(.5f));
        }

        [Test]
        public void Vision005_ElasticPunchStartsAtContactAndTransfersAlternateAcrossBanks()
        {
            var profile = Resources.Load<GameplaySfxProfiles>("GameplaySfxProfiles").Default;
            var punch = profile.PunchConfirmed[0];
            Assert.That(profile.PunchConfirmedStartSeconds, Is.InRange(.115f, .13f));
            Assert.That(punch.length, Is.GreaterThan(profile.PunchConfirmedStartSeconds));
            foreach (var departure in profile.LaunchDeparture)
            {
                var collision = GameplaySfx.SelectClip(profile.CrowdCollision, departure);
                Assert.That(collision, Is.Not.Null.And.Not.EqualTo(departure));
                Assert.That(GameplaySfx.SelectClip(profile.LaunchDeparture, collision), Is.Not.EqualTo(collision));
                Assert.That(GameplaySfx.SelectClip(new[] { departure }, departure), Is.EqualTo(departure));
            }
        }

        [TestCase(CombatImpactKind.Obstacle, true, true, .7f, true)]
        [TestCase(CombatImpactKind.Obstacle, true, false, .7f, false)]
        [TestCase(CombatImpactKind.Obstacle, false, true, .7f, false)]
        [TestCase(CombatImpactKind.Obstacle, true, true, .2f, false)]
        [TestCase(CombatImpactKind.InteractiveObject, true, true, .7f, false)]
        public void Vision005_WallAuditionRequiresFirstStrongPlayerReturn(CombatImpactKind kind,
            bool owned, bool first, float intensity, bool audible)
        {
            Assert.That(GameplaySfx.IsAudibleBank(new CombatFeedbackMessage
            {
                Kind = kind, PlayerOwned = owned, FirstWallBank = first, Intensity = intensity
            }), Is.EqualTo(audible));
        }

        [Test]
        public void Enemy014_ArmorSoundClassificationDoesNotChangeTheAcknowledgement()
        {
            var player = new GameObject();
            try
            {
                var bridge = player.AddComponent<PlayerEcsBridge>();
                int count = 0;
                bridge.PunchResolved += (_, hit, body) =>
                {
                    Assert.That(hit && body, Is.True);
                    Assert.That(bridge.ArmorBlockOnly, Is.EqualTo(count++ == 0));
                };
                bridge.ReceivePunchResult(1, true, true, armorBlockOnly: true);
                bridge.ReceivePunchResult(2, true, true);
                Assert.That(count, Is.EqualTo(2));
            }
            finally { Object.DestroyImmediate(player); }
        }

        [TestCase(EnemyLaunchOwner.None)]
        [TestCase(EnemyLaunchOwner.Environment)]
        [TestCase(EnemyLaunchOwner.Enemy)]
        [TestCase(EnemyLaunchOwner.Boss)]
        public void Vision005_NonPlayerAttacksKeepAuthoredColors(EnemyLaunchOwner owner)
        {
            var color = new Color(.8f, .2f, .1f, .6f);
            var accent = CombatOwnershipTint.AttackAccent(owner, null);
            Assert.That(CombatOwnershipTint.Blend(color, accent, .9f), Is.EqualTo(color));
            Assert.That(CombatOwnershipTint.PlayerTintWeight(owner), Is.Zero);
        }

        [Test]
        public void Vision005_PlayerAttacksUseProjectilePickerForMeshesAndShaders()
        {
            var library = ScriptableObject.CreateInstance<CombatVfxLibrary>();
            try
            {
                library.PlayerOwnedProjectileTint = new Color(.3f, .7f, .2f, .1f);
                var tint = new Color(.3f, .7f, .2f);
                Assert.That(CombatOwnershipTint.AttackAccent(EnemyLaunchOwner.Player, library), Is.EqualTo(tint));
                Assert.That(CombatOwnershipTint.PlayerTintWeight(EnemyLaunchOwner.Player), Is.EqualTo(1f));
                int property = Shader.PropertyToID("_PlayerProjectileTint");
                var actual = new MaterialPropertyBlock();
                var expected = new MaterialPropertyBlock();
                expected.SetColor(property, tint);
                CombatOwnershipTint.SetShaderTint(actual, library);
                Assert.That(actual.GetColor(property), Is.EqualTo(expected.GetColor(property)));
            }
            finally { Object.DestroyImmediate(library); }
        }

        [TestCase(16f / 9f)]
        [TestCase(4f / 3f)]
        public void Loop006_ClearCameraProjectsSubjectIntoExposedArena(float aspect)
        {
            var root = new GameObject("Clear shot camera");
            try
            {
                var camera = root.AddComponent<Camera>();
                camera.aspect = aspect;
                var subject = new Vector3(20f, 2f, -8f);
                const float height = .55f;
                float edge = Mono.UI.RingsideBackdrop.ArenaEdge(aspect, height, levelClear: true);
                var desired = new Vector2(Mathf.Lerp(edge, 1f, .5f), height);
                var pose = LevelClearCamera.Compose(camera, subject, new Vector3(0f, 10f, -12f), desired);
                root.transform.SetPositionAndRotation(pose.position, pose.rotation);
                Vector3 projected = camera.WorldToViewportPoint(subject);
                Assert.That(projected.z, Is.Positive);
                Assert.That(projected.x, Is.EqualTo(desired.x).Within(.001f));
                Assert.That(projected.y, Is.EqualTo(desired.y).Within(.001f));
            }
            finally { Object.DestroyImmediate(root); }
        }

        [TestCase(16f / 9f, 12f)]
        [TestCase(4f / 3f, 5f)]
        [TestCase(16f / 9f, 80f)]
        [TestCase(4f / 3f, 300f)]
        public void Loop006_ClearCameraOrbitsWithoutChangingDistanceOrSubjectFraming(float aspect, float separation)
        {
            var root = new GameObject("Two-subject clear shot");
            try
            {
                var camera = root.AddComponent<Camera>();
                camera.aspect = aspect;
                camera.fieldOfView = 60f;
                var screen = Mono.Levels.CampaignScreen.LevelComplete;
                var subject = new Vector3(20f, 2f, -8f);
                var player = subject - Vector3.right * separation;
                var offset = new Vector3(0f, 10f, -12f);
                const float height = .55f;
                float edge = Mono.UI.RingsideBackdrop.ArenaEdge(aspect, height, levelClear: true);
                var desired = new Vector2(Mathf.Lerp(edge, 1f, .5f), height);
                var focus = LevelClearCamera.Compose(camera, subject, offset, desired);
                var orbit = LevelClearCamera.FindPlayerOrbit(camera, focus, subject, player, desired, screen);
                var pose = LevelClearCamera.Orbit(focus, subject, orbit);
                root.transform.SetPositionAndRotation(pose.position, pose.rotation);

                var projected = camera.WorldToViewportPoint(subject);
                Assert.That(projected.x, Is.EqualTo(desired.x).Within(.001f));
                Assert.That(projected.y, Is.EqualTo(desired.y).Within(.001f));
                Assert.That(Vector3.Distance(pose.position, subject),
                    Is.EqualTo(Vector3.Distance(focus.position, subject)).Within(.001f));
                AssertExposed(camera.WorldToViewportPoint(player));
            }
            finally { Object.DestroyImmediate(root); }

            void AssertExposed(Vector3 point)
            {
                float edge = Mono.UI.RingsideBackdrop.ArenaEdge(aspect, point.y, levelClear: true);
                Assert.That(point.x, Is.InRange(edge, 1f));
                Assert.That(point.y, Is.InRange(0f, 1f));
                Assert.That(point.z, Is.Positive);
            }
        }

        [TestCase(EnemyLaunchCause.PlayerPunch)]
        [TestCase(EnemyLaunchCause.EnemyCollision)]
        public void Vision005LaunchAccentsObserveLaunchesRatherThanContactMailboxOrTrailCapacity(EnemyLaunchCause cause)
        {
            using var world = new World("launch accent identity test");
            var em = world.EntityManager;
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.MaximumTrails = 0;
            var go = new GameObject("launch accent bridge");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            bridge.FeedbackSettings = settings;
            PlayerBridgeRegistry.TryGetBridge(out var previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            int departures = 0;
            Vector3 direction = default;
            bridge.LaunchReceived += (_, flight, __) => { departures++; direction = flight; };
            try
            {
                var enemy = em.CreateEntity(typeof(EnemyImpactFeedback), typeof(EnemyLaunchState),
                    typeof(LocalTransform), typeof(Unity.Physics.PhysicsVelocity), typeof(RespawnRequest));
                em.SetComponentEnabled<RespawnRequest>(enemy, false);
                em.SetComponentData(enemy, LocalTransform.Identity);
                em.SetComponentData(enemy, new Unity.Physics.PhysicsVelocity { Linear = new float3(9, 0, 0) });
                var system = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.Zero, "An active enemy must not have a departure accent.");
                var launch = new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched, LaunchSequence = 1, LastCause = cause };
                em.SetComponentData(enemy, launch);
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.EqualTo(1));
                Assert.That(direction, Is.EqualTo(Vector3.right));
                Assert.That(em.GetComponentData<EnemyImpactFeedback>(enemy).LaunchAge, Is.Zero);
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.EqualTo(1), "Continuous contact and trail starvation cannot replay launch effects.");
                launch.LaunchSequence++;
                em.SetComponentData(enemy, launch);
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.EqualTo(2), "Re-punching a flying body starts another departure.");
                bridge.FeedbackSettings = null;
                system.Update(world.Unmanaged);
                bridge.FeedbackSettings = settings;
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.EqualTo(2), "Restoring presentation must not replay a pre-suspension launch.");
                settings.LaunchDeparturePuff = settings.LaunchBodySnap = false;
                launch.LaunchSequence++;
                em.SetComponentData(enemy, launch);
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.EqualTo(2));
                Assert.That(em.GetComponentData<EnemyImpactFeedback>(enemy).LaunchSnapDuration, Is.Zero);
                settings.LaunchDeparturePuff = true;
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.EqualTo(2), "Enabling a decoration must not manufacture another launch.");
                launch.Phase = EnemyLaunchPhase.Recovering;
                em.SetComponentData(enemy, launch);
                system.Update(world.Unmanaged);
                Assert.That(em.GetComponentData<EnemyImpactFeedback>(enemy).WasLaunched, Is.Zero);
                launch.Phase = EnemyLaunchPhase.Launched;
                em.SetComponentData(enemy, launch);
                system.Update(world.Unmanaged);
                Assert.That(departures, Is.EqualTo(3));
                em.SetComponentEnabled<RespawnRequest>(enemy, true);
                system.Update(world.Unmanaged);
                Assert.That(em.GetComponentData<EnemyImpactFeedback>(enemy).WasLaunched, Is.Zero);
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previousBridge != null) PlayerBridgeRegistry.Register(previousBridge);
                Object.DestroyImmediate(go); Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision005LaunchLineBoostExpiresAndLiveTogglePreservesMaterialProfilesAndWidth()
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.MaximumTrails = 1;
            settings.TrailLineOpacity = .3f;
            var go = new GameObject("launch line boost test");
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            using var pool = new LaunchedTrailPool(go.transform, settings, material);
            try
            {
                pool.Begin(); pool.Show(1, 1, Vector3.zero, 10, 1, Vector3.one, 0); pool.End();
                var trail = go.GetComponentInChildren<TrailRenderer>();
                var originalMaterial = trail.sharedMaterial;
                var block = new MaterialPropertyBlock();
                trail.GetPropertyBlock(block);
                var profiles = block.GetTexture("_LineProfiles");
                Assert.That(block.GetFloat("_LineOpacity"), Is.EqualTo(.6f).Within(.001));
                Assert.That(block.GetFloat("_LineBrightness"), Is.EqualTo(1.5f).Within(.001));
                float width = trail.widthMultiplier, lifetime = trail.time;
                pool.Begin(); pool.Show(1, 1, Vector3.forward, 10, 1, Vector3.one, .2f); pool.End();
                trail.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_LineOpacity"), Is.EqualTo(.3f).Within(.001));
                settings.LaunchSpeedLineBoost = false;
                pool.Begin(); pool.Show(1, 2, Vector3.forward, 10, 1, Vector3.one, 0); pool.End();
                trail.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_LineBrightness"), Is.EqualTo(1));
                Assert.That(block.GetTexture("_LineProfiles"), Is.SameAs(profiles));
                Assert.That(trail.sharedMaterial, Is.SameAs(originalMaterial));
                Assert.That(trail.widthMultiplier, Is.EqualTo(width));
                Assert.That(trail.time, Is.EqualTo(lifetime));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(material); Object.DestroyImmediate(settings); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Vision004LaunchSnapRestoresAnimatedModelsAndPreservesDasherScale(bool dasher)
        {
            using var world = new World("animated launch snap test");
            var em = world.EntityManager;
            Entity owner = em.CreateEntity(typeof(EnemyImpactFeedback), typeof(LocalTransform), typeof(Unity.Physics.PhysicsVelocity));
            var physics = LocalTransform.FromPosition(new float3(3, 2, 1));
            var velocity = new Unity.Physics.PhysicsVelocity { Linear = new float3(10, 1, 0) };
            em.SetComponentData(owner, physics); em.SetComponentData(owner, velocity);
            if (dasher) em.AddComponentData(owner, new DasherState());
            Entity visual = em.CreateEntity(typeof(EnemyVisualOwner), typeof(EnemyVisualDeformation),
                typeof(LocalToWorld), typeof(URPMaterialPropertyBaseColor));
            em.SetComponentData(visual, new EnemyVisualOwner { Value = owner, AnimationDriven = 1, UsesAtlas = 1 });
            var authored = float4x4.TRS(new float3(3, 2, 1), quaternion.identity, new float3(.8f, 1.4f, .6f));
            em.SetComponentData(visual, new LocalToWorld { Value = authored });
            var feedback = new EnemyImpactFeedback { WasLaunched = 1, LaunchSnapDuration = .18f,
                LaunchCompression = .22f, LaunchStretch = .38f, LaunchDirection = math.right(), LaunchPivot = authored.c3.xyz };
            var system = world.GetOrCreateSystem<EnemyImpactVisualSystem>();
            foreach (float age in new[] { 0f, .05f, .1f, .18f })
            {
                feedback.LaunchAge = age;
                em.SetComponentData(owner, feedback);
                system.Update(world.Unmanaged); em.CompleteAllTrackedJobs();
                var result = em.GetComponentData<LocalToWorld>(visual).Value;
                float x = math.length(result.c0.xyz);
                if (dasher) Assert.That(result, Is.EqualTo(authored), "Dasher retains prefab scale even during a launch snap.");
                else if (age == 0) Assert.That(x, Is.LessThan(.8f));
                else if (age < .18f) Assert.That(x, Is.GreaterThan(.8f));
                else Assert.That(result, Is.EqualTo(authored));
                Assert.That(math.determinant(new float3x3(result)), Is.EqualTo(.8f * 1.4f * .6f).Within(.0001f));
                for (int frame = 0; frame < 10; frame++) { system.Update(world.Unmanaged); em.CompleteAllTrackedJobs(); }
                Assert.That(em.GetComponentData<LocalToWorld>(visual).Value, Is.EqualTo(result), "The snap must not accumulate scale.");
            }
            feedback.LaunchAge = .04f;
            feedback.LaunchSnapDuration = 0;
            em.SetComponentData(owner, feedback);
            system.Update(world.Unmanaged); em.CompleteAllTrackedJobs();
            Assert.That(em.GetComponentData<LocalToWorld>(visual).Value, Is.EqualTo(authored));
            Assert.That(em.GetComponentData<LocalTransform>(owner), Is.EqualTo(physics));
            Assert.That(em.GetComponentData<Unity.Physics.PhysicsVelocity>(owner), Is.EqualTo(velocity));
        }

        [Test]
        public void Vision005DeparturePoolIsBoundedExpiresDuringHitStopAndClearsWhenDisabled()
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("departure pool test");
            var view = new GameObject("departure camera").AddComponent<UnityEngine.Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            float originalTimeScale = Time.timeScale;
            using var pool = new LaunchDeparturePool(go.transform, settings, material);
            try
            {
                Time.timeScale = 0;
                for (int i = 0; i < 200; i++) pool.Show(Vector3.zero, Vector3.right, Vector3.one);
                Assert.That(pool.ActiveCount, Is.EqualTo(pool.Capacity));
                pool.Tick(.04f, view);
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                Assert.That(go.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(1));
                pool.Tick(.2f, view);
                Assert.That(pool.ActiveCount, Is.Zero);
                pool.Show(Vector3.zero, Vector3.left, Vector3.one);
                settings.LaunchDeparturePuff = false;
                pool.Tick(0, view);
                Assert.That(mesh.vertexCount, Is.Zero);
                Assert.That(pool.ActiveCount, Is.Zero);
                pool.Show(Vector3.zero, Vector3.right, Vector3.one);
                Assert.That(pool.ActiveCount, Is.Zero);
                settings.LaunchDeparturePuff = true;
                pool.Show(Vector3.one, Vector3.forward, Vector3.one);
                pool.Clear();
                Assert.That(pool.ActiveCount, Is.Zero);
            }
            finally
            {
                Time.timeScale = originalTimeScale;
                Object.DestroyImmediate(go); Object.DestroyImmediate(view.gameObject);
                Object.DestroyImmediate(material); Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision005TrailStyleEditsUpdateActiveLinesAndLengthProfilesWithoutReplacingMaterials()
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.MaximumTrails = 1;
            var go = new GameObject("Trail style live edit test");
            var fallback = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            using var pool = new LaunchedTrailPool(go.transform, settings, fallback);
            try
            {
                pool.Begin(); pool.Show(1, 1, Vector3.zero, 10, 1, Vector3.one); pool.End();
                var trail = go.GetComponentInChildren<TrailRenderer>();
                var material = trail.sharedMaterial;
                var block = new MaterialPropertyBlock();
                trail.GetPropertyBlock(block);
                var originalProfiles = block.GetTexture("_LineProfiles");
                settings.TrailLineOpacity = .25f;
                settings.TrailLineCount = 3;
                settings.TrailLineWidth = .08f;
                settings.TrailLineBlur = .5f;
                settings.TrailLineSpacing = .7f;
                settings.TrailLineBrightness = 1.5f;
                settings.TrailOpacityAlongLength = AnimationCurve.Linear(0, 0, 1, 1);
                settings.TrailLineWidthAlongLength = AnimationCurve.Linear(0, .5f, 1, 1);
                settings.TrailLineBlurAlongLength = AnimationCurve.Linear(0, .25f, 1, 1);
                settings.TrailLineSpacingAlongLength = AnimationCurve.Linear(0, .5f, 1, 1);
                settings.TrailTintAlongLength = new Gradient
                {
                    colorKeys = new[] { new GradientColorKey(Color.red, 0), new GradientColorKey(Color.blue, 1) },
                    alphaKeys = new[] { new GradientAlphaKey(.5f, 0), new GradientAlphaKey(1, 1) }
                };
                settings.RefreshTrailStyle();
                pool.Begin(); pool.Show(1, 1, Vector3.one, 10, 1, Vector3.one); pool.End();
                trail.GetPropertyBlock(block);
                Assert.That(block.GetFloat("_LineOpacity"), Is.EqualTo(.25f));
                Assert.That(block.GetVector("_LineParameters"), Is.EqualTo(new Vector4(3, .08f, .5f, .7f)));
                Assert.That(block.GetFloat("_LineBrightness"), Is.EqualTo(1.5f));
                var profiles = (Texture2D)block.GetTexture("_LineProfiles");
                Assert.That(profiles, Is.SameAs(originalProfiles), "Live edits must reuse the shared profile texture.");
                Assert.That(trail.sharedMaterial, Is.SameAs(material));
                Color tail = profiles.GetPixel(0, 0), head = profiles.GetPixel(profiles.width - 1, 0);
                Assert.That(tail.r, Is.EqualTo(.5f).Within(.002f));
                Assert.That(tail.g, Is.Zero); Assert.That(head.g, Is.EqualTo(1));
                Assert.That(tail.b, Is.EqualTo(.25f).Within(.002f));
                Assert.That(tail.a, Is.EqualTo(.5f).Within(.002f));
                Assert.That(profiles.GetPixel(0, 1).r, Is.EqualTo(1));
                Assert.That(profiles.GetPixel(profiles.width - 1, 1).b, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(fallback); Object.DestroyImmediate(settings); }
        }

        [Test]
        public void ProjectileRibbonCanClearAfterRendererTeardown()
        {
            var parent = new GameObject("Ribbon teardown");
            try
            {
                var ribbon = new ProjectileRibbon(parent.transform, "Ribbon", null, .25f);
                Object.DestroyImmediate(parent.GetComponentInChildren<LineRenderer>());
                Assert.DoesNotThrow(ribbon.Clear);
            }
            finally { Object.DestroyImmediate(parent); }
        }

        [Test]
        public void Combat001LaunchTrailUsesVisibleModelAltitudeAndSizeInsteadOfPhysicsRoot()
        {
            using var world = new World("Launch trail model bounds");
            var em = world.EntityManager;
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("Trail bridge test");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            bridge.FeedbackSettings = settings;
            PlayerBridgeRegistry.TryGetBridge(out var previousBridge);
            PlayerBridgeRegistry.Register(bridge);
            var fallback = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            using var pool = new LaunchedTrailPool(go.transform, settings, fallback);
            bridge.TrailReceived += pool.Show;
            try
            {
                var enemy = em.CreateEntity(typeof(EnemyImpactFeedback), typeof(EnemyLaunchState),
                    typeof(LocalTransform), typeof(Unity.Physics.PhysicsVelocity));
                em.SetComponentData(enemy, LocalTransform.FromPosition(new float3(3, .5f, 7)));
                var flight = new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched, Owner = EnemyLaunchOwner.Boss };
                em.SetComponentData(enemy, flight);
                em.SetComponentData(enemy, new Unity.Physics.PhysicsVelocity { Linear = new float3(0, 0, 10) });
                var visual = em.CreateEntity(typeof(EnemyVisualOwner), typeof(RenderBounds), typeof(LocalToWorld));
                em.SetComponentData(visual, new EnemyVisualOwner { Value = enemy });
                em.SetComponentData(visual, new RenderBounds { Value = new AABB
                    { Center = new float3(0, 2, 0), Extents = new float3(1.5f, 2, .5f) } });
                em.SetComponentData(visual, new LocalToWorld { Value = float4x4.Translate(new float3(3, 5, 7)) });
                var system = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
                system.Update(world.Unmanaged);
                var trail = go.GetComponentInChildren<TrailRenderer>();
                var authoredTrailColor = trail.startColor;
                Assert.That(Vector4.Distance(authoredTrailColor, settings.TrailColor), Is.LessThan(.008f),
                    "The trail renderer stores authored colors at 8-bit precision.");
                Assert.That(trail.transform.position, Is.EqualTo(new Vector3(3, 7, 7)),
                    "A floating model's trail must follow its visible centre, not the capsule centre.");
                Assert.That(trail.startWidth, Is.EqualTo(3).Within(.001f));
                var view = new GameObject("Trail width test camera").AddComponent<UnityEngine.Camera>();
                var mesh = new Mesh();
                try
                {
                    view.transform.position = new Vector3(10, 10, -10);
                    view.transform.LookAt(new Vector3(0, 7, 9));
                    trail.transform.position = new Vector3(0, 7, 7);
                    trail.Clear();
                    trail.AddPositions(new[] { new Vector3(0, 7, 7), new Vector3(0, 7, 9), new Vector3(0, 7, 11) });
                    trail.transform.position = new Vector3(0, 7, 11);
                    trail.BakeMesh(mesh, view, true);
                    var points = mesh.vertices;
                    Assert.That(points.Length, Is.GreaterThanOrEqualTo(6));
                    Assert.That(mesh.uv[0].x, Is.Zero.Within(.001f),
                        "Unity's newest/head vertices use U=0; shader profiles reverse U to expose tail=0, enemy=1.");
                    for (int i = 0; i < points.Length; i += 2)
                        Assert.That(Vector3.Distance(points[i], points[i + 1]), Is.EqualTo(3).Within(.01f),
                            "Parallel cartoon strokes must retain the same bundle width at head, middle and tail.");
                    Assert.That(trail.endColor.a, Is.EqualTo(trail.startColor.a));
                }
                finally { Object.DestroyImmediate(view.gameObject); Object.DestroyImmediate(mesh); }
                Assert.That(trail.time * 10, Is.EqualTo(10).Within(.001f),
                    "At steady speed the ribbon should span two and a half model lengths.");
                em.SetComponentData(enemy, new Unity.Physics.PhysicsVelocity { Linear = new float3(0, 0, 20) });
                system.Update(world.Unmanaged);
                Assert.That(trail.time * 20, Is.EqualTo(10).Within(.001f),
                    "Faster launches should preserve the same spatial trail length.");
                Assert.That(trail.startWidth, Is.EqualTo(3).Within(.001f));
                using var builder = new BlobBuilder(Unity.Collections.Allocator.Temp);
                ref var probes = ref builder.ConstructRoot<EnemyGroundingMesh>();
                var vertices = builder.Allocate(ref probes.Vertices, 2);
                vertices[0] = new EnemyGroundingVertex { Position = new float3(-1), Weights = new float4(1, 0, 0, 0) };
                vertices[1] = new EnemyGroundingVertex { Position = new float3(1), Weights = new float4(1, 0, 0, 0) };
                using var blob = builder.CreateBlobAssetReference<EnemyGroundingMesh>(Unity.Collections.Allocator.Persistent);
                em.AddComponentData(visual, new EnemyTrailVisual { Owner = enemy, Root = visual, Probes = blob });
                em.AddBuffer<Unity.Deformations.SkinMatrix>(visual).Add(new Unity.Deformations.SkinMatrix
                    { Value = new float3x4(new float3(1, 0, 0), new float3(0, 1, 0), new float3(0, 0, 1), new float3(0, 3, 0)) });
                world.GetOrCreateSystem<EnemyTrailBoundsSystem>().Update(world.Unmanaged);
                system.Update(world.Unmanaged);
                Assert.That(trail.transform.position, Is.EqualTo(new Vector3(3, 8, 7)),
                    "The current skinned pose overrides the larger authored culling bounds.");
                Assert.That(trail.startWidth, Is.EqualTo(2).Within(.001f));

                EnemyLaunchTransition.Begin(ref flight, EnemyLaunchCause.PlayerPunch, 10);
                em.SetComponentData(enemy, flight);
                system.Update(world.Unmanaged);
                Assert.That(trail.startColor, Is.EqualTo(authoredTrailColor));

                EnemyLaunchTransition.Begin(ref flight, EnemyLaunchCause.EnvironmentImpact, 10);
                em.SetComponentData(enemy, flight);
                system.Update(world.Unmanaged);
                Assert.That(trail.startColor, Is.EqualTo(authoredTrailColor));

                flight.Phase = EnemyLaunchPhase.Recovering;
                em.SetComponentData(enemy, flight);
                var bounds = world.GetOrCreateSystem<EnemyTrailBoundsSystem>();
                bounds.Update(world.Unmanaged);
                Assert.That(em.GetComponentData<EnemyTrailVisual>(visual).Size, Is.EqualTo(float3.zero));
                bounds.Update(world.Unmanaged);
                flight.Phase = EnemyLaunchPhase.Launched;
                em.SetComponentData(enemy, flight);
                bounds.Update(world.Unmanaged);
                Assert.That(math.cmax(em.GetComponentData<EnemyTrailVisual>(visual).Size), Is.GreaterThan(0f));
            }
            finally
            {
                bridge.TrailReceived -= pool.Show;
                PlayerBridgeRegistry.Register(previousBridge);
                Object.DestroyImmediate(go); Object.DestroyImmediate(fallback); Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision005ComicCrowdSaturationKeepsPlayerAccentAndExpiresDuringFreeze()
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.ParticlePoolSizePerEffect = 1;
            var go = new GameObject("comic pool test");
            var view = new GameObject("comic camera test").AddComponent<UnityEngine.Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            float scale = Time.timeScale;
            ComicImpactPool pool = null;
            try
            {
                pool = new ComicImpactPool(go.transform, settings, material);
                for (int i = 0; i < 200; i++)
                    pool.Show(CombatImpactKind.EnemyCollision, Vector3.zero, Vector3.right, 1,
                        brightFlash: true, playerChainDepth: 4);
                Assert.That(pool.ActiveCount, Is.EqualTo(pool.Capacity));
                pool.Show(CombatImpactKind.PlayerDamage, Vector3.zero, Vector3.right, 1);
                pool.Tick(0, view);
                Assert.That(go.GetComponentsInChildren<MeshRenderer>().Length, Is.EqualTo(1));
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                Assert.That(System.Array.Exists(mesh.colors, c => c.r > .95f && c.g < .3f), Is.True,
                    "Saturation must not hide the coral player-damage accent.");
                Assert.That(mesh.vertexCount, Is.LessThanOrEqualTo(768 * pool.Capacity));
                Time.timeScale = 0;
                pool.Tick(.4f, view);
                Assert.That(pool.ActiveCount, Is.Zero);
                Assert.That(go.GetComponentInChildren<MeshRenderer>().enabled, Is.False);
                pool.Show(CombatImpactKind.Punch, Vector3.one, Vector3.forward, 1);
                pool.Tick(.02f, view);
                Assert.That(pool.ActiveCount, Is.EqualTo(1));
                pool.Show(CombatImpactKind.Punch, Vector3.one, Vector3.forward, 1, preserveDuringClear: true);
                pool.Tick(.02f, view);
                pool.Clear(preserveClearEffects: true);
                pool.Tick(.02f, view);
                Assert.That(pool.ActiveCount, Is.EqualTo(1), "Only the finishing contact survives clear");
                Assert.That(mesh.vertexCount, Is.GreaterThan(0));
                pool.Tick(.4f, view);
                Assert.That(pool.ActiveCount, Is.Zero, "A preserved contact must still expire");
                pool.Clear();
                Assert.That(mesh.vertexCount, Is.Zero);
            }
            finally
            {
                pool?.Dispose();
                Object.DestroyImmediate(go); Object.DestroyImmediate(view.gameObject);
                Object.DestroyImmediate(material); Object.DestroyImmediate(settings);
                Time.timeScale = scale;
            }
        }

        [TestCase(CombatImpactKind.DashStart)]
        [TestCase(CombatImpactKind.DashMove)]
        [TestCase(CombatImpactKind.DashEnd)]
        public void Vision005DashPhasesDoNotDrawComicStrokes(CombatImpactKind kind)
        {
            const PlayerPreference effects = PlayerPreference.ReducedEffects;
            bool wasSaved = PlayerPrefs.HasKey("CrowdPunch.Settings." + effects);
            int previous = PlayerPreferences.Get(effects);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("Dash strokes test");
            var view = go.AddComponent<Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            var pool = new ComicImpactPool(go.transform, settings, material);
            try
            {
                PlayerPreferences.Set(effects, 0);
                pool.Show(kind, Vector3.forward * 3f, Vector3.right, 1f);
                pool.Tick(.03f, view);
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                Assert.That(pool.ActiveCount, Is.Zero);
                Assert.That(mesh.vertexCount, Is.Zero);
            }
            finally
            {
                RestorePreference(effects, previous, wasSaved);
                pool.Dispose();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision005LaterEnemyContactsHaveLargerLongerAccentsAtTheSameStrength()
        {
            const PlayerPreference effects = PlayerPreference.ReducedEffects;
            bool wasSaved = PlayerPrefs.HasKey("CrowdPunch.Settings." + effects);
            int previous = PlayerPreferences.Get(effects);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("Chain accents test");
            var view = go.AddComponent<Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            var pool = new ComicImpactPool(go.transform, settings, material);
            try
            {
                PlayerPreferences.Set(effects, 0);
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                var position = Vector3.forward * 3f;
                pool.Show(CombatImpactKind.EnemyCollision, position, Vector3.right, .52f, playerChainDepth: 2);
                pool.Tick(.03f, view);
                float firstWidth = mesh.bounds.size.x;
                int firstVertices = mesh.vertexCount;
                pool.Tick(.32f, view);
                Assert.That(pool.ActiveCount, Is.Zero);

                pool.Show(CombatImpactKind.EnemyCollision, position, Vector3.right, .52f, playerChainDepth: 4);
                pool.Tick(.03f, view);
                Assert.That(mesh.bounds.size.x, Is.GreaterThan(firstWidth));
                Assert.That(mesh.vertexCount, Is.GreaterThan(firstVertices));
                pool.Tick(.32f, view);
                Assert.That(pool.ActiveCount, Is.EqualTo(1));
                pool.Tick(.04f, view);
                Assert.That(pool.ActiveCount, Is.Zero);
            }
            finally
            {
                RestorePreference(effects, previous, wasSaved);
                pool.Dispose();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision005EnemyContactAccentSpreadsWiderThanAnEquallyStrongWallHit()
        {
            const PlayerPreference effects = PlayerPreference.ReducedEffects;
            bool wasSaved = PlayerPrefs.HasKey("CrowdPunch.Settings." + effects);
            int previous = PlayerPreferences.Get(effects);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("Impact hierarchy test");
            var view = go.AddComponent<Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            var pool = new ComicImpactPool(go.transform, settings, material);
            try
            {
                PlayerPreferences.Set(effects, 0);
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                Vector3 contact = Vector3.forward * 3f;
                pool.Show(CombatImpactKind.Obstacle, contact, Vector3.back, .55f);
                pool.Tick(.06f, view);
                float wallWidth = mesh.bounds.size.x;
                Assert.That(wallWidth, Is.GreaterThan(0f));
                pool.Clear();

                pool.Show(CombatImpactKind.EnemyCollision, contact, Vector3.right, .55f, brightFlash: true);
                pool.Tick(.06f, view);
                Assert.That(mesh.bounds.size.x, Is.GreaterThan(wallWidth * 1.2f));
                Assert.That(System.Array.Exists(mesh.colors, c => c.b > c.r && c.a > .5f), Is.True);
            }
            finally
            {
                RestorePreference(effects, previous, wasSaved);
                pool.Dispose();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision006_HarvestPunchUsesSavedSettingsAndHonorsBothComfortOptions()
        {
            var settings = Resources.Load<CombatFeedbackSettings>("CombatFeedbackSettings");
            Assert.That(settings.CartoonExaggeration, Is.EqualTo(1));
            Assert.That(settings.PunchFlashSize, Is.EqualTo(.5f));
            Assert.That(settings.PunchFlashPadding, Is.EqualTo(.5f));
            Assert.That(settings.PlayerCanObscurePunchFlash, Is.True);
            var go = new GameObject("Harvest runtime punch");
            var view = go.AddComponent<Camera>();
            var pool = new ComicImpactPool(go.transform, settings, null);
            const PlayerPreference effects = PlayerPreference.ReducedEffects;
            const PlayerPreference flashes = PlayerPreference.ReducedFlashes;
            bool hadEffects = PlayerPrefs.HasKey("CrowdPunch.Settings." + effects);
            bool hadFlashes = PlayerPrefs.HasKey("CrowdPunch.Settings." + flashes);
            int previousEffects = PlayerPreferences.Get(effects), previousFlashes = PlayerPreferences.Get(flashes);
            try
            {
                PlayerPreferences.Set(effects, 0);
                PlayerPreferences.Set(flashes, 0);
                pool.Show(CombatImpactKind.Punch, Vector3.forward * 4f, Vector3.right, 1f);
                pool.Tick(0, view);
                var mesh = pool.PreviewMesh;
                float width = mesh.bounds.size.x;
                Assert.That(mesh.bounds.center.z, Is.EqualTo(4).Within(.0001f));
                Assert.That(mesh.colors[0].a, Is.EqualTo(.78f).Within(.001f));
                foreach (var option in new[] { effects, flashes })
                {
                    PlayerPreferences.Set(option, 1);
                    pool.Tick(0, view);
                    Assert.That(pool.PreviewWeight, Is.Zero);
                    Assert.That(width, Is.EqualTo(mesh.bounds.size.x * 1.48f).Within(.0001f));
                    PlayerPreferences.Set(option, 0);
                }
            }
            finally
            {
                RestorePreference(effects, previousEffects, hadEffects);
                RestorePreference(flashes, previousFlashes, hadFlashes);
                pool.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Vision006_PunchFlashTracksKnuckleThroughFollowThrough(bool playerCanObscure)
        {
            var root = new GameObject("Punch flash rig");
            var camera = root.AddComponent<UnityEngine.Camera>();
            var knuckle = new GameObject("Strike anchor").transform;
            knuckle.SetParent(root.transform, false);
            knuckle.localPosition = new Vector3(.5f, .4f, 4f);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.PunchFlashSize = 1f;
            settings.PunchFlashPadding = 0f;
            settings.PlayerCanObscurePunchFlash = playerCanObscure;
            var pool = new ComicImpactPool(root.transform, settings, null, knuckle);
            try
            {
                var mesh = root.GetComponentInChildren<MeshFilter>().sharedMesh;
                pool.Show(CombatImpactKind.Punch, new Vector3(-2, 0, 5), Vector3.right, 1);
                for (int frame = 0; frame < 2; frame++)
                {
                    pool.Tick(.024f, camera);
                    Vector3 center = camera.WorldToViewportPoint(mesh.vertices[0]);
                    Vector3 fist = camera.WorldToViewportPoint(knuckle.position);
                    Assert.That(center.x, Is.EqualTo(fist.x).Within(.0001f));
                    Assert.That(center.y, Is.EqualTo(fist.y).Within(.0001f));
                    float depth = playerCanObscure ? fist.z : ComicImpactPool.PunchFlashDepth(camera);
                    Assert.That(center.z, Is.EqualTo(depth).Within(.0001f));
                    knuckle.localPosition += new Vector3(.3f, -.2f, .5f);
                }
                pool.Tick(0, camera);
                var original = mesh.vertices;
                settings.PunchFlashSize = .5f;
                pool.Tick(0, camera);
                var smaller = mesh.vertices;
                Assert.That(smaller[0], Is.EqualTo(original[0]));
                Assert.That(Vector3.Distance(smaller[0], smaller[1]),
                    Is.EqualTo(Vector3.Distance(original[0], original[1]) * .5f).Within(.0001f));
            }
            finally
            {
                pool.Dispose();
                Object.DestroyImmediate(settings);
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(CombatImpactKind.Punch)]
        [TestCase(CombatImpactKind.EnemyCollision)]
        public void Vision006_HdrOnlyChangesImpactLightAndRevertsOnTheSameMesh(CombatImpactKind kind)
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("HDR impact test");
            var view = go.AddComponent<Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            var pool = new ComicImpactPool(go.transform, settings, material);
            try
            {
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                pool.Show(kind, Vector3.forward * 3f, Vector3.right, 1f, brightFlash: true, playerChainDepth: 4);
                GameplayGraphics.UpdateHighlights(false, settings);
                pool.Tick(0, view);
                var sdr = mesh.colors;
                var positions = mesh.vertices;
                Assert.That(sdr, Is.Not.Empty);
                GameplayGraphics.UpdateHighlights(true, settings);
                pool.Tick(0, view);
                var hdr = mesh.colors;
                Assert.That(mesh.vertices, Is.EqualTo(positions));
                Assert.That(Shader.GetGlobalFloat("_CrowdPunchHdrHighlights"), Is.EqualTo(1f));
                bool brighter = false;
                for (int i = 0; i < sdr.Length; ++i)
                {
                    Assert.That(hdr[i].a, Is.EqualTo(sdr[i].a));
                    brighter |= hdr[i].maxColorComponent > sdr[i].maxColorComponent;
                }
                Assert.That(brighter, Is.True);
                GameplayGraphics.UpdateHighlights(false, settings);
                pool.Tick(0, view);
                Assert.That(mesh.colors, Is.EqualTo(sdr));
                Assert.That(Shader.GetGlobalFloat("_CrowdPunchHdrHighlights"), Is.Zero);

                GameplayGraphics.UpdateHighlights(true, settings);
                settings.ReduceFlashes = true;
                GameplayGraphics.UpdateHighlights(true, settings);
                Assert.That(GameplayGraphics.HdrHighlights, Is.False);
                Assert.That(Shader.GetGlobalFloat("_CrowdPunchHdrHighlights"), Is.Zero);
            }
            finally
            {
                GameplayGraphics.UpdateHighlights(false, settings);
                pool.Dispose();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision006BrightImpactCoresAreBriefAndRespectReducedFlashes()
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.PlayerCanObscurePunchFlash = false;
            settings.CartoonExaggeration = 0f;
            var go = new GameObject("impact flash test");
            var view = go.AddComponent<UnityEngine.Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            var pool = new ComicImpactPool(go.transform, settings, material);
            try
            {
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                Vector3 contact = new Vector3(.4f, .2f, 3f);
                pool.Show(CombatImpactKind.Punch, contact, Vector3.right, 1f, brightFlash: true);
                pool.Tick(.27f, view);
                int core = System.Array.FindIndex(mesh.colors, color => color.r > 6.5f && color.a > .9f);
                Assert.That(core, Is.GreaterThanOrEqualTo(0), "A hitch before the first render must not consume the punch.");
                Vector3 projectedCore = view.WorldToViewportPoint(mesh.vertices[core]);
                Vector3 projectedContact = view.WorldToViewportPoint(contact + Vector3.up * .20f);
                Assert.That(projectedCore.x, Is.EqualTo(projectedContact.x).Within(.001f));
                Assert.That(projectedCore.y, Is.EqualTo(projectedContact.y).Within(.001f));
                foreach (Vector3 vertex in mesh.vertices)
                    Assert.That(view.WorldToViewportPoint(vertex).z, Is.EqualTo(view.nearClipPlane + .005f).Within(.0001f),
                        "A player between the camera and contact must not obscure any part of the punch flash.");
                int flashVertices = mesh.vertexCount;
                pool.Tick(.065f, view);
                Assert.That(System.Array.Exists(mesh.colors, color => color.r > 4f && color.a > .9f), Is.True);
                pool.Show(CombatImpactKind.Punch, contact + Vector3.right, Vector3.right, 1f);
                pool.Tick(.065f, view);
                Assert.That(pool.ActiveCount, Is.EqualTo(1));
                Assert.That(mesh.vertexCount, Is.EqualTo(flashVertices));
                pool.Tick(.065f, view);
                pool.Tick(.09f, view);
                Assert.That(pool.ActiveCount, Is.Zero);

                pool.Clear();
                pool.Show(CombatImpactKind.EnemyCollision, Vector3.forward, Vector3.right, .2f, brightFlash: true);
                pool.Tick(.02f, view);
                Assert.That(System.Array.Exists(mesh.colors, color => color.r > 1f), Is.False);

                pool.Clear();
                pool.ShowBlast(Vector3.forward, 3f);
                pool.Tick(.06f, view);
                Assert.That(System.Array.Exists(mesh.colors, color => color.r > 4f && color.a > .9f), Is.True);
                pool.Tick(.10f, view);
                Assert.That(pool.ActiveCount, Is.Zero);

                settings.ReduceFlashes = true;
                pool.ShowBlast(Vector3.forward, 3f);
                pool.Show(CombatImpactKind.Punch, Vector3.forward, Vector3.right, 1f, brightFlash: true);
                pool.Tick(.04f, view);
                Assert.That(pool.ActiveCount, Is.EqualTo(1));
                Assert.That(System.Array.Exists(mesh.colors, color => color.r > 1f), Is.False);
                Assert.That(mesh.vertexCount, Is.EqualTo(flashVertices));

                pool.Clear();
                Color beamTint = new Color(.8f, .2f, .65f);
                pool.Show(CombatImpactKind.MushroomBeamHit, Vector3.forward * 4f, Vector3.left, 1f, tint: beamTint);
                pool.Tick(.02f, view);
                Assert.That(System.Array.Exists(mesh.colors, color => color == beamTint), Is.True);
                pool.Tick(.2f, view);
                Assert.That(pool.ActiveCount, Is.Zero);
            }
            finally
            {
                pool.Dispose();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Info004_LandingAndDefeatPlayOnceIncludingWhileAwaitingPool()
        {
            using var world = new World("Landing and defeat cues");
            var em = world.EntityManager;
            var enemy = em.CreateEntity(typeof(EnemyImpactFeedback), typeof(EnemyLaunchState),
                typeof(LocalTransform), typeof(Unity.Physics.PhysicsVelocity), typeof(RespawnRequest));
            em.SetComponentEnabled<RespawnRequest>(enemy, false);
            em.SetComponentData(enemy, LocalTransform.Identity);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("Phase feedback bridge");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            bridge.FeedbackSettings = settings;
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            var delivered = new System.Collections.Generic.List<CombatImpactKind>();
            bridge.ImpactReceived += impact => delivered.Add(impact.Kind);
            try
            {
                var system = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
                void Present(EnemyLaunchPhase phase)
                {
                    em.SetComponentData(enemy, new EnemyLaunchState { Phase = phase });
                    system.Update(world.Unmanaged);
                }
                Present(EnemyLaunchPhase.Active);
                Present(EnemyLaunchPhase.Launched);
                Present(EnemyLaunchPhase.Recovering);
                Present(EnemyLaunchPhase.Recovering);
                em.SetComponentEnabled<RespawnRequest>(enemy, true);
                Present(EnemyLaunchPhase.Defeated);
                Present(EnemyLaunchPhase.Defeated);
                em.SetComponentEnabled<RespawnRequest>(enemy, false);
                Present(EnemyLaunchPhase.Active);
                Present(EnemyLaunchPhase.Defeated);
                Assert.That(delivered, Is.EqualTo(new[] { CombatImpactKind.Landing, CombatImpactKind.EnemyDefeat,
                    CombatImpactKind.EnemyDefeat }));
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision006ConfirmedPunchTakesPriorityWithinTheSharedImpactBudget()
        {
            using var world = new World("Punch feedback priority");
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.MaximumImpactsPerFrame = 2;
            var go = new GameObject("feedback bridge");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            bridge.FeedbackSettings = settings;
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            var delivered = new System.Collections.Generic.List<CombatImpactKind>();
            bridge.ImpactReceived += impact => delivered.Add(impact.Kind);
            try
            {
                var system = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
                system.Update(world.Unmanaged);
                for (int i = 0; i < 5; i++) CreateImpact(CombatImpactKind.EnemyCollision);
                CreateImpact(CombatImpactKind.Punch);
                system.Update(world.Unmanaged);
                Assert.That(delivered, Is.EqualTo(new[] { CombatImpactKind.Punch, CombatImpactKind.EnemyCollision }));
                delivered.Clear();
                system.Update(world.Unmanaged);
                Assert.That(delivered, Is.Empty, "Contacts dropped by the frame budget must not replay later.");
            }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(settings);
            }

            void CreateImpact(CombatImpactKind kind)
            {
                var entities = world.EntityManager;
                var enemy = entities.CreateEntity(typeof(EnemyImpactFeedback), typeof(EnemyLaunchState),
                    typeof(LocalTransform), typeof(Unity.Physics.PhysicsVelocity));
                entities.SetComponentData(enemy, LocalTransform.Identity);
                entities.SetComponentData(enemy, new EnemyImpactFeedback { Pending = 1, Kind = kind, Speed = 9f, Impulse = 9f });
            }
        }

        [TestCase("Pillar")]
        [TestCase("Cart")]
        [TestCase("Gate")]
        [TestCase("Covered target")]
        [TestCase("Rotating shield")]
        public void Vision005_LaunchedBodyContactPublishesOneInteractiveImpactAlongsideThePunch(string targetType)
        {
            using var world = new World("Interactive impact routing");
            var em = world.EntityManager;
            using var physics = new Unity.Physics.PhysicsWorld(0, 0, 0);
            using var collider = Unity.Physics.BoxCollider.Create(new Unity.Physics.BoxGeometry
            {
                Size = new float3(2f), Orientation = quaternion.identity
            });
            em.SetComponentData(em.CreateEntity(typeof(Unity.Physics.PhysicsWorldSingleton)),
                new Unity.Physics.PhysicsWorldSingleton { PhysicsWorld = physics });
            var shape = new Unity.Physics.PhysicsCollider { Value = collider };
            var target = em.CreateEntity(typeof(LocalTransform), typeof(Unity.Physics.PhysicsCollider));
            em.SetComponentData(target, shape);
            em.SetComponentData(target, LocalTransform.Identity);
            var source = em.CreateEntity(typeof(Enemy), typeof(EnemyLaunchState), typeof(EnemyImpactFeedback),
                typeof(AuthoritativeLaunchPath), typeof(Unity.Physics.PhysicsCollider), typeof(Unity.Physics.PhysicsVelocity),
                typeof(LocalTransform));
            em.SetComponentData(source, shape);
            em.SetComponentData(source, LocalTransform.Identity);
            var launch = new EnemyLaunchState
            {
                Phase = EnemyLaunchPhase.Launched, Owner = EnemyLaunchOwner.Player, LaunchSequence = 1, FeedbackChainDepth = 2
            };
            em.SetComponentData(source, launch);
            float3 point = new float3(3f, 4f, 5f);
            em.SetComponentData(source, new AuthoritativeLaunchPath
            {
                LaunchSequence = 1, Contact = target, ContactPoint = point, ContactNormal = -math.forward(),
                IncomingVelocity = targetType == "Cart" ? new float3(18f, 0f, .1f) : math.forward() * 20f
            });

            var go = new GameObject("Interactive impact bridge");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            bridge.FeedbackSettings = settings;
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            var delivered = new System.Collections.Generic.List<CombatFeedbackMessage>();
            bridge.ImpactReceived += delivered.Add;
            try
            {
                var presentation = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
                presentation.Update(world.Unmanaged); // A preceding Play Mode session may have advanced the restart sequence.
                var feedback = default(EnemyImpactFeedback);
                ImpactFeedbackRecording.Record(ref feedback, CombatImpactKind.Punch, float3.zero, math.forward(), 20f, 20f, launch, 0);
                em.SetComponentData(source, feedback);

                if (targetType == "Pillar")
                {
                    var boss = em.CreateEntity(typeof(DinoBoss), typeof(LocalTransform));
                    em.SetComponentData(boss, LocalTransform.Identity);
                    em.AddComponentData(target, new FallingPillar { Boss = boss });
                    em.AddComponentData(target, new PillarTuning());
                    em.AddBuffer<PillarFallHit>(target);
                    world.GetOrCreateSystem<PillarToppleSystem>().Update(world.Unmanaged);
                    Assert.That(em.GetComponentData<FallingPillar>(target).Phase, Is.EqualTo(PillarPhase.Falling));
                }
                else
                {
                    var wall = target;
                    if (targetType == "Rotating shield")
                    {
                        wall = em.CreateEntity(typeof(LocalTransform), typeof(Unity.Physics.PhysicsCollider));
                        em.SetComponentData(wall, LocalTransform.Identity);
                        em.SetComponentData(wall, shape);
                        em.AddComponentData(target, new RotatingCover { Target = wall });
                        em.AddBuffer<CoverReflection>(target);
                    }
                    em.AddComponentData(wall, new Barricade
                    {
                        HitsRemaining = 1, RequiredHits = 1, Sources = BarricadeLaunchSources.All,
                        IntactCollider = collider, BrokenCollider = collider,
                        Cover = targetType == "Covered target" ? em.CreateEntity(typeof(RotatingCover)) : Entity.Null
                    });
                    em.AddComponent<BarricadeFeedbackState>(wall);
                    em.AddBuffer<BarricadeHitHistory>(wall);
                    em.AddBuffer<BarricadeRebound>(wall);
                    if (targetType == "Cart")
                    {
                        em.AddComponentData(target, new TrackObject
                        {
                            Direction = math.right(), Length = 8f, RequiredNetHits = 4, SlideDuration = .4f
                        });
                        em.AddComponent<TrackObjectState>(target);
                        em.AddBuffer<TrackPushHistory>(target);
                    }
                    world.GetOrCreateSystem<BarricadeImpactSystem>().Update(world.Unmanaged);
                    if (targetType == "Cart")
                        Assert.That(em.GetComponentData<TrackObjectState>(target).TargetStep, Is.EqualTo(1));
                    else if (targetType == "Rotating shield")
                        Assert.That(em.GetBuffer<CoverReflection>(target).Length, Is.EqualTo(1));
                    else
                        Assert.That(em.GetComponentData<Barricade>(target).HitsRemaining, Is.Zero);
                    world.GetOrCreateSystem<BarricadePresentationSystem>().Update(world.Unmanaged);
                    Assert.That(delivered, Is.Empty, "A body hit does not emit a second dust accent.");
                }

                feedback = em.GetComponentData<EnemyImpactFeedback>(source);
                ImpactFeedbackRecording.RecordWorldContact(ref feedback, point, -math.forward(), 28f, 28f, launch, 0);
                em.SetComponentData(source, feedback);
                presentation.Update(world.Unmanaged);
                presentation.Update(world.Unmanaged);
                Assert.That(delivered.Count, Is.EqualTo(2));
                Assert.That(delivered[0].Kind, Is.EqualTo(CombatImpactKind.Punch));
                Assert.That(delivered[1].Kind, Is.EqualTo(CombatImpactKind.InteractiveObject));
                Assert.That(delivered[1].Position, Is.EqualTo((Vector3)point));
                Assert.That(delivered[1].ChainDepth, Is.EqualTo(3));
                Assert.That(delivered[1].Intensity, Is.GreaterThanOrEqualTo(.42f));
            }
            finally
            {
                PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(settings);
            }
        }

        [TestCase(0f, 30)]
        [TestCase(47f, 60)]
        [TestCase(-120f, 120)]
        public void Player004SideDashAndReversalKeepCameraHeading(float yaw, int rate)
        {
            var rotation = Quaternion.Euler(0, yaw, 0);
            var orbit = rotation * new Vector3(0, 6, -10);
            var focus = new Vector3(0, 1.5f, -13);
            var position = focus + orbit;
            int steps = Mathf.RoundToInt(.3f * rate);
            for (int i = 0; i < steps * 2; i++)
            {
                focus += rotation * Vector3.right * ((i < steps ? 10f : -10f) / steps);
                position = CameraFollow.FollowPosition(position - orbit, focus, orbit, 1f - Mathf.Exp(-12f / rate));
                Assert.That(Vector3.Distance(position, focus + orbit), Is.LessThan(.0001f));
            }
        }

        [Test]
        public void Player004ForwardAndVerticalFollowStillEaseDuringStrafe()
        {
            var orbit = new Vector3(0, 6, -10);
            var target = new Vector3(4, 2, 8);
            var position = CameraFollow.FollowPosition(Vector3.zero, target, orbit, .25f);
            Assert.That(position - orbit, Is.EqualTo(new Vector3(4, .5f, 2)));
        }

        [Test]
        public void Player004StickTurnUsesElapsedTimeAndBoundsFrameHitches()
        {
            Assert.That(CameraFollow.RateBasedTurn(1, 180, 1f / 60), Is.EqualTo(3).Within(.0001f));
            Assert.That(CameraFollow.RateBasedTurn(-.5f, 180, 1f / 30), Is.EqualTo(-3).Within(.0001f));
            Assert.That(CameraFollow.RateBasedTurn(1, 180, .5f), Is.EqualTo(9).Within(.0001f));
            Assert.That(CameraFollow.RateBasedTurn(0, 180, .5f), Is.Zero);
        }

        [Test]
        public void Player004CameraSpringIsBoundedRestoresExactlyAndNeverRotatesAim()
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("camera recoil test");
            go.AddComponent<UnityEngine.Camera>();
            var feedback = go.AddComponent<CombatCameraFeedback>();
            go.transform.SetPositionAndRotation(new Vector3(3, 7, -4), Quaternion.Euler(35, 20, 0));
            Vector3 baseline = go.transform.position;
            Quaternion aim = go.transform.rotation;
            try
            {
                feedback.Configure(settings);
                for (int i = 0; i < 100; i++) feedback.Impulse(Vector3.right, .3f, 1);
                for (int i = 0; i < 120; i++)
                {
                    feedback.RemoveOffset(); feedback.Advance(1f / 60f);
                    Assert.That(Vector3.Distance(go.transform.position, baseline),
                        Is.LessThanOrEqualTo(settings.MaximumCameraOffset * settings.CameraMotionScale + .00001f));
                    Assert.That(go.transform.rotation, Is.EqualTo(aim));
                }
                Assert.That(Vector3.Distance(go.transform.position, baseline), Is.LessThan(.00001f));
                feedback.RemoveOffset();
                settings.CameraMotionScale = 0;
                feedback.Impulse(Vector3.up, .3f, 1);
                feedback.Advance(.02f);
                Assert.That(go.transform.position, Is.EqualTo(baseline));
                feedback.ResetFeedback();
                Assert.That(go.transform.position, Is.EqualTo(baseline));
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(settings); }
        }

        [Test]
        public void CameraMotionOffClearsKickAndDashZoom()
        {
            const PlayerPreference motion = PlayerPreference.CameraMotion;
            bool wasSaved = PlayerPrefs.HasKey("CrowdPunch.Settings." + motion);
            int previous = PlayerPreferences.Get(motion);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.Shake = 0f;
            settings.DashFovDelta = 5f;
            var root = new GameObject("Camera motion preference test");
            try
            {
                var camera = root.AddComponent<Camera>();
                var feedback = root.AddComponent<CombatCameraFeedback>();
                float baselineFov = camera.fieldOfView;
                feedback.Configure(settings);
                PlayerPreferences.Set(motion, 1);
                const float strength = .22f;
                feedback.Dashing = true;
                feedback.Impulse(Vector3.up, strength, 1f);
                feedback.Advance(.04f);
                Assert.That(root.transform.position.y, Is.EqualTo(strength * settings.CameraMotionScale).Within(.00001f));
                Assert.That(camera.fieldOfView, Is.GreaterThan(baselineFov));

                PlayerPreferences.Set(motion, 0);
                feedback.Impulse(Vector3.up, strength, 1f);
                feedback.Advance(.04f);
                Assert.That(root.transform.position, Is.EqualTo(Vector3.zero));
                Assert.That(camera.fieldOfView, Is.EqualTo(baselineFov));
                Assert.That(feedback.Dashing, Is.True);
            }
            finally
            {
                RestorePreference(motion, previous, wasSaved);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Loop007FeelDashSpringSettlesAndClearsWithoutRotatingAim()
        {
            const PlayerPreference motion = PlayerPreference.CameraMotion;
            bool wasSaved = PlayerPrefs.HasKey("CrowdPunch.Settings." + motion);
            int previous = PlayerPreferences.Get(motion);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.Shake = 0f;
            var root = new GameObject("Dash spring test");
            try
            {
                PlayerPreferences.Set(motion, 1);
                var camera = root.AddComponent<Camera>();
                var feedback = root.AddComponent<CombatCameraFeedback>();
                root.transform.rotation = Quaternion.Euler(30f, 15f, 0f);
                var aim = root.transform.rotation;
                feedback.Configure(settings);
                float baselineFov = camera.fieldOfView;
                feedback.DashTug(Vector3.back);
                feedback.Advance(1f / 60f);
                Assert.That(root.transform.position.z, Is.EqualTo(-settings.DashCameraTug * settings.CameraMotionScale).Within(.0001f));
                for (int frame = 0; frame < 60; frame++)
                {
                    feedback.RemoveOffset();
                    feedback.Advance(1f / 60f);
                }
                Assert.That(root.transform.position.magnitude, Is.LessThan(.0001f));
                Assert.That(root.transform.rotation, Is.EqualTo(aim));
                Assert.That(camera.fieldOfView, Is.EqualTo(baselineFov));

                feedback.RemoveOffset();
                feedback.DashTug(Vector3.left);
                feedback.Advance(1f / 60f);
                PlayerPreferences.Set(motion, 0);
                feedback.Advance(1f / 60f);
                Assert.That(root.transform.position, Is.EqualTo(Vector3.zero));
            }
            finally
            {
                RestorePreference(motion, previous, wasSaved);
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Vision006BlastEchoKeepsTheAuthoritativeOuterRadius()
        {
            var full = ExplosionFeedback.BuildRing(includeEcho: true);
            var reduced = ExplosionFeedback.BuildRing(includeEcho: false);
            try
            {
                Assert.That(full.vertexCount, Is.EqualTo(reduced.vertexCount * 2));
                var points = full.vertices;
                var reducedPoints = reduced.vertices;
                for (int index = 0; index < reducedPoints.Length; index++)
                {
                    Assert.That(points[index].magnitude, Is.LessThan(.4f));
                    Assert.That(points[index + reducedPoints.Length], Is.EqualTo(reducedPoints[index]));
                    Assert.That(reducedPoints[index].magnitude, Is.LessThanOrEqualTo(.50001f));
                }
                Assert.That(reduced.bounds.extents.x, Is.EqualTo(.5f).Within(.00001f));
            }
            finally
            {
                Object.DestroyImmediate(full);
                Object.DestroyImmediate(reduced);
            }
        }

        [TestCase(Mono.Levels.CampaignScreen.LevelComplete, false)]
        [TestCase(Mono.Levels.CampaignScreen.Playing, true)]
        public void Loop006CameraMotionOffHoldsGameplayViewThroughResults(Mono.Levels.CampaignScreen screen, bool failed)
        {
            const PlayerPreference motion = PlayerPreference.CameraMotion;
            bool wasSaved = PlayerPrefs.HasKey("CrowdPunch.Settings." + motion);
            int previous = PlayerPreferences.Get(motion);
            var root = new GameObject("Results camera preference test");
            root.SetActive(false);
            try
            {
                var sequence = root.AddComponent<Mono.Levels.GauntletSequence>();
                typeof(Mono.Levels.GauntletSequence).GetProperty(nameof(sequence.Screen)).SetValue(sequence, screen);
                typeof(Mono.Levels.GauntletSequence).GetProperty(nameof(sequence.RunFailed)).SetValue(sequence, failed);
                var camera = root.AddComponent<Camera>();
                var start = new Pose(new Vector3(10f, 20f, -30f), Quaternion.Euler(40f, 30f, 0f));
                root.transform.SetPositionAndRotation(start.position, start.rotation);
                var results = new LevelClearCamera(camera, sequence);
                var player = new Vector3(10f, 0f, 20f);
                var aimOffset = Vector3.up;

                PlayerPreferences.Set(motion, 0);
                Assert.That(results.TryFrame(new Vector3(0f, 10f, -12f), player, aimOffset, out Vector3 focus), Is.True);
                Assert.That(focus, Is.EqualTo(player + aimOffset));
                Assert.That(root.transform.position, Is.EqualTo(start.position));
                Assert.That(Quaternion.Angle(root.transform.rotation, start.rotation), Is.LessThan(.001f));
            }
            finally
            {
                RestorePreference(motion, previous, wasSaved);
                Object.DestroyImmediate(root);
            }
        }

        private static void RestorePreference(PlayerPreference option, int value, bool wasSaved)
        {
            PlayerPreferences.Set(option, value);
            if (!wasSaved) PlayerPrefs.DeleteKey("CrowdPunch.Settings." + option);
        }

        [Test]
        public void Player009FreezeAndExceptionalSlowMotionExpireIndependently()
        {
            Assert.That(FeedbackTimeController.ResolveScale(.8f, false, 1, 1.03, 1.08, .3f), Is.Zero);
            Assert.That(FeedbackTimeController.ResolveScale(.8f, false, 1.04, 1.03, 1.08, .3f), Is.EqualTo(.24f).Within(.0001f));
            Assert.That(FeedbackTimeController.ResolveScale(.8f, false, 1.1, 1.03, 1.08, .3f), Is.EqualTo(.8f));
            Assert.That(FeedbackTimeController.ResolveScale(.8f, true, 3, 1.03, 1.08, .3f), Is.Zero);
        }

        [Test]
        public void Loop006PauseDuringFreezeNeverCapturesZeroAsResumeScale()
        {
            float original = Time.timeScale;
            var go = new GameObject("time ownership test");
            try
            {
                Time.timeScale = 1f;
                var controller = go.AddComponent<FeedbackTimeController>();
                typeof(FeedbackTimeController).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(controller, null); // EditMode does not dispatch MonoBehaviour lifecycle.
                FeedbackTimeController.Freeze(.03f);
                Assert.That(Time.timeScale, Is.Zero);
                FeedbackTimeController.SetPaused(true);
                FeedbackTimeController.SetTransition(true);
                FeedbackTimeController.SetPaused(false);
                Assert.That(Time.timeScale, Is.Zero);
                FeedbackTimeController.SetTransition(false);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                FeedbackTimeController.Slow(.3f, .08f);
                FeedbackTimeController.Freeze(.03f);
                FeedbackTimeController.CancelEffects();
                Assert.That(Time.timeScale, Is.EqualTo(1f));
                FeedbackTimeController.Freeze(.03f);
                typeof(FeedbackTimeController).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(controller, null);
                Object.DestroyImmediate(go);
                Assert.That(Time.timeScale, Is.EqualTo(1f));
            }
            finally { if (go != null) Object.DestroyImmediate(go); Time.timeScale = original; }
        }

        [Test]
        public void Info007BossHealthStaysVisibleDuringHitStopAndHidesDuringSuspension()
        {
            const System.Reflection.BindingFlags lifecycle =
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            float originalScale = Time.timeScale;
            var go = new GameObject("Boss health visibility test");
            try
            {
                Time.timeScale = 1f;
                var time = go.AddComponent<FeedbackTimeController>();
                typeof(FeedbackTimeController).GetMethod("Awake", lifecycle).Invoke(time, null);
                var bar = go.AddComponent<BossHealthBar>();
                var lateUpdate = typeof(BossHealthBar).GetMethod("LateUpdate", lifecycle);
                bar.Present(.65f);
                var root = go.transform.Find("Boss health");
                var fill = (RectTransform)root.Find("Boss health bar/Health fill");

                FeedbackTimeController.Freeze(.1f);
                lateUpdate.Invoke(bar, null);
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(root.gameObject.activeSelf, Is.True);
                Assert.That(fill.anchorMax.x, Is.EqualTo(.65f));

                FeedbackTimeController.SetPaused(true);
                lateUpdate.Invoke(bar, null);
                Assert.That(Time.timeScale, Is.Zero);
                Assert.That(root.gameObject.activeSelf, Is.False);
                FeedbackTimeController.SetPaused(false);
                lateUpdate.Invoke(bar, null);
                Assert.That(root.gameObject.activeSelf, Is.True);
                Assert.That(fill.anchorMax.x, Is.EqualTo(.65f));

                FeedbackTimeController.SetTransition(true);
                FeedbackTimeController.SetTransitionPhysicsWarmup(true);
                lateUpdate.Invoke(bar, null);
                Assert.That(Time.timeScale, Is.GreaterThan(0f));
                Assert.That(root.gameObject.activeSelf, Is.False);
                FeedbackTimeController.SetTransition(false);

                bar.Present(0f);
                Assert.That(root.gameObject.activeSelf, Is.False);
            }
            finally
            {
                var root = go.transform.Find("Boss health");
                if (root != null) Object.DestroyImmediate(root.gameObject);
                var time = go.GetComponent<FeedbackTimeController>();
                if (time != null) typeof(FeedbackTimeController).GetMethod("OnDisable", lifecycle).Invoke(time, null);
                Object.DestroyImmediate(go);
                Time.timeScale = originalScale;
            }
        }

        [Test]
        public void Combat014RepunchStartsNewPresentationChainWithoutChangingDamage()
        {
            var launch = new EnemyLaunchState { FeedbackChainDepth = 17, LaunchSequence = 5 };
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.PlayerPunch, 10f);
            Assert.That(launch.FeedbackChainDepth, Is.EqualTo(1));
            Assert.That(launch.LaunchSequence, Is.EqualTo(6));
            Assert.That(launch.LaunchDamage, Is.EqualTo(10f));
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.ElitePunch, 15f);
            Assert.That(launch.FeedbackChainDepth, Is.Zero);
            Assert.That(launch.Owner, Is.EqualTo(EnemyLaunchOwner.Enemy));
        }

        [Test]
        public void Vision005MailboxRetainsPunchAndRejectsSustainedContact()
        {
            var f = new EnemyImpactFeedback();
            var launch = new EnemyLaunchState { Owner = EnemyLaunchOwner.Player, FeedbackChainDepth = 1 };
            ImpactFeedbackRecording.Record(ref f, CombatImpactKind.Punch, float3.zero, math.forward(), 10, 10, launch, 0);
            ImpactFeedbackRecording.RecordWorldContact(ref f, math.up(), math.right(), 20, 20, launch, 0);
            Assert.That(f.Kind, Is.EqualTo(CombatImpactKind.Punch));
            f.Pending = 0; f.NextContactTime = 2;
            ImpactFeedbackRecording.Record(ref f, CombatImpactKind.EnemyCollision, float3.zero, math.up(), 20, 20, launch, 1);
            Assert.That(f.Pending, Is.Zero);
        }

        [TestCase(0f, 1f, CombatImpactKind.Environment)]
        [TestCase(1f, 0f, CombatImpactKind.Obstacle)]
        public void Vision005FloorAndObstacleContactsUseDifferentAccents(float x, float y, CombatImpactKind kind)
        {
            var feedback = new EnemyImpactFeedback();
            var launch = new EnemyLaunchState { Owner = EnemyLaunchOwner.Player };
            ImpactFeedbackRecording.RecordWorldContact(ref feedback, float3.zero, new float3(x, y, 0), 12, 12, launch, 0);
            Assert.That(feedback.Pending, Is.EqualTo(1));
            Assert.That(feedback.Kind, Is.EqualTo(kind));
        }

        [Test]
        public void Vision005ObstacleAccentStaysOnTheVisibleSideAndScalesWithEffectsQuality()
        {
            const PlayerPreference effects = PlayerPreference.ReducedEffects;
            bool wasSaved = PlayerPrefs.HasKey("CrowdPunch.Settings." + effects);
            int previous = PlayerPreferences.Get(effects);
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var go = new GameObject("Obstacle accents test");
            var view = go.AddComponent<Camera>();
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            var pool = new ComicImpactPool(go.transform, settings, material);
            try
            {
                PlayerPreferences.Set(effects, 0);
                var mesh = go.GetComponentInChildren<MeshFilter>().sharedMesh;
                var contact = Vector3.forward * 3f;
                pool.Show(CombatImpactKind.Obstacle, contact, Vector3.back, .7f, brightFlash: true);
                pool.Tick(.06f, view);
                int fullVertices = mesh.vertexCount;
                Assert.That(fullVertices, Is.GreaterThan(0).And.LessThanOrEqualTo(768));
                Assert.That(System.Array.TrueForAll(mesh.vertices, vertex => vertex.z < contact.z), Is.True);
                Assert.That(System.Array.TrueForAll(mesh.colors, color => color.r <= 1f), Is.True);
                pool.Clear();

                PlayerPreferences.Set(effects, 1);
                pool.Show(CombatImpactKind.Obstacle, contact, Vector3.back, .7f);
                pool.Tick(.06f, view);
                Assert.That(mesh.vertexCount, Is.GreaterThan(0).And.LessThan(fullVertices));
                pool.Tick(.25f, view);
                Assert.That(pool.ActiveCount, Is.Zero);
            }
            finally
            {
                RestorePreference(effects, previous, wasSaved);
                pool.Dispose();
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(material);
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void Info004DeformationRestoresAuthoredScaleAndNeverTouchesPhysicsTransform()
        {
            using var world = new World("render feedback test");
            var em = world.EntityManager;
            Entity owner = em.CreateEntity(typeof(EnemyImpactFeedback), typeof(LocalTransform));
            var physics = LocalTransform.FromPositionRotationScale(new float3(1, 2, 3), quaternion.identity, 2f);
            em.SetComponentData(owner, physics);
            Entity visual = em.CreateEntity(typeof(EnemyVisualOwner), typeof(EnemyVisualDeformation),
                typeof(LocalToWorld), typeof(URPMaterialPropertyBaseColor));
            em.SetComponentData(visual, new EnemyVisualOwner { Value = owner });
            var authored = float4x4.TRS(new float3(3, 2, 1), quaternion.RotateY(.4f), new float3(.8f, 1.4f, .6f));
            em.SetComponentData(visual, new LocalToWorld { Value = authored });
            em.SetComponentData(owner, new EnemyImpactFeedback { VisualRemaining = .1f, VisualDuration = .1f,
                VisualDirection = new float3(1, 0, 0), Squash = .2f, Intensity = 1 });
            var system = world.GetOrCreateSystem<EnemyImpactVisualSystem>();
            system.Update(world.Unmanaged); em.CompleteAllTrackedJobs();
            var first = em.GetComponentData<LocalToWorld>(visual).Value;
            for (int i = 0; i < 20; i++) { system.Update(world.Unmanaged); em.CompleteAllTrackedJobs(); }
            Assert.That(em.GetComponentData<LocalToWorld>(visual).Value, Is.EqualTo(first));
            Assert.That(em.GetComponentData<LocalTransform>(owner), Is.EqualTo(physics));
            em.SetComponentData(owner, new EnemyImpactFeedback());
            system.Update(world.Unmanaged); em.CompleteAllTrackedJobs();
            Assert.That(em.GetComponentData<LocalToWorld>(visual).Value, Is.EqualTo(authored));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Info004AtlasFeedbackPreservesPaletteAndRenderAccentsDoNotAccumulate(bool exploder)
        {
            using var world = new World("atlas presentation test");
            var em = world.EntityManager;
            var owner = em.CreateEntity(typeof(EnemyImpactFeedback), typeof(EnemyLaunchState),
                typeof(CrowdPunch.Components.EnemyArchetype), typeof(LocalTransform), typeof(Unity.Physics.PhysicsVelocity));
            em.SetComponentData(owner, new CrowdPunch.Components.EnemyArchetype { Value = EnemyArchetypeKind.Baseline });
            if (exploder) em.AddComponent<ExplosiveEnemyState>(owner);
            em.SetComponentData(owner, LocalTransform.Identity);
            em.SetComponentData(owner, new Unity.Physics.PhysicsVelocity { Linear = new float3(0, 0, 3) });
            var visual = em.CreateEntity(typeof(EnemyVisualOwner), typeof(EnemyVisualDeformation),
                typeof(LocalToWorld), typeof(URPMaterialPropertyBaseColor));
            em.SetComponentData(visual, new EnemyVisualOwner { Value = owner, UsesAtlas = 1 });
            em.SetComponentData(visual, new LocalToWorld { Value = float4x4.identity });
            var colors = world.GetOrCreateSystem<EnemyReadabilitySystem>();
            var accents = world.GetOrCreateSystem<EnemyImpactVisualSystem>();
            for (int i = 0; i < 300; i++)
            {
                world.SetTime(new Unity.Core.TimeData(i / 60d, 1 / 60f));
                colors.Update(world.Unmanaged); accents.Update(world.Unmanaged); em.CompleteAllTrackedJobs();
                var matrix = em.GetComponentData<LocalToWorld>(visual).Value;
                Assert.That(math.length(matrix.c0.xyz), Is.InRange(.97f, exploder ? 1.09f : 1.03f));
                Assert.That(matrix.c3.y, Is.InRange(0f, .036f));
            }
            Assert.That(em.GetComponentData<URPMaterialPropertyBaseColor>(visual).Value.xyz, Is.EqualTo(new float3(1.15f)));
            em.SetComponentData(owner, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched });
            colors.Update(world.Unmanaged); accents.Update(world.Unmanaged); em.CompleteAllTrackedJobs();
            if (!exploder) Assert.That(em.GetComponentData<LocalToWorld>(visual).Value, Is.EqualTo(float4x4.identity));
            else Assert.That(math.length(em.GetComponentData<LocalToWorld>(visual).Value.c0.xyz), Is.InRange(1f, 1.066f));
            Assert.That(em.GetComponentData<LocalTransform>(owner), Is.EqualTo(LocalTransform.Identity));
        }

        [Test]
        public void Info004ImportedImpactPrefabsAreBoundedAndDoNotDestroyPoolSlots()
        {
            var settings = Resources.Load<CombatFeedbackSettings>("CombatFeedbackSettings");
            foreach (var prefab in new[] { settings.PunchParticles, settings.EnemyParticles,
                settings.EnvironmentParticles, settings.ExplosionParticles })
            {
                Assert.That(prefab, Is.Not.Null);
                Assert.That(prefab.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty);
                Assert.That(prefab.GetComponentsInChildren<Light>(true), Is.Empty);
                foreach (var particle in prefab.GetComponentsInChildren<ParticleSystem>(true))
                {
                    Assert.That(particle.main.loop, Is.False);
                    Assert.That(particle.main.playOnAwake, Is.False);
                    Assert.That(particle.main.stopAction, Is.EqualTo(ParticleSystemStopAction.None));
                    Assert.That(particle.main.maxParticles, Is.LessThanOrEqualTo(40));
                }
            }
        }

        [Test]
        public void Combat001TrailPoolClearsOnLaunchEndAndReusesCapacity()
        {
            var settings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            settings.MaximumTrails = 1;
            var go = new GameObject("trail pool test");
            var material = new Material(Resources.Load<Shader>("Shaders/CombatFeedback"));
            try
            {
                using var pool = new LaunchedTrailPool(go.transform, settings, material);
                pool.Begin(); pool.Show(1, 1, Vector3.zero, 20, 1); pool.End();
                var trail = go.GetComponentInChildren<TrailRenderer>();
                Assert.That(trail.emitting, Is.True);
                pool.Begin(); pool.End();
                Assert.That(trail.emitting, Is.False);
                Assert.That(trail.positionCount, Is.Zero);
                pool.Begin(); pool.Show(2, 1, Vector3.one * 100, 20, 4); pool.End();
                Assert.That(trail.emitting, Is.True);
                Assert.That(go.GetComponentsInChildren<TrailRenderer>().Length, Is.EqualTo(1));
                pool.Clear();
                Assert.That(trail.positionCount, Is.Zero);
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(material); Object.DestroyImmediate(settings); }
        }
    }
}
