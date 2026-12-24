using System;
using System.Collections.Generic;
using UnityEngine;
using static CrowdPunch.Mono.Platform.LeaderboardCatalog;

namespace CrowdPunch.Mono.Platform
{
    internal sealed class CampaignLeaderboards : IDisposable
    {
        private readonly ILeaderboardTransport transport;
        private readonly LeaderboardOutbox records;
        private readonly Func<long> clock;
        private readonly Dictionary<(int board, BoardView view, int page), (BoardEntry[] rows, double expires)> cache = new();
        private readonly double[] retryAt = new double[Count];
        private readonly int[] failures = new int[Count];
        private readonly bool[] reconcile = new bool[Count];
        private readonly bool[] disabled = new bool[Count];
        private readonly bool[] uploadsPaused = new bool[Count];
        private readonly int[] ranks = new int[Count];
        private readonly int[] movement = new int[Count];
        private (int board, BoardView view, int page)? requested;
        private double now, nextScan, nextSave, deadline, nextCheck;
        private int priority = -1, remaining = Count;
        private bool checkedCampaign;
        private bool disposed, busy, stalled;
        internal bool Online { get; private set; }
        internal int Revision { get; private set; }
        internal bool Unsaved => records.Unsaved;
        internal bool Pending(int b) => !disposed && records.Pending[b] != null;
        internal RankedScore Best(int b) => disposed ? null : records.Confirmed[b];
        internal int Rank(int b) => ranks[b];
        internal int Movement(int b) => movement[b];
        internal bool Unavailable(int b) => disabled[b] || stalled || disposed || failures[b] != 0;
        internal RankedScore Projected => disposed ? null : Total(records.Confirmed, records.Pending);

        internal void PauseUploads(string apiName = null)
        {
            for (int i = 0; i < Count; i++)
                if (apiName == null || LeaderboardCatalog.Name(i) == apiName) uploadsPaused[i] = true;
        }

        internal CampaignLeaderboards(ILeaderboardTransport transport, LeaderboardOutbox records, Func<long> clock = null)
        {
            this.transport = transport;
            this.records = records;
            this.clock = clock ?? (() => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            Online = transport.Online;
            // Recompute any interrupted aggregate from confirmed contributions on recovery.
            records.Pending[Campaign] = null;
            reconcile[Campaign] = true;
        }

        internal bool Submit(RankedScore score)
        {
            if (disposed || score == null || !transport.CurrentAccount || !records.Offer(score)) return false;
            movement[score.Board] = 0;
            priority = score.Board;
            records.Save();
            Revision++;
            return true;
        }

        internal BoardEntry[] Page(int board, BoardView view, int page = 0)
        {
            if (disposed) return null;
            var key = (board, view, page);
            bool cached = cache.TryGetValue(key, out var item);
            if (Online && !disabled[board] && now >= retryAt[board] && (!cached || now >= item.expires))
                requested = key;
            return item.rows;
        }

        internal void Pump(double time)
        {
            now = time;
            if (disposed || now < nextCheck) return;
            nextCheck = now + .1;
            if (!transport.CurrentAccount) { Dispose(); return; }
            if (Online != transport.Online)
            {
                Online = !Online;
                if (Online)
                {
                    checkedCampaign = false;
                    reconcile[Campaign] = true;
                    remaining = Count;
                    nextScan = 0;
                }
                Revision++;
            }
            if (records.Unsaved && now >= nextSave) { nextSave = now + 15; records.Save(); Revision++; }
            if (busy)
            {
                // A missing callback does not prove Steam released its single upload slot.
                if (now > deadline && !stalled) { stalled = true; Revision++; }
                return;
            }
            if (!Online) return;
            for (int i = 0; i < Count; i++)
                if (reconcile[i] && Ready(i)) { Fetch(i, BoardView.Personal, 0); return; }

            if (requested is { } query)
            {
                requested = null;
                if (Ready(query.board) && (!cache.TryGetValue(query, out var item) || item.expires <= now))
                {
                    Fetch(query.board, query.view, query.page);
                    return;
                }
            }

            long utc = clock();
            if (records.CanUpload(utc))
            {
                if (priority >= 0 && Uploadable(priority)) { Send(priority, utc); return; }
                for (int i = 0; i < Count; i++)
                    if (Uploadable(i)) { Send(i, utc); return; }
            }

            // Spread account recovery over idle network slots. Never fan out a request per menu row.
            if (now < nextScan) return;
            if (remaining == 0) remaining = Count;
            int b = records.Scan;
            records.Scan = (b + 1) % Count;
            nextScan = now + (--remaining == 0 ? 900 : 2);
            if (Ready(b) && (!cache.TryGetValue((b, BoardView.Personal, 0), out var own) || own.expires <= now))
                Fetch(b, BoardView.Personal, 0);
        }

        private bool Ready(int b) => !disabled[b] && retryAt[b] <= now;
        private bool Uploadable(int b) => Ready(b) && !uploadsPaused[b] && !reconcile[b] && records.Pending[b] != null
            && (b != Campaign || checkedCampaign);

        private void Begin()
        {
            busy = true;
            deadline = now + 30;
        }

        private bool Finish(int b, BoardError error)
        {
            if (disposed) return false;
            if (!transport.CurrentAccount) { Dispose(); return false; }
            busy = stalled = false;
            Revision++;
            if (error == BoardError.None)
            {
                failures[b] = 0;
                retryAt[b] = 0;
                return true;
            }
            if (error == BoardError.Configuration)
            {
                disabled[b] = true;
                Debug.LogWarning("[Leaderboards] Missing, incompatible or invalid board: " + LeaderboardCatalog.Name(b));
            }
            else
            {
                double delay = (++failures[b]) switch { 1 => 5, 2 => 15, 3 => 60, _ => 300 };
                retryAt[b] = now + delay + (b % 7) * .17;
            }
            return false;
        }

        private void Send(int b, long utc)
        {
            var sent = records.Pending[b];
            priority = -1;
            Begin();
            records.Dispatched(utc);
            transport.Upload(sent, (error, changed, previous, rank) =>
            {
                if (!Finish(b, error)) return;
                Invalidate(b);
                ranks[b] = rank;
                movement[b] = changed && previous > 0 ? previous - rank : 0;
                if (changed) Accept(sent);
                else reconcile[b] = true;
            });
        }

        private void Fetch(int b, BoardView view, int page)
        {
            Begin();
            transport.Read(b, view, page, (error, rows) =>
            {
                bool personal = view == BoardView.Personal;
                if (error == BoardError.None && personal && rows.Length != 0 && !rows[0].Score.Valid(b))
                    error = BoardError.Configuration;
                if (personal && reconcile[b] && (b != Campaign || checkedCampaign)
                    && error == BoardError.None && rows.Length == 0)
                    error = BoardError.Temporary;
                if (!Finish(b, error)) return;
                if (cache.Count >= 128) cache.Clear();
                cache[(b, view, page)] = (rows, now + 30);
                if (!personal) return;
                reconcile[b] = false;
                ranks[b] = rows.Length == 0 ? 0 : rows[0].Rank;
                if (b == Campaign) checkedCampaign = true;
                if (rows.Length > 0) Accept(rows[0].Score);
                else if (b == Campaign) UpdateCampaign();
            });
        }

        private void Accept(RankedScore score)
        {
            bool pending = Pending(score.Board);
            bool changed = records.Confirm(score);
            if ((changed && IsLevel(score.Board)) || score.Board == Campaign) UpdateCampaign();
            if (pending || changed) records.Save();
        }

        private void UpdateCampaign()
        {
            if (!checkedCampaign) return;
            var aggregate = Total(records.Confirmed);
            var remote = records.Confirmed[Campaign];
            // A second device can have a different set of contributing levels. Missing reads
            // are unknown, even when this device's partial sum happens to beat the old total.
            if (remote != null)
            {
                for (int i = 2; i <= 4; i++)
                    if (aggregate == null || (aggregate.Details[i] & remote.Details[i]) != remote.Details[i])
                    {
                        records.Pending[Campaign] = null;
                        return;
                    }
            }
            records.Offer(aggregate);
        }

        private void Invalidate(int board)
        {
            var remove = new List<(int, BoardView, int)>();
            foreach (var k in cache.Keys) if (k.board == board) remove.Add(k);
            foreach (var key in remove) cache.Remove(key);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Online = false;
            records.Save();
            transport.Dispose();
            cache.Clear();
            Array.Clear(ranks, 0, Count);
            Array.Clear(movement, 0, Count);
            Revision++;
        }
    }
}
