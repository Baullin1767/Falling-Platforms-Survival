using System;
using System.Collections;
using System.Reflection;
using FallingPlatformsSurvival.Platform;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.EventSystems;
using YG;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    // Editor-only integration smoke. Does not save scenes or production settings.
    public static class YGRewardedSmoke
    {
        public static string Result { get; private set; }
        private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private static void Check(bool value, string message)
        { if (!value) throw new InvalidOperationException("Rewarded smoke: " + message); }
        public static void Run()
        {
            Check(Application.isPlaying, "requires playing GameScene"); Result = "running";
            UnityEngine.Object.FindAnyObjectByType<YGFoundationBootstrap>().StartCoroutine(Guard(Scenario()));
        }
        private static IEnumerator Guard(IEnumerator scenario)
        {
            while (true)
            {
                object next;
                try { if (!scenario.MoveNext()) break; next = scenario.Current; }
                catch (Exception exception) { Result = "FAIL: " + exception; Debug.LogError(Result); yield break; }
                yield return next;
            }
            Result = "PASS: real adapter/gate, UI, safe revive/first physics/jump, independent countdown pauses, input, one revive, record policy, reset, cancellation, stale callbacks, moving freeze";
            Debug.Log(Result);
        }
        private static IEnumerator Scenario()
        {
            var lifecycle = PlatformServices.Lifecycle;
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            var ui = UnityEngine.Object.FindAnyObjectByType<UIManager>();
            var adapter = UnityEngine.Object.FindAnyObjectByType<YGRewardedAdapter>();
            var simulation = YG2.infoYG.Simulation;
            float oldLoad = simulation.loadAdv, oldDuration = simulation.durationAdv;
            bool oldFail = simulation.testFailAds;
            var originalService = PlatformServices.Rewarded;
            var originalReasons = lifecycle.Reasons;
            var originalKeyboard = Keyboard.current;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var background = InputSystem.settings.backgroundBehavior;
            var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            try
            {
                double deadline = Time.realtimeSinceStartupAsDouble + 15;
                while (!PlatformServices.CanStart && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Check(adapter != null && ui.ContinueRewardedButton != null && PlatformServices.CanStart, "startup/UI refs");
                lifecycle.Set(lifecycle.Reasons, false); YG2.SetFocusWindowGame(true);
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.EnableDevice(keyboard);
                simulation.loadAdv = .1f; simulation.durationAdv = .4f; simulation.testFailAds = false;
                game.RestartRun();
                typeof(GameManager).GetField("elapsedSurvivalTime", Private).SetValue(game, 10f);
                game.HandlePlayerDeath();
                Check(game.CanRequestRevive, "rewarded available");
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
                var platforms = UnityEngine.Object.FindAnyObjectByType<PlatformManager>();
                var nextY = typeof(PlatformManager).GetField("nextSpawnY", Private).GetValue(platforms);
                int run = game.RunId;
                EventSystem.current.SetSelectedGameObject(ui.ContinueRewardedButton.gameObject);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Enter)); InputSystem.Update();
                var submit = (InputAction)typeof(GameManager).GetField("submitAction", Private).GetValue(game);
                Check(submit.WasPressedThisFrame(), "Enter test device reached Submit action");
                typeof(GameManager).GetMethod("Update", Private).Invoke(game, null);
                Check(!game.IsTransitionPending, "Enter on Continue must not use restart shortcut");
                ExecuteEvents.Execute(ui.ContinueRewardedButton.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
                game.RequestRewardedRevive(); game.RequestRestartRun();
                Check(game.IsRevivePending && PlatformServices.Requests.IsBusy && PlatformServices.Requests.HasInFlightTransport,
                    "accepted once and transition blocked");
                Check(!player.IsAlive && game.RunState == GameRunState.GameOver, "no early revive");
                deadline = Time.realtimeSinceStartupAsDouble + 5;
                while (game.IsRevivePending && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Check(game.RunState == GameRunState.ReviveCountdown && !player.IsAlive && !PlatformServices.Requests.IsBusy,
                    "native close starts countdown");
                Check(PlatformServices.Ads != null && !PlatformServices.Ads.IsAvailable, "interstitial cooldown after rewarded");
                var field = typeof(GameManager).GetField("countdownRemaining", Private);
                float remaining = (float)field.GetValue(game);
                lifecycle.Set(PauseReason.Manual | PauseReason.Focus, true);
                player.QueueJumpPress(); player.SetTouchMoveInput(1);
                yield return new WaitForSecondsRealtime(.25f);
                Check(Mathf.Abs(remaining - (float)field.GetValue(game)) < .001f, "overlapping pauses stop countdown");
                lifecycle.Set(PauseReason.Focus, false);
                yield return new WaitForSecondsRealtime(.15f);
                Check(Mathf.Abs(remaining - (float)field.GetValue(game)) < .001f, "manual pause remains");
                lifecycle.Set(PauseReason.Manual, false);
                deadline = Time.realtimeSinceStartupAsDouble + 5;
                while (game.RunState == GameRunState.ReviveCountdown && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
                Check(game.RunState == GameRunState.Playing && game.ReviveUsed && player.IsAlive, "countdown commit");
                Check(game.RunId == run && game.ElapsedSurvivalTime >= 10 && game.ElapsedSurvivalTime < 11, "time/run preserved");
                Check(Equals(nextY, typeof(PlatformManager).GetField("nextSpawnY", Private).GetValue(platforms)), "generator not reset");
                Check(!player.HasBufferedJump && player.HorizontalIntent == 0, "no accumulated input");
                yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                Check(player.IsAlive && player.IsGrounded, "safe first physics/support");
                Check(player.transform.position.y - player.CollisionSize.y * .5f > UnityEngine.Object.FindAnyObjectByType<DeathZoneFollower>().Top + .5f,
                    "outside actual death zone");
                player.QueueJumpPress(); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                Check(player.GetRuntimeState().Velocity.y > 0, "can jump off support");
                int best = PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds;
                typeof(GameManager).GetField("elapsedSurvivalTime", Private).SetValue(game, best / 1000f + 100);
                game.HandlePlayerDeath();
                Check(!game.CanRequestRevive && PlatformServices.Profile.Snapshot.bestSurvivalMilliseconds == best, "first-life record and one revive");
                game.RestartRun(); Check(!game.ReviveUsed && game.RunId != run, "new run resets limit");

                var fake = new FakeRewarded(); PlatformServices.Rewarded = fake;
                game.HandlePlayerDeath(); game.RequestRewardedRevive();
                Check(fake.Close != null, "cancel request accepted");
                var oldReward = fake.Reward; var oldClose = fake.Close;
                oldClose(PlatformResult.Cancelled);
                Check(game.RunState == GameRunState.GameOver && !game.ReviveUsed, "close without reward remains gameover");
                game.RequestRestartRun(); yield return null; yield return null;
                oldReward(); oldClose(PlatformResult.Completed);
                Check(game.RunState == GameRunState.Playing && !game.ReviveUsed, "late callback cannot revive new run");

                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/MovingPlatform.prefab");
                var go = UnityEngine.Object.Instantiate(prefab);
                var moving = go.GetComponent<PlatformBehaviour>(); moving.Activate(Vector2.zero, Vector2.one, 1, 1);
                yield return new WaitForFixedUpdate(); var before = go.transform.position;
                moving.SetSimulationEnabled(false); yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
                Check(before == go.transform.position && moving.MovementDelta == Vector2.zero, "moving platform freeze");
                UnityEngine.Object.Destroy(go);
            }
            finally
            {
                simulation.loadAdv = oldLoad; simulation.durationAdv = oldDuration; simulation.testFailAds = oldFail;
                PlatformServices.Rewarded = originalService;
                InputSystem.RemoveDevice(keyboard); originalKeyboard?.MakeCurrent();
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
                lifecycle.Set(lifecycle.Reasons, false); lifecycle.Set(originalReasons, true);
            }
        }
        private sealed class FakeRewarded : IRewardedService
        {
            public bool IsAvailable => true;
            public Action Reward; public Action<PlatformResult> Close;
            public void ShowRewarded(string id, Action reward, Action<PlatformResult> closed) { Reward = reward; Close = closed; }
        }
    }
}
