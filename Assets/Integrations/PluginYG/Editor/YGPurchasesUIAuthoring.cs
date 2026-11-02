using FallingPlatformsSurvival.Platform;
using TMPro;
using UIModule.UI.Shop;
using UIModule.UI.Windows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public static class YGPurchasesUIAuthoring
    {
        private static readonly Color Ink = new Color(.12f, .19f, .25f);
        private static void Place(Transform transform, Vector2 size, Vector2 pos)
        {
            var r = (RectTransform)transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = size; r.anchoredPosition = pos; r.localScale = Vector3.one;
        }
        private static Text Label(Transform parent, string name, string caption, Vector2 size, Vector2 pos)
        {
            var child = parent.Find(name);
            var go = child != null ? child.gameObject : new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false); Place(go.transform, size, pos);
            var t = go.GetComponent<Text>(); t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 28; t.resizeTextForBestFit = true; t.resizeTextMinSize = 20; t.resizeTextMaxSize = 28;
            t.color = Ink; t.alignment = TextAnchor.MiddleCenter; t.text = caption; t.raycastTarget = false; t.supportRichText = false;
            return t;
        }
        public static string Author()
        {
            if (Application.isPlaying) return "Stop Play Mode";
            const string rowPath = "Assets/Prefabs/UI/ShopSkinItemView.prefab", windowPath = "Assets/Prefabs/UI/ShopWindow.prefab", playerPath = "Assets/Prefabs/Player.prefab";
            var row = PrefabUtility.LoadPrefabContents(rowPath);
            try
            {
                var layout = row.GetComponent<VerticalLayoutGroup>(); if (layout != null) Object.DestroyImmediate(layout);
                Place(row.transform, new Vector2(390, 260), Vector2.zero);
                var image = row.GetComponent<Image>(); image.sprite = null; image.color = new Color(.88f, .90f, .88f);
                var d = new SerializedObject(row.GetComponent<ShopSkinItemView>());
                var preview = (Image)d.FindProperty("skinPreviewImage").objectReferenceValue; Place(preview.transform, new Vector2(110, 125), new Vector2(-110, 20)); preview.preserveAspect = true;
                var name = (TMP_Text)d.FindProperty("nameText").objectReferenceValue;
                Place(name.transform, new Vector2(240, 55), new Vector2(50, 85)); name.fontSize = 28; name.color = Ink; name.richText = false; name.enableAutoSizing = true; name.fontSizeMin = 20; name.fontSizeMax = 28;
                var price = Label(row.transform, "Price", "Unavailable", new Vector2(230, 65), new Vector2(60, 10));
                var action = Label(row.transform, "Action", "Select", new Vector2(350, 60), new Vector2(0, -85));
                var highlight = (GameObject)d.FindProperty("selectedHighlight").objectReferenceValue;
                Place(highlight.transform, new Vector2(375, 245), Vector2.zero);
                highlight.GetComponent<Image>().color = new Color(.2f, .55f, .55f, .15f); highlight.GetComponent<Image>().raycastTarget = false;
                d.FindProperty("priceText").objectReferenceValue = price; d.FindProperty("actionText").objectReferenceValue = action;
                d.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(row, rowPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(row); }
            var root = PrefabUtility.LoadPrefabContents(windowPath);
            try
            {
                var layout = root.GetComponent<VerticalLayoutGroup>(); if (layout != null) Object.DestroyImmediate(layout);
                root.GetComponent<Image>().color = new Color(.98f, .96f, .91f);
                var d = new SerializedObject(root.GetComponent<ShopWindow>());
                Place(root.transform, new Vector2(930, 1460), Vector2.zero);
                Place(root.transform.Find("Title"), new Vector2(820, 100), new Vector2(0, 620));
                var title = root.transform.Find("Title").GetComponent<TMP_Text>(); title.text = "SKINS"; title.color = Ink; title.fontSize = 58;
                var panel = root.transform.Find("PreviewPanel"); Place(panel, new Vector2(820, 180), new Vector2(0, 470));
                foreach (var group in panel.GetComponents<LayoutGroup>()) Object.DestroyImmediate(group);
                var preview = (Image)d.FindProperty("selectedSkinPreview").objectReferenceValue; Place(preview.transform, new Vector2(140, 150), new Vector2(-220, 0)); preview.preserveAspect = true;
                var name = (TMP_Text)d.FindProperty("selectedSkinName").objectReferenceValue; Place(name.transform, new Vector2(400, 80), new Vector2(100, 0)); name.color = Ink; name.fontSize = 40;
                var scroll = root.GetComponentInChildren<ScrollRect>(true); Place(scroll.transform, new Vector2(820, 830), new Vector2(0, -65)); scroll.horizontal = false;
                scroll.viewport.anchorMin = Vector2.zero; scroll.viewport.anchorMax = Vector2.one; scroll.viewport.offsetMin = scroll.viewport.offsetMax = Vector2.zero;
                var content = scroll.content; content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one; content.pivot = new Vector2(.5f, 1); content.sizeDelta = Vector2.zero; content.anchoredPosition = Vector2.zero;
                var grid = content.GetComponent<GridLayoutGroup>(); grid.cellSize = new Vector2(390, 260); grid.spacing = new Vector2(20, 16); grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 2;
                var status = Label(root.transform, "PaymentStatus", "Loading purchases...", new Vector2(820, 90), new Vector2(0, -540));
                var retryObject = root.transform.Find("PaymentRetry");
                var retry = retryObject != null ? retryObject.GetComponent<Button>() : new GameObject("PaymentRetry", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
                retry.transform.SetParent(root.transform, false); Place(retry.transform, new Vector2(350, 65), new Vector2(-200, -650)); retry.GetComponent<Image>().color = Ink; retry.targetGraphic = retry.GetComponent<Image>();
                Label(retry.transform, "Label", "Refresh / Restore", new Vector2(330, 60), Vector2.zero).color = Color.white;
                var close = (Button)d.FindProperty("closeButton").objectReferenceValue; Place(close.transform, new Vector2(350, 65), new Vector2(200, -650)); close.GetComponent<Image>().sprite = null; close.GetComponent<Image>().color = Ink;
                foreach (var text in close.GetComponentsInChildren<TMP_Text>()) { text.text = "Close"; text.color = Color.white; text.fontSize = 28; }
                d.FindProperty("statusText").objectReferenceValue = status; d.FindProperty("retryButton").objectReferenceValue = retry;
                d.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.SaveAsPrefabAsset(root, windowPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var player = PrefabUtility.LoadPrefabContents(playerPath);
            try
            {
                if (player.GetComponent<PlayerSkinPresenter>() == null) player.AddComponent<PlayerSkinPresenter>();
                var db = IntegrationSettings.Current.skinDatabase;
                var sprite = player.GetComponentInChildren<SpriteRenderer>().sprite;
                foreach (var skin in db.skins)
                {
                    skin.tint = skin.id == "gold" ? new Color(1, .72f, .16f) : skin.id == "violet" ? new Color(.70f, .38f, 1)
                        : skin.id == "red" ? new Color(1, .35f, .35f) : skin.id == "blue" ? new Color(.35f, .65f, 1) : skin.id == "neon" ? new Color(.4f, 1, .55f) : Color.white;
                    skin.skinSprite = sprite;
                }
                EditorUtility.SetDirty(db); AssetDatabase.SaveAssets(); PrefabUtility.SaveAsPrefabAsset(player, playerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenuScene.unity");
            var window = Object.FindAnyObjectByType<ShopWindow>(FindObjectsInactive.Include);
            foreach (var rect in window.GetComponentsInChildren<RectTransform>(true))
            {
                var data = new SerializedObject(rect);
                foreach (var key in new[] { "m_AnchorMin", "m_AnchorMax", "m_Pivot", "m_SizeDelta", "m_AnchoredPosition" })
                { var value = data.FindProperty(key); if (value != null && value.prefabOverride) PrefabUtility.RevertPropertyOverride(value, InteractionMode.AutomatedAction); }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            EditorSceneManager.OpenScene("Assets/Scenes/GameScene.unity");
            return "Shop, cards, tint previews and animated Player prefab authored";
        }
    }
}
