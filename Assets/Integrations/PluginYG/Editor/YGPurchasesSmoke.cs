using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using FallingPlatformsSurvival.Platform;
using UIModule.UI.Windows;
using UnityEngine;
using UnityEngine.SceneManagement;
using YG;
using YG.Utils.Pay;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public static class YGPurchasesSmoke
    {
        public static string Result { get; private set; }
        private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException("Purchases smoke: " + message); }
        public static void Run()
        {
            Check(Application.isPlaying, "requires GameScene Play Mode"); Result = "running";
            UnityEngine.Object.FindAnyObjectByType<YGFoundationBootstrap>().StartCoroutine(Guard(Scenario()));
        }
        public static void RunUI()
        {
            Check(Application.isPlaying, "requires Play Mode"); Result = "running";
            UnityEngine.Object.FindAnyObjectByType<YGFoundationBootstrap>().StartCoroutine(Guard(UIScenario()));
        }
        private static IEnumerator UIScenario()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while ((!PlatformServices.Profile.CanWrite || PlatformServices.Purchases == null) && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            var adapter = (YGPurchasesAdapter)PlatformServices.Purchases;
            var snapshot = PlatformServices.Profile.Snapshot;
            var save = (Action<PlayerProfile>)typeof(ProfileService).GetField("persist", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(PlatformServices.Profile);
            var originalProducts = YG2.purchases; float duration = YG2.infoYG.Payments.durationPayPanel; bool fail = YG2.infoYG.Payments.testBuyFail;
            string key = "FPS_EditorPermanentPurchases_" + YG2.player.id; bool hadKey = PlayerPrefs.HasKey(key); string originalReceipts = PlayerPrefs.GetString(key);
            try
            {
                PlatformServices.Lifecycle.Set(PlatformServices.Lifecycle.Reasons, false); YG2.SetFocusWindowGame(true);
                YG2.infoYG.Payments.durationPayPanel = .6f; YG2.infoYG.Payments.testBuyFail = false; PlayerPrefs.DeleteKey(key);
                PlatformServices.Profile.WaitForLoad(); PlatformServices.Profile.Load(new PlayerProfile(), save);
                YG2.purchases = Array.Empty<Purchase>(); adapter.Restore();
                SceneManager.LoadScene("MainMenuScene"); yield return new WaitForSecondsRealtime(.4f);
                var manager = UnityEngine.Object.FindAnyObjectByType<WindowsManager>(); var window = UnityEngine.Object.FindAnyObjectByType<ShopWindow>(FindObjectsInactive.Include);
                manager.OpenWindow(WindowType.Shop); yield return new WaitForSecondsRealtime(.2f);
                Check(window.DisplayState == "Unavailable" && !window.Items[5].ActionButton.interactable, "empty catalog fallback");
                System.IO.Directory.CreateDirectory("Logs/PaymentsChecks"); ScreenCapture.CaptureScreenshot("Logs/PaymentsChecks/shop-unavailable.png"); yield return new WaitForSecondsRealtime(.2f);
                YG2.purchases = new[] { new Purchase { id = "skin_gold", title = "Gold color", price = "17 TEST", priceCurrencyCode = "TEST" }, new Purchase { id = "skin_violet", title = "Violet color", price = "23 TEST", priceCurrencyCode = "TEST" } };
                window.RetryButton.onClick.Invoke(); yield return new WaitForSecondsRealtime(.3f);
                Check(window.Items[5].Caption == "Buy" && window.Items[5].ActionButton.interactable, "buy card wired");
                window.Items[5].ActionButton.onClick.Invoke();
                Check(PlatformServices.Requests.IsBusy && !window.Items[5].ActionButton.interactable && window.DisplayState == "Busy", "actual card opens one guarded purchase");
                ScreenCapture.CaptureScreenshot("Logs/PaymentsChecks/shop-payment-busy.png");
                yield return new WaitForSecondsRealtime(.9f);
                Check(PlatformServices.Profile.Owns("violet") && window.Items[5].Caption == "Select", "UI Buy delivers and changes to Select");
                window.Items[5].ActionButton.onClick.Invoke(); yield return null;
                Check(PlatformServices.Profile.Snapshot.selectedSkinId == "violet" && window.Items[5].Caption == "Selected", "actual Select updates profile");
                var preview = (UnityEngine.UI.Image)typeof(ShopWindow).GetField("selectedSkinPreview", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                Check(preview.sprite != null && Mathf.Abs(preview.color.g - .38f) < .01f, "selected preview tint");
                ScreenCapture.CaptureScreenshot("Logs/PaymentsChecks/shop-selected-violet.png"); yield return new WaitForSecondsRealtime(.2f);
                SceneManager.LoadScene("GameScene"); yield return null; yield return null;
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>(); var renderer = player.GetComponentInChildren<SpriteRenderer>();
                Check(Mathf.Abs(renderer.color.g - .38f) < .01f && player.GetComponentInChildren<Animator>().enabled, "selected UI purchase reaches animated player");
                Debug.Log("PASS UI E2E: actual Buy -> SDK Editor simulation -> ownership -> actual Select -> selected preview -> animated violet Player");
            }
            finally
            {
                YG2.purchases = originalProducts; YG2.infoYG.Payments.durationPayPanel = duration; YG2.infoYG.Payments.testBuyFail = fail;
                if (hadKey) PlayerPrefs.SetString(key, originalReceipts); else PlayerPrefs.DeleteKey(key); PlayerPrefs.Save();
                PlatformServices.Profile.WaitForLoad(); PlatformServices.Profile.Load(snapshot, save); PlatformServices.Profile.SaveCurrent();
            }
        }
        private static IEnumerator Guard(IEnumerator scenario)
        {
            while (true)
            {
                object next;
                try { if (!scenario.MoveNext()) break; next = scenario.Current; }
                catch (Exception e) { Result = "FAIL: " + e; Debug.LogError(Result); yield break; }
                yield return next;
            }
            Result = "PASS: four services, closed-shop purchase/cancel/restore, identity binding, tint across Animator frames/restart, UI prices/stale opening/error/busy"; Debug.Log(Result);
        }
        private static IEnumerator Scenario()
        {
            double deadline = Time.realtimeSinceStartupAsDouble + 15;
            while ((!PlatformServices.Profile.CanWrite || PlatformServices.Purchases == null) && Time.realtimeSinceStartupAsDouble < deadline) yield return null;
            Check(PlatformServices.Ads != null && PlatformServices.Rewarded != null && PlatformServices.Leaderboard != null && PlatformServices.Purchases is YGPurchasesAdapter, "four registered services");
            var adapter = (YGPurchasesAdapter)PlatformServices.Purchases;
            var snapshot = PlatformServices.Profile.Snapshot;
            var save = (Action<PlayerProfile>)typeof(ProfileService).GetField("persist", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(PlatformServices.Profile);
            var originalProducts = YG2.purchases; float duration = YG2.infoYG.Payments.durationPayPanel; bool fail = YG2.infoYG.Payments.testBuyFail;
            string receiptKey = "FPS_EditorPermanentPurchases_" + YG2.player.id; bool hadKey = PlayerPrefs.HasKey(receiptKey); string receipts = PlayerPrefs.GetString(receiptKey);
            var reasons = PlatformServices.Lifecycle.Reasons;
            try
            {
                PlatformServices.Lifecycle.Set(reasons, false); YG2.SetFocusWindowGame(true);
                YG2.infoYG.Payments.durationPayPanel = .25f; YG2.infoYG.Payments.testBuyFail = false;
                YG2.purchases = new[] { new Purchase { id = "skin_gold", title = "Gold color", price = "17 TEST", priceCurrencyCode = "TEST" }, new Purchase { id = "skin_violet", title = "Violet color", price = "23 TEST", priceCurrencyCode = "TEST" } };
                PlayerPrefs.DeleteKey(receiptKey);
                PlatformServices.Profile.WaitForLoad(); PlatformServices.Profile.Load(new PlayerProfile(), save);
                adapter.Restore(); yield return new WaitForSecondsRealtime(.4f);
                Check(adapter.State == PurchasesState.Ready, "restored catalog");
                string identity = YG2.player.id;
                YG2.player.id = "payment-foreign-identity";
                adapter.Buy("skin_gold", _ => { });
                Check(!PlatformServices.Requests.IsBusy && !PlatformServices.Profile.Owns("gold"), "old profile cannot buy for new SDK identity");
                YG2.player.id = identity;
                PlatformServices.Profile.WaitForLoad(); PlatformServices.Profile.Load(new PlayerProfile(), save);
                adapter.Restore(); yield return new WaitForSecondsRealtime(.3f);
                // No ShopWindow has been opened. The long-lived adapter must grant anyway.
                adapter.Buy("skin_gold", _ => { }); adapter.Buy("skin_violet", _ => { });
                Check(PlatformServices.Requests.IsBusy && PlatformServices.Requests.HasInFlightTransport, "payment gate/double click");
                yield return new WaitForSecondsRealtime(.4f);
                Check(PlatformServices.Profile.Owns("gold") && !PlatformServices.Profile.Owns("violet") && !PlatformServices.Requests.IsBusy, "closed-shop delivery");
                yield return new WaitForSecondsRealtime(.3f);
                YG2.infoYG.Payments.testBuyFail = true;
                adapter.Buy("skin_violet", _ => { }); yield return new WaitForSecondsRealtime(.4f);
                Check(!PlatformServices.Profile.Owns("violet") && !PlatformServices.Requests.IsBusy && !PlatformServices.Requests.HasInFlightTransport, "cancel no grant, terminal cleanup");
                YG2.infoYG.Payments.testBuyFail = false;
                // Lost cloud snapshot, permanent SDK receipt still reconstructs ownership.
                PlatformServices.Profile.WaitForLoad(); PlatformServices.Profile.Load(new PlayerProfile(), save);
                adapter.Restore(); yield return new WaitForSecondsRealtime(.4f);
                Check(PlatformServices.Profile.Owns("gold"), "receipt restores lost profile grant");
                PlatformServices.Profile.SelectSkin("gold", false);
                var game = UnityEngine.Object.FindAnyObjectByType<GameManager>(); game.RestartRun();
                var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>(); var renderer = player.GetComponentInChildren<SpriteRenderer>(); var animator = player.GetComponentInChildren<Animator>();
                animator.Play("Jump"); yield return null; yield return new WaitForSecondsRealtime(.15f);
                Check(animator.enabled && Mathf.Abs(renderer.color.g - .72f) < .01f, "gold tint survives animated Jump");
                game.RestartRun(); yield return null; Check(Mathf.Abs(renderer.color.b - .16f) < .01f, "tint survives reused player");
                PlatformServices.Profile.SelectSkin("default", true); yield return null; Check(renderer.color == Color.white && animator.enabled, "default animation restored");
                SceneManager.LoadScene("MainMenuScene"); yield return null; yield return null;
                var manager = UnityEngine.Object.FindAnyObjectByType<WindowsManager>(); var window = UnityEngine.Object.FindAnyObjectByType<ShopWindow>(FindObjectsInactive.Include);
                manager.OpenWindow(WindowType.Shop); yield return new WaitForSecondsRealtime(.2f);
                Check(window.Items.Count == 6 && window.RetryButton != null, "authored shop references");
                Check(window.Items[4].Caption == "Select" && window.Items[5].Caption == "Buy", "owned and buy UI");
                var fake = new Fake(); PlatformServices.Purchases = fake;
                manager.CloseCurrentWindow(); manager.OpenWindow(WindowType.Shop); Check(fake.Callbacks.Count == 1, "catalog request");
                manager.CloseCurrentWindow(); manager.OpenWindow(WindowType.Shop);
                fake.Callbacks[0](PlatformResult.Completed, Fake.Catalog("STALE"));
                fake.Callbacks[1](PlatformResult.Completed, Fake.Catalog("CURRENT"));
                Check(Contains(window, "CURRENT") && !Contains(window, "STALE"), "closed opening ignored");
                fake.State = PurchasesState.Busy; yield return null;
                Check(!window.Items[5].ActionButton.interactable, "busy blocks buy UI");
                fake.State = PurchasesState.Unavailable; window.RetryButton.onClick.Invoke(); fake.Callbacks[2](PlatformResult.Failed, null);
                Check(window.DisplayState == "Unavailable", "error displayed");
                PlatformServices.Purchases = adapter; manager.CloseCurrentWindow(); manager.OpenWindow(WindowType.Shop);
                yield return new WaitForSecondsRealtime(.2f);
            }
            finally
            {
                PlatformServices.Purchases = adapter;
                YG2.purchases = originalProducts; YG2.infoYG.Payments.durationPayPanel = duration; YG2.infoYG.Payments.testBuyFail = fail;
                if (hadKey) PlayerPrefs.SetString(receiptKey, receipts); else PlayerPrefs.DeleteKey(receiptKey); PlayerPrefs.Save();
                PlatformServices.Profile.WaitForLoad(); PlatformServices.Profile.Load(snapshot, save); PlatformServices.Profile.SaveCurrent();
                PlatformServices.Lifecycle.Set(PlatformServices.Lifecycle.Reasons, false); PlatformServices.Lifecycle.Set(reasons, true);
            }
        }
        private static bool Contains(ShopWindow window, string value)
        { foreach (var label in window.GetComponentsInChildren<TMPro.TMP_Text>()) if (label.text == value) return true; return false; }
        private sealed class Fake : IPurchasesService, IPurchasesStatus
        {
            public event Action Changed { add { } remove { } }
            public event Action<string> PurchaseDelivered { add { } remove { } }
            public int ScopeGeneration => 1;
            public PurchasesState State { get; set; } = PurchasesState.Ready;
            public readonly List<Action<PlatformResult, IReadOnlyList<ProductInfo>>> Callbacks = new();
            public void LoadCatalog(Action<PlatformResult, IReadOnlyList<ProductInfo>> callback) => Callbacks.Add(callback);
            public void Buy(string id, Action<PlatformResult> closed) { }
            public void Restore() { }
            public static ProductInfo[] Catalog(string title) => new[] { new ProductInfo { ProductId = "skin_violet", Title = title, Price = "23 TEST", CurrencyCode = "TEST" } };
        }
    }
}
