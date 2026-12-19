using CrowdPunch.Systems.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CrowdPunch.Tests
{
    public sealed class BossPoseTimingTests
    {
        [TestCase(0f)]
        [TestCase(.17f)]
        [TestCase(.55f)]
        [TestCase(.93f)]
        [TestCase(1f)]
        public void Chicken007_SweepIsContinuousAndPinnedAtRelease(float release)
        {
            Assert.That(BossPoseTiming.Cast(release, release), Is.EqualTo(release).Within(.00001f));
            AssertClip(t => BossPoseTiming.Cast(t, release));
        }

        [Test]
        public void Pillar006_Roll007_HoldBraceWithoutChangingTheClipEndpoints()
        {
            AssertClip(BossPoseTiming.Brace);
            AssertClip(BossPoseTiming.Recoil);
            Assert.That(BossPoseTiming.Brace(.8f), Is.EqualTo(1f));
            Assert.That(BossPoseTiming.Recoil(.2f), Is.GreaterThan(.2f));
        }

        private static void AssertClip(System.Func<float, float> sample)
        {
            Assert.That(sample(0), Is.Zero);
            float previous = 0;
            for (int i = 1; i <= 200; i++)
            {
                float value = sample(i / 200f);
                Assert.That(value, Is.InRange(previous, 1f));
                Assert.That(value - previous, Is.LessThan(.02f));
                previous = value;
            }
            Assert.That(previous, Is.EqualTo(1f).Within(.00001f));
        }

        [TestCase("Materials/Enemies/GoblinDino/Goblin Giant")]
        [TestCase("Materials/Enemies/GoblinDino/Weapon")]
        [TestCase("Materials/Enemies/GoblinChicken/Goblin Giant")]
        [TestCase("Materials/Enemies/GoblinChicken/Weapon")]
        [TestCase("Materials/Enemies/RollingSpike/Spike")]
        [TestCase("Data/Boss/Gatekeeper Magma Cel")]
        [TestCase("Data/Campaign/Finale/Wraith Cel")]
        [TestCase("Resources/SuncrestWraith")]
        public void Vision006_BossMaterialsUseDedicatedCelLighting(string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/CrowdPunch/" + path + ".mat");
            Assert.That(material, Is.Not.Null);
            Assert.That(material.IsKeywordEnabled("_BOSS_CEL"), Is.True);
        }
    }
}
