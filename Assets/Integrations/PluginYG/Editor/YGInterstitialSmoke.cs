using System;
using System.Collections;
using System.Reflection;
using FallingPlatformsSurvival.Platform;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using YG;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    // Run from execute_code in a playing GameScene. Runtime settings are restored;
    // this utility is excluded from player builds and never saves a scene or asset.
    public static class YGInterstitialSmoke
    {
        public static string Result { get; private set; }
        private static void Check(bool condition, string message)
        { if (!condition) throw new InvalidOperationException("Interstitial smoke: " + message); }
        public static void Run()
        {
            Check(Application.isPlaying, "requires Play Mode");
            Result = "running";
            UnityEngine.Object.FindAnyObjectByType<YGFoundationBootstrap>().StartCoroutine(Scenario());
        }
        private static IEnumerator Scenario()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 20;
            while ((!YG2.isSDKEnabled || !PlatformServices.CanStart) && Time.realtimeSinceStartupAsDouble < deadline)
                yield return null;
            var adapter = UnityEngine.Object.FindAnyObjectByType<YGAdsAdapter>();
            var game = UnityEngine.Object.FindAnyObjectByType<GameManager>();
            Check(adapter != null && game != null && PlatformServices.CanStart, "startup");
            var field = typeof(YGAdsAdapter).GetField("session", BindingFlags.Instance | BindingFlags.NonPublic);
            var original = (InterstitialSession)field.GetValue(adapter);
            var lifecycle = PlatformServices.Lifecycle;
            var reasons = lifecycle.Reasons;
            var simulation = YG2.infoYG.Simulation;
            float load = simulation.loadAdv, duration = simulation.durationAdv, timer = YG.Insides.YGInsides.timeShowInterAdv;
            bool fail = simulation.testFailAds, enabled = simulation.enableInterAdv;
            var settings = IntegrationSettings.Current;
            bool configured = settings.interstitialEnabled;
            var originalKeyboard = Keyboard.current;
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var background = InputSystem.settings.backgroundBehavior;
            var editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            try
            {
                lifecycle.Set(reasons, false);
                YG2.SetFocusWindowGame(true);
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.EnableDevice(keyboard);
                settings.interstitialEnabled = true;
                simulation.enableInterAdv = true; simulation.testFailAds = false;
                simulation.loadAdv = .1f; simulation.durationAdv = .2f;
                var session = new InterstitialSession(PlatformServices.Requests, lifecycle,
                    () => Time.realtimeSinceStartupAsDouble, 0, 0);
                field.SetValue(adapter, session);
                YG.Insides.YGInsides.timeShowInterAdv = 0;
                game.RestartRun();
                Check(!session.Pending && !game.IsTransitionPending, "initial reset requested ad");
                game.HandlePlayerDeath();
                var ui = UnityEngine.Object.FindAnyObjectByType<UIManager>();
                var restart = (Button)typeof(UIManager).GetField("restartButton", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(ui);
                restart.onClick.Invoke(); restart.onClick.Invoke(); game.GoMainMenu();
                Check(session.Pending && game.IsTransitionPending && game.RunState == GameRunState.GameOver, "request/double-click");
                yield return new WaitForSecondsRealtime(.18f);
                Check(Time.timeScale == 0 && AudioListener.pause && !lifecycle.ShouldReportGameplay, "pause/audio");
                yield return new WaitForSecondsRealtime(.3f);
                Check(game.RunState == GameRunState.Playing && !game.IsTransitionPending && !PlatformServices.Requests.IsBusy, "success transition");
                // Stale callbacks must not turn the new run into another transition.
                float closedTimer = YG.Insides.YGInsides.timeShowInterAdv;
                adapter.InterstitialResponse("{\"request\":1,\"state\":\"close\",\"shown\":true}");
                Check(game.RunState == GameRunState.Playing, "late callback");
                Check(YG.Insides.YGInsides.timeShowInterAdv == closedTimer, "duplicate callback reset vendor cooldown");
                simulation.testFailAds = true; YG.Insides.YGInsides.timeShowInterAdv = 0;
                game.HandlePlayerDeath(); game.RequestRestartRun();
                yield return new WaitForSecondsRealtime(.25f);
                Check(game.RunState == GameRunState.Playing && !PlatformServices.Requests.IsBusy, "error transition");
                simulation.testFailAds = false; YG.Insides.YGInsides.timeShowInterAdv = 0;
                game.HandlePlayerDeath();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
                InputSystem.Update();
                Check(keyboard.rKey.wasPressedThisFrame, "keyboard event was not processed");
                typeof(GameManager).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(game, null);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState()); InputSystem.Update();
                Check(session.Pending && game.IsTransitionPending, "keyboard bypassed gateway");
                yield return new WaitForSecondsRealtime(.5f);
                Check(game.RunState == GameRunState.Playing && !game.IsTransitionPending, "keyboard restart");
                YG.Insides.YGInsides.timeShowInterAdv = 0;
                game.HandlePlayerDeath(); game.GoMainMenu(); game.RequestRestartRun();
                yield return new WaitForSecondsRealtime(.5f);
                Check(SceneManager.GetActiveScene().name == "MainMenuScene" && !PlatformServices.Requests.IsBusy, "menu transition");
                Check(!lifecycle.GameplayActive && !YG2.isGameplaying, "menu gameplay stop");
                Check(UnityEngine.Object.FindObjectsByType<YGFoundationBootstrap>().Length == 1, "duplicate bootstrap");
                Check(PlatformServices.Rewarded != null && PlatformServices.Leaderboard is YGLeaderboardAdapter && PlatformServices.Purchases is YGPurchasesAdapter, "sequential service registration");
                session.Dispose();
                Result = "PASS: initial reset, result button, double-click, pause/audio, success, error, late callback, keyboard R, Main Menu, singleton, isolated services";
                Debug.Log(Result);
            }
            finally
            {
                ((InterstitialSession)field.GetValue(adapter))?.Dispose();
                field.SetValue(adapter, original);
                simulation.loadAdv = load; simulation.durationAdv = duration; simulation.testFailAds = fail;
                simulation.enableInterAdv = enabled; settings.interstitialEnabled = configured;
                YG.Insides.YGInsides.timeShowInterAdv = timer;
                InputSystem.RemoveDevice(keyboard);
                originalKeyboard?.MakeCurrent();
                InputSystem.settings.backgroundBehavior = background;
                InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
                lifecycle.Set(lifecycle.Reasons, false); lifecycle.Set(reasons, true);
                if (Result == "running") Result = "FAILED: inspect Console";
            }
        }
    }
}
