using TMPro;
using UIModule.UI.Windows;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public static class YGLeaderboardUIAuthoring
    {
        private static readonly Color Ink = new Color(.12f, .19f, .25f);
        private static void Place(RectTransform rect, Vector2 size, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size; rect.anchoredPosition = position; rect.localScale = Vector3.one;
        }
        private static Text Label(Transform parent, string name, string caption, float y, float height = 60)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, new Vector2(820, height), new Vector2(0, y));
            var text = go.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 30; text.color = Ink; text.alignment = TextAnchor.MiddleCenter;
            text.supportRichText = false; text.raycastTarget = false; text.text = caption;
            return text;
        }
        private static Button Button(Transform parent, string name, string caption, float x)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, new Vector2(350, 80), new Vector2(x, -610));
            go.GetComponent<Image>().color = Ink;
            var text = Label(go.transform, "Label", caption, 0, 76); text.rectTransform.sizeDelta = new Vector2(330, 76); text.color = Color.white;
            var button = go.GetComponent<Button>(); button.targetGraphic = go.GetComponent<Image>(); return button;
        }
        public static string Author()
        {
            const string windowPath = "Assets/Prefabs/UI/LeaderboardWindow.prefab";
            const string rowPath = "Assets/Prefabs/UI/LeaderboardItemView.prefab";
            var root = PrefabUtility.LoadPrefabContents(windowPath);
            try
            {
                var window = root.GetComponent<LeaderboardWindow>(); var data = new SerializedObject(window);
                if (data.FindProperty("statusText").objectReferenceValue != null) return "Already authored";
                var rootLayout = root.GetComponent<VerticalLayoutGroup>();
                if (rootLayout != null) Object.DestroyImmediate(rootLayout);
                root.GetComponent<Image>().color = new Color(.98f, .96f, .91f, 1);
                root.GetComponent<Image>().sprite = null;
                var title = root.transform.Find("Title").GetComponent<TMP_Text>();
                Place(title.rectTransform, new Vector2(820, 100), new Vector2(0, 620));
                title.fontSize = 58; title.color = Ink; title.text = "LEADERBOARD";
                var scroll = root.GetComponentInChildren<ScrollRect>(true);
                Place((RectTransform)scroll.transform, new Vector2(820, 780), new Vector2(0, 60));
                scroll.horizontal = false;
                var viewport = scroll.viewport; viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
                viewport.offsetMin = viewport.offsetMax = Vector2.zero;
                var content = scroll.content; content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
                content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero; content.sizeDelta = Vector2.zero;
                var status = Label(root.transform, "LeaderboardStatus", "Loading leaderboard...", 515, 80);
                var guest = Label(root.transform, "GuestStatus", "First life only. Revive time is excluded.", -390, 72);
                var best = Label(root.transform, "PersonalBest", "Your best: 0.000 s", -490, 112);
                var retry = Button(root.transform, "RetryButton", "Refresh / Retry", -195);
                var auth = Button(root.transform, "SignInButton", "Sign in", 195);
                var close = (Button)data.FindProperty("closeButton").objectReferenceValue;
                Place((RectTransform)close.transform, new Vector2(350, 65), new Vector2(0, -705));
                close.GetComponent<Image>().color = Ink; close.GetComponent<Image>().sprite = null;
                foreach (var label in close.GetComponentsInChildren<TMP_Text>(true)) { label.text = "Close"; label.fontSize = 30; label.color = Color.white; }
                data.FindProperty("statusText").objectReferenceValue = status;
                data.FindProperty("guestText").objectReferenceValue = guest;
                data.FindProperty("personalBestText").objectReferenceValue = best;
                data.FindProperty("retryButton").objectReferenceValue = retry;
                data.FindProperty("signInButton").objectReferenceValue = auth;
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, windowPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var row = PrefabUtility.LoadPrefabContents(rowPath);
            try
            {
                var layout = row.GetComponent<HorizontalLayoutGroup>();
                if (layout != null) Object.DestroyImmediate(layout);
                Place((RectTransform)row.transform, new Vector2(820, 80), Vector2.zero);
                var size = row.GetComponent<LayoutElement>() ?? row.AddComponent<LayoutElement>(); size.preferredHeight = 80;
                string[] names = { "Rank", "PlayerName", "Score" }; float[] widths = { 90, 370, 330 }; float[] positions = { -355, -110, 235 };
                for (int i = 0; i < names.Length; i++)
                {
                    var text = row.transform.Find(names[i]).GetComponent<TMP_Text>();
                    Place(text.rectTransform, new Vector2(widths[i], 76), new Vector2(positions[i], 0));
                    text.fontSize = 30; text.enableAutoSizing = true; text.fontSizeMin = 20; text.fontSizeMax = 30;
                    text.richText = false; text.color = Ink; text.alignment = i == 1 ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight;
                    text.overflowMode = TextOverflowModes.Ellipsis;
                    if (i == 2) text.text = "12.345 s";
                }
                PrefabUtility.SaveAsPrefabAsset(row, rowPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(row); }
            return "Leaderboard prefab UI authored";
        }
        public static string RepairLayout()
        {
            const string path = "Assets/Prefabs/UI/LeaderboardWindow.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var layout = root.GetComponent<VerticalLayoutGroup>();
                if (layout != null) Object.DestroyImmediate(layout);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/MainMenuScene.unity");
            var window = Object.FindAnyObjectByType<LeaderboardWindow>(FindObjectsInactive.Include);
            // Existing scene stored layout-driven overrides. Restore only these authored
            // RectTransform layout properties; preserve font, scripts and unrelated UI.
            string[] names = { "Title", "LeaderboardScroll", "CloseButton" };
            string[] properties = { "m_AnchorMin", "m_AnchorMax", "m_Pivot", "m_SizeDelta", "m_AnchoredPosition" };
            foreach (var name in names)
            {
                var data = new SerializedObject(window.transform.Find(name));
                foreach (var property in properties)
                {
                    var value = data.FindProperty(property);
                    if (value != null && value.prefabOverride) PrefabUtility.RevertPropertyOverride(value, InteractionMode.AutomatedAction);
                }
            }
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            return "Removed conflicting root layout and restored three scene RectTransform layouts";
        }
    }
}
