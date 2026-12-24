using System.IO;
using System.Linq;
using CrowdPunch.Editor;
using NUnit.Framework;

namespace CrowdPunch.Tests.Editor
{
    // No Steam API calls in these tests. Live writes are restricted to the explicit editor menu.
    public sealed class SteamLeaderboardSetupTests
    {
        [Test]
        public void Rank001_ChecklistMatchesTheRuntimeCatalogAndRejectsRenamedBoards()
        {
            var lines = File.ReadAllLines("Steam/5756220-leaderboards.csv");
            LeaderboardProvisioning.ValidateChecklist(lines);
            lines[1] = lines[1].Replace("CP_LEVEL_001_V1", "CP_LEVEL_002_V1");
            Assert.Throws<InvalidDataException>(() => LeaderboardProvisioning.ValidateChecklist(lines));
        }

        [Test]
        public void Rank001_CreateOnlyMissingAndVerifyWithoutCreating()
        {
            var run = new LeaderboardProvisioning(true);
            var check = new LeaderboardProvisioning(false);
            for (int i = 0; i < 83; i++)
            {
                string name = run.Current;
                if (i % 2 == 0)
                {
                    run.Absent();
                    Assert.That(run.Creating, Is.True);
                    Assert.That(run.Current, Is.EqualTo(name));
                }
                run.Found((ulong)i + 1, name, true, true);
                check.Absent();
                Assert.That(check.Creating, Is.False);
            }
            Assert.That(run.Done, Is.True);
            Assert.That(run.Created, Is.EqualTo(42));
            Assert.That(run.Existing, Is.EqualTo(41));
            Assert.That(run.Report().Count(), Is.EqualTo(84));
            Assert.That(check.Missing, Is.EqualTo(83));
        }

        [Test]
        public void Rank001_MismatchFailureAndDuplicateHandleDoNotCreateOrOverwrite()
        {
            var run = new LeaderboardProvisioning(true);
            run.Found(1, run.Current, true, true);
            run.Found(1, run.Current, true, true);
            run.Found(3, "Wrong", true, true);
            run.Found(4, run.Current, false, true);
            run.Found(5, run.Current, true, false);
            run.Fail("Timeout");
            run.Absent();
            run.Absent();
            Assert.That(run.Existing, Is.EqualTo(1));
            Assert.That(run.Mismatched, Is.EqualTo(4));
            Assert.That(run.Failed, Is.EqualTo(2));
            Assert.That(run.Created, Is.Zero);
            Assert.That(run.Creating, Is.False);
        }
    }
}
