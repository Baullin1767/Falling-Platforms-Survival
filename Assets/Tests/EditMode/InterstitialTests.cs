using System;
using FallingPlatformsSurvival.Platform;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace FallingPlatformsSurvival.Tests
{
    public sealed class InterstitialSessionTests
    {
        private double now;
        private GameLifecycle lifecycle;
        private ExternalRequestGate gate;
        private InterstitialSession session;
        private int id, calls;
        private PlatformResult result;
        [SetUp] public void Setup()
        {
            now = 0; id = calls = 0;
            lifecycle = new GameLifecycle(); gate = new ExternalRequestGate(lifecycle);
            session = new InterstitialSession(gate, lifecycle, () => now, 0, 60);
        }
        [TearDown] public void Cleanup() => session.Dispose();
        private void Show() => session.Show(true, request => id = request, value => { result = value; calls++; });

        [TestCase(true, PlatformResult.Completed)]
        [TestCase(false, PlatformResult.Unavailable)]
        public void CloseCompletesOnceAndPreservesIndependentPause(bool shown, PlatformResult expected)
        {
            lifecycle.Set(PauseReason.Manual, true); Show(); session.Opened(id);
            lifecycle.Set(PauseReason.Focus, true); session.Closed(id, shown); session.Failed(id);
            Assert.That(calls, Is.EqualTo(1)); Assert.That(result, Is.EqualTo(expected));
            Assert.That(gate.IsBusy, Is.False);
            Assert.That(lifecycle.Reasons, Is.EqualTo(PauseReason.Manual | PauseReason.Focus));
            Assert.That(session.CanRequest, Is.False);
        }
        [Test] public void ErrorWithoutCloseAndThrownDispatchDoNotHang()
        {
            Show(); session.Failed(id); Assert.That(calls, Is.EqualTo(1));
            now = 61;
            session.Show(true, _ => throw new InvalidOperationException(), value => { result = value; calls++; });
            Assert.That(calls, Is.EqualTo(2)); Assert.That(result, Is.EqualTo(PlatformResult.Failed));
            Assert.That(gate.IsBusy, Is.False);
        }
        [Test] public void FirstDelayCooldownAndNotReadyNeverDispatchOrWait()
        {
            session.Dispose(); session = new InterstitialSession(gate, lifecycle, () => now, 60, 60);
            int dispatches = 0;
            session.Show(true, _ => dispatches++, _ => calls++);
            now = 60; session.Show(false, _ => dispatches++, _ => calls++);
            Assert.That(dispatches, Is.Zero); Assert.That(calls, Is.EqualTo(2)); Assert.That(gate.IsBusy, Is.False);
            Show(); session.Closed(id, true); now = 119; Assert.That(session.CanRequest, Is.False);
            now = 120; Assert.That(session.CanRequest, Is.True);
        }
        [Test] public void TimeoutWithoutOpenContinuesAndLateOpenStillPausesWithoutSecondContinuation()
        {
            Show(); now = 3; session.Tick(); Assert.That(calls, Is.EqualTo(1));
            Assert.That(gate.IsBusy, Is.False); Assert.That(session.CanRequest, Is.False);
            Assert.That(gate.HasInFlightTransport, Is.True);
            Assert.That(gate.TryAcquire(out _), Is.False, "another native UI must not overlap an unresolved ad");
            session.Opened(id); Assert.That(lifecycle.Reasons, Is.EqualTo(PauseReason.AdOverlay));
            session.Closed(id, true); Assert.That(lifecycle.IsPaused, Is.False); Assert.That(calls, Is.EqualTo(1));
            Assert.That(gate.HasInFlightTransport, Is.False);
            Assert.That(gate.TryAcquire(out var next), Is.True); next.Dispose();
            now = 999; Assert.That(session.CanRequest, Is.False);
        }
        [Test] public void OpenWithoutCloseTimesOutButDoesNotUnpauseVisibleOverlay()
        {
            Show(); session.Opened(id); now = 121; session.Tick();
            Assert.That(calls, Is.EqualTo(1)); Assert.That(gate.IsBusy, Is.False);
            Assert.That(lifecycle.Reasons, Is.EqualTo(PauseReason.AdOverlay));
            session.Closed(id, false); Assert.That(lifecycle.IsPaused, Is.False); Assert.That(calls, Is.EqualTo(1));
        }
        [Test] public void OldTaggedCallbacksCannotCompleteOrPauseNewRequest()
        {
            Show(); int old = id; session.Closed(id, true); now = 61; Show();
            session.Opened(old); session.Closed(old, true); session.Failed(old);
            Assert.That(session.Pending, Is.True); Assert.That(calls, Is.EqualTo(1));
            Assert.That(lifecycle.Reasons, Is.EqualTo(PauseReason.ExternalRequest));
            session.Closed(id, false); Assert.That(calls, Is.EqualTo(2));
        }
        [Test] public void BusyAndExternalPauseRejectWithoutDisturbingLease()
        {
            Assert.That(gate.TryAcquire(out var other), Is.True);
            Show(); Assert.That(calls, Is.EqualTo(1)); Assert.That(gate.IsBusy, Is.True);
            other.Dispose(); lifecycle.Set(PauseReason.Platform, true); Show();
            Assert.That(calls, Is.EqualTo(2)); Assert.That(lifecycle.Reasons, Is.EqualTo(PauseReason.Platform));
        }
        [Test] public void DisposalCancelsContinuationAndIgnoresCallbacks()
        {
            Show(); session.Dispose(); session.Closed(id, true); session.Opened(id);
            Assert.That(calls, Is.Zero); Assert.That(gate.IsBusy, Is.False); Assert.That(lifecycle.IsPaused, Is.False);
        }
    }

    public sealed class InterstitialTransitionTests
    {
        private sealed class FakeAds : IAdsService
        {
            public bool IsAvailable { get; set; } = true;
            public int Calls;
            public Action<PlatformResult> Closed;
            public void ShowInterstitial(Action<PlatformResult> closed) { Calls++; Closed = closed; }
        }
        private FakeAds ads;
        private IAdsService previous;
        private GameManager game;
        [SetUp] public void Setup()
        {
            previous = PlatformServices.Ads; ads = new FakeAds(); PlatformServices.Ads = ads;
            EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
            game = UnityEngine.Object.FindFirstObjectByType<GameManager>(); game.RestartRun();
        }
        [TearDown] public void Cleanup()
        {
            PlatformServices.Ads = previous;
            PlatformServices.Lifecycle.GameplayActive = false;
            PlatformServices.Lifecycle.Set(PauseReason.Manual, false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        [Test] public void InitialResetAndActiveRunPauseRestartNeverShowAds()
        {
            game.RestartRun(); game.Pause(); game.RequestRestartRun();
            Assert.That(ads.Calls, Is.Zero); Assert.That(game.RunState, Is.EqualTo(GameRunState.Playing));
        }
        [TestCase(PlatformResult.Completed)] [TestCase(PlatformResult.Unavailable)] [TestCase(PlatformResult.Failed)]
        public void ResultButtonUsesSingleGatewayAndCompletesOnEveryOutcome(PlatformResult outcome)
        {
            game.HandlePlayerDeath();
            var button = GameObject.Find("RestartButton").GetComponent<Button>(); button.onClick.Invoke();
            game.RequestRestartRun(); game.GoMainMenu(); game.RestartRun();
            Assert.That(ads.Calls, Is.EqualTo(1)); Assert.That(button.interactable, Is.False);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.GameOver));
            var close = ads.Closed; close(outcome);
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            close(outcome);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.Playing));
            Assert.That(game.IsTransitionPending, Is.False); Assert.That(button.interactable, Is.True);
            Assert.That(UnityEngine.Object.FindFirstObjectByType<PlayerController>(), Is.SameAs(player));
        }
        [Test] public void LateCallbackAfterOwnerDisabledDoesNotRestartRun()
        {
            game.HandlePlayerDeath(); game.RequestRestartRun();
            // Unity rejects SendMessage on ordinary behaviours outside Play Mode.
            typeof(GameManager).GetMethod("OnDisable", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(game, null);
            ads.Closed(PlatformResult.Completed);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.GameOver));
            Assert.That(GameObject.Find("RestartButton").GetComponent<Button>().interactable, Is.True);
        }
        [Test] public void ExternalPauseDoesNotBufferTouchJumpOrMovement()
        {
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            PlatformServices.Lifecycle.Set(PauseReason.AdOverlay, true);
            try
            {
                player.QueueJumpPress(); player.SetTouchMoveInput(1);
                Assert.That(player.GetRuntimeState().HasBufferedJump, Is.False);
                Assert.That(player.HorizontalIntent, Is.Zero);
            }
            finally { PlatformServices.Lifecycle.Set(PauseReason.AdOverlay, false); }
        }
    }
}
