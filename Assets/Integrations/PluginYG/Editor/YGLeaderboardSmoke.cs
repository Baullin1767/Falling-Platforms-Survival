using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FallingPlatformsSurvival.Platform;
using UIModule.UI.Windows;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using YG;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public static class YGLeaderboardSmoke
    {
        public static string Result { get; private set; }
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException("Leaderboard smoke: " + message); }
        public static void Run()
        {
            Check(Application.isPlaying, "requires Play Mode"); Result = "running";
            UnityEngine.Object.FindAnyObjectByType<YGFoundationBootstrap>().StartCoroutine(Guard(Scenario()));
        }
        private static IEnumerator Guard(IEnumerator scenario)
        {
            while (true)
            {
                object next;
                try { if (!scenario.MoveNext()) break; next = scenario.Current; }
                catch (Exception error) { Result = "FAIL: " + error; Debug.LogError(Result); yield break; }
                yield return next;
            }
            Result = "PASS: real registration/first-life event/profile best, authored UI, loading/empty/error/retry/guest, stale window/account callbacks, safe names/time, native-ready Editor simulation; four mechanics registered";
            Debug.Log(Result);
        }
        private static IEnumerator Scenario()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while (PlatformServices.Leaderboard == null && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            var real = PlatformServices.Leaderboard;
            Check(real is YGLeaderboardAdapter && PlatformServices.Purchases is YGPurchasesAdapter, "sequential registration");
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            Check(game != null && PlatformServices.Profile.CanWrite, "playing GameScene with profile");
            PlatformServices.Lifecycle.Set(PlatformServices.Lifecycle.Reasons, false); YG2.SetFocusWindowGame(true);
            game.RestartRun();
            typeof(GameManager).GetField("elapsedSurvivalTime", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(game, 12.3459f);
            game.HandlePlayerDeath();
            Check(game.FirstLifeSurvivalTime > 12 && PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds >= 12345, "first-life profile");
            deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (((ILeaderboardStatus)real).ConfirmedBest < 12345 && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Check(((ILeaderboardStatus)real).ConfirmedBest >= 12345, "real recorder/adapter submission");
            string originalId = YG2.player.id;
            try
            {
                YG2.player.id = "leaderboard-qa-foreign-account";
                typeof(YGLeaderboardAdapter).GetMethod("RefreshContext", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(real, null);
                Check(((ILeaderboardStatus)real).SyncState == LeaderboardSyncState.Waiting, "old ready profile is not rebound to new SDK identity");
                real.SubmitBest(999);
                Check(((ILeaderboardStatus)real).SyncState == LeaderboardSyncState.Waiting, "new record cannot authorize old profile");
            }
            finally
            {
                YG2.player.id = originalId;
                typeof(YGLeaderboardAdapter).GetMethod("RefreshContext", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(real, null);
            }
            SceneManager.LoadScene("MainMenuScene"); yield return null; yield return null;
            var manager = UnityEngine.Object.FindAnyObjectByType<WindowsManager>();
            var window = UnityEngine.Object.FindAnyObjectByType<LeaderboardWindow>(FindObjectsInactive.Include);
            Check(manager != null && window != null && window.RetryButton != null && window.SignInButton != null, "prefab references");
            manager.OpenWindow(WindowType.Leaderboard);
            deadline = Time.realtimeSinceStartupAsDouble + 5;
            while (window.DisplayState == "Loading" && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Check(window.DisplayState == "Ready" && window.RowCount > 0, "real Editor entries");
            manager.CloseCurrentWindow();
            var fake = new Fake(); var auth = PlatformServices.Authorization;
            try
            {
                PlatformServices.Leaderboard = fake;
                manager.OpenWindow(WindowType.Leaderboard);
                Check(window.DisplayState == "Loading", "loading state");
                manager.CloseCurrentWindow(); manager.OpenWindow(WindowType.Leaderboard);
                fake.callbacks[0](PlatformResult.Completed, new[] { Entry() }); Check(window.RowCount == 0, "closed/reopened stale callback");
                fake.callbacks[1](PlatformResult.Completed, Array.Empty<Platform.LeaderboardEntry>()); Check(window.DisplayState == "Empty", "empty");
                window.RetryButton.onClick.Invoke(); fake.callbacks[2](PlatformResult.Failed, null); Check(window.DisplayState == "Error", "error/retry");
                window.RetryButton.onClick.Invoke(); fake.ScopeGeneration++;
                fake.callbacks[3](PlatformResult.Completed, new[] { Entry() }); Check(window.RowCount == 0, "old identity ignored");
                yield return null;
                fake.callbacks[4](PlatformResult.Completed, new[] { Entry() });
                Check(window.DisplayState == "Ready" && window.RowCount == 1, "current identity displayed");
                var texts = window.GetComponentsInChildren<TMPro.TMP_Text>();
                bool safe = false, formatted = false;
                foreach (var text in texts)
                { if (text.text == "<b>Player</b>") safe = !text.richText; if (text.text == "12.345 s") formatted = true; }
                Check(safe && formatted, "safe nickname and ms formatter");
                var guest = new Guest(); PlatformServices.Authorization = guest; yield return null;
                Check(window.SignInButton.gameObject.activeSelf && window.SignInButton.interactable, "guest entry point");
                window.SignInButton.onClick.Invoke(); Check(guest.Requested, "explicit auth path");
                // Remain open for composited ScreenCapture QA on real authored UI.
                yield return new WaitForSecondsRealtime(.2f);
                Check(UnityEngine.Object.FindObjectsByType<YGFoundationBootstrap>().Length == 1, "single bootstrap");
            }
            finally
            {
                PlatformServices.Leaderboard = real; PlatformServices.Authorization = auth;
                manager.CloseCurrentWindow(); manager.OpenWindow(WindowType.Leaderboard);
            }
        }
        private static Platform.LeaderboardEntry Entry() => new Platform.LeaderboardEntry { PlayerId = "A", DisplayName = "<b>Player</b>", Rank = 23, ScoreMilliseconds = 12345 };
        private sealed class Guest : IAuthorizationService
        {
            public bool IsAuthorized => false;
            public bool Requested;
            public void Request(Action<PlatformResult> closed) { Requested = true; closed(PlatformResult.Cancelled); }
        }
        private sealed class Fake : ILeaderboardService, ILeaderboardStatus
        {
            public readonly List<Action<PlatformResult, IReadOnlyList<Platform.LeaderboardEntry>>> callbacks = new();
            public event Action Changed { add { } remove { } }
            public int ScopeGeneration { get; set; }
            public int ConfirmedBest => 12345;
            public LeaderboardSyncState SyncState => LeaderboardSyncState.Confirmed;
            public void SubmitBest(int value) { }
            public void Load(Action<PlatformResult, IReadOnlyList<Platform.LeaderboardEntry>> cb) => callbacks.Add(cb);
        }
    }
}
