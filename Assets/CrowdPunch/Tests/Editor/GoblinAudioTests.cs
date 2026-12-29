using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Entities;
using Unity.Transforms;
using UnityEditor;
using UnityEngine;
using EnemyArchetype = CrowdPunch.Components.EnemyArchetype;

namespace CrowdPunch.Tests
{
    public sealed class GoblinAudioTests
    {
        private static GameplaySfxProfile Profile => Resources.Load<GameplaySfxProfiles>("GameplaySfxProfiles").Default;

        [Test]
        public void Vision005_DefaultProfileUsesApprovedSetAndRetainsDasher()
        {
            var profile = Profile;
            var ids = new HashSet<string>();
            void Check(AudioClip[] takes)
            {
                Assert.That(takes, Is.Not.Null.And.Not.Empty);
                foreach (var clip in takes)
                {
                    Assert.That(clip, Is.Not.Null);
                    Assert.That(clip.channels, Is.EqualTo(1));
                    Assert.That(clip.frequency, Is.EqualTo(48000));
                    Assert.That(clip.samples, Is.GreaterThan(0));
                    Assert.That(ids.Add(clip.name.Substring(0, 3)), Is.True, clip.name);
                }
            }
            foreach (var group in typeof(GoblinTrooperSounds).GetFields())
                Check((AudioClip[])group.GetValue(profile.Trooper));
            Assert.That(profile.RangerCharge, Has.Length.EqualTo(1));
            Assert.That(profile.RangerCharge[0].name, Is.EqualTo("A-Orb-Rise"));
            Assert.That(profile.RangerCharge[0].length, Is.EqualTo(1f).Within(.001f));
            Check(profile.RangerCast);
            Check(profile.RangerImpact);
            Assert.That(ids.Count, Is.EqualTo(40));
            Assert.That(profile.Trooper.CartoonLaunch, Has.Length.EqualTo(4));
            foreach (var take in profile.Trooper.CartoonLaunch) StringAssert.StartsWith("L0", take.name);
            StringAssert.StartsWith("L05", profile.Trooper.LongLaunch[0].name);
            string Guid(AudioClip clip) => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(clip));
            Assert.That(Guid(profile.DasherRollLoop), Is.EqualTo("97c20d4b357c81347ac0548c6a37f927"));
            Assert.That(Guid(profile.GoblinGrunt[0]), Is.EqualTo("8b1d2e21066107a47b80702ffde7ac21"));
            Assert.That(Guid(profile.GoblinGrunt[1]), Is.EqualTo("5429636950963a24c9bc61e27f1c250c"));
        }

        [Test]
        public void Vision005_ThreeVoicesReserveDelayedRepliesAndClearTogether()
        {
            var go = new GameObject("Voice budget");
            try
            {
                var pool = new GoblinVoicePool(new GameplaySfxPlayback(Profile), Profile.Trooper,
                    go.AddComponent<AudioSource>(), go.AddComponent<AudioSource>(), go.AddComponent<AudioSource>());
                pool.React(GameplaySfxCue.PairHitA, 1, 1, -.3f);
                pool.React(GameplaySfxCue.PairReplyB, 1, 1, .3f);
                pool.React(GameplaySfxCue.PairSwingA, 1, 1, -.3f);
                pool.React(GameplaySfxCue.TrooperLaunch, 1, 1, 0);
                Assert.That(pool.FindSlot(1.05, 1), Is.EqualTo(-1));
                var voices = go.GetComponents<AudioSource>();
                StringAssert.StartsWith("P01", voices[0].clip.name);
                StringAssert.StartsWith("P06", voices[1].clip.name);
                Assert.That(Profile.Trooper.SwingA, Does.Contain(voices[2].clip));
                pool.Clear();
                Assert.That(pool.FindSlot(1.05, 1), Is.EqualTo(0));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Enemy002_Enemy003_Enemy014_Link002_PunchAndFlightAreObservedOnce()
        {
            using var world = new World("Goblin contacts");
            var em = world.EntityManager;
            var system = world.GetOrCreateSystem<CombatFeedbackBridgeSystem>();
            WithBridge((bridge, events) =>
            {
                var enemy = em.CreateEntity(typeof(EnemyImpactFeedback), typeof(EnemyLaunchState), typeof(LocalTransform),
                    typeof(Unity.Physics.PhysicsVelocity), typeof(EnemyArchetype));
                em.SetComponentData(enemy, LocalTransform.Identity);
                var pair = em.CreateEntity(typeof(LinkedPair));
                em.SetComponentData(pair, new LinkedPair { B = enemy });
                em.AddComponentData(enemy, new LinkedPairEndpoint { Pair = pair });
                system.Update(world.Unmanaged);
                uint sequence = 0;
                void Punch(EnemyArchetypeKind role, params GameplaySfxCue[] expected)
                {
                    events.Clear();
                    em.SetComponentData(enemy, new EnemyArchetype { Value = role });
                    em.SetComponentData(enemy, new EnemyImpactFeedback { Kind = CombatImpactKind.Punch, Pending = 1 });
                    em.SetComponentData(enemy, new EnemyLaunchState { Phase = EnemyLaunchPhase.Launched,
                        LastCause = EnemyLaunchCause.PlayerPunch, LaunchSequence = ++sequence });
                    system.Update(world.Unmanaged);
                    system.Update(world.Unmanaged);
                    Assert.That(events, Is.EqualTo(expected), role.ToString());
                }
                Punch(EnemyArchetypeKind.Baseline, GameplaySfxCue.TrooperPunch, GameplaySfxCue.TrooperLaunch);
                Punch(EnemyArchetypeKind.Ranged, GameplaySfxCue.RangerHit);
                Punch(EnemyArchetypeKind.Armored, GameplaySfxCue.UnarmoredHit);
                Punch(EnemyArchetypeKind.LinkedPair, GameplaySfxCue.PairHitB);
                Punch(EnemyArchetypeKind.Dasher, GameplaySfxCue.GoblinGrunt);
                Punch(EnemyArchetypeKind.Dragon);
            });
        }

        [Test]
        public void Enemy003_Enemy014_Link002_OnlyPhaseChangesAndMatchingRolesSpeak()
        {
            using var world = new World("Goblin phases");
            var em = world.EntityManager;
            var system = world.GetOrCreateSystemManaged<GameplaySfxBridgeSystem>();
            WithBridge((bridge, events) =>
            {
                var a = em.CreateEntity(typeof(LocalTransform), typeof(EnemyArmor));
                var b = em.CreateEntity(typeof(LocalTransform), typeof(EnemyArchetype), typeof(RangedAttackState));
                var pair = em.CreateEntity(typeof(LinkedPair));
                em.SetComponentData(a, EnemyArmor.Fresh);
                em.SetComponentData(b, new EnemyArchetype { Value = EnemyArchetypeKind.Ranged });
                system.Update();
                Assert.That(events, Is.Empty);
                em.SetComponentData(a, new EnemyArmor { Stages = 1, HitSequence = 1 });
                em.SetComponentData(b, new RangedAttackState { Phase = RangedAttackPhase.WindUp });
                em.SetComponentData(pair, new LinkedPair { A = a, B = b,
                    Swing = new LinkedPairSwing { Endpoint = a, LaunchSequence = 1 } });
                system.Update();
                system.Update();
                Assert.That(events, Is.EquivalentTo(new[] { GameplaySfxCue.HelmetLost, GameplaySfxCue.RangerWindup,
                    GameplaySfxCue.PairSwingA, GameplaySfxCue.PairReplyB }));
                events.Clear();
                em.SetComponentData(a, new EnemyArmor { Stages = 0, HitSequence = 2 });
                em.SetComponentData(b, new RangedAttackState { CancelledWindUps = 1 });
                em.CreateEntity(typeof(RangedProjectile));
                system.Update();
                system.Update();
                Assert.That(events, Is.EquivalentTo(new[] { GameplaySfxCue.ShieldLost, GameplaySfxCue.RangerInterrupted,
                    GameplaySfxCue.RangerCast }));
            });
        }

        [Test]
        public void Enemy003_WindupInterruptionAndPunchGiveOneReaction()
        {
            WithBridge((bridge, _) =>
            {
                bridge.GameplayAudio.Configure(bridge, bridge.FeedbackSettings, null);
                bridge.ReceiveGameplaySfx(GameplaySfxCue.RangerInterrupted, Vector3.right);
                bridge.ReceiveGameplaySfx(GameplaySfxCue.RangerHit, Vector3.right);
                int active = 0;
                foreach (var source in bridge.GetComponentsInChildren<AudioSource>())
                {
                    if (source.clip == null || source.name != "Goblin voice") continue;
                    StringAssert.StartsWith("R04", source.clip.name);
                    active++;
                }
                Assert.That(active, Is.EqualTo(1));
            });
        }

        [Test]
        public void Combat003_ReserveLongCallForExceptionalPlayerChains()
        {
            var launch = new EnemyLaunchState { LastCause = EnemyLaunchCause.EnemyCollision,
                FeedbackChainDepth = 4, Owner = EnemyLaunchOwner.Player };
            Assert.That(CombatFeedbackBridgeSystem.LaunchReaction(EnemyArchetypeKind.Baseline, launch, 4),
                Is.EqualTo(GameplaySfxCue.TrooperLongLaunch));
            Assert.That(CombatFeedbackBridgeSystem.LaunchReaction(EnemyArchetypeKind.Dasher, launch, 4), Is.Null);
            launch.Owner = EnemyLaunchOwner.Enemy;
            Assert.That(CombatFeedbackBridgeSystem.LaunchReaction(EnemyArchetypeKind.Ranged, launch, 4),
                Is.EqualTo(GameplaySfxCue.TrooperLaunch));
        }

        private static void WithBridge(System.Action<PlayerEcsBridge, List<GameplaySfxCue>> run)
        {
            var player = new GameObject("Audio bridge");
            var bridge = player.AddComponent<PlayerEcsBridge>();
            bridge.GameplayAudio = player.AddComponent<GameplaySfx>();
            bridge.FeedbackSettings = ScriptableObject.CreateInstance<CombatFeedbackSettings>();
            var events = new List<GameplaySfxCue>();
            bridge.GameplaySfxReceived += (cue, _) => events.Add(cue);
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            try { run(bridge, events); }
            finally
            {
                PlayerBridgeRegistry.Unregister(bridge);
                if (previous != null) PlayerBridgeRegistry.Register(previous);
                Object.DestroyImmediate(bridge.FeedbackSettings);
                Object.DestroyImmediate(player);
            }
        }
    }
}
