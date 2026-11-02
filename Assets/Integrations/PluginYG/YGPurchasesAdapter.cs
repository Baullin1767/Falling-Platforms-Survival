using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using FallingPlatformsSurvival.Platform;
using UnityEngine;
using YG;

namespace FallingPlatformsSurvival.Integrations
{
    public sealed class YGPurchasesAdapter : MonoBehaviour, IPurchasesService, IPurchasesStatus
    {
        private PurchasesSession session;
        private bool awaitingProfile = true, profileAuthorized;
        private string profileIdentity;
        public PurchasesState State => session?.State ?? PurchasesState.Waiting;
        public int ScopeGeneration => session?.ScopeGeneration ?? 0;
        public event Action Changed { add { session.Changed += value; } remove { session.Changed -= value; } }
        public event Action<string> PurchaseDelivered { add { session.PurchaseDelivered += value; } remove { session.PurchaseDelivered -= value; } }
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void FPS_PurchasesContext(string json);
        [DllImport("__Internal")] private static extern void FPS_PurchasesRequest(string json);
#endif
        private void Awake()
        {
            session = new PurchasesSession(IntegrationSettings.Current, PlatformServices.Profile, PlatformServices.Requests,
                () => Time.realtimeSinceStartupAsDouble, Dispatch);
            PlatformServices.Profile.Changed += ProfileChanged;
        }
        private void Start() { PlatformServices.Purchases = this; ProfileChanged(); }
        private void ProfileChanged()
        {
            if (PlatformServices.Profile.State == ProfileState.Loading) awaitingProfile = true;
            // Ordinary Changed events cannot bind an old profile to a new SDK identity.
            if (awaitingProfile && PlatformServices.Profile.CanWrite && YG2.isSDKEnabled)
            { profileIdentity = YG2.player.id ?? ""; profileAuthorized = YG2.player.auth; awaitingProfile = false; }
            RefreshContext();
        }
        private void RefreshContext()
        {
            string id = YG2.isSDKEnabled ? YG2.player.id ?? "" : "";
            bool auth = YG2.isSDKEnabled && YG2.player.auth;
            bool ready = YG2.isSDKEnabled && PlatformServices.Profile.CanWrite && !awaitingProfile && profileIdentity == id && profileAuthorized == auth;
            session.SetContext(id, ready, auth);
#if UNITY_WEBGL && !UNITY_EDITOR
            FPS_PurchasesContext(JsonUtility.ToJson(new Context { generation = ScopeGeneration, identity = id, authorized = auth, ready = ready }));
#endif
        }
        [Serializable] private sealed class Context { public int generation; public string identity; public bool authorized, ready; }
        private void Update()
        {
            if (YG2.isSDKEnabled && PlatformServices.Profile.CanWrite && !awaitingProfile
                && (profileIdentity != (YG2.player.id ?? "") || profileAuthorized != YG2.player.auth))
            {
                YGFoundationBootstrap.BeginProfileReload();
#if Storage_yg
                YG.Insides.YGInsides.LoadProgress();
#endif
            }
            RefreshContext(); session.Tick();
        }
        public void LoadCatalog(Action<PlatformResult, IReadOnlyList<ProductInfo>> callback) { RefreshContext(); session.LoadCatalog(callback); }
        public void Buy(string productId, Action<PlatformResult> callback) { RefreshContext(); session.Buy(productId, callback); }
        public void Restore() { RefreshContext(); session.Restore(); }
        private void Dispatch(PaymentRequest request)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            FPS_PurchasesRequest(JsonUtility.ToJson(request));
#elif UNITY_EDITOR
            StartCoroutine(Simulate(request));
#else
            session.Complete(Reply(request));
#endif
        }
        private static PaymentReply Reply(PaymentRequest r) => new PaymentReply { request = r.request, generation = r.generation, identity = r.identity, authorized = r.authorized, action = r.action, product = r.product };
#if UNITY_EDITOR
        // Editor-only receipts, isolated from the real platform and scoped by SDK identity.
        private IEnumerator Simulate(PaymentRequest request)
        {
            yield return new WaitForSecondsRealtime(request.action == "buy" ? Mathf.Max(.1f, YG2.infoYG.Payments.durationPayPanel) : .1f);
            var reply = Reply(request);
            reply.ok = YG2.isSDKEnabled && ScopeGeneration == request.generation && YG2.player.id == request.identity && YG2.player.auth == request.authorized;
            var products = new List<ProductInfo>();
            if (YG2.purchases != null) foreach (var p in YG2.purchases)
                if (p != null) products.Add(new ProductInfo { ProductId = p.id, Title = p.title, Price = p.price, CurrencyCode = p.priceCurrencyCode, CurrencyImageUrl = p.currencyImageURL });
            reply.products = products.ToArray();
            string key = "FPS_EditorPermanentPurchases_" + request.identity;
            var owned = new HashSet<string>(PlayerPrefs.GetString(key, "").Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries));
            if (request.action == "buy")
            {
                reply.cancelled = YG2.infoYG.Payments.testBuyFail;
                reply.ok &= !reply.cancelled;
                if (reply.ok) { owned.Add(request.product); PlayerPrefs.SetString(key, string.Join("|", owned)); PlayerPrefs.Save(); }
                reply.owned = reply.ok ? new[] { request.product } : Array.Empty<string>();
            }
            else reply.owned = new List<string>(owned).ToArray();
            RefreshContext(); session.Complete(reply);
        }
#endif
        public void PaymentsResponse(string json)
        {
            try { RefreshContext(); session.Complete(JsonUtility.FromJson<PaymentReply>(json)); }
            catch (Exception) { Debug.LogWarning("Invalid payment response; native operation remains protected."); }
        }
        private void OnDestroy()
        {
            PlatformServices.Profile.Changed -= ProfileChanged;
            // Destruction does not fabricate a native terminal.
            if (ReferenceEquals(PlatformServices.Purchases, this)) PlatformServices.Purchases = null;
        }
    }
}
