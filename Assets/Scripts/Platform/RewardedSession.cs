using System;

namespace FallingPlatformsSurvival.Platform
{
    // Native messages are tagged; reward is confirmation, never window completion.
    public sealed class RewardedSession : IDisposable
    {
        private readonly ExternalRequestGate gate;
        private readonly GameLifecycle lifecycle;
        private readonly Func<double> clock;
        private readonly Action suppressInterstitial;
        private IDisposable lease, transport;
        private Action reward;
        private Action<PlatformResult> closed;
        private int serial, request;
        private bool terminal = true, confirmed, opened, quarantined;
        private double deadline;
        public bool Pending => lease != null;
        public bool CanRequest => terminal && !quarantined;
        public RewardedSession(ExternalRequestGate gate, GameLifecycle lifecycle, Func<double> clock,
            Action suppressInterstitial)
        { this.gate = gate; this.lifecycle = lifecycle; this.clock = clock; this.suppressInterstitial = suppressInterstitial; }

        public void Show(bool ready, Action<int> dispatch, Action onReward, Action<PlatformResult> onClose)
        {
            if (!ready || !CanRequest || !gate.TryAcquire(out var acquired))
            { onClose?.Invoke(PlatformResult.Unavailable); return; }
            lease = acquired; transport = gate.TrackTransport();
            reward = onReward; closed = onClose;
            confirmed = opened = terminal = false;
            request = ++serial; deadline = clock() + 10;
            try { dispatch(request); } catch { Failed(request); }
        }
        public void Opened(int id)
        {
            if (id != request || terminal || opened) return;
            opened = true; deadline = clock() + 180;
            lifecycle.Set(PauseReason.AdOverlay, true);
        }
        public void Confirm(int id)
        {
            if (id != request || terminal || confirmed) return;
            confirmed = true;
            // Keep both guards. Scene consumers only receive reward after native close.
        }
        public void Closed(int id) => End(id, PlatformResult.Completed);
        public void Failed(int id) => End(id, PlatformResult.Failed);
        private void End(int id, PlatformResult result)
        {
            if (id != request || terminal) return;
            terminal = true;
            // Also suppress a second ad after a watched but cancelled video.
            if (opened || confirmed) suppressInterstitial?.Invoke();
            transport?.Dispose(); transport = null;
            lifecycle.Set(PauseReason.AdOverlay, false);
            var grant = reward; var callback = closed;
            reward = null; closed = null;
            lease?.Dispose(); lease = null;
            try { if (confirmed && result == PlatformResult.Completed) grant?.Invoke(); }
            finally { callback?.Invoke(result == PlatformResult.Completed && !confirmed ? PlatformResult.Cancelled : result); }
        }
        public void Tick()
        {
            if (!Pending || clock() < deadline) return;
            // A watchdog does not prove native closure. Quarantine the transport,
            // release navigation, detach this reward, and still handle late open/close.
            quarantined = true;
            reward = null;
            var callback = closed; closed = null;
            lease?.Dispose(); lease = null;
            callback?.Invoke(PlatformResult.Failed);
        }
        public void Dispose()
        {
            reward = null; closed = null; terminal = quarantined = true;
            transport?.Dispose(); transport = null;
            lease?.Dispose(); lease = null;
            lifecycle.Set(PauseReason.AdOverlay, false);
        }
    }
}
