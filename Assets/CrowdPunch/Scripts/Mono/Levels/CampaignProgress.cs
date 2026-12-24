using System;
using System.Collections.Generic;
using System.IO;
using CrowdPunch.Components;
using CrowdPunch.Configuration;
using UnityEngine;
using static CrowdPunch.Mono.Levels.CampaignSaveFormat;

namespace CrowdPunch.Mono.Levels
{
    internal enum CampaignSaveStatus
    {
        Ready, Unreadable, RecoveredBackup, WriteFailed, ResetSavedInBackup, ClearSuperseded,
        TemporarilyUnavailable, Unsupported, LocalClearSuperseded, ClockMismatch
    }

    /// <summary>Campaign completion and best clears keyed by stable level IDs (LOOP-007, SCORE-001).</summary>
    public sealed class CampaignProgress
    {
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
        private string cloudOriginal;
        private Save conflictingCloud;
        internal bool SyncPending => syncPending;
        internal bool CloudOnline => cloud?.Online == true;
        internal bool CloudDisabled => cloud?.Disabled == true;
        internal bool LocalResetConflict { get; private set; }
        internal bool SeparateSaveUnresolved { get; private set; }
        internal bool FutureCloudReset => conflictingCloud != null && Future(conflictingCloud.resetTicks);
        internal bool ResetConflict => conflictingCloud != null;
        internal int CloudClears => conflictingCloud?.completed.Count ?? 0;
        internal int LocalClears => data.completed.Count;
        internal bool AllLevelsUnlocked { get; set; }
        internal bool HasCompletedLevels => data.completed.Count > 0;
        private Save data = Save.Empty();
        internal CampaignSaveStatus Status { get; private set; }
        private bool localReadPending;
        internal bool NeedsLocalRetry => localReadPending || HasPendingClears;
        internal bool HasPendingClears => pendingClears.Count != 0;
        internal bool HasPendingClear(string id) => pendingClears.ContainsKey(id);
        internal bool SessionOnly { get; }
        private CampaignProgress() => SessionOnly = true;
        internal static CampaignProgress ForDemo() => new CampaignProgress();

        public CampaignProgress(string savePath) : this(savePath, null) { }

        internal CampaignProgress(string savePath, ICampaignCloud cloud, string verifiedAlternate = null)
        {
            path = savePath;
            this.cloud = cloud;
            Load(verifiedAlternate);
        }
        public bool IsComplete(string id) => data.completed.Contains(id);
        public int NextUnfinished(CampaignCatalog catalog)
        {
            for (int i = 0; i < catalog.Count; i++)
                if (!IsComplete(catalog.Get(i).id)) return i;
            return catalog.Count;
        }
        public bool IsUnlocked(CampaignCatalog catalog, int index)
            => index >= 0 && index < catalog.Count && ((!SessionOnly && AllLevelsUnlocked) || index <= NextUnfinished(catalog));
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
            if (!ValidScore(score)) score = default;
            if (SessionOnly)
            {
                RecordCompletion(data, id);
                newBest = score.IsBetterThan(GetBestClear(id));
                if (newBest) RecordBest(data, new BestClear { id = id, score = score });
                return true;
            }
            return SaveClears(id, score, retryRead: true, out newBest, out superseded);
        }

        internal bool RetryPendingClears(out bool superseded) =>
            SaveClears(null, default, retryRead: false, out _, out superseded);

        private bool SaveClears(string id, LevelClearScore score, bool retryRead, out bool newBest, out bool superseded)
        {
            newBest = superseded = false;
            if (SessionOnly) return true;
            using var lease = LockProfile(retryRead);
            if (lease == null || !ReadLocalCopies(out var primary, out var backup, retryRead))
            {
                RememberClear(id, score);
                return false;
            }
            bool cloudReady = TryReadCloud(out Save remote);
            Save local = MergeLocalCopies(primary, backup);
            bool upload = false;
            Save reconciled = cloudReady ? ReconcileCloud(local, remote, out upload) : local;
            bool newerReset = reconciled.Generation != data.Generation;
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
                RememberClear(id, score);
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

        internal void LeaveUnsaved(string id)
        {
            pendingClears.Remove(id);
            if (Status == CampaignSaveStatus.WriteFailed && !HasPendingClears) Status = CampaignSaveStatus.Ready;
        }

        public bool Reset() => ReplaceCampaign(null);

        internal bool ResolveResetConflict(bool useCloud) => ReplaceCampaign(useCloud);

        private bool ReplaceCampaign(bool? useCloud)
        {
            if (SessionOnly) return false;
            using var lease = LockProfile(true);
            if (lease == null || !ReadLocalCopies(out var primary, out var backup)) return false;
            Save local = MergeLocalCopies(primary, backup);
            bool ready = TryReadCloud(out Save remote);
            if (useCloud.HasValue && (conflictingCloud == null || remote == null ||
                JsonUtility.ToJson(remote) != JsonUtility.ToJson(conflictingCloud) ||
                JsonUtility.ToJson(local) != JsonUtility.ToJson(data)))
            {
                // A choice refers only to the two snapshots the player was shown.
                SyncCloud();
                return false;
            }

            long latest = Math.Max(local.resetTicks, remote?.resetTicks ?? 0);
            if (Future(latest))
            {
                conflictingCloud = remote;
                Status = CampaignSaveStatus.ClockMismatch;
                return false;
            }
            Save replacement = useCloud.HasValue ? Copy(useCloud.Value ? remote : local) : Save.Empty();
            replacement.resetTicks = Math.Max(DateTime.UtcNow.Ticks, latest + 1);
            replacement.resetLineage = new List<string>();
            IncludeHistory(local);
            if (remote != null) IncludeHistory(remote);
            replacement.resetLineage.Add(Guid.NewGuid().ToString("N"));
            if (!Write(replacement, primary, backup)) return false;
            data = replacement;
            LocalResetConflict = false;
            pendingClears.Clear();
            conflictingCloud = null;
            if (ready) PublishCloud(true);
            return useCloud.HasValue || !HasCompletedLevels;

            void IncludeHistory(Save source)
            {
                if (source.resetTicks == 0) return;
                if (source.resetLineage is { Count: > 0 })
                {
                    foreach (string token in source.resetLineage)
                        if (!replacement.resetLineage.Contains(token)) replacement.resetLineage.Add(token);
                }
                else if (!replacement.resetLineage.Contains(source.Generation))
                    replacement.resetLineage.Add(source.Generation);
            }
        }

        private static bool Future(long ticks) => ticks > DateTime.UtcNow.AddMinutes(5).Ticks;

        // PI-05. Serialize reads, backup repair, replacement and publication per profile.
        // Leave the lock file in place. The OS releases its handle even after an abrupt exit.
        private FileStream LockProfile(bool retry, string profile = null)
        {
            try
            {
                profile ??= path;
                Directory.CreateDirectory(Path.GetDirectoryName(profile));
                for (int attempt = 0; ; attempt++)
                {
                    try { return File.Open(profile + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
                    catch (IOException) when (retry && attempt < 3) { System.Threading.Thread.Sleep(10 << attempt); }
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                localReadPending = true;
                Status = CampaignSaveStatus.TemporarilyUnavailable;
                return null;
            }
        }

        internal void RetryCloud()
        {
            if (SessionOnly) return;
            if (!syncPending || NeedsLocalRetry || CloudDisabled || ResetConflict) return;
            using var lease = LockProfile(false);
            if (lease != null) SyncCloud();
        }

        private void Load(string verifiedAlternate)
        {
            using var lease = LockProfile(true);
            if (lease == null) return;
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
                    if (backup.Data.preserveOriginal)
                    {
                        try { Preserve(path + ".bak"); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                        {
                            Debug.LogWarning("Could not preserve the old backup: " + ex.Message);
                            return;
                        }
                    }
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

            if (verifiedAlternate != null)
                SeparateSaveUnresolved = !RecoverAlternate(verifiedAlternate, primary, backup);
            SyncCloud();
        }

        // PI-07. Only the exact marker owner can supply this account-specific fallback.
        private bool RecoverAlternate(string alternate, LocalCopy primary, LocalCopy backup)
        {
            using var lease = LockProfile(false, alternate);
            if (lease == null) return false;
            var first = ReadLocalCopy(alternate);
            var second = ReadLocalCopy(alternate + ".bak");
            if (first.Status is not (ReadStatus.Valid or ReadStatus.Missing)
                || second.Status is not (ReadStatus.Valid or ReadStatus.Missing)) return false;
            Save other = MergeClears(MergeClears(Save.Empty(), first.Data), second.Data);
            if (Future(other.resetTicks) || !Related(first.Data, second.Data) || !Related(data, other))
                return false;
            Save merged = MergeClears(data, other);
            if (merged != data && !Commit(merged, primary, backup, false, false)) return false;
            try
            {
                if (second.Data != null) File.Move(alternate + ".bak", alternate + ".bak.recovered-" + Guid.NewGuid().ToString("N"));
                if (first.Data != null) File.Move(alternate, alternate + ".recovered-" + Guid.NewGuid().ToString("N"));
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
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
            // A copied-in backup may be an independent reset. Keep both originals recoverable
            // before a repair or rotation, and never union unrelated equal-tick campaigns.
            if (!Related(primary.Data, backup.Data))
            {
                primary.Data.preserveOriginal = backup.Data.preserveOriginal = true;
                LocalResetConflict = true;
            }
            if (Future(primary.Data?.resetTicks ?? 0) || Future(backup.Data?.resetTicks ?? 0))
            {
                Status = CampaignSaveStatus.ClockMismatch;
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
                if (!malformed) Preserve(source);
                return new LocalCopy(malformed ? ReadStatus.Malformed : ReadStatus.Unsupported,
                    diagnostic: malformed ? "The save data is invalid." : "The save uses an unsupported format.");
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            { return new LocalCopy(ReadStatus.Missing); }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            { return new LocalCopy(ReadStatus.Unavailable, diagnostic: exception.Message); }
        }

        private static bool RecordCompletion(Save target, string id)
        {
            if (target.completed.Contains(id)) return false;
            target.completed.Add(id);
            return true;
        }

        private static Save Copy(Save source) => new()
        {
            version = source.version,
            resetTicks = source.resetTicks,
            resetLineage = source.resetLineage,
            completed = new List<string>(source.completed),
            bestClears = new List<BestClear>(source.bestClears)
        };

        private Save MergeLocalCopies(LocalCopy primary, LocalCopy backup)
        {
            Save disk = MergeClears(primary.Data ?? Save.Empty(), backup.Data);
            if (!Related(data, disk))
            {
                LocalResetConflict = true;
                return disk;
            }
            return MergeClears(data, disk);
        }

        private static Save MergeClears(Save current, Save other)
        {
            if (other == null || other.resetTicks < current.resetTicks) return current;
            if (other.resetTicks > current.resetTicks) return other;
            if (other.Generation != current.Generation) return current;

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
            cloudOriginal = null;
            if (cloud == null) return false;
            syncPending = true;
            if (!cloud.Online || cloud.Disabled || !cloud.TryRead(out string json)) return false;
            if (json == null) return true;
            if (!TryParse(json, out remote, out _))
            {
                remote = null;
                Debug.LogWarning("[Steam Cloud] Unreadable or unsupported campaign file. Sync deferred.");
                return false;
            }
            if (remote.preserveOriginal) cloudOriginal = json;
            return true;
        }

        private static bool Related(Save a, Save b)
        {
            if (a == null || b == null || a.resetTicks == 0 || b.resetTicks == 0) return true;
            if (a.resetTicks == b.resetTicks) return a.Generation == b.Generation;
            var newer = a.resetTicks > b.resetTicks ? a : b;
            var older = newer == a ? b : a;
            return newer.resetLineage?.Contains(older.Generation) == true;
        }

        private Save ReconcileCloud(Save local, Save remote, out bool upload)
        {
            if (remote != null && (Future(remote.resetTicks) || !Related(local, remote)))
            {
                conflictingCloud = remote;
                upload = false;
                return local;
            }
            conflictingCloud = null;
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
            if (ResetConflict)
            {
                // A concurrent local save can change the choice while the conflict page is open.
                data = reconciled;
                return;
            }
            if (reconciled == data && (remote == null || data.resetTicks > remote.resetTicks))
                PublishCloud(upload);
            else Commit(reconciled, primary, backup, true, upload);
        }

        private bool Commit(Save reconciled, LocalCopy primary, LocalCopy backup, bool cloudReady, bool upload)
        {
            if ((reconciled != data || Status != CampaignSaveStatus.Ready) && !Write(reconciled, primary, backup)) return false;
            data = reconciled;
            if (cloudReady) PublishCloud(upload);
            return true;
        }

        private void PublishCloud(bool upload)
        {
            if (ResetConflict) return;
            if (upload && cloudOriginal != null && WriteFile(path + ".cloud-preserved", cloudOriginal, flushToDisk: true) != null)
                return;
            syncPending = upload && !cloud.TryWrite(JsonUtility.ToJson(data));
        }

        private bool Write(Save save, LocalCopy primary, LocalCopy backup)
        {
            string json = JsonUtility.ToJson(save, true);
            string backupPath = path + ".bak";
            bool newGeneration = save.Generation != data.Generation;
            // Only rotate a readable primary from this generation into the backup.
            string rotateTo = !newGeneration && primary.Status == ReadStatus.Valid && primary.Data.resetTicks == save.resetTicks
                ? backupPath : null;
            try
            {
                if (primary.Data?.preserveOriginal == true) Preserve(path);
                if ((newGeneration || rotateTo != null) && backup.Data?.preserveOriginal == true) Preserve(backupPath);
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

        // PI-03. A downgrade must leave an exact, non-rotating copy, including unknown v1 fields.
        private static void Preserve(string source)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            byte[] bytes = File.ReadAllBytes(source);
            string archive = source + ".preserved-" + BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            if (File.Exists(archive) && System.Linq.Enumerable.SequenceEqual(bytes, File.ReadAllBytes(archive))) return;
            File.WriteAllBytes(archive, bytes);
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
