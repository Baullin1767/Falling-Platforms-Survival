using System;
using System.Collections.Generic;
using UnityEngine;

namespace FallingPlatformsSurvival.Platform
{
    public enum ProfileState { Loading, Ready, Offline, UnsupportedSchema }
    [Flags] public enum PauseReason { None = 0, Manual = 1, Platform = 2, Focus = 4, ExternalRequest = 8, Loading = 16, ApplicationSuspended = 32, NativeFocus = 64, Revive = 128, AdOverlay = 256 }

    [Serializable]
    public sealed class PlayerProfile
    {
        public int schemaVersion = 1;
        public string selectedSkinId = "default";
        public List<string> ownedSkinIds = new List<string>();
        public int bestSurvivalMilliseconds;
        public int bestPlatformsPassed;
        public bool legacySelectionMigrated;
    }

    public interface IProfileService
    {
        ProfileState State { get; }
        bool CanWrite { get; }
        event Action Changed;
        PlayerProfile Snapshot { get; }
        bool Owns(string skinId);
        bool SelectSkin(string skinId, bool freelyAvailable);
        bool GrantSkin(string skinId);
        bool RecordBest(int milliseconds);
    }

    // The profile is never handed out by reference: UI cannot bypass ownership or readiness.
    public sealed class ProfileService : IProfileService
    {
        private PlayerProfile profile = new PlayerProfile();
        private Action<PlayerProfile> persist;
        public ProfileState State { get; private set; } = ProfileState.Loading;
        public bool CanWrite => State == ProfileState.Ready && persist != null;
        public event Action Changed;
        public PlayerProfile Snapshot => Clone(profile);
        public bool Owns(string id) => !string.IsNullOrEmpty(id) && profile.ownedSkinIds.Contains(id);

        public void Load(PlayerProfile loaded, Action<PlayerProfile> save, int legacyIndex = -1)
        {
            profile = Clone(loaded ?? new PlayerProfile());
            persist = null;
            profile.ownedSkinIds ??= new List<string>();
            if (profile.schemaVersion > 1 || profile.schemaVersion < 0)
            {
                State = ProfileState.UnsupportedSchema;
                Changed?.Invoke();
                return;
            }
            profile.schemaVersion = 1;
            profile.ownedSkinIds ??= new List<string>();
            profile.bestSurvivalMilliseconds = Math.Max(0, profile.bestSurvivalMilliseconds);
            profile.bestPlatformsPassed = Math.Max(0, profile.bestPlatformsPassed);
            if (!profile.legacySelectionMigrated)
            {
                // Frozen mapping from the pre-YG catalog; never use a reordered live catalog.
                string[] legacyIds = { "default", "red", "blue", "neon" };
                if (loaded == null && legacyIndex >= 0 && legacyIndex < legacyIds.Length)
                    profile.selectedSkinId = legacyIds[legacyIndex];
                profile.legacySelectionMigrated = true;
            }
            if (string.IsNullOrEmpty(profile.selectedSkinId)) profile.selectedSkinId = "default";
            persist = save;
            State = ProfileState.Ready;
            // Loading alone never writes, including migrations. The next explicit change persists it.
            Changed?.Invoke();
        }

        public void WaitForLoad() { persist = null; profile = new PlayerProfile(); State = ProfileState.Loading; Changed?.Invoke(); }
        public void UseOfflineFallback() { persist = null; State = ProfileState.Offline; Changed?.Invoke(); }
        public bool SelectSkin(string id, bool freelyAvailable)
        {
            if (!CanWrite || string.IsNullOrEmpty(id) || (!freelyAvailable && !Owns(id))) return false;
            if (profile.selectedSkinId == id) return true;
            profile.selectedSkinId = id;
            Commit();
            return true;
        }
        public bool GrantSkin(string id)
        {
            if (!CanWrite || string.IsNullOrEmpty(id)) return false;
            if (Owns(id)) return true;
            profile.ownedSkinIds.Add(id);
            Commit();
            return true;
        }
        public bool RecordBest(int milliseconds)
        {
            if (!CanWrite || milliseconds <= profile.bestSurvivalMilliseconds) return false;
            profile.bestSurvivalMilliseconds = milliseconds;
            Commit();
            return true;
        }
        public bool RecordBestPlatforms(int count)
        {
            if (!CanWrite || count <= profile.bestPlatformsPassed) return false;
            profile.bestPlatformsPassed = count;
            Commit();
            return true;
        }
        // An entitlement may have reached memory before persistence threw. Recovery must
        // be able to retry that snapshot even though GrantSkin is already idempotent.
        public void SaveCurrent() { if (CanWrite) Commit(); }
        private void Commit()
        {
            persist(Clone(profile));
            if (Changed == null) return;
            foreach (Action listener in Changed.GetInvocationList())
                try { listener(); } catch (Exception) { Debug.LogWarning("Profile observer failed; progress remains recoverable."); }
        }
        private static PlayerProfile Clone(PlayerProfile value) => JsonUtility.FromJson<PlayerProfile>(JsonUtility.ToJson(value));
    }

    public sealed class GameLifecycle
    {
        public PauseReason Reasons { get; private set; }
        public bool IsPaused => Reasons != PauseReason.None;
        public bool GameplayActive { get; set; }
        public bool ShouldReportGameplay => GameplayActive && !IsPaused;
        public void Set(PauseReason reason, bool active) => Reasons = active ? Reasons | reason : Reasons & ~reason;
    }

    // A lease owns both request exclusion and its pause. Keep it until the external UI closes,
    // even if a reward/purchase callback arrives earlier. Dispose in every terminal path.
    public sealed class ExternalRequestGate
    {
        private readonly GameLifecycle lifecycle;
        private IDisposable current;
        private int transports;
        public bool IsBusy => current != null;
        // Separate from navigation: a timed-out call can still open a native window.
        public bool HasInFlightTransport => transports > 0;
        public ExternalRequestGate(GameLifecycle owner) { lifecycle = owner; }
        public bool TryAcquire(out IDisposable lease)
        {
            lease = null;
            if (IsBusy || HasInFlightTransport || (lifecycle.Reasons & ~PauseReason.Manual) != PauseReason.None) return false;
            lease = current = new Lease(this);
            lifecycle.Set(PauseReason.ExternalRequest, true);
            return true;
        }
        // Acquire only after TryAcquire succeeds; retain until a real native terminal.
        // Disposing the normal request lease does not dispose this independent guard.
        public IDisposable TrackTransport() { transports++; return new Transport(this); }
        private sealed class Transport : IDisposable
        {
            private ExternalRequestGate owner;
            public Transport(ExternalRequestGate gate) { owner = gate; }
            public void Dispose()
            {
                if (owner == null) return;
                owner.transports--; owner = null;
            }
        }
        private sealed class Lease : IDisposable
        {
            private ExternalRequestGate owner;
            public Lease(ExternalRequestGate gate) { owner = gate; }
            public void Dispose()
            {
                if (owner == null) return;
                owner.current = null;
                owner.lifecycle.Set(PauseReason.ExternalRequest, false);
                owner = null;
            }
        }
    }

    public enum PlatformResult { Completed, Cancelled, Unavailable, Failed }
    [Serializable] public sealed class LeaderboardEntry { public string PlayerId, DisplayName; public int Rank, ScoreMilliseconds; }
    [Serializable] public sealed class ProductInfo { public string ProductId, Title, Price, CurrencyCode, CurrencyImageUrl; }
    public interface IAuthorizationService { bool IsAuthorized { get; } void Request(Action<PlatformResult> closed); }
    public interface IAdsService { bool IsAvailable { get; } void ShowInterstitial(Action<PlatformResult> closed); }
    public interface IRewardedService { bool IsAvailable { get; } void ShowRewarded(string placementId, Action reward, Action<PlatformResult> closed); }
    public interface ILeaderboardService
    {
        void SubmitBest(int milliseconds);
        void Load(Action<PlatformResult, IReadOnlyList<LeaderboardEntry>> completed);
    }
    public interface IPurchasesService
    {
        event Action<string> PurchaseDelivered;
        void LoadCatalog(Action<PlatformResult, IReadOnlyList<ProductInfo>> completed);
        void Buy(string productId, Action<PlatformResult> closed);
        void Restore();
    }
    public static class PlatformServices
    {
        public static ProfileService Profile { get; private set; } = new ProfileService();
        public static GameLifecycle Lifecycle { get; private set; } = new GameLifecycle();
        public static ExternalRequestGate Requests { get; private set; } = new ExternalRequestGate(Lifecycle);
        public static IAdsService Ads { get; set; }
        public static IAuthorizationService Authorization { get; set; }
        public static IRewardedService Rewarded { get; set; }
        public static ILeaderboardService Leaderboard { get; set; }
        public static IPurchasesService Purchases { get; set; }
        public static bool CanStart => Profile.State != ProfileState.Loading && !Requests.IsBusy;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Profile = new ProfileService(); Lifecycle = new GameLifecycle(); Requests = new ExternalRequestGate(Lifecycle);
            Ads = null; Authorization = null; Rewarded = null; Leaderboard = null; Purchases = null;
        }
    }
}
