using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Levels;
using CrowdPunch.Mono.Platform;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Combat;
using CrowdPunch.Systems.Lifetime;
using NUnit.Framework;
using Unity.Entities;
using Unity.Physics;
using UnityEditor;
using UnityEngine;
using A = CrowdPunch.Components.CampaignAchievement;

namespace CrowdPunch.Tests
{
    public sealed class CampaignAchievementTests
    {
        private List<A> awards;
        private CampaignAchievements attempt;

        [SetUp]
        public void SetUp()
        {
            awards = new List<A>();
            attempt = new CampaignAchievements(awards.Add);
        }

        [Test]
        public void Ach001_LateStoreReplyCannotAcknowledgeANewerAward()
        {
            ulong account = (ulong)DateTime.UtcNow.Ticks;
            string key = "CrowdPunch.Achievements.Pending." + account;
            int sent = 0;
            try
            {
                using var store = new SteamAchievementStore(account, () => account, _ => false, _ => true, () => ++sent > 0);
                store.Unlock(A.SecondOpinion);
                store.Pump(0);
                store.Unlock(A.DoubleTrouble);
                store.Pump(10);
                store.Pump(61);
                store.OnStored(true, 62);
                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(1 << (int)A.DoubleTrouble));
                store.OnStored(false, 63);
                store.OnStored(true, 64);
                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo(1 << (int)A.DoubleTrouble));
                store.Pump(160);
                Assert.That(sent, Is.EqualTo(3));
                store.OnStored(true, 161);
                Assert.That(PlayerPrefs.GetInt(key), Is.Zero);
            }
            finally { PlayerPrefs.DeleteKey(key); }
        }

        [Test]
        public void Ach001_ClearStagesChallengesBeforeAnotherSteamPump()
        {
            ulong account = (ulong)DateTime.UtcNow.Ticks;
            string key = "CrowdPunch.Achievements.Pending." + account;
            try
            {
                using var store = new SteamAchievementStore(account, () => account, _ => false, _ => true, () => true);
                var attempt = new CampaignAchievements(store.Unlock);
                attempt.Begin("cp-001", null);
                attempt.Clear(GauntletCompletionKind.Gauntlet, new LevelClearScore { IsScored = true, Defeats = 8, Punches = 2 });
                store.FlushEarned();
                Assert.That(PlayerPrefs.GetInt(key), Is.EqualTo((1 << (int)A.FirstImpressions) | (1 << (int)A.EconomyOfMotion)));
            }
            finally { PlayerPrefs.DeleteKey(key); }
        }

        [Test]
        public void Ach001_DefinitionsMatchStableIds()
        {
            var ids = SteamAchievementStore.ApiNames;
            Assert.AreEqual(25, ids.Distinct().Count());
            var rows = File.ReadAllLines("Steam/5756220-achievements-definitions.csv").Skip(1).ToArray();
            CollectionAssert.AreEqual(ids, rows.Select(row => row.Split(',')[0]));
            foreach (A id in Enum.GetValues(typeof(A)))
            {
                string key = ids[(int)id];
                Assert.AreEqual(id.ToString().ToUpperInvariant(), key.Substring(4).Replace("_", ""));
                bool hidden = id is A.BringDownTheSky or A.Grounded;
                Assert.AreEqual(key + ",,Client," + (hidden ? "true" : "false") + ",false,,0,0", rows[(int)id]);
            }
        }

        [Test]
        public void Ach001_SteamRetriesPartialBatchesUnderTheOriginalAccountOnly()
        {
            ulong account = (ulong)DateTime.UtcNow.Ticks;
            ulong active = account;
            int stores = 0;
            var attempts = new List<string>();
            bool Set(string id)
            {
                attempts.Add(id);
                return id != "ACH_TIMBER" || stores > 0;
            }
            SteamAchievementStore Open() => new(account, () => active, id => id == "ACH_FIRST_IMPRESSIONS",
                Set, () => ++stores > 1);
            try
            {
                using (var store = Open())
                {
                    store.Unlock(A.FirstImpressions);
                    store.Unlock(A.Timber);
                    store.Unlock(A.LaserShow);
                    store.Pump(0);
                    Assert.AreEqual(1, stores);
                    store.Pump(2);
                    Assert.AreEqual(1, stores);
                }
                using (var retry = Open())
                {
                    active++;
                    retry.Pump(3);
                    Assert.AreEqual(1, stores);
                    active--;
                    retry.Pump(4);
                    retry.OnStored(false, 5);
                    retry.Pump(65);
                    retry.Unlock(A.HandsOff);
                    retry.Pump(66);
                    retry.OnStored(true, 67);
                    retry.Pump(73);
                    retry.OnStored(true, 74);
                }
                using (var clean = Open()) clean.Pump(100);
                Assert.AreEqual(4, stores);
                CollectionAssert.AreEqual(new[] { "ACH_LASER_SHOW", "ACH_TIMBER", "ACH_LASER_SHOW", "ACH_TIMBER",
                    "ACH_LASER_SHOW", "ACH_TIMBER", "ACH_HANDS_OFF" }, attempts);
            }
            finally { PlayerPrefs.DeleteKey("CrowdPunch.Achievements.Pending." + account); }
        }

        [Test]
        public void Loop007_BackfillsMilestonesOnceAndSurvivesNewCampaign()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<CampaignCatalog>("Assets/CrowdPunch/Data/Campaign/Campaign.asset");
            string directory = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString());
            Directory.CreateDirectory(directory);
            try
            {
                var progress = new CampaignProgress(Path.Combine(directory, "test.json"));
                foreach (var id in new[] { "cp-010", "cp-020", "cp-030", "cp-040", "cp-081" })
                    progress.Complete(id);
                attempt.Restore(catalog, progress);
                Assert.That(awards.Contains(A.BringDownTheSky), Is.False, "Sparse finale data cannot prove campaign completion.");
                for (int i = 0; i < catalog.Count; i++) progress.Complete(catalog.Get(i).id);
                attempt.Restore(catalog, progress);
                attempt.Restore(catalog, progress);
                progress.Reset();
                attempt.Begin("cp-050", null);
                attempt.Clear(GauntletCompletionKind.Boss, default);
                CollectionAssert.AreEquivalent(new[] { A.FirstImpressions, A.TheBiggerTheyAre, A.StopDropAndRoll,
                    A.SpellBroken, A.KnockKnock, A.BringDownTheSky }, awards);
            }
            finally { Directory.Delete(directory, true); }
        }

        [Test]
        public void Score001_ChainThresholdsIncludeJumpsAndIgnorePreview()
        {
            attempt.Chain(25);
            Assert.IsEmpty(awards);
            attempt.Begin("cp-008", null);
            attempt.Chain(2);
            Assert.IsEmpty(awards);
            attempt.Chain(10);
            attempt.Chain(24);
            Assert.AreEqual(2, awards.Count);
            attempt.Chain(26);
            CollectionAssert.AreEqual(new[] { A.ThreeForOne, A.CrowdControl, A.WholesaleViolence }, awards);
        }

        [TestCase(3, 5, GauntletCompletionKind.Gauntlet, false)]
        [TestCase(3, 6, GauntletCompletionKind.Gauntlet, true)]
        [TestCase(0, 3, GauntletCompletionKind.Gauntlet, false)]
        [TestCase(1, 6, GauntletCompletionKind.Objective, false)]
        public void Score001_EfficiencyCountsAllPunchesOnlyInWaveClears(int punches, int kos, GauntletCompletionKind kind, bool expected)
        {
            attempt.Begin("cp-001", null);
            attempt.Clear(kind, new LevelClearScore { IsScored = true, Punches = punches, Defeats = kos });
            Assert.AreEqual(expected, awards.Contains(A.EconomyOfMotion));
        }

        [Test]
        public void Track006_CornersRequiredAndReverseResetsOnRetry()
        {
            attempt.Begin("cp-006", null);
            attempt.Clear(GauntletCompletionKind.Objective, default);
            attempt.Begin("cp-019", null);
            attempt.Observe(new AchievementSignal { Event = AchievementEvent.CargoReversed });
            attempt.Clear(GauntletCompletionKind.Objective, default);
            Assert.IsFalse(awards.Contains(A.SpecialDelivery));
            attempt.Begin("cp-069", null);
            attempt.Clear(GauntletCompletionKind.Objective, default);
            Assert.Contains(A.SpecialDelivery, awards);
        }

        [Test]
        public void Loop008_HealingAndDisablingDebugDoNotEraseAttemptHistory()
        {
            var go = new GameObject("Achievement health");
            try
            {
                var health = go.AddComponent<PlayerHealth>();
                health.ResetHealth();
                attempt.Begin("cp-008", health);
                health.ApplyDamage(1);
                health.Restore(1);
                attempt.Clear(GauntletCompletionKind.Gauntlet, default);
                health.ResetHealth();
                attempt.Begin("cp-018", health);
                health.DebugInvincible = true;
                health.DebugInvincible = false;
                attempt.Chain(25);
                attempt.Clear(GauntletCompletionKind.Gauntlet, default);
                CollectionAssert.AreEqual(new[] { A.FirstImpressions }, awards);
                health.ResetHealth();
                attempt.Begin("cp-078", health);
                attempt.Clear(GauntletCompletionKind.Gauntlet, default);
                Assert.Contains(A.Untouchable, awards);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [TestCase(0, false)]
        [TestCase(4, true)]
        [TestCase(5, false)]
        public void Finale002_CountsDowningsAcrossAnchorResets(int count, bool expected)
        {
            attempt.Begin("cp-081", null);
            for (int i = 0; i < count; i++)
                attempt.Observe(new AchievementSignal { Event = AchievementEvent.WraithDowning });
            attempt.Clear(GauntletCompletionKind.Boss, default);
            Assert.AreEqual(expected, awards.Contains(A.Grounded));
        }

        [Test]
        public void Enemy013_Sporella002_SeparatePunchesEmittersLifetimesAndRetries()
        {
            var blast = new AchievementSignal { Event = AchievementEvent.Explosion, Punch = 5 };
            var seed = new AchievementSignal { Event = AchievementEvent.SporellaKnockout, Punch = 5,
                Emitter = new Entity { Index = 10 }, Lifetime = 1 };
            attempt.Begin("cp-043", null);
            attempt.Observe(blast);
            attempt.Observe(seed);
            attempt.Begin("cp-043", null);
            attempt.Observe(blast);
            attempt.Observe(seed);
            attempt.Observe(blast);
            attempt.Observe(seed);
            var other = seed;
            other.Lifetime++;
            attempt.Observe(other);
            other = seed;
            other.Emitter.Index++;
            attempt.Observe(other);
            other = blast;
            other.Punch++;
            attempt.Observe(other);
            Assert.IsEmpty(awards);
            attempt.Observe(blast);
            attempt.Observe(seed);
            CollectionAssert.AreEqual(new[] { A.ChainReaction, A.FriendlyFire }, awards);
        }

        [TestCase(10f, true, true)]
        [TestCase(9f, true, false)]
        [TestCase(10f, false, false)]
        public void Chicken005_OnlyLethalReturnedOrbs(float damage, bool returned, bool expected)
        {
            using var world = new World("Archmage");
            var em = world.EntityManager;
            var owner = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            var boss = em.CreateEntity(typeof(ChickenBoss), typeof(Health), typeof(ChickenTuning),
                typeof(ChickenHit), typeof(ChickenHitHistory), typeof(PhysicsVelocity));
            em.SetComponentData(boss, new Health { Current = 10, Max = 10 });
            em.GetBuffer<ChickenHit>(boss).Add(new ChickenHit { Source = boss, Damage = damage,
                ReturnedOrb = new ReturnedOrbContact { Pending = (byte)(returned ? 1 : 0) } });
            world.GetOrCreateSystem<ChickenDamageSystem>().Update(world.Unmanaged);
            var buffer = em.GetBuffer<AchievementSignal>(em.GetComponentData<AchievementInbox>(owner).Score);
            Assert.AreEqual(expected ? 1 : 0, buffer.Length);
            if (expected) Assert.AreEqual(A.ReturnToSender, buffer[0].Award);
        }

        [TestCase(RollingPhase.WindUp, true)]
        [TestCase(RollingPhase.Pause, false)]
        [TestCase(RollingPhase.Roll, false)]
        public void Roll001_OnlyWindUpFinish(RollingPhase phase, bool expected)
        {
            using var world = new World("Wrecking Ball");
            var em = world.EntityManager;
            var owner = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            var boss = em.CreateEntity(typeof(RollingBoss), typeof(Health), typeof(RollingTuning),
                typeof(RollingHit), typeof(RollingHitHistory), typeof(PhysicsVelocity));
            em.SetComponentData(boss, new RollingBoss { Stage = 3, Phase = phase });
            em.SetComponentData(boss, new Health { Current = 10, Max = 10 });
            em.GetBuffer<RollingHit>(boss).Add(new RollingHit { Source = boss, Damage = 10 });
            world.GetOrCreateSystem<RollingDamageSystem>().Update(world.Unmanaged);
            var buffer = em.GetBuffer<AchievementSignal>(em.GetComponentData<AchievementInbox>(owner).Score);
            Assert.AreEqual(expected ? 1 : 0, buffer.Length);
            if (expected) Assert.AreEqual(A.BeforeYouRoll, buffer[0].Award);
        }

        [Test]
        public void Boss002_RequiresOverlappingStaggers()
        {
            using var world = new World("Gatekeeper");
            var em = world.EntityManager;
            var owner = world.GetOrCreateSystem<EnemyWaveDefeatCountSystem>();
            var boss = em.CreateEntity(typeof(BossEncounter), typeof(BossTuning));
            var body = em.CreateEntity(typeof(EnemyLaunchState));
            em.SetComponentData(body, new EnemyLaunchState { Owner = EnemyLaunchOwner.Player, Phase = EnemyLaunchPhase.Launched });
            Entity Hand(BossPartKind kind)
            {
                var part = em.CreateEntity(typeof(BossPart), typeof(BossHand), typeof(BossImpactFeedback), typeof(CollisionDamageHistory));
                em.SetComponentData(part, new BossPart { Encounter = boss, Kind = kind });
                return part;
            }
            var left = Hand(BossPartKind.LeftHand);
            var right = Hand(BossPartKind.RightHand);
            em.SetComponentData(boss, new BossEncounter { LeftHand = left, RightHand = right });
            em.SetComponentData(boss, new BossTuning { StaggerDuration = 1.4f });
            var score = em.GetComponentData<AchievementInbox>(owner).Score;
            Assert.IsTrue(BossImpactResolution.TryHit(em, body, left, 10, 10, 0, default, default));
            Assert.AreEqual(0, em.GetBuffer<AchievementSignal>(score).Length);
            Assert.IsTrue(BossImpactResolution.TryHit(em, body, right, 10, 10, 0, default, default));
            Assert.AreEqual(A.HandsOff, em.GetBuffer<AchievementSignal>(score)[0].Award);
        }
    }
}
