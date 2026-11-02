using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using FallingPlatformsSurvival.Platform;

namespace UIModule.UI.Shop
{
    public sealed class ShopSkinItemView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private Image skinPreviewImage;
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private GameObject selectedHighlight;
        [SerializeField] private Text priceText;
        [SerializeField] private Text actionText;
        private SkinData skin;
        public Button ActionButton => button;
        public string Caption => actionText != null ? actionText.text : "";

        private int index;
        private Action<int> onSelected;

        public void Bind(SkinData data, int itemIndex, bool isSelected, Action<int> selectedCallback)
        {
            index = itemIndex;
            skin = data;
            onSelected = selectedCallback;

            if (skinPreviewImage != null)
            {
                skinPreviewImage.sprite = data != null ? data.skinSprite : null;
                skinPreviewImage.enabled = data != null && data.skinSprite != null;
                skinPreviewImage.color = data != null ? data.tint : Color.white;
            }

            if (nameText != null)
            {
                nameText.text = data != null ? data.displayName : "Unknown";
            }

            SetSelected(isSelected);

            if (button != null)
            {
                button.onClick.RemoveListener(HandleClicked);
                button.onClick.AddListener(HandleClicked);
            }
        }

        public void SetSelected(bool isSelected)
        {
            if (selectedHighlight != null)
            {
                selectedHighlight.SetActive(isSelected);
            }
        }

        public void SetInteractable(bool value) { if (button != null) button.interactable = value; }

        public void SetPresentation(ProductInfo product, bool owned, bool selected, bool enabled)
        {
            if (nameText != null) { nameText.richText = false; nameText.text = product?.Title ?? skin?.displayName ?? "Unavailable"; }
            if (priceText != null) priceText.text = owned ? "Owned" : product != null ? product.Price : "Unavailable";
            if (actionText != null) actionText.text = selected ? "Selected" : owned ? "Select" : product != null ? "Buy" : "Locked";
            SetSelected(selected); SetInteractable(enabled && !selected);
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(HandleClicked);
            }
        }

        private void HandleClicked()
        {
            onSelected?.Invoke(index);
        }
    }
}
