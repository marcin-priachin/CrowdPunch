using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.InputBridge;
using CrowdPunch.Systems.Physics;
using NUnit.Framework;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Tests
{
    public sealed partial class AuthoritativeLaunchTests
    {
        private void AuditTuning()
        {
            using var query = em.CreateEntityQuery(typeof(EnemyLaunchSettings));
            em.SetComponentData(query.GetSingletonEntity(), new EnemyLaunchSettings
            {
                MinimumPropagationImpulse = 1.5f, MinimumDamageImpulse = 2,
                BaseCollisionDamageMultiplier = .5f, DamageMultiplierPerExcessImpulse = .2f,
                MaximumCollisionDamageMultiplier = 3, MaximumPlayerImpactDamage = 25,
                PlayerOwnedLaunchDamageReduction = .8f, UsefulMomentumSpeed = 25,
                LowMomentumPeriod = .25f, RecoveryDuration = .6f
            });
        }

        private void SetFlight(Entity body, float3 position, float3 velocity, bool player, float damage = 10)
        {
            em.SetComponentData(body, LocalTransform.FromPosition(position));
            em.SetComponentData(body, new PhysicsVelocity { Linear = velocity });
            var launch = new EnemyLaunchState();
            EnemyLaunchTransition.Begin(ref launch, EnemyLaunchCause.EnemyCollision, damage,
                player ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Boss, player ? 42u : 0u);
            em.SetComponentData(body, launch);
        }

        // PC-01: impulse 1.74 can propagate, but must not hide the 10.53 hit in the same layer.
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void CollisionConsistency_Combat012_StrongContactWinsBeforePhaseChanges(bool reverse, bool bothPlayer)
        {
            AuditTuning();
            var material = Unity.Physics.Material.Default;
            material.Restitution = .75f;
            material.RestitutionCombinePolicy = Unity.Physics.Material.CombinePolicy.Maximum;
            material.Friction = .05f;
            material.CollisionResponse = CollisionResponsePolicy.CollideRaiseCollisionEvents;
            var capsule = Unity.Physics.CapsuleCollider.Create(new CapsuleGeometry
            {
                Radius = .5f, Vertex0 = -.5f * math.up(), Vertex1 = .5f * math.up()
            }, CollisionFilter.Default, material);
            colliders.Add(capsule);
            var second = Body(default, capsule, true);
            var target = Body(default, capsule, true);
            em.SetComponentData(source, new PhysicsCollider { Value = capsule });
            foreach (var e in new[] { source, second, target })
            {
                var mass = PhysicsMass.CreateDynamic(capsule.Value.MassProperties, 1);
                mass.InverseInertia.xz = 0;
                em.SetComponentData(e, mass);
            }
            em.SetComponentData(target, new Health { Current = 5, Max = 5 });
            var strong = reverse ? second : source;
            var weak = reverse ? source : second;
            SetFlight(strong, -.998f * math.right(), 12 * math.right(), true);
            SetFlight(weak, -.998f * math.forward(), 1.9f * math.forward(), bothPlayer, bothPlayer ? 10 : 8);
            PhysicsStep();
            world.GetOrCreateSystem<EnemyLaunchCollisionSystem>().Update(world.Unmanaged);
            em.CompleteAllTrackedJobs();

            var launch = em.GetComponentData<EnemyLaunchState>(target);
            Assert.AreEqual(EnemyLaunchOwner.Player, launch.Owner);
            Assert.AreEqual(42, launch.OriginatingPunchSequence);
            Assert.AreEqual(1, launch.LaunchSequence);
            Assert.AreEqual(1, em.GetBuffer<CollisionDamageHistory>(target).Length);
            Assert.AreEqual(strong, em.GetBuffer<CollisionDamageHistory>(target)[0].Source);
            Assert.That(em.GetComponentData<DamageRequest>(target).Amount, Is.InRange(21f, 23f));
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);
            Assert.AreEqual(0, em.GetComponentData<Health>(target).Current);
            Assert.AreEqual(1, em.GetComponentData<EnemyDamageState>(target).IsDefeatDeferred);
            for (int i = 0; i < 16; i++)
            {
                world.SetTime(new TimeData(++tick * Dt, Dt));
                world.GetOrCreateSystem<EnemyRecoverySystem>().Update(world.Unmanaged);
            }
            Assert.AreEqual(EnemyLaunchPhase.Defeated, em.GetComponentData<EnemyLaunchState>(target).Phase);
            Assert.IsTrue(em.IsComponentEnabled<DeathRequest>(target));
        }

        // PC-02: equal entry uses the player chain. An earlier Boss crossing beats a later player.
        [TestCase(false, false, false)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(true, true, false)]
        [TestCase(false, false, true)]
        [TestCase(true, false, true)]
        public void CollisionConsistency_Enemy007_SweepsRespectTimeAndStableTies(bool reverse, bool earlierBoss, bool sameOwner)
        {
            AuditTuning();
            Entity boss = Body(default, colliders[0], true);
            Entity target = Body(default, colliders[0], true);
            em.AddComponentData(target, new EnemyContactDamageSettings { ContactRadius = .75f });
            em.AddComponent<KnockbackResponse>(target);
            foreach (var body in reverse ? new[] { boss, source } : new[] { source, boss })
            {
                bool player = body == source || sameOwner;
                float3 dir = body == source ? math.right() : math.forward();
                float distance = player && earlierBoss ? 1.9f : 1.3f;
                SetFlight(body, -dir * (distance - .6f), dir * 36, player);
                em.AddComponentData(body, new DasherSettings { DashSpeed = 36, LaunchedEnemyDamage = 25,
                    LaunchedEnemyKnockback = 90, LaunchedImpactPositionWeight = .35f });
                em.AddComponentData(body, new DasherState
                {
                    Phase = player ? DasherPhase.Dashing : DasherPhase.Positioning,
                    PreviousPosition = -dir * distance, PreservedLaunchedVelocity = dir * 36, NormalizedLaunchSequence = 1
                });
                em.AddComponentData(body, new EnemyContactDamageSettings { ContactRadius = .75f });
                em.AddBuffer<DasherHitHistory>(body);
            }

            world.SetTime(new TimeData(Dt, Dt));
            world.GetOrCreateSystem<DasherEnemyImpactSystem>().Update(world.Unmanaged);
            var launched = em.GetComponentData<EnemyLaunchState>(target);
            Assert.AreEqual(earlierBoss ? EnemyLaunchOwner.Boss : EnemyLaunchOwner.Player, launched.Owner);
            Assert.AreEqual(earlierBoss ? 0u : 42u, launched.OriginatingPunchSequence);
            Assert.AreEqual(1, launched.LaunchSequence);
            Assert.AreEqual(25, em.GetComponentData<DamageRequest>(target).Amount);
            Assert.AreEqual(1, em.GetBuffer<DasherHitHistory>(earlierBoss ? boss : source).Length);
            Assert.AreEqual(0, em.GetBuffer<DasherHitHistory>(earlierBoss ? source : boss).Length);
            float3 expected = (earlierBoss ? math.forward() : math.right()) * 90;
            Assert.Less(math.distance(expected, em.GetComponentData<ExternalImpulse>(target).Value), .001f);
        }

        // PC-04: a feedback component moves one source into a different chunk.
        [TestCase(false, false, 5)]
        [TestCase(true, false, 5)]
        [TestCase(false, true, 5)]
        [TestCase(true, true, 5)]
        [TestCase(true, true, 35)]
        [TestCase(false, false, 100)]
        public void CollisionConsistency_Enemy013_BlastWaveKeepsOneCauseAndAllForces(bool reverse, bool split, int hp)
        {
            Entity other = Body(default, colliders[0], true);
            Entity target = Body(default, colliders[0], true);
            Entity playerBomb = reverse ? other : source;
            em.SetComponentData(target, new Health { Current = hp, Max = hp });
            foreach (var body in new[] { source, other })
            {
                bool player = body == playerBomb;
                em.SetComponentData(body, LocalTransform.FromPosition(-6 * (player ? math.right() : math.forward())));
                em.AddComponentData(body, new ExplosiveEnemySettings { Radius = 7, Damage = 20, NormalEnemyKnockbackForce = 16 });
                em.AddComponent<ExplosiveEnemyState>(body);
                em.AddComponentData(body, new ExplosiveDetonationRequest { Trigger = new LaunchChainAttribution
                    { Owner = player ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Enemy, PunchSequence = player ? 42u : 0u } });
            }
            if (split) em.AddComponent<EnemyImpactFeedback>(playerBomb);
            world.SetTime(new TimeData(Dt, Dt));
            var explosions = world.GetOrCreateSystemManaged<ExplosionResolutionSystem>();
            explosions.Update();
            explosions.Update();
            Assert.AreEqual(40, em.GetComponentData<DamageRequest>(target).Amount);
            Assert.AreEqual(new float3(16, 0, 16), em.GetComponentData<ExternalImpulse>(target).Value);
            var launch = em.GetComponentData<EnemyLaunchState>(target);
            Assert.AreEqual(1, launch.LaunchSequence);
            Assert.AreEqual(20, launch.LaunchDamage);
            Assert.AreEqual(EnemyLaunchOwner.Player, launch.Owner);
            Assert.AreEqual(42, launch.OriginatingPunchSequence);
            world.GetOrCreateSystem<DamageApplicationSystem>().Update(world.Unmanaged);
            Assert.AreEqual(math.max(0, hp - 40), em.GetComponentData<Health>(target).Current);
            Assert.AreEqual(hp <= 40 ? 42u : 0u, em.GetComponentData<EnemyDamageState>(target).DefeatPunchSequence);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CollisionConsistency_Enemy013_SecondWaveInheritsTheSameTrigger(bool reverse)
        {
            Entity other = Body(default, colliders[0], true);
            Entity relay = Body(default, colliders[0], true);
            Entity victim = Body(math.forward() * 6, colliders[0], true);
            Entity playerBomb = reverse ? other : source;
            foreach (var e in new[] { source, other, relay })
            {
                bool player = e == playerBomb;
                if (e != relay)
                    em.SetComponentData(e, LocalTransform.FromPosition(math.right() * (player ? -6 : 6)));
                em.AddComponentData(e, new ExplosiveEnemySettings { Radius = 7, Damage = 20, NormalEnemyKnockbackForce = 16 });
                em.AddComponent<ExplosiveEnemyState>(e);
                em.AddComponentData(e, new ExplosiveDetonationRequest { Trigger = new LaunchChainAttribution
                    { Owner = player ? EnemyLaunchOwner.Player : EnemyLaunchOwner.Enemy, PunchSequence = player ? 42u : 0u } });
                em.SetComponentEnabled<ExplosiveDetonationRequest>(e, e != relay);
            }
            world.SetTime(new TimeData(Dt, Dt));
            world.GetOrCreateSystemManaged<ExplosionResolutionSystem>().Update();
            Assert.AreEqual(1, em.GetComponentData<ExplosiveEnemyState>(relay).HasExploded);
            Assert.AreEqual(42, em.GetComponentData<EnemyDamageState>(relay).DefeatPunchSequence);
            Assert.AreEqual(1, em.GetComponentData<EnemyLaunchState>(relay).LaunchSequence);
            var result = em.GetComponentData<EnemyLaunchState>(victim);
            Assert.AreEqual(EnemyLaunchOwner.Player, result.Owner);
            Assert.AreEqual(42, result.OriginatingPunchSequence);
            Assert.AreEqual(20, em.GetComponentData<DamageRequest>(victim).Amount);
            Assert.AreEqual(math.forward() * 16, em.GetComponentData<ExternalImpulse>(victim).Value);
        }

        // PC-05: entries are already combined per source before the boss opens its protection window.
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void CollisionConsistency_Chicken005_Roll005_StrongestHitAndBothReceipts(bool rolling, bool reverse)
        {
            Entity strong = Body(default, colliders[0], true);
            SetFlight(source, math.right(), default, true);
            SetFlight(strong, math.forward(), default, true);
            Entity boss = em.CreateEntity(typeof(Health), typeof(PhysicsVelocity), typeof(LocalTransform));
            em.SetComponentData(boss, new Health { Current = 500, Max = 500 });
            world.SetTime(new TimeData(Dt, Dt));
            if (rolling)
            {
                em.AddComponentData(boss, new RollingBoss { Stage = 1, Phase = RollingPhase.Pause });
                em.AddComponentData(boss, new RollingTuning { Invulnerability = .75f, StageTwoThreshold = .66f });
                em.AddBuffer<RollingHitHistory>(boss);
                em.AddBuffer<RollingHit>(boss);
            }
            else
            {
                em.AddComponentData(boss, new ChickenBoss { Stage = 1, Phase = ChickenPhase.Pause });
                em.AddComponentData(boss, new ChickenTuning { Invulnerability = 1.15f });
                em.AddBuffer<ChickenHitHistory>(boss);
                em.AddBuffer<ChickenHit>(boss);
            }
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var e in reverse ? new[] { strong, source } : new[] { source, strong })
                {
                    float damage = e == strong ? 30 : 5;
                    if (rolling) RollingDamageResolution.Queue(em, boss, e, 1, damage);
                    else ChickenDamageResolution.Queue(em, boss, e, 1, damage);
                }
                if (rolling)
                {
                    world.GetOrCreateSystem<RollingDamageSystem>().Update(world.Unmanaged);
                    Assert.AreEqual(2, em.GetBuffer<RollingHitHistory>(boss).Length);
                    Assert.AreEqual(math.forward(), em.GetComponentData<RollingBoss>(boss).HitDirection);
                }
                else
                {
                    world.GetOrCreateSystem<ChickenDamageSystem>().Update(world.Unmanaged);
                    Assert.AreEqual(2, em.GetBuffer<ChickenHitHistory>(boss).Length);
                }
                Assert.AreEqual(470, em.GetComponentData<Health>(boss).Current);
                world.SetTime(new TimeData(2, Dt)); // Re-entry after protection must not revive discarded hits.
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CollisionConsistency_Boss001_HeadChoosesStrongestAfterInterception(bool reverse)
        {
            Entity second = Body(default, colliders[0], true);
            SetFlight(reverse ? second : source, -math.right() * .998f, math.right() * 12, true, 5);
            SetFlight(reverse ? source : second, -math.forward() * .998f, math.forward() * 12, true, 30);
            Entity head = Body(default, colliders[0], false);
            em.AddComponentData(head, new BossPart { Encounter = head, Kind = BossPartKind.Head });
            em.AddComponentData(head, new BossEncounter { Stage = 1, Cycle = BossCycle.Opening });
            em.AddComponentData(head, new BossTuning { Invulnerability = 1, StageTwoThreshold = .66f });
            em.AddComponentData(head, new Health { Current = 500, Max = 500 });
            em.AddComponent<BossImpactFeedback>(head);
            em.AddBuffer<CollisionDamageHistory>(head);
            PhysicsStep();
            world.GetOrCreateSystem<BossCollisionSystem>().Update(world.Unmanaged);
            Assert.AreEqual(470, em.GetComponentData<Health>(head).Current);
            Assert.AreEqual(2, em.GetBuffer<CollisionDamageHistory>(head).Length);
        }

        // PC-08: same continuous paths across frames with zero, one or several fixed steps.
        [TestCase(30, -1.52f, 0)]
        [TestCase(60, -1.52f, 0)]
        [TestCase(120, -1.52f, 0)]
        [TestCase(0, -1.52f, 0)]
        [TestCase(30, 0f, 1)]
        [TestCase(60, 0f, 1)]
        [TestCase(120, 0f, 1)]
        [TestCase(0, 0f, 1)]
        public void CollisionConsistency_Combat015_CrossingUsesTheFixedInterval(int hz, float offset, int expected)
        {
            AuditTuning();
            using var query = em.CreateEntityQuery(typeof(PlayerSnapshot));
            em.AddBuffer<PlayerMotionSample>(query.GetSingletonEntity());
            em.AddComponentData(source, new EnemyContactDamageSettings { ContactRadius = .75f });
            em.AddComponent<LaunchedBodyStep>(source);
            SetFlight(source, default, math.forward() * 60, false);
            bridge.PublishPlayerHealth(100, 100);
            int hits = 0;
            bridge.EnemyContactHitReceived += (amount, protection, impulse) => hits++;
            var frameSystem = world.GetOrCreateSystem<PlayerMotionCaptureSystem>();
            var capture = world.GetOrCreateSystem<ImpactVelocityCaptureSystem>();
            var sync = world.GetOrCreateSystem<PlayerBridgeSystem>();
            var impact = world.GetOrCreateSystemManaged<LaunchedEnemyPlayerImpactSystem>();
            float3 PlayerAt(double t) => new float3(offset + 12 * ((float)t - .1f), 0, 6);
            double frameEnd = 0;
            for (int i = 0; tick < 12; i++)
            {
                float frameDt = 1f / (hz > 0 ? hz : new[] { 120, 120, 20, 60 }[i % 4]);
                float3 start = PlayerAt(frameEnd);
                frameEnd += frameDt;
                float3 end = PlayerAt(frameEnd);
                world.SetTime(new TimeData(frameEnd, frameDt));
                uint sequence = bridge.PublishMovement(start, end, .5f, frameDt);
                bridge.PublishPlayerSnapshot(end, math.forward(), .5f);
                bridge.ResolveMovement(sequence, end);
                frameSystem.Update(world.Unmanaged);
                while (tick < 12 && (tick + 1) * (double)Dt <= frameEnd + 1e-8)
                {
                    world.SetTime(new TimeData((tick + 1) * (double)Dt, Dt));
                    sync.Update(world.Unmanaged);
                    capture.Update(world.Unmanaged);
                    PhysicsStep();
                    impact.Update();
                }
            }
            Assert.AreEqual(expected, hits);
            Assert.AreEqual(expected, em.GetComponentData<EnemyLaunchState>(source).PlayerImpactLaunchSequence);
        }

        [Test]
        public void CollisionConsistency_Combat015_ResetDiscardsOldFrameWithoutSweepingAcrossSpawn()
        {
            using var query = em.CreateEntityQuery(typeof(PlayerSnapshot));
            var player = query.GetSingletonEntity();
            em.AddBuffer<PlayerMotionSample>(player);
            var capture = world.GetOrCreateSystem<PlayerMotionCaptureSystem>();
            world.SetTime(new TimeData(.5 * Dt, .5f * Dt));
            bridge.PublishPlayerSnapshot(-math.right(), math.forward(), .5f);
            capture.Update(world.Unmanaged);
            bridge.PublishMovement(-math.right(), float3.zero, .5f, .5f * Dt);
            bridge.PublishPlayerSnapshot(math.right(), math.forward(), .5f);
            bridge.ClearMovement();
            world.SetTime(new TimeData(Dt, .5f * Dt));
            capture.Update(world.Unmanaged);
            var samples = em.GetBuffer<PlayerMotionSample>(player);
            Assert.AreEqual(1, samples.Length);
            Assert.AreEqual(math.right(), samples[0].Start);
            Assert.AreEqual(math.right(), samples[0].End);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CollisionConsistency_Combat015_ReboundUsesCapturedSegment(bool alongRealPath)
        {
            AuditTuning();
            using var query = em.CreateEntityQuery(typeof(PlayerSnapshot));
            em.SetComponentData(query.GetSingletonEntity(), new PlayerSnapshot { IsAvailable = true,
                Position = math.right() * (alongRealPath ? -1 : 1), Radius = .25f });
            em.AddComponentData(source, new EnemyContactDamageSettings { ContactRadius = .25f });
            em.AddComponent<LaunchedBodyStep>(source);
            SetFlight(source, -math.right() * 2, math.right() * 120, false);
            world.SetTime(new TimeData(Dt, Dt));
            world.GetOrCreateSystem<ImpactVelocityCaptureSystem>().Update(world.Unmanaged);
            em.SetComponentData(source, LocalTransform.Identity);
            em.SetComponentData(source, new PhysicsVelocity { Linear = -math.right() * 120 });
            world.GetOrCreateSystemManaged<LaunchedEnemyPlayerImpactSystem>().Update();
            Assert.AreEqual(alongRealPath ? 1u : 0u, em.GetComponentData<EnemyLaunchState>(source).PlayerImpactLaunchSequence);
        }
    }
}
