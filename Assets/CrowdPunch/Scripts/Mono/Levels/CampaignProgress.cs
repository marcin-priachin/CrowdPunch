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
        public LevelClearScore GetBestClear(string id) => GetBestClear(data, id);

        private static LevelClearScore GetBestClear(Save save, string id)
        {
            int index = save.bestClears.FindIndex(entry => entry.id == id);
            return index < 0 ? default : save.bestClears[index].score;
        }

        public bool Complete(string id, LevelClearScore score = default) =>
            Complete(id, score, out _, out _);

        internal bool Complete(string id, LevelClearScore score, out bool newBest, out bool superseded)
        {
            newBest = superseded = false;
            // A worse replay leaves the save and backup alone. Retry earlier failed writes.
            if (IsComplete(id) && !score.IsBetterThan(GetBestClear(id)) && Error == null && !syncPending)
                return true;

            bool cloudReady = TryReadCloud(out Save remote);
            Save reconciled = ReconcileCloud(remote, out bool upload);
            superseded = reconciled.resetTicks > data.resetTicks;
            bool recordedBest = false;
            bool changed = !superseded && (!reconciled.completed.Contains(id)
                || score.IsBetterThan(GetBestClear(reconciled, id)));
            if (changed)
            {
                if (reconciled == data)
                {
                    // Keep the last committed unlocks and scores if the local write fails.
                    reconciled = new Save
                    {
                        version = data.version,
                        resetTicks = data.resetTicks,
                        completed = new List<string>(data.completed),
                        bestClears = new List<BestClear>(data.bestClears)
                    };
                }
                RecordCompletion(reconciled, id);
                recordedBest = RecordBest(reconciled, new BestClear { id = id, score = score });
            }

            if (!Commit(reconciled, cloudReady, upload || changed)) return false;
            if (superseded)
            {
                Error = "A newer Steam Cloud campaign reset was applied. This clear was not saved.";
                return false;
            }

            newBest = recordedBest;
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

        private bool TryReadCloud(out Save remote)
        {
            remote = null;
            if (cloud == null) return false;
            syncPending = true;
            if (!cloud.TryRead(out string json)) return false;
            if (json == null) return true;
            if (!TryParse(json, out remote))
            {
                remote = null;
                Debug.LogWarning("[Steam Cloud] Unreadable or unsupported campaign file. Sync deferred.");
                return false;
            }
            return true;
        }

        private Save ReconcileCloud(Save remote, out bool upload)
        {
            // A fresh install has nothing to publish. A confirmed reset does.
            upload = remote == null ? data.resetTicks != 0 || data.completed.Count > 0
                : data.resetTicks > remote.resetTicks;
            if (remote == null || upload) return data;
            if (data.resetTicks == remote.resetTicks)
            {
                foreach (string id in data.completed) upload |= RecordCompletion(remote, id);
                foreach (var best in data.bestClears) upload |= RecordBest(remote, best);
            }
            return JsonUtility.ToJson(data) == JsonUtility.ToJson(remote) ? data : remote;
        }

        private void SyncCloud()
        {
            if (!TryReadCloud(out Save remote)) return;
            Save reconciled = ReconcileCloud(remote, out bool upload);
            if (remote == null || data.resetTicks > remote.resetTicks)
            {
                PublishCloud(upload);
                return;
            }
            Commit(reconciled, true, upload);
        }

        private bool Commit(Save reconciled, bool cloudReady, bool upload)
        {
            if ((reconciled != data || Error != null) && !Write(reconciled)) return false;
            data = reconciled;
            if (cloudReady) PublishCloud(upload);
            return true;
        }

        private void PublishCloud(bool upload) =>
            syncPending = upload && !cloud.TryWrite(JsonUtility.ToJson(data));

        private bool Write() => Write(data);

        private bool Write(Save save)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temporary = path + ".tmp";
                string json = JsonUtility.ToJson(save, true);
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
