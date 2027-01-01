using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CrowdPunch.Authoring;
using CrowdPunch.Configuration;
using NUnit.Framework;
using UnityEditor;

namespace CrowdPunch.Tests
{
    public sealed class CampaignEnemyRevisionTests
    {
        private const string WaveFolder = "Assets/CrowdPunch/Data/Campaign/Waves";
        private static readonly Dictionary<string, string> ProfileNames = new()
        {
            ["B"] = "EnemySpawnSettings", ["R"] = "RangedEnemySpawnSettings",
            ["X"] = "ExplosiveEnemySpawnSettings", ["D"] = "EnemyDasherSpawnSettings",
            ["E"] = "EliteEnemySpawnSettings", ["A"] = "ArmoredEnemySpawnSettings",
            ["W"] = "WizardEnemySpawnSettings", ["T"] = "TrailEnemySpawnSettings",
            ["LP"] = "LinkedPairEnemySpawnSettings", ["F"] = "DragonEnemySpawnSettings",
            ["S"] = "SnakeEnemySpawnSettings", ["N"] = "NinjaEnemySpawnSettings",
            ["M"] = "MushroomShooterSpawnSettings", ["AS"] = "AlienSpikeEnemySpawnSettings",
            ["SP"] = "SporellaSpawnSettings"
        };

        // Wave clearance excludes Snake orbs and includes both LinkedPair endpoints.
        // Crowd-size checks must instead include every initial physical body.
        public static int PhysicalPopulation(EnemyWaveSettings wave) =>
            wave.TotalEnemyCount + wave.LinkedPairCount * 2 + wave.EliteEnemies.Sum(e => e.Count)
            + wave.Enemies.Sum(e => e.MinimumCount *
                (e.Settings.EnemyPrefab.GetComponent<SnakeAuthoring>()?.settings.initialTailSegmentCount ?? 0));

        private static EnemyWaveSettings[] Waves() => AssetDatabase.FindAssets("t:EnemyWaveSettings", new[] { WaveFolder })
            .Select(g => AssetDatabase.LoadAssetAtPath<EnemyWaveSettings>(AssetDatabase.GUIDToAssetPath(g)))
            .OrderBy(w => w.name).ToArray();

        [TestCase(8, 0, 4, 5, 6, 7)]
        [TestCase(18, 0, 4, 5, 6, 7)]
        [TestCase(28, 2, 6, 7, 8, 11)]
        [TestCase(38, 2, 6, 7, 9, 11)]
        [TestCase(48, 3, 6, 7, 8, 9, 10)]
        [TestCase(58, 3, 6, 7, 8, 9, 11)]
        [TestCase(68, 3, 5, 6, 7, 7, 8, 8)]
        [TestCase(78, 3, 5, 6, 7, 7, 8, 9)]
        public void Loop008And011_EnduranceKeepsBatchCountsAndAuthoredTransitions(
            int level, int midpoint, params int[] batches)
        {
            var waves = Waves().Where(w => w.name.StartsWith($"CP{level:00}_")).ToArray();
            Assert.That(waves.Length, Is.EqualTo(batches.Length));
            for (int i = 0; i < waves.Length; i++)
            {
                var wave = waves[i];
                bool final = i == waves.Length - 1;
                bool clear = final || i + 1 == midpoint;
                int size = level == 28 && i >= midpoint ? 6 : final ? 8 : 7;
                int lastBatch = level switch
                {
                    28 when i == 2 => 4,
                    28 when i == 3 => 3,
                    _ => size
                };
                int enemies = wave.TotalEnemyCount + 2 * wave.LinkedPairCount + wave.EliteEnemies.Sum(e => e.Count);
                Assert.That(enemies, Is.EqualTo(size * (batches[i] - 1) + lastBatch), wave.name);
                Assert.That(wave.SpawnMode, Is.EqualTo(EnemyWaveSpawnMode.Batched));
                Assert.That(wave.BatchSize, Is.EqualTo(size));
                float interval = level switch
                {
                    8 or 18 => 5f,
                    28 when i == 2 => 7f,
                    28 when i == 3 => 7.5f,
                    _ => 6f
                };
                float handoff = level switch
                {
                    8 or 18 => 4f,
                    28 when i == 2 => 12f,
                    _ => 6f
                };
                Assert.That(wave.BatchInterval, Is.EqualTo(interval));
                Assert.That(wave.DelayBeforeWave, Is.EqualTo(i == 0 || i == midpoint ? 3 : 0));
                Assert.That(wave.ActivationMode, Is.EqualTo(clear
                    ? EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated
                    : EnemyWaveActivationMode.DurationElapsed));
                Assert.That(wave.Duration, Is.EqualTo(clear ? 0 : handoff));
            }
        }

        [TestCase(41)] [TestCase(43)] [TestCase(45)] [TestCase(47)] [TestCase(48)] [TestCase(49)]
        [TestCase(52)] [TestCase(55)] [TestCase(57)] [TestCase(58)] [TestCase(59)] [TestCase(61)]
        [TestCase(63)] [TestCase(65)] [TestCase(67)] [TestCase(68)]
        [TestCase(71)] [TestCase(73)] [TestCase(75)] [TestCase(77)] [TestCase(78)] [TestCase(79)]
        [TestCase(11)] [TestCase(14)] [TestCase(15)] [TestCase(16)] [TestCase(21)] [TestCase(23)]
        [TestCase(25)] [TestCase(27)] [TestCase(31)] [TestCase(33)] [TestCase(35)] [TestCase(37)] [TestCase(44)]
        public void Campaign_ExactAuthoredWavesMatchAcceptedProposal(int level)
        {
            string row = File.ReadLines("Docs/Design/Campaign80Proposal.md")
                .Single(l => l.StartsWith($"| {level:00} |"));
            string[] expected = row.Split('|')[4].Split(';')[0].Split('>');
            var waves = Waves().Where(w => w.name.StartsWith($"CP{level:00}_")).ToArray();
            Assert.That(waves.Length, Is.EqualTo(expected.Length));
            for (int i = 0; i < waves.Length; i++)
            {
                var wave = waves[i];
                var counts = Regex.Matches(expected[i], @"(\d+)(LP|AS|SP|B|R|X|D|E|A|W|T|F|S|N|M)\b")
                    .Cast<Match>().ToDictionary(m => ProfileNames[m.Groups[2].Value], m => int.Parse(m.Groups[1].Value));
                var actual = wave.Enemies.ToDictionary(e => e.Settings.name, e => e.MinimumCount);
                foreach (var elite in wave.EliteEnemies) actual.Add(elite.Settings.name, elite.Count);
                if (wave.LinkedPairCount > 0)
                {
                    actual.Add(wave.LinkedPairProfile.name, wave.LinkedPairCount);
                    Assert.That(wave.LinkedPairProfile.EnemyPrefab.GetComponent<LinkedPairAuthoring>()?.settings, Is.Not.Null);
                }
                Assert.That(actual, Is.EquivalentTo(counts), $"Level {level}, wave {i + 1}");
                Assert.That(wave.Enemies.Sum(e => e.MinimumCount), Is.EqualTo(wave.TotalEnemyCount));
                Assert.That(wave.Enemies.All(e => e.Weight == 0 && e.Settings.EnemyPrefab != null), Is.True);
                bool batched = level is 11 or 14 or 15 or 16 or 21 or 23 or 25 or 27 or 31 or 33 or 35 or 37 or 41 or 43 or 44 or 45 or 47 or 48 or 49 or 52 or 55 or 57 or 58 or 59 or 61 or 63 or 65 or 67 or 68 or 71 or 73 or 75 or 77 or 78 or 79;
                bool timed = expected[i].TrimEnd().EndsWith("~");
                bool followsTimed = i > 0 && expected[i - 1].TrimEnd().EndsWith("~");
                Assert.That(wave.SpawnMode, Is.EqualTo(batched ? EnemyWaveSpawnMode.Batched : EnemyWaveSpawnMode.AllAtOnce));
                Assert.That(wave.ActivationMode, Is.EqualTo(timed ? EnemyWaveActivationMode.DurationElapsed : EnemyWaveActivationMode.AllCurrentAndPreviousEnemiesDefeated));
                Assert.That(wave.DelayBeforeWave, Is.EqualTo(followsTimed ? 0 : (level is 11 or 15) && i == 1 ? 2 : 3));
                int handoff = level switch
                {
                    11 or 14 or 15 => 3,
                    49 => i == 0 ? 3 : 2,
                    16 or 21 or 23 or 25 or 27 or 31 or 33 or 35 or 37 or 41 or 43 or 45 or 52 or 55 or 61 or 63 or 65 or 67 or 71 or 73 => 4,
                    59 or 79 => 5,
                    _ => 6
                };
                Assert.That(wave.Duration, Is.EqualTo(timed ? handoff : 0));
                if (batched)
                {
                    int batchSize = level switch
                    {
                        11 => new[] { 4, 5, 6, 7 }[i],
                        14 or 15 or 21 => new[] { 4, 6, 7, 8 }[i],
                        23 => new[] { 5, 6, 7, 8 }[i],
                        25 => new[] { 6, 8, 9 }[i],
                        27 => new[] { 6, 8, 8 }[i],
                        31 or 33 or 41 or 43 => new[] { 4, 6, 8, 9 }[i],
                        45 => new[] { 8, 9, 10 }[i],
                        52 => new[] { 4, 7, 9, 10 }[i],
                        55 or 59 => new[] { 8, 10, 11 }[i],
                        61 => new[] { 4, 8, 10, 11 }[i],
                        63 or 67 => new[] { 8, 9, 10, 11 }[i],
                        65 => new[] { 8, 9, 10, 10 }[i],
                        71 => new[] { 4, 9, 11, 12 }[i],
                        73 or 79 => new[] { 9, 10, 11, 12 }[i],
                        16 => new[] { 6, 7, 8 }[i],
                        35 or 37 => i == 0 ? 7 : 8,
                        49 => i == 0 ? 8 : 10,
                        48 or 58 or 68 or 78 => i == waves.Length - 1 ? 8 : 7,
                        _ => 4
                    };
                    Assert.That(wave.BatchSize, Is.EqualTo(batchSize));
                    int batchInterval = level switch
                    {
                        11 or 14 or 15 or 21 or 23 or 25 or 27 or 31 or 33 or 41 or 43 or 52 or 61 or 71 => i == 0 ? 5 : 4,
                        45 or 47 or 49 or 55 or 57 or 63 or 65 or 67 or 73 or 75 or 77 => 4,
                        48 or 58 or 68 or 78 => 6,
                        _ => 5
                    };
                    Assert.That(wave.BatchInterval, Is.EqualTo(batchInterval));
                }
                Assert.That(wave.ReplenishWhileBossLives, Is.EqualTo(level == 44));
                bool defense = level is 75 or 77;
                bool waitsForZones = level == 49 ? i == waves.Length - 1 : !defense && counts.ContainsKey(ProfileNames["W"]);
                Assert.That(wave.WaitForPersistentHazards, Is.EqualTo(waitsForZones));
                bool armorSafeguard = counts.ContainsKey(ProfileNames["A"]) || level == 75 && i >= 1 || level == 77;
                Assert.That(wave.ArmoredAmmunitionProfile != null, Is.EqualTo(armorSafeguard));
            }
        }

        [TestCase("LP", "41,45,48,55,58,63,65,68,73,78")]
        [TestCase("F", "52,55,58,63,65,67,68,73,78")]
        [TestCase("S", "61,65,67,68,73,78")]
        [TestCase("N", "71,73,78")]
        public void LinkDragonSnakeNinja_IntroductionsAndEveryLaterChapterMatchProposal(string token, string expected)
        {
            var actual = Waves().Where(w => token == "LP" ? w.LinkedPairCount > 0
                : w.Enemies.Any(e => e.MinimumCount > 0 && e.Settings.name == ProfileNames[token]))
                .Select(w => int.Parse(w.name.Substring(2, 2))).Distinct().OrderBy(n => n);
            Assert.That(actual, Is.EqualTo(expected.Split(',').Select(int.Parse)));
        }

        [Test]
        public void Snake006Ninja004_CampaignReusesSixSegmentTailsAndTwoAmbushSlots()
        {
            var snake = AssetDatabase.LoadAssetAtPath<EnemySpawnSettings>("Assets/CrowdPunch/Data/Settings/Enemies/SnakeEnemySpawnSettings.asset");
            var ninja = AssetDatabase.LoadAssetAtPath<EnemySpawnSettings>("Assets/CrowdPunch/Data/Settings/Enemies/NinjaEnemySpawnSettings.asset");
            var dragon = AssetDatabase.LoadAssetAtPath<EnemySpawnSettings>("Assets/CrowdPunch/Data/Settings/Enemies/DragonEnemySpawnSettings.asset");
            Assert.That(snake.EnemyPrefab.GetComponent<SnakeAuthoring>().settings.initialTailSegmentCount, Is.EqualTo(6));
            Assert.That(ninja.EnemyPrefab.GetComponent<NinjaAuthoring>().settings.maximumConcurrentAmbushes, Is.EqualTo(2));
            Assert.That(dragon.EnemyPrefab.GetComponent<DragonAuthoring>().settings.groundY, Is.EqualTo(-1));
        }
    }
}
