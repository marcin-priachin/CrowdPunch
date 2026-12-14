using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using UnityEngine;

namespace CrowdPunch.Mono.Levels
{
    internal enum CampaignSaveStatus
    {
        Ready, Unreadable, RecoveredBackup, WriteFailed, ResetSavedInBackup, ClearSuperseded,
        TemporarilyUnavailable, Unsupported, LocalClearSuperseded
    }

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

        private enum ReadStatus { Valid, Missing, Unavailable, Malformed, Unsupported }

        private readonly struct LocalCopy
        {
            public readonly ReadStatus Status;
            public readonly Save Data;
            public readonly string Diagnostic;

            public LocalCopy(ReadStatus status, Save data = null, string diagnostic = null)
            {
                Status = status;
                Data = data;
                Diagnostic = diagnostic;
            }
        }

        private readonly string path;
        private readonly ICampaignCloud cloud;
        private readonly Dictionary<string, LevelClearScore> pendingClears = new();
        private bool syncPending;
        internal bool AllLevelsUnlocked { get; set; }
        internal bool HasCompletedLevels => data.completed.Count > 0;
        private Save data = Save.Empty();
        internal CampaignSaveStatus Status { get; private set; }
        private bool localReadPending;
        internal bool NeedsLocalRetry => localReadPending || HasPendingClears;
        internal bool HasPendingClears => pendingClears.Count != 0;
        internal bool HasPendingClear(string id) => pendingClears.ContainsKey(id);
        public CampaignProgress(string savePath) : this(savePath, null) { }

        internal CampaignProgress(string savePath, ICampaignCloud cloud)
        {
            path = savePath;
            this.cloud = cloud;
            Load();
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
            if (string.IsNullOrWhiteSpace(id)) return false;
            // A worse replay leaves the save and backup alone. Retry earlier failed writes.
            if (!HasPendingClears && IsComplete(id) && !score.IsBetterThan(GetBestClear(id)) && Status == CampaignSaveStatus.Ready && !syncPending)
                return true;

            return SaveClears(id, score, retryRead: true, out newBest, out superseded);
        }

        internal bool RetryPendingClears(out bool superseded) =>
            SaveClears(null, default, retryRead: false, out _, out superseded);

        private bool SaveClears(string id, LevelClearScore score, bool retryRead, out bool newBest, out bool superseded)
        {
            newBest = superseded = false;
            if (!retryRead && !ReadLocalCopies(out _, out _, retry: false)) return false;
            bool cloudReady = TryReadCloud(out Save remote);
            if (!ReadLocalCopies(out var primary, out var backup, retryRead))
            {
                RememberClear(id, score);
                return false;
            }

            Save local = MergeLocalCopies(primary, backup);
            Save reconciled = ReconcileCloud(local, remote, out bool upload);
            bool newerReset = reconciled.resetTicks > data.resetTicks;
            bool recordedBest = false, changed = false;
            if (!newerReset)
            {
                // Keep uncommitted clears separate from unlocks until both local copies can be checked.
                Save updated = null;
                if (id != null)
                    changed = AddClear(id, score, out recordedBest);
                foreach (var pending in pendingClears)
                    changed |= AddClear(pending.Key, pending.Value, out _);
                if (changed) reconciled = updated;

                bool AddClear(string levelId, LevelClearScore result, out bool best)
                {
                    best = result.IsBetterThan(GetBestClear(updated ?? reconciled, levelId));
                    if (!best && (updated ?? reconciled).completed.Contains(levelId)) return false;
                    updated ??= Copy(reconciled);
                    RecordCompletion(updated, levelId);
                    if (best) RecordBest(updated, new BestClear { id = levelId, score = result });
                    return true;
                }
            }

            bool hadClear = id != null || HasPendingClears;
            if (!Commit(reconciled, primary, backup, cloudReady, upload || changed))
            {
                if (HasPendingClears) RememberClear(id, score);
                return false;
            }
            pendingClears.Clear();
            superseded = newerReset;
            if (superseded && hadClear)
            {
                bool cloudReset = reconciled.resetTicks > local.resetTicks;
                Status = cloudReset ? CampaignSaveStatus.ClearSuperseded : CampaignSaveStatus.LocalClearSuperseded;
                Debug.LogWarning(cloudReset
                    ? "A newer Steam Cloud campaign reset was applied. This clear was not saved."
                    : "A newer local campaign reset was recovered. This clear was not saved.");
                return false;
            }

            newBest = recordedBest;
            return true;
        }

        private void RememberClear(string id, LevelClearScore score)
        {
            if (id != null && (!pendingClears.TryGetValue(id, out var pending) || score.IsBetterThan(pending)))
                pendingClears[id] = score;
        }

        public bool Reset()
        {
            if (!ReadLocalCopies(out var primary, out var backup)) return false;
            long latestReset = MergeLocalCopies(primary, backup).resetTicks;
            if (latestReset == DateTime.MaxValue.Ticks)
            {
                Status = CampaignSaveStatus.WriteFailed;
                return false;
            }
            Save reset = Save.Empty();
            reset.resetTicks = Math.Max(DateTime.UtcNow.Ticks, latestReset + 1);
            if (!Write(reset, primary, backup)) return false;
            data = reset;
            pendingClears.Clear();
            SyncCloud();
            return true;
        }

        private void Load()
        {
            bool ready = ReadLocalCopies(out var primary, out var backup);
            data = MergeLocalCopies(primary, backup);
            if (primary.Diagnostic != null) Debug.LogWarning($"Could not read campaign save '{path}': {primary.Diagnostic}");
            if (backup.Diagnostic != null) Debug.LogWarning($"Could not read campaign backup '{path}.bak': {backup.Diagnostic}");
            if (!ready) return;

            if (primary.Status == ReadStatus.Valid)
            {
                if (backup.Status == ReadStatus.Valid && primary.Data.resetTicks > backup.Data.resetTicks)
                {
                    // Repair known pre-reset backups created by older builds while the newer primary is readable.
                    string failure = WriteFile(path + ".bak", JsonUtility.ToJson(primary.Data, true), flushToDisk: true);
                    if (failure != null) Debug.LogWarning("Could not update the campaign reset backup: " + failure);
                }
                else if (backup.Status == ReadStatus.Valid && backup.Data.resetTicks > primary.Data.resetTicks)
                    Status = CampaignSaveStatus.RecoveredBackup;
            }
            else if (backup.Status == ReadStatus.Valid)
                Status = CampaignSaveStatus.RecoveredBackup;
            else if (primary.Status == ReadStatus.Malformed || backup.Status == ReadStatus.Malformed)
                Status = CampaignSaveStatus.Unreadable;

            SyncCloud();
        }

        // LOOP-007 / PI-02. File.Exists can report false for an inaccessible file.
        // Only a missing-file exception authorizes treating a copy as absent.
        private bool ReadLocalCopies(out LocalCopy primary, out LocalCopy backup, bool retry = true)
        {
            primary = ReadLocalCopy(path);
            backup = ReadLocalCopy(path + ".bak");
            for (int attempt = 0; retry && attempt < 3 &&
                (primary.Status == ReadStatus.Unavailable || backup.Status == ReadStatus.Unavailable); attempt++)
            {
                System.Threading.Thread.Sleep(10 << attempt);
                primary = ReadLocalCopy(path);
                backup = ReadLocalCopy(path + ".bak");
            }
            localReadPending = primary.Status == ReadStatus.Unavailable || backup.Status == ReadStatus.Unavailable;
            if (primary.Status == ReadStatus.Unsupported || backup.Status == ReadStatus.Unsupported)
            {
                Status = CampaignSaveStatus.Unsupported;
                return false;
            }
            if (localReadPending)
            {
                Status = CampaignSaveStatus.TemporarilyUnavailable;
                return false;
            }
            return true;
        }

        private static LocalCopy ReadLocalCopy(string source)
        {
            try
            {
                if (TryParse(File.ReadAllText(source), out Save saved, out bool malformed))
                    return new LocalCopy(ReadStatus.Valid, saved);
                return new LocalCopy(malformed ? ReadStatus.Malformed : ReadStatus.Unsupported,
                    diagnostic: malformed ? "The save data is invalid." : "The save uses an unsupported format.");
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            { return new LocalCopy(ReadStatus.Missing); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            { return new LocalCopy(ReadStatus.Unavailable, diagnostic: exception.Message); }
        }

        // LOOP-007 / PI-01. Read the actual tokens that govern progression and reset precedence.
        // JsonUtility can normalize a missing or mis-typed completion array to an empty list.
        private static bool TryParse(string json, out Save saved, out bool malformed)
        {
            saved = null;
            malformed = true;
            try
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object) return false;
                JsonElement version = default, reset = default, completed = default;
                foreach (var field in document.RootElement.EnumerateObject())
                {
                    switch (field.Name)
                    {
                        case "version":
                            if (version.ValueKind != JsonValueKind.Undefined) return false;
                            version = field.Value;
                            break;
                        case "resetTicks":
                            if (reset.ValueKind != JsonValueKind.Undefined) return false;
                            reset = field.Value;
                            break;
                        case "completed":
                            if (completed.ValueKind != JsonValueKind.Undefined) return false;
                            completed = field.Value;
                            break;
                    }
                }

                if (version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int schema)) return false;
                if (schema != 1)
                {
                    malformed = false;
                    return false;
                }
                long resetTicks = 0;
                if (reset.ValueKind != JsonValueKind.Undefined &&
                    (reset.ValueKind != JsonValueKind.Number || !reset.TryGetInt64(out resetTicks)
                        || resetTicks < 0 || resetTicks > DateTime.MaxValue.Ticks)) return false;
                if (completed.ValueKind != JsonValueKind.Array) return false;
                var ids = new List<string>(completed.GetArrayLength());
                foreach (var entry in completed.EnumerateArray())
                {
                    if (entry.ValueKind != JsonValueKind.String) return false;
                    string id = entry.GetString();
                    if (string.IsNullOrWhiteSpace(id)) return false;
                    ids.Add(id);
                }

                var parsed = JsonUtility.FromJson<Save>(json);
                if (parsed == null) return false;
                parsed.version = schema;
                parsed.resetTicks = resetTicks;
                parsed.completed = ids;
                parsed.bestClears ??= new List<BestClear>();
                saved = parsed;
                malformed = false;
                return true;
            }
            catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException)
            {
                return false;
            }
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

        private static Save Copy(Save source) => new()
        {
            version = source.version,
            resetTicks = source.resetTicks,
            completed = new List<string>(source.completed),
            bestClears = new List<BestClear>(source.bestClears)
        };

        private Save MergeLocalCopies(LocalCopy primary, LocalCopy backup) =>
            MergeClears(MergeClears(data, primary.Data), backup.Data);

        private static Save MergeClears(Save current, Save other)
        {
            if (other == null || other.resetTicks < current.resetTicks) return current;
            if (other.resetTicks > current.resetTicks) return other;

            Save merged = null;
            foreach (string id in other.completed)
            {
                if ((merged ?? current).completed.Contains(id)) continue;
                merged ??= Copy(current);
                RecordCompletion(merged, id);
            }
            foreach (var best in other.bestClears)
            {
                if (string.IsNullOrEmpty(best.id) || !best.score.IsBetterThan(GetBestClear(merged ?? current, best.id)))
                    continue;
                merged ??= Copy(current);
                RecordBest(merged, best);
            }
            return merged ?? current;
        }

        private bool TryReadCloud(out Save remote)
        {
            remote = null;
            if (cloud == null) return false;
            syncPending = true;
            if (!cloud.TryRead(out string json)) return false;
            if (json == null) return true;
            if (!TryParse(json, out remote, out _))
            {
                remote = null;
                Debug.LogWarning("[Steam Cloud] Unreadable or unsupported campaign file. Sync deferred.");
                return false;
            }
            return true;
        }

        private static Save ReconcileCloud(Save local, Save remote, out bool upload)
        {
            // A fresh install has nothing to publish. A confirmed reset does.
            upload = remote == null ? local.resetTicks != 0 || local.completed.Count > 0
                : local.resetTicks > remote.resetTicks;
            if (remote == null || upload) return local;
            if (remote.resetTicks > local.resetTicks) return remote;

            Save merged = MergeClears(remote, local);
            upload = merged != remote;
            return JsonUtility.ToJson(local) == JsonUtility.ToJson(merged) ? local : merged;
        }

        private void SyncCloud()
        {
            if (!TryReadCloud(out Save remote)) return;
            if (!ReadLocalCopies(out var primary, out var backup)) return;
            Save reconciled = ReconcileCloud(MergeLocalCopies(primary, backup), remote, out bool upload);
            if (remote == null || data.resetTicks > remote.resetTicks)
            {
                if (reconciled == data) PublishCloud(upload);
                else Commit(reconciled, primary, backup, true, upload);
                return;
            }
            Commit(reconciled, primary, backup, true, upload);
        }

        private bool Commit(Save reconciled, LocalCopy primary, LocalCopy backup, bool cloudReady, bool upload)
        {
            if ((reconciled != data || Status != CampaignSaveStatus.Ready) && !Write(reconciled, primary, backup)) return false;
            data = reconciled;
            if (cloudReady) PublishCloud(upload);
            return true;
        }

        private void PublishCloud(bool upload) =>
            syncPending = upload && !cloud.TryWrite(JsonUtility.ToJson(data));

        private bool Write(Save save, LocalCopy primary, LocalCopy backup)
        {
            string json = JsonUtility.ToJson(save, true);
            string backupPath = path + ".bak";
            bool newGeneration = save.resetTicks > data.resetTicks;
            // Only rotate a readable primary from this generation into the backup.
            string rotateTo = !newGeneration && primary.Status == ReadStatus.Valid && primary.Data.resetTicks == save.resetTicks
                ? backupPath : null;
            try
            {
                if (primary.Status == ReadStatus.Malformed) Quarantine(path);
                if ((newGeneration || rotateTo != null) && backup.Status == ReadStatus.Malformed) Quarantine(backupPath);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Status = CampaignSaveStatus.WriteFailed;
                Debug.LogError("The invalid campaign file could not be preserved. Progress was not saved: " + exception.Message);
                return false;
            }
            if (newGeneration)
            {
                // The new backup commits the reset. A crash or failed primary write must leave it recoverable.
                string backupFailure = WriteFile(backupPath, json, flushToDisk: true);
                if (backupFailure != null)
                {
                    Status = CampaignSaveStatus.WriteFailed;
                    Debug.LogError("The campaign reset could not be saved: " + backupFailure);
                    return false;
                }
            }

            string failure = WriteFile(path, json, rotateTo);
            if (failure == null)
            {
                Status = CampaignSaveStatus.Ready;
                return true;
            }
            if (newGeneration)
            {
                Status = CampaignSaveStatus.ResetSavedInBackup;
                Debug.LogWarning("The campaign reset was saved in the backup. The primary save could not be updated: " + failure);
                return true;
            }
            Status = CampaignSaveStatus.WriteFailed;
            Debug.LogError("Progress could not be saved: " + failure);
            return false;
        }

        private static void Quarantine(string source) =>
            File.Copy(source, source + ".corrupt-" + Guid.NewGuid().ToString("N"));

        private static string WriteFile(string destination, string json, string backup = null, bool flushToDisk = false)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                string temporary = destination + ".tmp";
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        if (flushToDisk)
                        {
                            using var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write);
                            using var writer = new StreamWriter(stream);
                            writer.Write(json);
                            writer.Flush();
                            stream.Flush(flushToDisk: true);
                        }
                        else File.WriteAllText(temporary, json);

                        if (File.Exists(destination)) File.Replace(temporary, destination, backup);
                        else File.Move(temporary, destination);
                        return null;
                    }
                    catch (IOException) when (attempt < 3)
                    {
                        // Windows file scanners can briefly lock the replacement or backup.
                        // Bound the total retry delay to 70ms; permanent failures still surface.
                        System.Threading.Thread.Sleep(10 << attempt);
                    }
                }
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return exception.Message;
            }
        }
    }
}
