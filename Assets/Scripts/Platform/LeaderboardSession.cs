using System;
using System.Collections.Generic;
using System.Globalization;

namespace FallingPlatformsSurvival.Platform
{
    public static class SurvivalScore
    {
        public static int FromSeconds(double seconds) => double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0
            ? 0 : (int)Math.Min(int.MaxValue, Math.Floor(seconds * 1000d));
        public static string Format(int milliseconds) => (Math.Max(0, milliseconds) / 1000d).ToString("0.000", CultureInfo.InvariantCulture) + " s";
    }

    public enum LeaderboardSyncState { Waiting, Guest, Pending, Confirmed, Failed }
    public interface ILeaderboardStatus
    {
        event Action Changed;
        LeaderboardSyncState SyncState { get; }
        int ConfirmedBest { get; }
        int ScopeGeneration { get; }
    }
    [Serializable]
    public sealed class LeaderboardRequest
    {
        public int request, generation, score;
        public string action, identity, board;
    }
    [Serializable]
    public sealed class LeaderboardReply
    {
        public int request, generation, score;
        public string action, identity, board;
        public bool ok;
        public LeaderboardEntry[] entries;
    }

    // Timeout ends a consumer's wait, never the underlying write. Only its tagged
    // terminal reply releases single-flight. A lost terminal quarantines this session.
    public sealed class LeaderboardSession : ILeaderboardService, ILeaderboardStatus
    {
        private readonly Func<double> now;
        private readonly Action<LeaderboardRequest> dispatch;
        private readonly string board;
        private readonly Dictionary<string, int> candidates = new Dictionary<string, int>();
        private readonly List<Action<PlatformResult, IReadOnlyList<LeaderboardEntry>>> readers = new List<Action<PlatformResult, IReadOnlyList<LeaderboardEntry>>>();
        private LeaderboardRequest active;
        private string identity = "";
        private bool ready, authorized, timedOut, remoteKnown;
        private int serial, confirmed, failures;
        private double deadline, nextSubmit, nextRequest;
        public int Generation { get; private set; }
        public int ScopeGeneration => Generation;
        public bool Ready => ready;
        public string Identity => identity;
        public bool Authorized => authorized;
        public bool HasTransport => active != null;
        public int ConfirmedBest => confirmed;
        public int LocalBest => Pending;
        public LeaderboardSyncState SyncState => !ready ? LeaderboardSyncState.Waiting : !authorized ? LeaderboardSyncState.Guest
            : failures > 0 || timedOut ? LeaderboardSyncState.Failed : !remoteKnown || Pending > confirmed ? LeaderboardSyncState.Pending : LeaderboardSyncState.Confirmed;
        private int Pending => candidates.TryGetValue(identity, out var value) ? value : 0;
        public event Action Changed;
        public LeaderboardSession(string name, Func<double> clock, Action<LeaderboardRequest> send)
        { board = name; now = clock; dispatch = send; }
        public void SetContext(string id, bool canUse, bool auth)
        {
            id ??= "";
            if (identity == id && ready == canUse && authorized == auth) return;
            bool samePlayer = identity == id && authorized == auth;
            identity = id; ready = canUse; authorized = auth; Generation++;
            if (!samePlayer) confirmed = 0;
            remoteKnown = false; failures = 0; nextSubmit = 0;
            FinishReaders(PlatformResult.Cancelled, null);
            Notify();
        }
        public void SubmitBest(int milliseconds)
        {
            if (milliseconds <= 0) return;
            candidates[identity] = Math.Max(Pending, milliseconds);
            Notify();
        }
        public void Load(Action<PlatformResult, IReadOnlyList<LeaderboardEntry>> completed)
        {
            if (!ready || string.IsNullOrWhiteSpace(board)) { completed?.Invoke(PlatformResult.Unavailable, Array.Empty<LeaderboardEntry>()); return; }
            // Explicit reopen/retry starts a new bounded retry series for pending records.
            failures = 0; nextSubmit = 0;
            if (readers.Count >= 32) { completed?.Invoke(PlatformResult.Unavailable, Array.Empty<LeaderboardEntry>()); return; }
            if (completed != null) readers.Add(completed);
            if (active != null && timedOut) FinishReaders(PlatformResult.Failed, null);
            else Pump();
        }
        public void Tick()
        {
            if (active != null && !timedOut && now() >= deadline)
            { timedOut = true; FinishReaders(PlatformResult.Failed, null); Notify(); }
            Pump();
        }
        private void Pump()
        {
            if (active != null || !ready || now() < nextRequest || string.IsNullOrWhiteSpace(board)) return;
            if (readers.Count != 0) Start("load", 0);
            else if (authorized && (!remoteKnown || Pending > confirmed) && failures < 3 && now() >= nextSubmit) Start("submit", Pending);
        }
        private void Start(string action, int score)
        {
            active = new LeaderboardRequest { request = ++serial, generation = Generation, identity = identity, board = board, action = action, score = score };
            deadline = now() + 45; nextRequest = now() + 1.05; timedOut = false;
            var request = active;
            try { dispatch(request); }
            catch { Complete(new LeaderboardReply { request = request.request, generation = request.generation, identity = request.identity, board = board, action = action }); }
        }
        public void Complete(LeaderboardReply reply)
        {
            if (active == null || reply == null || reply.request != active.request || reply.generation != active.generation
                || reply.identity != active.identity || reply.board != active.board || reply.action != active.action) return;
            var request = active;
            active = null; timedOut = false;
            if (request.generation != Generation || request.identity != identity) { Notify(); return; }
            if (request.action == "load") FinishReaders(reply.ok ? PlatformResult.Completed : PlatformResult.Failed, reply.entries);
            else if (reply.ok && reply.score >= request.score)
            { confirmed = Math.Max(confirmed, reply.score); remoteKnown = true; failures = 0; }
            else
            { failures++; nextSubmit = now() + Math.Pow(2, failures) * 5; }
            Notify();
        }
        private void FinishReaders(PlatformResult result, IReadOnlyList<LeaderboardEntry> entries)
        {
            var callbacks = readers.ToArray(); readers.Clear();
            foreach (var callback in callbacks)
                try { callback(result, entries ?? Array.Empty<LeaderboardEntry>()); } catch (Exception) { /* Isolate consumers. */ }
        }
        private void Notify() => Changed?.Invoke();
    }
}
