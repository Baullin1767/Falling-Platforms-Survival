using System;

namespace FallingPlatformsSurvival.Platform
{
    // Callbacks must carry the request ID supplied to dispatch.
    public sealed class InterstitialSession : IDisposable
    {
        private readonly ExternalRequestGate gate;
        private readonly GameLifecycle lifecycle;
        private readonly Func<double> clock;
        private readonly double interval, openTimeout, closeTimeout;
        private IDisposable lease;
        private IDisposable transport;
        private Action<PlatformResult> completed;
        private double eligibleAt, deadline;
        private int serial, transportId;
        private bool opened, terminal, quarantined;
        public bool Pending => lease != null;
        public bool CanRequest => !Pending && !quarantined && clock() >= eligibleAt;
        public void SuppressAfterRewarded() => eligibleAt = Math.Max(eligibleAt, clock() + interval);

        public InterstitialSession(ExternalRequestGate gate, GameLifecycle lifecycle, Func<double> clock,
            double firstDelay, double interval, double openTimeout = 2, double closeTimeout = 120)
        {
            this.gate = gate; this.lifecycle = lifecycle; this.clock = clock;
            this.interval = Math.Max(0, interval);
            this.openTimeout = Math.Max(.1, openTimeout); this.closeTimeout = Math.Max(1, closeTimeout);
            eligibleAt = clock() + Math.Max(0, firstDelay);
        }
        public void Show(bool ready, Action<int> dispatch, Action<PlatformResult> callback)
        {
            if (!ready || !CanRequest || !gate.TryAcquire(out var acquired))
            { callback?.Invoke(PlatformResult.Unavailable); return; }
            lease = acquired; completed = callback; opened = terminal = false;
            transport = gate.TrackTransport();
            transportId = ++serial;
            // Shared attempt cooldown survives no-fill and scene changes.
            eligibleAt = clock() + interval;
            deadline = clock() + openTimeout;
            try { dispatch(transportId); } catch { Failed(transportId); }
        }
        public void Opened(int id)
        {
            if (id != transportId || terminal || opened) return;
            opened = true;
            lifecycle.Set(PauseReason.AdOverlay, true);
            deadline = clock() + closeTimeout;
        }
        public bool Closed(int id, bool shown) => End(id, shown ? PlatformResult.Completed : PlatformResult.Unavailable);
        public void Failed(int id) => End(id, PlatformResult.Failed);
        private bool End(int id, PlatformResult result)
        {
            if (id != transportId || terminal) return false;
            terminal = true;
            transport?.Dispose(); transport = null;
            lifecycle.Set(PauseReason.AdOverlay, false);
            if (result == PlatformResult.Completed) eligibleAt = clock() + interval;
            Complete(result);
            return true;
        }
        public void Tick()
        {
            if (!Pending || clock() < deadline) return;
            // Quarantine requests, not navigation. A late open/close still controls its
            // overlay pause but cannot repeat a completed navigation callback.
            quarantined = true;
            Complete(PlatformResult.Unavailable);
        }
        private void Complete(PlatformResult result)
        {
            var callback = completed; completed = null;
            lease?.Dispose(); lease = null;
            callback?.Invoke(result);
        }
        public void Dispose()
        {
            completed = null; terminal = quarantined = true;
            transport?.Dispose(); transport = null;
            lease?.Dispose(); lease = null;
            lifecycle.Set(PauseReason.AdOverlay, false);
        }
    }
}
