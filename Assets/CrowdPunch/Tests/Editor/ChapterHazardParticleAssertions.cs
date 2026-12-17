using System.Reflection;
using CrowdPunch.Components;
using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace CrowdPunch.Tests
{
    internal static class ChapterHazardParticleAssertions
    {
        // GROUND-007: smoke, embers and active flames now have separate draw batches.
        internal static void CheckPhases(GroundHazardStyle style)
        {
            using var world = new Unity.Entities.World(style + " particle presentation regression");
            var em = world.EntityManager;
            var entity = em.CreateEntity(typeof(GroundHazard), typeof(GroundHazardState), typeof(GroundHazardAppearance));
            em.SetComponentData(entity, new GroundHazard { Shape = GroundHazardShape.Circle, Radius = 3 });
            em.SetComponentData(entity, new GroundHazardAppearance { Style = style });
            var camera = new GameObject("Particle test camera", typeof(Camera)) { tag = "MainCamera" };
            Mesh embers = null;
            try
            {
                var system = world.GetOrCreateSystemManaged<GroundHazardParticlePresentationSystem>();
                T Batch<T>(string field) => (T)system.GetType()
                    .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(system);
                embers = Batch<Mesh>("mesh");
                var smoke = Batch<CombatSpriteMesh>("smoke");
                var flames = Batch<GroundHazardFlameMesh>("flames").Mesh;
                foreach (var phase in new[] { GroundHazardPhase.Inactive, GroundHazardPhase.Warning, GroundHazardPhase.Active })
                {
                    world.SetTime(new Unity.Core.TimeData(1, .02f));
                    em.SetComponentData(entity, new GroundHazardState { Introduced = 1, Phase = phase });
                    system.Update();
                    Assert.That(smoke.QuadCount, Is.GreaterThan(0), phase.ToString());
                    Assert.That(smoke.Mesh.vertexCount, Is.EqualTo(smoke.QuadCount * 4));
                    Assert.That(flames.vertexCount > 0, Is.EqualTo(phase == GroundHazardPhase.Active));
                    Assert.That(embers.vertexCount > 0, Is.EqualTo(phase == GroundHazardPhase.Active));
                }
                em.SetComponentData(entity, new GroundHazardState());
                system.Update();
                // An empty sprite batch skips submission and retains its previous GPU buffer.
                Assert.That(smoke.QuadCount, Is.Zero);
                Assert.That(flames.vertexCount, Is.Zero);
                Assert.That(embers.vertexCount, Is.Zero);
            }
            finally
            {
                if (embers != null) Object.DestroyImmediate(embers);
                Object.DestroyImmediate(camera);
            }
        }
    }
}
