using System;
using System.Reflection;
using FallingPlatformsSurvival.Platform;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FallingPlatformsSurvival.Tests
{
    public sealed class RewardedSessionTests
    {
        private double now;
        private GameLifecycle lifecycle;
        private ExternalRequestGate gate;
        private RewardedSession session;
        private int id, rewards, closes, suppressed;
        private PlatformResult result;
        [SetUp] public void Setup()
        {
            now = 0; id = rewards = closes = suppressed = 0;
            lifecycle = new GameLifecycle(); gate = new ExternalRequestGate(lifecycle);
            session = new RewardedSession(gate, lifecycle, () => now, () => suppressed++);
        }
        [TearDown] public void Cleanup() => session.Dispose();
        private void Show() => session.Show(true, request => id = request, () => rewards++, value => { result = value; closes++; });
        [Test] public void RewardDoesNotReleaseGuardsAndOnlyNativeCloseGrantsOnce()
        {
            Show(); session.Opened(id); session.Confirm(id); session.Confirm(id);
            Assert.That(rewards, Is.Zero); Assert.That(gate.IsBusy && gate.HasInFlightTransport, Is.True);
            Assert.That(gate.TryAcquire(out _), Is.False);
            session.Closed(id); session.Closed(id); session.Confirm(id); session.Failed(id);
            Assert.That(rewards, Is.EqualTo(1)); Assert.That(closes, Is.EqualTo(1)); Assert.That(suppressed, Is.EqualTo(1));
            Assert.That(gate.IsBusy || gate.HasInFlightTransport || lifecycle.IsPaused, Is.False);
        }
        [Test] public void CloseWithoutRewardAndLateRewardNeverGrant()
        {
            Show(); session.Opened(id); session.Closed(id); session.Confirm(id);
            Assert.That(rewards, Is.Zero); Assert.That(result, Is.EqualTo(PlatformResult.Cancelled));
            Show(); int next = id; session.Confirm(next - 1); session.Closed(next);
            Assert.That(rewards, Is.Zero); Assert.That(closes, Is.EqualTo(2));
        }
        [Test] public void ErrorAfterRewardDoesNotGrantAndPreservesIndependentPauses()
        {
            lifecycle.Set(PauseReason.Manual, true); Show(); session.Opened(id); session.Confirm(id);
            lifecycle.Set(PauseReason.Focus, true); session.Failed(id);
            Assert.That(rewards, Is.Zero); Assert.That(closes, Is.EqualTo(1));
            Assert.That(lifecycle.Reasons, Is.EqualTo(PauseReason.Manual | PauseReason.Focus));
        }
        [Test] public void TimeoutQuarantinesTransportAndCannotReviveOnLateClose()
        {
            Show(); session.Confirm(id); now = 11; session.Tick();
            Assert.That(rewards, Is.Zero); Assert.That(closes, Is.EqualTo(1));
            Assert.That(gate.IsBusy, Is.False); Assert.That(gate.HasInFlightTransport, Is.True);
            Assert.That(gate.TryAcquire(out _), Is.False);
            session.Opened(id); Assert.That(lifecycle.IsPaused, Is.True);
            session.Closed(id); Assert.That(lifecycle.IsPaused || gate.HasInFlightTransport, Is.False);
            Assert.That(rewards, Is.Zero); Assert.That(closes, Is.EqualTo(1)); Assert.That(session.CanRequest, Is.False);
        }
        [Test] public void BusyUnavailableAndThrownDispatchCompleteWithoutLeaks()
        {
            session.Show(false, _ => Assert.Fail("dispatch unavailable"), () => rewards++, _ => closes++);
            Assert.That(closes, Is.EqualTo(1));
            Assert.That(gate.TryAcquire(out var lease), Is.True);
            Show(); Assert.That(result, Is.EqualTo(PlatformResult.Unavailable)); lease.Dispose();
            session.Show(true, _ => throw new InvalidOperationException(), () => rewards++, _ => closes++);
            Assert.That(closes, Is.EqualTo(3)); Assert.That(gate.IsBusy || gate.HasInFlightTransport, Is.False);
        }
        [Test] public void SynchronousCompletionAndDisposeAreIdempotent()
        {
            session.Show(true, request => { session.Confirm(request); session.Closed(request); }, () => rewards++, _ => closes++);
            session.Dispose(); session.Dispose();
            Assert.That(rewards, Is.EqualTo(1)); Assert.That(closes, Is.EqualTo(1));
        }
        [Test] public void RewardedExtendsRealInterstitialCooldownAndDoesNotShortenExistingDelay()
        {
            using var ads = new InterstitialSession(gate, lifecycle, () => now, 0, 60);
            now = 100; ads.SuppressAfterRewarded(); now = 159; Assert.That(ads.CanRequest, Is.False);
            now = 160; Assert.That(ads.CanRequest, Is.True);
            using var delayed = new InterstitialSession(gate, lifecycle, () => now, 120, 60);
            delayed.SuppressAfterRewarded(); now = 279; Assert.That(delayed.CanRequest, Is.False);
            now = 280; Assert.That(delayed.CanRequest, Is.True);
        }
    }

    public sealed class RewardedGameplayTests
    {
        private GameManager game;
        private FakeRewarded service;
        private IRewardedService previous;
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
        [SetUp] public void Setup()
        {
            PlatformServices.Lifecycle.Set(PlatformServices.Lifecycle.Reasons, false);
            EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity", OpenSceneMode.Single);
            previous = PlatformServices.Rewarded; service = new FakeRewarded(); PlatformServices.Rewarded = service;
            game = UnityEngine.Object.FindFirstObjectByType<GameManager>(); game.RestartRun();
            PlatformServices.Profile.Load(new PlayerProfile(), _ => {});
            Set(game, "elapsedSurvivalTime", 10f);
            Set(game, "<PlatformsPassed>k__BackingField", 3);
            game.HandlePlayerDeath();
        }
        [TearDown] public void Cleanup()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PlatformServices.Rewarded = previous;
            PlatformServices.Lifecycle.Set(PlatformServices.Lifecycle.Reasons, false);
        }
        [Test] public void RevivePreservesScoreAndWorldAndOnlyFirstLifeImprovesProfile()
        {
            var manager = UnityEngine.Object.FindFirstObjectByType<PlatformManager>();
            var generator = typeof(PlatformManager).GetField("nextSpawnY", Private).GetValue(manager);
            int run = game.RunId;
            game.RequestRewardedRevive(); game.RequestRewardedRevive();
            Assert.That(service.Calls, Is.EqualTo(1));
            service.Reward(); Assert.That(game.RunState, Is.EqualTo(GameRunState.GameOver));
            service.Close(PlatformResult.Completed);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.ReviveCountdown));
            Assert.That(game.GetRuntimeSnapshot().Player.IsAlive, Is.False);
            game.GetType().GetMethod("CompleteRevive", Private).Invoke(game, null);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.Playing));
            Assert.That(game.ElapsedSurvivalTime, Is.EqualTo(10)); Assert.That(game.RunId, Is.EqualTo(run));
            Assert.That(game.GetRuntimeSnapshot().Player.IsAlive, Is.True);
            Assert.That(typeof(PlatformManager).GetField("nextSpawnY", Private).GetValue(manager), Is.EqualTo(generator));
            Assert.That(game.PlatformsPassed, Is.EqualTo(3));
            Set(game, "<PlatformsPassed>k__BackingField", 8);
            Set(game, "elapsedSurvivalTime", 50f); game.HandlePlayerDeath(); game.RequestRewardedRevive();
            Assert.That(PlatformServices.Profile.Snapshot.bestPlatformsPassed, Is.EqualTo(3));
            Assert.That(PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds, Is.Zero);
            Assert.That(service.Calls, Is.EqualTo(1)); Assert.That(game.ReviveUsed, Is.True);
            game.RestartRun(); Assert.That(game.ReviveUsed, Is.False); Assert.That(game.RunId, Is.GreaterThan(run));
        }
        [Test] public void CancelAndOldCallbacksDoNotReviveNewRun()
        {
            game.RequestRewardedRevive(); var reward = service.Reward; var close = service.Close;
            close(PlatformResult.Cancelled);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.GameOver)); Assert.That(game.ReviveUsed, Is.False);
            game.RequestRestartRun();
            reward(); close(PlatformResult.Completed);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.Playing)); Assert.That(game.ReviveUsed, Is.False);
            Assert.That(game.ElapsedSurvivalTime, Is.Zero);
        }
        [TestCase(PauseReason.Focus)]
        [TestCase(PauseReason.Manual)]
        [TestCase(PauseReason.Platform)]
        [TestCase(PauseReason.NativeFocus)]
        [TestCase(PauseReason.ApplicationSuspended)]
        [TestCase(PauseReason.Loading)]
        [TestCase(PauseReason.AdOverlay)]
        public void CountdownWaitsForIndependentPauseAndRejectsInput(PauseReason reason)
        {
            game.RequestRewardedRevive(); service.Reward(); service.Close(PlatformResult.Completed);
            var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            PlatformServices.Lifecycle.Set(reason, true);
            player.QueueJumpPress(); player.SetTouchMoveInput(1);
            game.GetType().GetMethod("CompleteRevive", Private).Invoke(game, null);
            Assert.That(game.RunState, Is.EqualTo(GameRunState.ReviveCountdown));
            Assert.That(player.HasBufferedJump, Is.False); Assert.That(player.HorizontalIntent, Is.Zero);
            PlatformServices.Lifecycle.Set(reason, false);
            game.GetType().GetMethod("CompleteRevive", Private).Invoke(game, null);
            var support = player.CurrentPlatform;
            Assert.That(support, Is.Not.Null); Assert.That(support.IsSafeReviveSupport, Is.True);
            Assert.That(player.GetRuntimeState().Position.y - player.CollisionSize.y * .5f,
                Is.GreaterThan(UnityEngine.Object.FindFirstObjectByType<DeathZoneFollower>().Top + .5f));
        }
        [Test] public void MovingPlatformDoesNotMoveAfterSimulationDisabled()
        {
            var go = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/MovingPlatform.prefab"));
            var platform = go.GetComponent<PlatformBehaviour>();
            platform.Activate(Vector2.zero, Vector2.one, 1, 1);
            var moving = go.GetComponent<MovingPlatform>();
            typeof(MovingPlatform).GetMethod("Awake", Private).Invoke(moving, null);
            typeof(MovingPlatform).GetMethod("OnEnable", Private).Invoke(moving, null);
            var before = go.transform.position; platform.SetSimulationEnabled(false); typeof(MovingPlatform).GetMethod("FixedUpdate", Private).Invoke(moving, null);
            Assert.That(go.transform.position, Is.EqualTo(before)); Assert.That(platform.MovementDelta, Is.EqualTo(Vector2.zero));
            UnityEngine.Object.DestroyImmediate(go);
        }
        [Test] public void DestroyedSceneConsumerIgnoresLateRewardAndClose()
        {
            game.RequestRewardedRevive(); var reward = service.Reward; var close = service.Close;
            Assert.That(reward, Is.Not.Null);
            UnityEngine.Object.DestroyImmediate(game.gameObject);
            Assert.DoesNotThrow(() => { reward(); close(PlatformResult.Completed); });
            Assert.That(PlatformServices.Lifecycle.Reasons & PauseReason.Revive, Is.EqualTo(PauseReason.None));
        }
        [Test] public void NoSurvivingPlatformBuildsBoundedEmergencyRouteAndCancellationRecyclesOnlyAddedPlatforms()
        {
            var manager = UnityEngine.Object.FindFirstObjectByType<PlatformManager>();
            var active = manager.GetComponentsInChildren<PlatformBehaviour>();
            foreach (var platform in active) manager.RecyclePlatform(platform);
            Assert.That(manager.TryPlanRevive(0, -6, out var plan), Is.True);
            Assert.That(plan.Support, Is.Not.Null);
            Assert.That(plan.Support.IsSafeReviveSupport, Is.True);
            Assert.That(plan.PlayerPosition.y, Is.GreaterThan(-5));
            Assert.That(manager.GetActivePlatformStates(null).Count, Is.InRange(1, 32));
            manager.CancelRevivePlan(plan);
            Assert.That(manager.GetActivePlatformStates(null).Count, Is.Zero);
        }
        [Test] public void FreezeRestoresFallingVelocityWithoutResurrectingVanishedPlatform()
        {
            var manager = UnityEngine.Object.FindFirstObjectByType<PlatformManager>();
            var platform = manager.GetComponentsInChildren<PlatformBehaviour>()[0];
            platform.SetSimulationEnabled(true);
            var body = platform.GetComponent<Rigidbody2D>(); body.bodyType = RigidbodyType2D.Dynamic;
            body.linearVelocity = new Vector2(2, -3); body.angularVelocity = 17;
            platform.SetSimulationEnabled(false); platform.SetSimulationEnabled(false);
            platform.SetSimulationEnabled(true);
            Assert.That(body.simulated, Is.True); Assert.That(body.linearVelocity, Is.EqualTo(new Vector2(2, -3)));
            Assert.That(body.angularVelocity, Is.EqualTo(17));
            platform.StartCollapseCountdown(0, PlatformCollapseMode.Vanish);
            typeof(PlatformBehaviour).GetMethod("Collapse", Private).Invoke(platform, null);
            platform.SetSimulationEnabled(false); platform.SetSimulationEnabled(true);
            Assert.That(body.simulated, Is.False); Assert.That(platform.GetComponent<Collider2D>().enabled, Is.False);
        }
        private sealed class FakeRewarded : IRewardedService
        {
            public bool IsAvailable => true;
            public int Calls; public Action Reward; public Action<PlatformResult> Close;
            public void ShowRewarded(string placement, Action reward, Action<PlatformResult> close)
            { Calls++; Reward = reward; Close = close; }
        }
    }
}
