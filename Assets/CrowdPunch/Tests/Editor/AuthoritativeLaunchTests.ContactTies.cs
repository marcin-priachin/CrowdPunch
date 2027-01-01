using CrowdPunch.Components;
using CrowdPunch.Systems.Combat;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace CrowdPunch.Tests
{
    public sealed partial class AuthoritativeLaunchTests
    {
        [TestCase(EnemyArchetypeKind.MushroomShooter, true)]
        [TestCase(EnemyArchetypeKind.Sporella, true)]
        [TestCase(EnemyArchetypeKind.MushroomShooter, false)]
        [TestCase(EnemyArchetypeKind.Sporella, false)]
        public void Combat015_DirectPunchProtectsAgainstShooterContact(EnemyArchetypeKind kind, bool planted)
        {
            ContactTarget(source, kind);
            if (kind == EnemyArchetypeKind.MushroomShooter)
            {
                em.AddBuffer<MushroomBeamImpact>(source);
                em.AddComponentData(source, new MushroomShooterSettings { FireInPlaceOnHit = planted });
            }
            else
            {
                em.AddComponent<SporellaImpactBurst>(source);
                em.AddBuffer<SporellaImpactHistory>(source);
                var tuning = SporellaSettings.Default;
                tuning.FireInPlaceOnHit = planted;
                em.AddComponentData(source, tuning);
            }
            Assert.That(PunchResolution.TryApply(em, source, new PunchSpecification
            {
                Origin = -math.forward(), Direction = math.forward(), Range = 2f, Radius = 1f,
                Strength = 12f, Damage = 1f, Cause = EnemyLaunchCause.PlayerPunch, AffectActive = 1, PunchSequence = 7
            }), Is.True);
            if (!planted)
            {
                var flight = em.GetComponentData<EnemyLaunchState>(source);
                Assert.That(flight.Phase, Is.EqualTo(EnemyLaunchPhase.Launched));
                Assert.That(LaunchedEnemyPlayerImpactSystem.CanDamagePlayer(flight), Is.False);
                EnemyLaunchTransition.Begin(ref flight, EnemyLaunchCause.EnemyCollision, 10f, EnemyLaunchOwner.Player, 7);
                Assert.That(LaunchedEnemyPlayerImpactSystem.CanDamagePlayer(flight), Is.True);
                return;
            }

            int hits = 0;
            bridge.EnemyContactHitReceived += (_, _, _) => hits++;
            var contact = world.GetOrCreateSystemManaged<PlayerContactDamageSystem>();
            contact.Update();
            Assert.That(hits, Is.Zero);
            if (kind == EnemyArchetypeKind.MushroomShooter)
                em.GetBuffer<MushroomBeamImpact>(source).Clear();
            else
                em.SetComponentData(source, default(SporellaImpactBurst));
            contact.Update();
            Assert.That(hits, Is.EqualTo(1));
        }

        private void AssertContactPush(float3 expected, float damage = .05f, float protection = .5f)
        {
            using var players = em.CreateEntityQuery(typeof(PlayerSnapshot));
            em.SetComponentData(players.GetSingletonEntity(), new PlayerSnapshot { IsAvailable = true, Radius = .5f });
            int calls = 0;
            bridge.EnemyContactHitReceived += (amount, seconds, impulse) =>
            {
                calls++;
                Assert.That(amount, Is.EqualTo(damage).Within(.00001f));
                Assert.That(seconds, Is.EqualTo(protection).Within(.00001f));
                float3 push = impulse;
                Assert.IsTrue(math.all(math.isfinite(push)));
                Assert.That(math.distance(push, expected), Is.LessThan(.0001f));
            };
            world.GetOrCreateSystemManaged<PlayerContactDamageSystem>().Update();
            Assert.AreEqual(1, calls);
        }

        // PC-16. Reverse the order of entering the query, keeping both world positions fixed.
        [Test]
        public void ContactTies_Enemy012_OppositionRetainsFullPush(
            [Values(0f, -.00005f, .00005f, -.001f, .001f)] float offset, [Values] bool reverse)
        {
            var other = Peer((.8f + offset) * math.right());
            em.SetComponentData(source, LocalTransform.FromPosition(-.8f * math.right()));
            ContactTarget(reverse ? other : source, EnemyArchetypeKind.Baseline);
            ContactTarget(reverse ? source : other, EnemyArchetypeKind.Baseline);
            AssertContactPush((offset == -.001f ? -10 : 10) * math.right());
        }

        [TestCase(false, false), TestCase(false, true), TestCase(true, false), TestCase(true, true)]
        public void ContactTies_Combat013_ThreeWayByWallUsesTrueNearestBand(bool reverse, bool staggerDistances)
        {
            Wall(1f);
            float step = staggerDistances ? .000075f : 0;
            em.SetComponentData(source, LocalTransform.FromPosition(-.8f * math.right()));
            var back = Peer(-(.8f + step) * math.forward());
            var right = Peer((.8f + 2 * step) * math.right());
            ContactTarget(reverse ? right : source, EnemyArchetypeKind.Baseline);
            ContactTarget(back, EnemyArchetypeKind.Baseline);
            ContactTarget(reverse ? source : right, EnemyArchetypeKind.Baseline);
            // Height still counts and ineligible contacts may not bias the tie.
            ContactTarget(Peer(2 * math.up()), EnemyArchetypeKind.Baseline);
            ContactTarget(Peer(default), EnemyArchetypeKind.Dragon);
            var expected = staggerDistances ? math.normalize(math.right() + math.forward()) : math.forward();
            AssertContactPush(10 * expected);
        }

        [TestCase(false), TestCase(true)]
        public void ContactTies_Enemy012_CoincidentCentersChooseOneWholeProfile(bool reverse)
        {
            var other = Peer(default);
            ContactTarget(reverse ? other : source, EnemyArchetypeKind.Baseline);
            ContactTarget(reverse ? source : other, EnemyArchetypeKind.Baseline);
            em.SetComponentData(other, new EnemyContactDamageSettings
            {
                DamagePercent = .08f, PushStrength = 6, PlayerInvincibilitySeconds = .3f, ContactRadius = .75f
            });
            AssertContactPush(-6 * math.forward(), .08f, .3f);
        }

        private Entity ShieldTarget(byte stages)
        {
            var target = Peer(default);
            em.AddComponentData(target, new EnemyArmor { Stages = stages });
            em.AddComponentData(target, new EnemyArmorSettings
                { KnockbackSpeed = 3, InvulnerabilityDuration = .25f, StaggerDuration = .3f });
            em.AddBuffer<ArmorHitHistory>(target);
            return target;
        }

        private float2 AssertShieldRecoil(Entity target, int stages, int records)
        {
            var armor = em.GetComponentData<EnemyArmor>(target);
            Assert.AreEqual(stages, armor.Stages);
            Assert.AreEqual(1, armor.HitSequence);
            Assert.That(armor.ProtectedUntil, Is.EqualTo(world.Time.ElapsedTime + .25).Within(.00001));
            Assert.That(armor.StaggerUntil, Is.EqualTo(world.Time.ElapsedTime + .3).Within(.00001));
            Assert.AreEqual(records, em.GetBuffer<ArmorHitHistory>(target).Length);
            Assert.AreEqual(EnemyLaunchPhase.Active, em.GetComponentData<EnemyLaunchState>(target).Phase);
            Assert.AreEqual(100, em.GetComponentData<Health>(target).Current);
            Assert.IsFalse(em.IsComponentEnabled<DamageRequest>(target));
            float2 recoil = em.GetComponentData<PhysicsVelocity>(target).Linear.xz;
            Assert.IsTrue(math.all(math.isfinite(recoil)));
            Assert.That(math.length(recoil), Is.EqualTo(3).Within(.0001f));
            return recoil;
        }

        [TestCase(false, 30), TestCase(true, 30), TestCase(false, 60), TestCase(true, 60),
         TestCase(false, 120), TestCase(true, 120)]
        public void ContactTies_Enemy014_EqualPerpendicularHitsShareOneRecoil(bool reverse, int hz)
        {
            CapsuleCrowd();
            var other = Peer(default);
            var target = ShieldTarget(2);
            SetFlight(reverse ? other : source, -.998f * math.right(), 12 * math.right(), true);
            SetFlight(reverse ? source : other, -.998f * math.forward(), 12 * math.forward(), true);
            SolveContacts(hz);
            var recoil = AssertShieldRecoil(target, 1, 2);
            Assert.That(math.distance(recoil, 3 * math.normalize(new float2(1, 1))), Is.LessThan(.0001f));
        }

        [TestCase(false, false), TestCase(true, false), TestCase(false, true), TestCase(true, true)]
        public void ContactTies_Enemy014_OppositionAndWallKeepLastShieldProtection(bool reverse, bool wall)
        {
            CapsuleCrowd();
            var other = Peer(default);
            var target = ShieldTarget(1);
            SetFlight(reverse ? other : source, -.998f * math.right(), 12 * math.right(), true);
            SetFlight(reverse ? source : other, .998f * math.right(), -12 * math.right(), false);
            if (wall)
            {
                Wall(1);
                SetFlight(Peer(default), -.998f * math.forward(), 12 * math.forward(), true);
            }
            SolveContacts(60);
            var recoil = AssertShieldRecoil(target, 0, wall ? 3 : 2);
            var expected = wall ? new float2(0, 3) : new float2(3, 0);
            Assert.That(math.distance(recoil, expected), Is.LessThan(.0001f));
        }

        [TestCase(11.9995f, false), TestCase(12.0005f, false), TestCase(11.99f, false),
         TestCase(12.01f, false), TestCase(12f, true)]
        public void ContactTies_Enemy014_OnlyNewNearEqualHitsContribute(float speed, bool alreadyConsumed)
        {
            CapsuleCrowd();
            var other = Peer(default);
            var target = ShieldTarget(2);
            SetFlight(source, -.998f * math.right(), 12 * math.right(), true);
            SetFlight(other, -.998f * math.forward(), speed * math.forward(), true);
            if (alreadyConsumed)
                em.GetBuffer<ArmorHitHistory>(target).Add(new ArmorHitHistory
                    { Source = other, LaunchSequence = em.GetComponentData<EnemyLaunchState>(other).LaunchSequence });
            SolveContacts(60);
            var recoil = AssertShieldRecoil(target, 1, 2);
            if (!alreadyConsumed && math.abs(speed - 12) < .001f)
                Assert.That(recoil.x, Is.EqualTo(recoil.y).Within(.0001f));
            else
            {
                // A sole winner keeps its original post-solve source-to-target direction.
                var winner = speed > 12 ? other : source;
                float2 offset = em.GetComponentData<LocalTransform>(target).Position.xz
                    - em.GetComponentData<LocalTransform>(winner).Position.xz;
                Assert.That(math.distance(recoil, 3 * math.normalize(offset)), Is.LessThan(.0001f));
            }
        }
    }
}
