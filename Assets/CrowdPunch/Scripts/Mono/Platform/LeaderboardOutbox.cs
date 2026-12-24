using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static CrowdPunch.Mono.Platform.LeaderboardCatalog;

namespace CrowdPunch.Mono.Platform
{
    // One account's V1 online history. Never seed this from a local or Steam Cloud campaign.
    internal sealed class LeaderboardOutbox
    {
        [Serializable]
        private sealed class Snapshot
        {
            public string Owner;
            public List<RankedScore> Queued = new();
            public List<RankedScore> Known = new();
            public List<long> Attempts = new();
            public int Scan;
        }

        internal readonly RankedScore[] Pending = new RankedScore[Count];
        internal readonly RankedScore[] Confirmed = new RankedScore[Count];
        private readonly string path, owner;
        private List<long> attempts = new();
        internal int Scan { get; set; }
        internal bool Unsaved { get; private set; }

        internal LeaderboardOutbox(ulong account, string directory)
        {
            owner = account.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (directory == null) return;
            path = Path.Combine(directory, "leaderboards-5756220-" + owner + "-v1.json");
            if (!Read(path)) Read(path + ".bak");
        }

        private bool Read(string file)
        {
            if (!File.Exists(file)) return false;
            try
            {
                var s = JsonUtility.FromJson<Snapshot>(File.ReadAllText(file));
                if (s == null || s.Owner != owner || s.Queued == null || s.Known == null || s.Attempts == null
                    || s.Attempts.Count > 10 || s.Scan < 0 || s.Scan >= Count
                    || !Valid(s.Known) || !Valid(s.Queued)) throw new InvalidDataException();
                foreach (var record in s.Known) Confirmed[record.Board] = record;
                foreach (var record in s.Queued) Pending[record.Board] = record;
                attempts = s.Attempts;
                Scan = s.Scan;
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException)
            {
                Debug.LogWarning("[Leaderboards] Invalid or inaccessible account cache. Trying recovery.");
                try { File.Move(file, file + ".invalid-" + DateTime.UtcNow.Ticks); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
                return false;
            }

            static bool Valid(List<RankedScore> records)
            {
                var seen = new HashSet<int>();
                foreach (var r in records)
                    if (r == null || !r.Valid(r.Board) || !seen.Add(r.Board)) return false;
                return true;
            }
        }

        internal void Save()
        {
            if (path == null) return;
            var s = new Snapshot { Owner = owner, Attempts = attempts, Scan = Scan };
            foreach (var r in Pending) if (r != null) s.Queued.Add(r);
            foreach (var r in Confirmed) if (r != null) s.Known.Add(r);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp = path + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(s));
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
                Unsaved = false;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (!Unsaved) Debug.LogWarning("[Leaderboards] Could not persist pending records. Retrying.");
                Unsaved = true;
            }
        }

        internal bool Offer(RankedScore score)
        {
            if (score == null || !score.Valid(score.Board)) return false;
            int b = score.Board;
            if (score.Key <= (Confirmed[b]?.Key ?? -1) || score.Key <= (Pending[b]?.Key ?? -1)) return false;
            Pending[b] = score;
            return true;
        }

        internal bool Confirm(RankedScore score)
        {
            if (score == null || !score.Valid(score.Board)) return false;
            int b = score.Board;
            bool improved = score.Key > (Confirmed[b]?.Key ?? -1);
            if (improved) Confirmed[b] = score;
            if (Pending[b] != null && Pending[b].Key <= score.Key) Pending[b] = null;
            return improved;
        }

        internal bool CanUpload(long now)
        {
            for (int i = attempts.Count - 1; i >= 0; i--)
            {
                if (attempts[i] > now) attempts[i] = now;
                if (attempts[i] <= now - 600) attempts.RemoveAt(i);
            }
            return attempts.Count < 10;
        }

        internal void Dispatched(long now)
        {
            attempts.Add(now);
            Save();
        }
    }
}
