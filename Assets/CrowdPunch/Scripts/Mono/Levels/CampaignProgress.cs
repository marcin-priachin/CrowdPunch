using System;
using System.Collections.Generic;
using System.IO;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    /// <summary>Campaign completion and best clears keyed by stable level IDs (LOOP-007, SCORE-001).</summary>
    public sealed class CampaignProgress
    {
        [Serializable]
        private sealed class Save
        {
            public int version;
            public long resetTicks;
            public List<string> completed;
            public List<BestClear> bestClears;

            public static Save Empty() => new() { version = 1, completed = new(), bestClears = new() };
        }

        [Serializable]
        private struct BestClear
        {
            public string id;
            public LevelClearScore score;
        }

        private readonly string path;
        private readonly ICampaignCloud cloud;
        private bool syncPending;
        internal bool AllLevelsUnlocked { get; set; }
        internal bool HasCompletedLevels => data.completed.Count > 0;
        private Save data = Save.Empty();
        public string Error { get; private set; }
        public CampaignProgress(string savePath) : this(savePath, null) { }

        internal CampaignProgress(string savePath, ICampaignCloud cloud)
        {
            path = savePath;
            this.cloud = cloud;
            Load();
            SyncCloud();
        }
        public bool IsComplete(string id) => data.completed.Contains(id);
        public int NextUnfinished(CampaignCatalog catalog)
        {
            for (int i = 0; i < catalog.Count; i++)
                if (!IsComplete(catalog.Get(i).id)) return i;
            return catalog.Count;
        }
        public bool IsUnlocked(CampaignCatalog catalog, int index)
            => index >= 0 && index < catalog.Count && (AllLevelsUnlocked || index <= NextUnfinished(catalog));
        public LevelClearScore GetBestClear(string id)
        {
            int index = data.bestClears.FindIndex(entry => entry.id == id);
            return index < 0 ? default : data.bestClears[index].score;
        }

        public bool Complete(string id, LevelClearScore score = default)
        {
            bool changed = RecordCompletion(data, id);
            changed |= RecordBest(data, new BestClear { id = id, score = score });
            // A worse replay leaves the save and backup alone. Retry earlier failed writes.
            bool saveRequired = changed || Error != null;
            if (saveRequired && !Write()) return false;
            if (saveRequired || syncPending) SyncCloud();
            return true;
        }
        public bool Reset()
        {
            Save previous = data;
            data = Save.Empty();
            data.resetTicks = Math.Max(DateTime.UtcNow.Ticks, previous.resetTicks + 1);
            if (Write())
            {
                SyncCloud();
                return true;
            }
            data = previous;
            return false;
        }
        private void Load()
        {
            if (TryRead(path) || TryRead(path + ".bak")) return;
            if (File.Exists(path)) Error = "Campaign save could not be read. The original file has been retained.";
        }
        private bool TryRead(string source)
        {
            try
            {
                if (!File.Exists(source)) return false;
                if (!TryParse(File.ReadAllText(source), out var saved)) return false;
                data = saved;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException)
            { return false; }
        }

        private static bool TryParse(string json, out Save saved)
        {
            saved = new Save();
            try { JsonUtility.FromJsonOverwrite(json, saved); }
            catch (ArgumentException) { return false; }
            if (saved.version != 1 || saved.completed == null || saved.resetTicks < 0
                || saved.resetTicks > DateTime.MaxValue.Ticks) return false;
            saved.completed.RemoveAll(string.IsNullOrEmpty);
            saved.bestClears ??= new List<BestClear>();
            return true;
        }

        private static bool RecordCompletion(Save target, string id)
        {
            if (target.completed.Contains(id)) return false;
            target.completed.Add(id);
            return true;
        }

        private static bool RecordBest(Save target, BestClear best)
        {
            if (!best.score.IsScored || string.IsNullOrEmpty(best.id)) return false;
            int index = target.bestClears.FindIndex(entry => entry.id == best.id);
            if (index < 0) target.bestClears.Add(best);
            else if (best.score.IsBetterThan(target.bestClears[index].score)) target.bestClears[index] = best;
            else return false;
            return true;
        }

        private void SyncCloud()
        {
            if (cloud == null) return;
            syncPending = true;
            if (!cloud.TryRead(out string json)) return;
            if (json == null)
            {
                // A fresh install has nothing to publish. A confirmed reset does.
                syncPending = (data.resetTicks != 0 || data.completed.Count > 0)
                    && !cloud.TryWrite(JsonUtility.ToJson(data));
                return;
            }
            if (!TryParse(json, out var remote))
            {
                Debug.LogWarning("[Steam Cloud] Unreadable or unsupported campaign file. Sync deferred.");
                return;
            }

            bool upload = data.resetTicks > remote.resetTicks;
            if (!upload)
            {
                if (data.resetTicks == remote.resetTicks)
                {
                    foreach (string id in data.completed) upload |= RecordCompletion(remote, id);
                    foreach (var best in data.bestClears) upload |= RecordBest(remote, best);
                }
                if (JsonUtility.ToJson(data) != JsonUtility.ToJson(remote) || Error != null)
                {
                    data = remote;
                    if (!Write()) return;
                }
            }
            syncPending = upload && !cloud.TryWrite(JsonUtility.ToJson(data));
        }

        private bool Write()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".tmp";
                string json = JsonUtility.ToJson(data, true);
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        File.WriteAllText(temporary, json);
                        if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
                        else File.Move(temporary, path);
                        break;
                    }
                    catch (IOException) when (attempt < 3)
                    {
                        // Windows file scanners can briefly lock the replacement or backup.
                        // Bound the total retry delay to 70ms; permanent failures still surface.
                        System.Threading.Thread.Sleep(10 << attempt);
                    }
                }
                Error = null;
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Error = "Progress could not be saved: " + exception.Message;
                Debug.LogError(Error);
                return false;
            }
        }
    }
}
