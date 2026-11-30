using System.Collections.Generic;
using CrowdPunch.Components;
using CrowdPunch.Mono.Player;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class PillarImpactEffectTests
    {
        [TestCase(PillarPhase.Falling)]
        [TestCase(PillarPhase.Waiting)]
        [TestCase(PillarPhase.Consumed)]
        public void Pillar006_LandingAndBossContactFireOnceEvenAfterMissedPresentation(PillarPhase phase)
        {
            using var world = new World("Pillar effects");
            var em = world.EntityManager;
            var go = new GameObject("Effect bridge");
            var bridge = go.AddComponent<PlayerEcsBridge>();
            var positions = new List<Vector3>();
            int bossHits = 0, landings = 0;
            float landingLength = 0;
            bridge.PillarImpactReceived += (p, d, w, length, boss) =>
            {
                positions.Add(p);
                if (boss) bossHits++;
                else { landings++; landingLength = length; }
            };
            PlayerBridgeRegistry.TryGetBridge(out var previous);
            PlayerBridgeRegistry.Register(bridge);
            try
            {
                var pillar = em.CreateEntity(typeof(FallingPillar), typeof(PillarTuning), typeof(PillarFeedbackState));
                em.SetComponentData(pillar, new PillarTuning { Height = 18, Width = 3, InitialPosition = new float3(0,-1,0) });
                var falling = new FallingPillar { FallSequence = 1, Phase = phase, HitBoss = 1,
                    BossImpactPosition = new float3(8, 4, 0), Angle = math.PI * .5f, Direction = math.right() };
                em.SetComponentData(pillar, falling);
                var system = world.GetOrCreateSystem<PillarImpactEffectSystem>();
                system.Update(world.Unmanaged); system.Update(world.Unmanaged);
                Assert.AreEqual(1, bossHits); Assert.AreEqual(1, landings, "Emit one landing for camera shake and dust.");
                Assert.AreEqual(new Vector3(8, 4, 0), positions[0], "Use the recorded boss body position, even after the boss moves.");
                Assert.AreEqual(new Vector3(0, -.76f, 0), positions[1], "The dust span begins just above the hinge.");
                Assert.AreEqual(18f, landingLength);
                em.SetComponentData(pillar, new FallingPillar());
                system.Update(world.Unmanaged);
                Assert.AreEqual(2, positions.Count, "Retry must not replay the old effect.");
                em.SetComponentData(pillar, falling);
                system.Update(world.Unmanaged);
                Assert.AreEqual(2, bossHits); Assert.AreEqual(2, landings, "A new run can reuse fall sequence one.");
            }
            finally { PlayerBridgeRegistry.Unregister(bridge); PlayerBridgeRegistry.Register(previous); Object.DestroyImmediate(go); }
        }
    }
}
