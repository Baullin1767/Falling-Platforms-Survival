using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FallingPlatformsSurvival
{
    public static class PlatformUI
    {
        public static void SetLabel(GameObject owner, string value)
        {
            var tmp = owner.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null) { tmp.text = value; tmp.richText = false; }
            else { var text = owner.GetComponentInChildren<Text>(true); if (text != null) text.text = value; }
        }

        public static Button ActionButton(Transform parent, string name, string caption, Action action)
        {
            var owner = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            owner.transform.SetParent(parent, false);
            owner.GetComponent<Image>().color = new Color(.16f, .30f, .48f, 1);
            var size = owner.GetComponent<LayoutElement>(); size.preferredHeight = 64; size.minHeight = 52;
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(owner.transform, false);
            var rect = (RectTransform)label.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(12, 4); rect.offsetMax = new Vector2(-12, -4);
            var text = label.GetComponent<TextMeshProUGUI>();
            text.font = TMP_Settings.defaultFontAsset; text.fontSize = 24; text.enableAutoSizing = true;
            text.fontSizeMin = 14; text.fontSizeMax = 24; text.alignment = TextAlignmentOptions.Center;
            text.text = caption; text.richText = false;
            var button = owner.GetComponent<Button>(); button.targetGraphic = owner.GetComponent<Image>();
            button.onClick.AddListener(() => action());
            return button;
        }

        public static TMP_Text Status(Transform parent, string name)
        {
            var owner = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            owner.transform.SetParent(parent, false);
            owner.GetComponent<LayoutElement>().preferredHeight = 56;
            var label = owner.GetComponent<TextMeshProUGUI>();
            label.font = TMP_Settings.defaultFontAsset; label.fontSize = 22; label.alignment = TextAlignmentOptions.Center;
            label.richText = false; label.raycastTarget = false;
            return label;
        }
    }
}
