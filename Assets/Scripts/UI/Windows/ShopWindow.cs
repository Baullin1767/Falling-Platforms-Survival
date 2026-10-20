using System.Collections.Generic;
using TMPro;
using UIModule.Data.ScriptableObjects;
using UIModule.UI.Services;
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

        private readonly List<ShopSkinItemView> spawnedItems = new();
        private SkinService skinService;

        public override void Initialize(WindowsManager windowsManager)
        {
            base.Initialize(windowsManager);
            skinService = new SkinService(skinDatabase, PlatformServices.Profile);
            PlatformServices.Profile.Changed += OnProfileChanged;
            skinService.Initialize();
            BuildList();
            RefreshSelection();
        }

        public override void Show()
        {
            base.Show();

            skinService ??= new SkinService(skinDatabase, PlatformServices.Profile);
            skinService.Initialize();
            BuildList();
            RefreshSelection();
        }

        private void BuildList()
        {
            if (itemPrefab == null || contentRoot == null || skinService == null)
            {
                return;
            }

            foreach (var item in spawnedItems)
            {
                if (item != null)
                {
                    Destroy(item.gameObject);
                }
            }

            spawnedItems.Clear();

            var skins = skinService.GetAllSkins();
            for (var i = 0; i < skins.Count; i++)
            {
                var item = Instantiate(itemPrefab, contentRoot);
                item.Bind(skins[i], i, i == skinService.GetCurrentSkinIndex(), HandleSkinSelected);
                item.SetInteractable(PlatformServices.Profile.CanWrite && skinService.IsUnlocked(i));
                spawnedItems.Add(item);
            }
        }

        private void HandleSkinSelected(int index)
        {
            skinService.SetCurrentSkinIndex(index);
            RefreshSelection();
        }

        private void OnProfileChanged()
        {
            skinService?.Initialize();
            BuildList();
            RefreshSelection();
        }

        protected override void OnDestroy()
        {
            PlatformServices.Profile.Changed -= OnProfileChanged;
            base.OnDestroy();
        }

        private void RefreshSelection()
        {
            if (skinService == null)
            {
                return;
            }

            var currentSkin = skinService.GetCurrentSkin();
            var hasSkin = currentSkin != null;

            if (selectedSkinPreview != null)
            {
                selectedSkinPreview.enabled = hasSkin && currentSkin.skinSprite != null;
                selectedSkinPreview.sprite = hasSkin ? currentSkin.skinSprite : null;
            }

            if (selectedSkinName != null)
            {
                selectedSkinName.text = hasSkin ? currentSkin.displayName : "No skins configured";
            }

            if (emptyStateLabel != null)
            {
                var state = PlatformServices.Profile.State;
                emptyStateLabel.gameObject.SetActive(!hasSkin || state != ProfileState.Ready);
                emptyStateLabel.text = state == ProfileState.Loading ? "Loading progress..."
                    : state == ProfileState.Offline ? "Progress unavailable. Playing without saving."
                    : state == ProfileState.UnsupportedSchema ? "Progress requires a newer game version."
                    : "No skins available.";
            }

            var currentIndex = skinService.GetCurrentSkinIndex();
            for (var i = 0; i < spawnedItems.Count; i++)
            {
                var item = spawnedItems[i];
                if (item != null)
                {
                    item.SetSelected(i == currentIndex);
                }
            }
        }
    }
}
