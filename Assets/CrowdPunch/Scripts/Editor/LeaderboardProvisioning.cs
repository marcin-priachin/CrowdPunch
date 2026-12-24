using System;
using System.Collections.Generic;
using System.IO;
using CrowdPunch.Mono.Platform;

namespace CrowdPunch.Editor
{
    // RANK-001. Only a successful lookup reporting absence can lead to creation.
    internal sealed class LeaderboardProvisioning
    {
        private readonly bool allowCreate;
        private readonly HashSet<ulong> handles = new();
        private readonly string[] rows = new string[LeaderboardCatalog.Count];
        internal int Completed { get; private set; }
        internal int Created { get; private set; }
        internal int Existing { get; private set; }
        internal int Missing { get; private set; }
        internal int Mismatched { get; private set; }
        internal int Failed { get; private set; }
        internal bool Creating { get; private set; }
        internal bool Done => Completed == LeaderboardCatalog.Count;
        internal string Current => LeaderboardCatalog.Name(Completed);
        internal string Summary => $"{Completed}/{rows.Length} checked, {Created} created, {Existing} existing, " +
            $"{Mismatched} mismatched, {Missing} missing, {Failed} failed";

        internal LeaderboardProvisioning(bool allowCreate) => this.allowCreate = allowCreate;

        internal static void ValidateChecklist(string[] lines)
        {
            if (lines.Length != LeaderboardCatalog.Count + 1 || LeaderboardCatalog.Count != 83)
                throw new InvalidDataException("Expected 83 leaderboard entries.");
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 1; i < lines.Length; i++)
            {
                // Check the quoted prefix against the runtime IDs. Never use free-form CSV input as an API name.
                int board = i <= LeaderboardCatalog.Levels ? i : i == 82 ? LeaderboardCatalog.Campaign : LeaderboardCatalog.Biggest;
                string name = LeaderboardCatalog.Name(board);
                string id = LeaderboardCatalog.IsLevel(board) ? "cp-" + board.ToString("D3", System.Globalization.CultureInfo.InvariantCulture) : "";
                string prefix = $"\"5756220\",\"{name}\",\"{id}\",";
                if (!names.Add(name) || !lines[i].StartsWith(prefix, StringComparison.Ordinal)
                    || !lines[i].Contains(",\"Descending\",\"Numeric\",\"Global\",\"Client\","))
                    throw new InvalidDataException($"Check the Steam manifest at row {i + 1} ({name}).");
            }
        }

        internal void Absent()
        {
            if (Creating) { Fail("Creation rejected"); return; }
            if (allowCreate) { Creating = true; return; }
            Missing++;
            Record("Missing");
        }

        internal void Found(ulong handle, string actualName, bool descending, bool numeric)
        {
            if (handle == 0) { Fail("Invalid handle"); return; }
            if (!handles.Add(handle) || actualName != Current || !descending || !numeric)
            {
                Mismatched++;
                Record("Mismatch", handle, actualName, descending, numeric);
                return;
            }

            if (Creating) Created++;
            else Existing++;
            Record(Creating ? "Created" : "Existing", handle, actualName, descending, numeric);
        }

        internal void Fail(string reason)
        {
            Failed++;
            Record(reason);
        }

        private void Record(string outcome, ulong handle = 0, string name = "", bool descending = false, bool numeric = false)
        {
            string safeName = name.Replace("\"", "\"\"").Replace("\r", "").Replace("\n", "");
            rows[Completed] = $"5756220,{Current},{outcome},{handle},\"{safeName}\",{descending},{numeric}";
            Completed++;
            Creating = false;
        }

        internal IEnumerable<string> Report()
        {
            yield return "App ID,API name,Result,Session handle,Returned name,Descending,Numeric";
            for (int i = 0; i < rows.Length; i++)
                yield return rows[i] ?? $"5756220,{LeaderboardCatalog.Name(i)},Unchecked,,,,";
        }
    }
}
