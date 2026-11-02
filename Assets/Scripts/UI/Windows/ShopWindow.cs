using System;
using System.Collections.Generic;
using TMPro;
using UIModule.Data.ScriptableObjects;
using UIModule.UI.Shop;
using UnityEngine;
using UnityEngine.UI;
using FallingPlatformsSurvival.Platform;

namespace UIModule.UI.Windows
{
    public sealed class ShopWindow : BaseWindow
    {
        [SerializeField] private SkinDatabaseSO skinDatabase;
        [SerializeField] private ShopSkinItemView itemPrefab;
        [SerializeField] private Transform contentRoot;
        [SerializeField] private Image selectedSkinPreview;
        [SerializeField] private TMP_Text selectedSkinName;
        [SerializeField] private TMP_Text emptyStateLabel;
        [SerializeField] private Text statusText;
        [SerializeField] private Button retryButton;
        private readonly List<ShopSkinItemView> spawnedItems = new();
        private readonly Dictionary<string, ProductInfo> products = new();
        private SkinService skinService;
        private IPurchasesService payments;
        private IPurchasesStatus status;
        private int opening, generation;
        private bool loading, initialized;
        private PurchasesState lastState = PurchasesState.Waiting;
        public Button RetryButton => retryButton;
        public string DisplayState { get; private set; } = "Waiting";
        public IReadOnlyList<ShopSkinItemView> Items => spawnedItems;
        public override void Initialize(WindowsManager manager)
        {
            base.Initialize(manager);
            if (initialized) return;
            initialized = true;
            skinService = new SkinService(skinDatabase, PlatformServices.Profile);
            if (retryButton != null) retryButton.onClick.AddListener(Retry);
        }
        public override void Show()
        {
            base.Show(); opening++;
            PlatformServices.Profile.Changed -= Refresh;
            PlatformServices.Profile.Changed += Refresh;
            BindPayments(); BuildList(); Refresh(); Load();
        }
        public override void Hide()
        {
            opening++; loading = false;
            PlatformServices.Profile.Changed -= Refresh;
            if (status != null) status.Changed -= Refresh;
            payments = null; status = null; products.Clear(); base.Hide();
        }
        private void BindPayments()
        {
            if (status != null) status.Changed -= Refresh;
            payments = PlatformServices.Purchases; status = payments as IPurchasesStatus;
            generation = status?.ScopeGeneration ?? 0;
            if (status != null) status.Changed += Refresh;
        }
        private void Update()
        {
            if (!ReferenceEquals(payments, PlatformServices.Purchases) || generation != (status?.ScopeGeneration ?? 0))
            { opening++; products.Clear(); loading = false; BindPayments(); Load(); }
            Refresh();
        }
        private void Retry() { payments?.Restore(); Load(); }
        private void Load()
        {
            if (loading || payments == null || !PlatformServices.Profile.CanWrite) return;
            loading = true; int token = ++opening, scope = generation; var service = payments;
            payments.LoadCatalog((result, catalog) =>
            {
                if (this == null || !isActiveAndEnabled || token != opening || scope != (status?.ScopeGeneration ?? 0) || !ReferenceEquals(service, payments)) return;
                loading = false; products.Clear();
                if (result == PlatformResult.Completed && catalog != null)
                    foreach (var p in catalog) if (p != null && !products.ContainsKey(p.ProductId)) products.Add(p.ProductId, p);
                Refresh();
            });
        }
        private void BuildList()
        {
            if (skinService == null || itemPrefab == null || contentRoot == null) return;
            foreach (var row in spawnedItems) if (row != null) Destroy(row.gameObject);
            spawnedItems.Clear();
            var skins = skinService.GetAllSkins();
            for (int i = 0; i < skins.Count; i++)
            {
                var row = Instantiate(itemPrefab, contentRoot);
                row.Bind(skins[i], i, false, HandleClicked); spawnedItems.Add(row);
            }
        }
        private void HandleClicked(int index)
        {
            if (skinService == null || !PlatformServices.Profile.CanWrite) return;
            if (skinService.IsUnlocked(index)) { skinService.SetCurrentSkinIndex(index); Refresh(); return; }
            var skins = skinService.GetAllSkins();
            if (index < 0 || index >= skins.Count || skins[index] == null || !products.ContainsKey(skins[index].productId ?? "")) return;
            // Completion has no direct UI mutation: state/snapshot on current opening drive it.
            payments?.Buy(skins[index].productId, _ => { }); Refresh();
        }
        private void Refresh()
        {
            if (skinService == null || !isActiveAndEnabled) return;
            skinService.Initialize();
            var selected = skinService.GetCurrentSkin();
            if (selectedSkinPreview != null)
            { selectedSkinPreview.sprite = selected?.skinSprite; selectedSkinPreview.enabled = selected?.skinSprite != null; selectedSkinPreview.color = selected?.tint ?? Color.white; }
            if (selectedSkinName != null) selectedSkinName.text = selected?.displayName ?? "No skin";
            if (emptyStateLabel != null) emptyStateLabel.gameObject.SetActive(false);
            var state = status?.State ?? PurchasesState.Waiting;
            bool becameReady = state == PurchasesState.Ready && lastState != state;
            lastState = state;
            // Automatic recovery can refresh the SDK catalog while this opening remains visible.
            if (becameReady && !loading) Load();
            DisplayState = !PlatformServices.Profile.CanWrite ? "Waiting" : state.ToString();
            if (statusText != null) statusText.text = !PlatformServices.Profile.CanWrite ? "Progress unavailable / loading. Purchases disabled."
                : state == PurchasesState.Busy ? "Payment window open. Waiting for completion..."
                : state == PurchasesState.Checking ? "Checking purchase. Please do not pay again."
                : state == PurchasesState.Restoring || loading ? "Loading catalog and restoring purchases..."
                : state == PurchasesState.Ready ? "Permanent color variants. Appearance only."
                : "Purchases unavailable. Refresh to retry.";
            bool busy = PlatformServices.Requests.IsBusy || PlatformServices.Requests.HasInFlightTransport;
            if (retryButton != null)
            {
                retryButton.gameObject.SetActive(payments != null);
                retryButton.interactable = PlatformServices.Profile.CanWrite && !busy && !loading && state != PurchasesState.Restoring && state != PurchasesState.Checking;
            }
            var skins = skinService.GetAllSkins();
            for (int i = 0; i < spawnedItems.Count; i++)
            {
                var data = skins[i]; products.TryGetValue(data?.productId ?? "", out var product);
                bool owned = skinService.IsUnlocked(i), current = i == skinService.GetCurrentSkinIndex();
                spawnedItems[i].SetPresentation(product, owned, current, PlatformServices.Profile.CanWrite && !busy && (owned || state == PurchasesState.Ready && product != null));
            }
        }
        protected override void OnDestroy()
        {
            PlatformServices.Profile.Changed -= Refresh;
            if (status != null) status.Changed -= Refresh;
            if (retryButton != null) retryButton.onClick.RemoveListener(Retry);
            base.OnDestroy();
        }
    }
}
