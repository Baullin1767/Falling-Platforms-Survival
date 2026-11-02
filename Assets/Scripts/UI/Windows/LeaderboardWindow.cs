using System.Collections.Generic;
using FallingPlatformsSurvival.Platform;
using TMPro;
using UIModule.UI.Leaderboard;
using UnityEngine;
using UnityEngine.UI;
using Entry = FallingPlatformsSurvival.Platform.LeaderboardEntry;

namespace UIModule.UI.Windows
{
    public sealed class LeaderboardWindow : BaseWindow
    {
        [SerializeField] private LeaderboardItemView itemPrefab;
        [SerializeField] private Transform contentRoot;
        [SerializeField] private Text statusText, guestText, personalBestText;
        [SerializeField] private Button retryButton, signInButton;
        private ILeaderboardService service;
        private ILeaderboardStatus sync;
        private int generation, authAttempt, scopeGeneration = -1;
        private bool shown, loading, signingIn;
        public string DisplayState { get; private set; }
        public int RowCount => contentRoot == null ? 0 : contentRoot.childCount;
        public Button RetryButton => retryButton;
        public Button SignInButton => signInButton;
        public override void Initialize(WindowsManager manager)
        {
            base.Initialize(manager);
            if (retryButton != null) { retryButton.onClick.RemoveListener(Retry); retryButton.onClick.AddListener(Retry); }
            if (signInButton != null) { signInButton.onClick.RemoveListener(SignIn); signInButton.onClick.AddListener(SignIn); }
        }
        public override void Show()
        {
            base.Show();
            if (shown) return;
            shown = true;
            PlatformServices.Profile.Changed -= ProfileChanged;
            PlatformServices.Profile.Changed += ProfileChanged;
            BindService(); BeginLoad();
        }
        public override void Hide() { Invalidate(); base.Hide(); }
        private void OnDisable() => Invalidate();
        private void Invalidate()
        {
            shown = false; loading = false; signingIn = false; generation++; authAttempt++;
            PlatformServices.Profile.Changed -= ProfileChanged;
            service = null; sync = null; scopeGeneration = -1;
        }
        private void BindService()
        {
            service = PlatformServices.Leaderboard; sync = service as ILeaderboardStatus;
            scopeGeneration = sync?.ScopeGeneration ?? -1;
        }
        private void Update()
        {
            if (!shown) return;
            if (!ReferenceEquals(service, PlatformServices.Leaderboard) || scopeGeneration != (sync?.ScopeGeneration ?? -1))
            { generation++; ClearRows(); BindService(); BeginLoad(); }
            RefreshPersonal();
        }
        private void ProfileChanged()
        {
            if (!shown) return;
            generation++; ClearRows(); BindService(); BeginLoad();
        }
        private void Retry() { if (!shown || loading) return; BeginLoad(); }
        private void BeginLoad()
        {
            int version = ++generation;
            ClearRows(); RefreshPersonal();
            if (service == null || !PlatformServices.Profile.CanWrite || sync != null && sync.SyncState == LeaderboardSyncState.Waiting)
            {
                loading = false;
                SetState(PlatformServices.Profile.State == ProfileState.Loading ? "Loading" : "Unavailable",
                    PlatformServices.Profile.State == ProfileState.Loading ? "Waiting for profile..." : "Leaderboard unavailable. Retry when connected.");
                return;
            }
            loading = true; SetState("Loading", "Loading leaderboard...");
            var owner = service; int scope = scopeGeneration;
            service.Load((result, entries) => {
                if (this == null || !shown || !isActiveAndEnabled || version != generation || !ReferenceEquals(owner, PlatformServices.Leaderboard)
                    || scope != (sync?.ScopeGeneration ?? -1)) return;
                loading = false;
                if (result != PlatformResult.Completed) { SetState("Error", "Could not load leaderboard. Please retry."); return; }
                int count = 0;
                if (entries != null && itemPrefab != null && contentRoot != null)
                    foreach (var entry in entries)
                    {
                        if (entry == null || entry.Rank < 1) continue;
                        var row = Instantiate(itemPrefab, contentRoot);
                        row.Bind(new UIModule.UI.Leaderboard.LeaderboardEntry { rank = entry.Rank, playerName = entry.DisplayName, score = entry.ScoreMilliseconds });
                        count++;
                    }
                SetState(count == 0 ? "Empty" : "Ready", count == 0 ? "No records yet. Be the first!" : "Best time before the first fall");
            });
        }
        private void SetState(string value, string caption)
        {
            DisplayState = value;
            if (statusText != null) statusText.text = caption;
            if (retryButton != null) retryButton.interactable = !loading;
        }
        private void RefreshPersonal()
        {
            bool guest = PlatformServices.Authorization == null || !PlatformServices.Authorization.IsAuthorized;
            if (guestText != null) guestText.text = PlatformServices.Authorization == null
                ? "Your record is saved on this device."
                : guest ? "Guest: sign in to publish your record." : "First life only. Revive time is excluded.";
            if (signInButton != null)
            {
                signInButton.gameObject.SetActive(guest && PlatformServices.Authorization != null);
                signInButton.interactable = !signingIn && PlatformServices.Profile.State != ProfileState.Loading
                    && !PlatformServices.Requests.IsBusy && !PlatformServices.Requests.HasInFlightTransport;
            }
            string state = guest ? "saved in this profile" : sync == null ? "waiting" : sync.SyncState switch {
                LeaderboardSyncState.Confirmed => "confirmed", LeaderboardSyncState.Pending => "pending upload",
                LeaderboardSyncState.Failed => "upload unconfirmed - retry", _ => "waiting for profile"
            };
            if (personalBestText != null) personalBestText.text = "Your best: " + SurvivalScore.Format(PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds) + "\n" + state;
        }
        private void SignIn()
        {
            if (!shown || signingIn || PlatformServices.Authorization == null) return;
            signingIn = true;
            int attempt = ++authAttempt;
            PlatformServices.Authorization.Request(result => {
                if (this == null || !shown || attempt != authAttempt) return;
                signingIn = false; RefreshPersonal();
                // Profile reload completion, not dialog close, starts the next load.
            });
            RefreshPersonal();
        }
        private void ClearRows()
        {
            if (contentRoot == null) return;
            for (int i = contentRoot.childCount - 1; i >= 0; i--)
            {
                var child = contentRoot.GetChild(i); child.SetParent(null, false);
                if (Application.isPlaying) Destroy(child.gameObject); else DestroyImmediate(child.gameObject);
            }
        }
        protected override void OnDestroy()
        {
            Invalidate();
            if (retryButton != null) retryButton.onClick.RemoveListener(Retry);
            if (signInButton != null) signInButton.onClick.RemoveListener(SignIn);
            base.OnDestroy();
        }
    }
}
