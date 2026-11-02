using System;
using System.Collections.Generic;
using System.Reflection;
using FallingPlatformsSurvival.Platform;
using NUnit.Framework;
using UIModule.UI.Windows;
using UnityEditor;
using UnityEngine;

namespace FallingPlatformsSurvival.Tests
{
    public sealed class LeaderboardTests
    {
        private double time;
        private List<LeaderboardRequest> calls;
        private LeaderboardSession service;
        [SetUp] public void Setup()
        {
            time = 0; calls = new List<LeaderboardRequest>();
            service = new LeaderboardSession("survival_time_ms", () => time, r => calls.Add(r));
        }
        private void Ready(string id = "A") => service.SetContext(id, true, true);
        private void Reply(LeaderboardRequest request, bool ok = true, int score = 0) => service.Complete(new LeaderboardReply {
            request = request.request, identity = request.identity, board = request.board, generation = request.generation, action = request.action, ok = ok, score = score
        });
        [TestCase(double.NaN, 0)] [TestCase(double.PositiveInfinity, 0)] [TestCase(-1, 0)]
        [TestCase(0, 0)] [TestCase(12.3459, 12345)] [TestCase(60, 60000)] [TestCase(1e20, int.MaxValue)]
        public void ScoreNormalizesWithoutOverflow(double seconds, int expected) => Assert.That(SurvivalScore.FromSeconds(seconds), Is.EqualTo(expected));
        [Test] public void FormatUsesMillisecondsInvariantAndDoesNotWrapMinutes()
        {
            Assert.That(SurvivalScore.Format(60000), Is.EqualTo("60.000 s"));
            Assert.That(SurvivalScore.Format(int.MaxValue), Is.EqualTo("2147483.647 s"));
        }
        [Test] public void LateProfileCoalescesMaximumAndSendsOnlyImprovements()
        {
            service.SetContext("A", false, true);
            service.SubmitBest(10000); service.SubmitBest(12000); service.SubmitBest(11000); service.Tick();
            Assert.That(calls, Is.Empty);
            Ready(); service.Tick(); Assert.That(calls[0].score, Is.EqualTo(12000));
            Reply(calls[0], score: 12000); service.SubmitBest(9000); time = 100; service.Tick();
            Assert.That(calls.Count, Is.EqualTo(1));
        }
        [Test] public void NewMaximumDuringSubmitSurvivesOldAcknowledgement()
        {
            Ready(); service.SubmitBest(12000); service.Tick(); service.SubmitBest(15000);
            Reply(calls[0], score: 12000); service.Tick(); Assert.That(calls.Count, Is.EqualTo(1));
            time = 2; service.Tick(); Assert.That(calls[1].score, Is.EqualTo(15000));
        }
        [Test] public void TimeoutNeverReleasesWriteAndLateTerminalCannotOverwriteNewerWrite()
        {
            Ready(); service.SubmitBest(10000); service.Tick(); time = 46; service.Tick();
            Assert.That(service.HasTransport, Is.True); Assert.That(service.SyncState, Is.EqualTo(LeaderboardSyncState.Failed));
            service.SubmitBest(20000); time = 100; service.Tick(); Assert.That(calls.Count, Is.EqualTo(1));
            Reply(calls[0], score: 10000); service.Tick(); Assert.That(calls.Count, Is.EqualTo(2));
            Reply(calls[0], score: 10000); Assert.That(service.HasTransport, Is.True);
            Reply(calls[1], score: 20000); Assert.That(service.ConfirmedBest, Is.EqualTo(20000));
        }
        [Test] public void ContextChangeRejectsOutstandingAcknowledgementAndNeverTransfersOtherPlayerScore()
        {
            Ready(); service.SubmitBest(50000); service.Tick();
            service.SetContext("A", false, true); Ready("B"); Reply(calls[0], score: 50000);
            time = 2; service.Tick(); Assert.That(service.ConfirmedBest, Is.Zero);
            Assert.That(calls[1].identity, Is.EqualTo("B")); Assert.That(calls[1].score, Is.Zero);
            Reply(calls[1]); service.SubmitBest(3000); time = 4; service.Tick(); Assert.That(calls[2].score, Is.EqualTo(3000));
        }
        [Test] public void ErrorIsNotAcknowledgementAndRetriesAreBounded()
        {
            Ready(); service.SubmitBest(9000);
            for (int i = 0; i < 3; i++) { service.Tick(); Reply(calls[i], false); time += 100; }
            service.Tick(); Assert.That(calls.Count, Is.EqualTo(3)); Assert.That(service.ConfirmedBest, Is.Zero);
            Assert.That(service.SyncState, Is.EqualTo(LeaderboardSyncState.Failed));
        }
        [Test] public void RemoteLargerRecordBecomesConfirmedWithoutLowerUpload()
        {
            Ready(); service.SubmitBest(9000); service.Tick(); Reply(calls[0], score: 60000);
            service.SubmitBest(59000); time = 10; service.Tick(); Assert.That(calls.Count, Is.EqualTo(1));
        }
        [Test] public void WrongTagCannotReleaseNativeSingleFlight()
        {
            Ready(); service.SubmitBest(1); service.Tick();
            service.Complete(new LeaderboardReply { request = calls[0].request, identity = "B", generation = calls[0].generation, board = "survival_time_ms", action = "submit", ok = true, score = 1 });
            Assert.That(service.HasTransport, Is.True); Assert.That(service.ConfirmedBest, Is.Zero);
        }
        [Test] public void GuestCanReadButNeverPublishes()
        {
            service.SetContext("guest", true, false); service.SubmitBest(100); service.Tick(); Assert.That(calls, Is.Empty);
            PlatformResult? result = null; service.Load((r, e) => result = r); Reply(calls[0]);
            Assert.That(result, Is.EqualTo(PlatformResult.Completed)); Assert.That(service.SyncState, Is.EqualTo(LeaderboardSyncState.Guest));
        }
        [Test] public void EmptyLoadSuccessDiffersFromErrorAndReadersCoalesce()
        {
            Ready(); int success = 0; service.Load((r, e) => { if (r == PlatformResult.Completed && e.Count == 0) success++; });
            service.Load((r, e) => { if (r == PlatformResult.Completed && e.Count == 0) success++; });
            Assert.That(calls.Count, Is.EqualTo(1)); Reply(calls[0]); Assert.That(success, Is.EqualTo(2));
        }
        [Test] public void ProfileReloadCancelsOldReadAndPreservesQuarantine()
        {
            Ready(); PlatformResult? result = null; service.Load((r, e) => result = r);
            service.SetContext("A", false, true); Assert.That(result, Is.EqualTo(PlatformResult.Cancelled));
            Ready("B"); time = 100; service.Tick(); Assert.That(service.HasTransport, Is.True);
            Reply(calls[0]); Assert.That(service.HasTransport, Is.False);
        }
        [Test] public void InitialZeroReadsServerBestAndNeverClaimsLocalZeroAsConfirmed()
        {
            Ready(); service.Tick(); Assert.That(calls[0].score, Is.Zero);
            Reply(calls[0], score: 12345); Assert.That(service.ConfirmedBest, Is.EqualTo(12345));
            time = 10; service.Tick(); Assert.That(calls.Count, Is.EqualTo(1));
        }
        [Test] public void ReaderOverflowAlwaysTerminatesNewConsumer()
        {
            Ready(); for (int i = 0; i < 32; i++) service.Load((r, e) => { });
            PlatformResult? terminal = null; service.Load((r, e) => terminal = r);
            Assert.That(terminal, Is.EqualTo(PlatformResult.Unavailable));
        }
        [Test] public void OfflineImprovementSurvivesSameAccountReloadForProfileMergeOnly()
        {
            Ready(); service.SetContext("A", false, true); service.SubmitBest(30000);
            Ready(); Assert.That(service.LocalBest, Is.EqualTo(30000));
            Ready("B"); Assert.That(service.LocalBest, Is.Zero);
            Ready(); Assert.That(service.LocalBest, Is.EqualTo(30000));
        }
        private sealed class FakeLeaderboard : ILeaderboardService, ILeaderboardStatus
        {
            public readonly List<Action<PlatformResult, IReadOnlyList<FallingPlatformsSurvival.Platform.LeaderboardEntry>>> callbacks = new();
            public event Action Changed { add { } remove { } }
            public LeaderboardSyncState SyncState => LeaderboardSyncState.Confirmed;
            public int ConfirmedBest => 0;
            public int ScopeGeneration { get; set; }
            public void SubmitBest(int value) { }
            public void Load(Action<PlatformResult, IReadOnlyList<FallingPlatformsSurvival.Platform.LeaderboardEntry>> callback) => callbacks.Add(callback);
        }
        [Test] public void WindowIgnoresClosedReopenedAndForeignScopeReplies()
        {
            var old = PlatformServices.Leaderboard;
            var fake = new FakeLeaderboard(); PlatformServices.Leaderboard = fake;
            PlatformServices.Profile.Load(new PlayerProfile(), p => { });
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/LeaderboardWindow.prefab");
            var root = UnityEngine.Object.Instantiate(prefab); var window = root.GetComponent<LeaderboardWindow>();
            try
            {
                window.Initialize(null); window.Initialize(null); window.Show(); window.Show();
                Assert.That(fake.callbacks.Count, Is.EqualTo(1));
                window.Hide(); window.Show();
                var entry = new FallingPlatformsSurvival.Platform.LeaderboardEntry { Rank = 1, DisplayName = "Late", ScoreMilliseconds = 1000 };
                fake.callbacks[0](PlatformResult.Completed, new[] { entry }); Assert.That(window.RowCount, Is.Zero);
                fake.ScopeGeneration++;
                fake.callbacks[1](PlatformResult.Completed, new[] { entry }); Assert.That(window.RowCount, Is.Zero);
                typeof(LeaderboardWindow).GetMethod("Update", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(window, null);
                fake.callbacks[2](PlatformResult.Completed, Array.Empty<FallingPlatformsSurvival.Platform.LeaderboardEntry>());
                Assert.That(window.DisplayState, Is.EqualTo("Empty"));
            }
            finally { UnityEngine.Object.DestroyImmediate(root); PlatformServices.Leaderboard = old; }
        }
    }
}
