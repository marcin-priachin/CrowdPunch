using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Groups;
using NUnit.Framework;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

namespace CrowdPunch.Tests
{
    public sealed partial class AuthoritativeLaunchTests
    {
        private void SolveContacts(int hz)
        {
            world.SetTime(new TimeData(++tick / (double)hz, 1f / hz));
            world.GetOrCreateSystemManaged<PhysicsSystemGroup>().Update();
            world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();
        }

        private void CapsuleCrowd()
        {
            AuditTuning();
            var material = Material.Default;
            material.Restitution = .75f;
            material.Friction = .05f;
            material.RestitutionCombinePolicy = Material.CombinePolicy.Maximum;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            var shape = CapsuleCollider.Create(new CapsuleGeometry
            {
                Radius = .5f, Vertex0 = -.5f * math.up(), Vertex1 = .5f * math.up()
            }, CollisionFilter.Default, material);
            colliders.Add(shape);
            em.SetComponentData(source, new PhysicsCollider { Value = shape });
            var mass = PhysicsMass.CreateDynamic(shape.Value.MassProperties, 1);
            mass.InverseInertia.xz = 0;
            em.SetComponentData(source, mass);
        }

        private Entity Peer(float3 point)
        {
            var peer = Body(point, em.GetComponentData<PhysicsCollider>(source).Value, true);
            em.SetComponentData(peer, em.GetComponentData<PhysicsMass>(source));
            return peer;
        }

        [TestCase(30), TestCase(60), TestCase(120)]
        public void MediumAudit_Combat012_Enemy014_OverlapSeparatesWithoutSpendingArmor(int hz)
        {
            CapsuleCrowd();
            int row = 0;
            var targets = new Entity[24];
            foreach (float overlap in new[] { 0f, .01f, .05f, .1f })
            foreach (bool armored in new[] { false, true })
            foreach (float speed in new[] { 0f, .001f, 30f })
            {
                var point = math.right() * row++ * 4;
                var seed = row == 1 ? source : Peer(point);
                SetFlight(seed, point, math.forward() * speed, true);
                var target = Peer(point + math.forward() * (1 - overlap));
                targets[row - 1] = target;
                if (!armored) continue;
                em.AddComponentData(target, EnemyArmor.Fresh);
                em.AddComponentData(target, new EnemyArmorSettings { KnockbackSpeed = 3 });
                em.AddBuffer<ArmorHitHistory>(target);
            }
            SolveContacts(hz);
            for (int lane = 0; lane < targets.Length; lane++)
            {
                var target = targets[lane];
                bool hit = lane % 3 == 2;
                if (em.HasComponent<EnemyArmor>(target))
                {
                    Assert.AreEqual(hit ? 1 : 2, em.GetComponentData<EnemyArmor>(target).Stages, $"lane {lane}");
                    Assert.AreEqual(hit ? 1 : 0, em.GetBuffer<ArmorHitHistory>(target).Length);
                }
                else
                {
                    Assert.AreEqual(hit, em.GetComponentData<EnemyLaunchState>(target).Phase == EnemyLaunchPhase.Launched);
                    Assert.AreEqual(hit, em.IsComponentEnabled<DamageRequest>(target));
                    if (!hit && lane >= 12) Assert.Greater(em.GetComponentData<PhysicsVelocity>(target).Linear.z, 0);
                }
            }
        }

        [TestCase(30), TestCase(60), TestCase(120)]
        public void MediumAudit_Vision004_FastMissHasNoPhantomBounceAndCleanHitsTransfer(int hz)
        {
            CapsuleCrowd();
            var targets = new Entity[41];
            var seeds = new Entity[41];
            for (int i = 0; i < targets.Length; i++)
            {
                float offset = .90f + .005f * i;
                float3 start = i * 10 * math.right();
                seeds[i] = i == 0 ? source : Peer(start);
                float drift = i % 2 == 0 ? 0 : 4;
                SetFlight(seeds[i], start, new float3(drift, 0, 90), true);
                targets[i] = Peer(start + new float3(offset, 0, 2.1f));
                em.SetComponentData(targets[i], new PhysicsVelocity { Linear = drift * math.right() });
            }
            for (int t = 0; t < hz / 15; t++) SolveContacts(hz);
            for (int i = 0; i < targets.Length; ++i)
            {
                var launch = em.GetComponentData<EnemyLaunchState>(targets[i]);
                if (i <= 18)
                    Assert.AreEqual(EnemyLaunchOwner.Player, launch.Owner, $"solid offset index {i}");
                if (i < 22) continue; // Allow the contact skin and floating point boundary.
                Assert.AreEqual(EnemyLaunchPhase.Active, launch.Phase, $"miss offset index {i}");
                Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(targets[i]));
                Assert.AreEqual(0, em.GetBuffer<CollisionDamageHistory>(targets[i]).Length);
                Assert.That(em.GetComponentData<PhysicsVelocity>(seeds[i]).Linear.z, Is.EqualTo(90).Within(.001f));
            }
        }

        [TestCase(.8f, true), TestCase(1.01f, false), TestCase(1.05f, false)]
        public void MediumAudit_Player003_CommittedSweepAgreesWithDisplayedContact(float offset, bool hit)
        {
            CapsuleCrowd();
            var target = Peer(new float3(offset, 0, 3.95f));
            bridge.PublishPunchPreview(UnityEngine.Vector3.back, UnityEngine.Vector3.forward, 1, 2, 5, 0, 22, 12,
                previewStrength: 90, releaseAngleDegrees: 16, useDottedTrajectory: true, trajectoryMaximumSeconds: 1);
            Preview();
            bool predicted = false;
            foreach (var point in em.GetBuffer<DisplayedLaunchPathPoint>(source))
                predicted |= point.Value.Surface == target;
            Assert.AreEqual(hit, predicted, "Displayed impact");
            Punch(90);
            for (int i = 0; i < 8; ++i) Step();
            Assert.AreEqual(hit, em.GetComponentData<EnemyLaunchState>(target).Phase == EnemyLaunchPhase.Launched);
            Assert.AreEqual(hit ? 1 : 0, em.GetBuffer<CollisionDamageHistory>(target).Length);
        }

        [Test]
        public void MediumAudit_Combat003_PoolingSeveralBodiesKeepsLiveIndicesAndExport()
        {
            CapsuleCrowd();
            var bodies = new Entity[24];
            for (int i = 0; i < bodies.Length; i++)
            {
                var body = bodies[i] = i == 0 ? source : Peer(default);
                em.SetComponentData(body, LocalTransform.FromPosition((24 - i) * 4 * math.forward()));
                em.SetComponentData(body, new PhysicsVelocity { Linear = i * math.forward() });
            }
            using var query = em.CreateEntityQuery(typeof(PhysicsWorldSingleton));
            int active = bodies.Length;
            for (int step = 0; step < 6; step++)
            {
                if (step > 0) for (int j = 0; j < 3; j++) em.SetEnabled(bodies[--active], false);
                SolveContacts(60);
                var physics = query.GetSingleton<PhysicsWorldSingleton>().PhysicsWorld;
                Assert.AreEqual(active, physics.NumDynamicBodies);
                for (int i = 0; i < active; i++)
                {
                    int slot = physics.GetRigidBodyIndex(bodies[i]);
                    Assert.That(slot, Is.InRange(0, active - 1));
                    Assert.AreEqual(bodies[i], physics.Bodies[slot].Entity);
                    Assert.That(em.GetComponentData<LocalTransform>(bodies[i]).Position.z,
                        Is.EqualTo((24 - i) * 4 + i * (step + 1) / 60f).Within(.001f));
                }
            }
        }

        [TestCase(24, false), TestCase(88, true), TestCase(208, false), TestCase(208, true)]
        public void MediumAudit_Combat003_PackedChainsIgnoreChunkOrder(int count, bool parallel)
        {
            CapsuleCrowd();
            using var query = em.CreateEntityQuery(typeof(Unity.Physics.PhysicsStep));
            var step = query.GetSingleton<Unity.Physics.PhysicsStep>();
            step.MultiThreaded = (byte)(parallel ? 1 : 0);
            em.SetComponentData(query.GetSingletonEntity(), step);
            var bodies = new Entity[count];
            bodies[0] = source;
            for (int i = 1; i < count; ++i) bodies[i] = Peer(default);
            var launched = new bool[count];
            var damage = new float[count];
            var velocities = new float3[count];
            for (int pass = 0; pass < 3; pass++)
            {
                if (pass == 1) System.Array.Reverse(bodies);
                if (pass == 2)
                {
                    var random = new Unity.Mathematics.Random(42);
                    for (int i = count - 1; i > 0; --i)
                    {
                        int j = random.NextInt(i + 1);
                        (bodies[i], bodies[j]) = (bodies[j], bodies[i]);
                    }
                }
                for (int i = 0; i < count; ++i)
                {
                    var e = bodies[i];
                    float3 p = count == 208 ? new float3((i / 16 + 6) % 13 - 6, 0, i % 16) : i * math.forward();
                    em.SetComponentData(e, LocalTransform.FromPosition(p * .995f));
                    em.SetComponentData(e, new PhysicsVelocity());
                    em.SetComponentData(e, new EnemyLaunchState());
                    em.SetComponentEnabled<DamageRequest>(e, false);
                    em.GetBuffer<CollisionDamageHistory>(e).Clear();
                }
                SetFlight(bodies[0], default, math.forward() * 90, true);
                SolveContacts(60);
                int hits = 0;
                for (int i = 0; i < count; ++i)
                {
                    var e = bodies[i];
                    var launch = em.GetComponentData<EnemyLaunchState>(e);
                    bool flying = launch.Phase == EnemyLaunchPhase.Launched;
                    float amount = em.IsComponentEnabled<DamageRequest>(e) ? em.GetComponentData<DamageRequest>(e).Amount : 0;
                    float3 v = em.GetComponentData<PhysicsVelocity>(e).Linear;
                    if (amount > 0) hits++;
                    if (flying) Assert.AreEqual(42, launch.OriginatingPunchSequence);
                    if (pass == 0) { launched[i] = flying; damage[i] = amount; velocities[i] = v; }
                    else
                    {
                        Assert.AreEqual(launched[i], flying, $"slot {i}");
                        Assert.AreEqual(damage[i], amount, .001f);
                        Assert.Less(math.distance(v, velocities[i]), .001f, $"export slot {i}");
                    }
                }
                Assert.Greater(hits, 2, "A stationary middle body transfers momentum in the same solve.");
            }
        }

        [TestCase(true, false, "flying", 42)]
        [TestCase(false, true, "flying", 71)]
        [TestCase(true, true, "flying", 71)]
        [TestCase(false, false, "flying", 0)]
        [TestCase(true, false, "active", 42)]
        [TestCase(true, false, "recovering", 42)]
        [TestCase(true, false, "intentional", -1)]
        [TestCase(true, false, "spent", -1)]
        [TestCase(true, false, "pool", -1)]
        public void MediumAudit_Enemy013_DasherContactUsesFlyingExploderPrecedence(
            bool player, bool playerBomb, string mode, int punch)
        {
            var bomb = Peer(default);
            SetFlight(source, -.7f * math.forward(), 36 * math.forward(), player);
            if (mode == "intentional") em.SetComponentData(source, new EnemyLaunchState());
            em.AddComponentData(source, new DasherState
            {
                Phase = player ? DasherPhase.Dashing : DasherPhase.Positioning,
                PreviousPosition = -1.3f * math.forward(), PreservedLaunchedVelocity = 36 * math.forward(),
                NormalizedLaunchSequence = 1
            });
            em.AddComponentData(source, new DasherSettings { DashSpeed = 36, LaunchedEnemyDamage = 25 });
            em.AddBuffer<DasherHitHistory>(source);
            foreach (var e in new[] { source, bomb })
                em.AddComponentData(e, new EnemyContactDamageSettings { ContactRadius = .75f });
            em.AddComponent<KnockbackResponse>(bomb);
            em.AddComponentData(bomb, new ExplosiveEnemyState { HasExploded = (byte)(mode == "spent" ? 1 : 0) });
            em.AddComponent<ExplosiveDetonationRequest>(bomb);
            em.SetComponentEnabled<ExplosiveDetonationRequest>(bomb, false);
            em.SetComponentEnabled<RespawnRequest>(bomb, mode == "pool");
            bool grounded = mode == "active" || mode == "recovering";
            em.SetComponentData(bomb, new EnemyLaunchState
            {
                Owner = playerBomb ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Boss,
                Phase = grounded ? (mode == "active" ? EnemyLaunchPhase.Active : EnemyLaunchPhase.Recovering)
                    : EnemyLaunchPhase.Launched,
                LaunchSequence = 7, OriginatingPunchSequence = playerBomb ? 71u : 0u
            });
            world.SetTime(new TimeData(Dt, Dt));
            var system = world.GetOrCreateSystem<DasherEnemyImpactSystem>();
            system.Update(world.Unmanaged);
            system.Update(world.Unmanaged);
            Assert.AreEqual(punch >= 0, em.IsComponentEnabled<ExplosiveDetonationRequest>(bomb));
            if (punch >= 0)
            {
                var trigger = em.GetComponentData<ExplosiveDetonationRequest>(bomb).Trigger;
                Assert.AreEqual(punch, trigger.PunchSequence);
                Assert.AreEqual(punch > 0 ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Boss, trigger.Owner);
            }
            Assert.AreEqual(grounded, em.IsComponentEnabled<DamageRequest>(bomb));
            Assert.AreEqual(grounded ? 1 : 0, em.GetBuffer<DasherHitHistory>(source).Length);
        }

        private void ContactTarget(Entity e, EnemyArchetypeKind kind)
        {
            using var query = em.CreateEntityQuery(typeof(PlayerSnapshot));
            em.SetComponentData(query.GetSingletonEntity(), new PlayerSnapshot
                { IsAvailable = true, Position = .8f * math.right(), Radius = .5f });
            em.AddComponentData(e, new EnemyArchetype { Value = kind });
            em.AddComponentData(e, new EnemyContactDamageSettings { DamagePercent = .05f, ContactRadius = .75f,
                PlayerInvincibilitySeconds = .5f, PushStrength = 10 });
        }

        [TestCase(5, true), TestCase(31, false)]
        public void MediumAudit_Combat012_EliteLethalCollisionSettlesBeforeContact(int hp, bool lethal)
        {
            CapsuleCrowd();
            var victim = Peer(default);
            ContactTarget(victim, EnemyArchetypeKind.Elite);
            em.SetComponentData(victim, new EnemyTier { Value = EnemyCombatTier.Elite });
            em.AddComponent<ElitePunchState>(victim);
            em.SetComponentData(victim, new Health { Current = hp, Max = 100 });
            SetFlight(source, -.999f * math.forward(), 30 * math.forward(), true);
            int hits = 0;
            bridge.EnemyContactHitReceived += (_, _, _) => hits++;
            SolveContacts(60);
            Assert.AreEqual(30, em.GetComponentData<DamageRequest>(victim).Amount);
            var group = world.GetOrCreateSystemManaged<GamePostPhysicsGroup>();
            group.AddSystemToUpdateList(world.GetOrCreateSystemManaged<PlayerContactDamageSystem>());
            group.AddSystemToUpdateList(world.GetOrCreateSystem<CollisionDefeatSystem>());
            group.SortSystems();
            group.Update();
            Assert.AreEqual(lethal ? 0 : 1, hits);
            Assert.AreEqual(lethal, em.IsComponentEnabled<DeathRequest>(victim));
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);
            Assert.AreEqual(lethal ? 0 : 1, em.GetComponentData<Health>(victim).Current);
            if (lethal) Assert.AreEqual(42, em.GetComponentData<EnemyDamageState>(victim).DefeatPunchSequence);
        }

        [TestCase(DragonFlamePhase.Cooldown), TestCase(DragonFlamePhase.Warning), TestCase(DragonFlamePhase.Active)]
        public void MediumAudit_Dragon001_OrdinaryTouchNeverSendsPushOrDamage(DragonFlamePhase phase)
        {
            ContactTarget(source, EnemyArchetypeKind.Dragon);
            em.AddComponentData(source, new DragonFlameState { Phase = phase });
            int hits = 0;
            bridge.EnemyContactHitReceived += (_, _, _) => hits++;
            var contact = world.GetOrCreateSystemManaged<PlayerContactDamageSystem>();
            contact.Update();
            Assert.AreEqual(0, hits);
            ContactTarget(Peer(default), EnemyArchetypeKind.Baseline);
            contact.Update();
            Assert.AreEqual(1, hits);
        }
    }
}
