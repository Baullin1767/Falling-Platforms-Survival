using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    // Explicit one-time authoring utility; no runtime auto-generation or scene mutation.
    public static class YGRewardedUIAuthoring
    {
        private static readonly Color Ink = new Color(.12f, .19f, .25f);
        private static void Place(RectTransform rect, Transform parent, Vector2 size, Vector2 position)
        {
            rect.SetParent(parent, false); rect.localScale = Vector3.one;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size; rect.anchoredPosition = position;
        }
        private static Text Label(Transform parent, string name, string caption, int size, Vector2 area, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            Place((RectTransform)go.transform, parent, area, position);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size; text.alignment = TextAnchor.MiddleCenter;
            text.color = Ink; text.text = caption; text.raycastTarget = false;
            text.supportRichText = false;
            return text;
        }
        public static string Author()
        {
            if (Application.isPlaying) return "Stop Play Mode before authoring";
            var ui = Object.FindAnyObjectByType<UIManager>();
            var data = new SerializedObject(ui);
            if (data.FindProperty("continueRewardedButton").objectReferenceValue != null) return "Already authored";
            var panel = (GameObject)data.FindProperty("gameOverPanel").objectReferenceValue;
            var root = (Canvas)data.FindProperty("rootCanvas").objectReferenceValue;
            var card = new GameObject("RewardedGameOverCard", typeof(RectTransform), typeof(Image));
            Place((RectTransform)card.transform, panel.transform, new Vector2(640, 630), Vector2.zero);
            card.GetComponent<Image>().color = new Color(.98f, .96f, .91f, .98f);
            Label(card.transform, "GameOverTitle", "GAME OVER", 48, new Vector2(560, 70), new Vector2(0, 245));
            var final = (Text)data.FindProperty("finalTimeText").objectReferenceValue;
            Place(final.rectTransform, card.transform, new Vector2(560, 60), new Vector2(0, 170));
            final.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); final.fontSize = 32; final.color = Ink;
            var hint = (TMPro.TextMeshProUGUI)data.FindProperty("restartHintText").objectReferenceValue;
            Place(hint.rectTransform, card.transform, new Vector2(560, 60), new Vector2(0, 105));
            hint.fontSize = 22; hint.color = Ink; hint.alignment = TMPro.TextAlignmentOptions.Center;
            var buttonGo = new GameObject("ContinueRewardedButton", typeof(RectTransform), typeof(Image), typeof(Button));
            Place((RectTransform)buttonGo.transform, card.transform, new Vector2(540, 76), new Vector2(0, 20));
            var button = buttonGo.GetComponent<Button>(); button.targetGraphic = buttonGo.GetComponent<Image>();
            buttonGo.GetComponent<Image>().color = new Color(.25f, .58f, .40f);
            var caption = Label(buttonGo.transform, "Label", "Продолжить за рекламу", 30, new Vector2(520, 72), Vector2.zero);
            caption.color = Color.white;
            var status = Label(card.transform, "ReviveStatusText", "Один раз за забег · Рейтинг учитывает первую жизнь", 23,
                new Vector2(550, 75), new Vector2(0, -70));
            string[] properties = { "restartButton", "mainMenuButton" };
            string[] labels = { "Начать заново", "Главное меню" };
            for (int i = 0; i < 2; i++)
            {
                var existing = (Button)data.FindProperty(properties[i]).objectReferenceValue;
                existing.gameObject.SetActive(true);
                Place((RectTransform)existing.transform, card.transform, new Vector2(540, 62), new Vector2(0, -157 - i * 78));
                foreach (Transform child in existing.transform) child.gameObject.SetActive(false);
                var image = existing.GetComponent<Image>(); image.sprite = null; image.color = Ink;
                var label = Label(existing.transform, "ActionLabel", labels[i], 27, new Vector2(520, 58), Vector2.zero);
                label.color = Color.white;
            }
            // The existing authored decoration remains stored, hidden behind the new card.
            foreach (Transform child in panel.transform) if (child != card.transform) child.gameObject.SetActive(false);
            var overlay = new GameObject("ReviveCountdownOverlay", typeof(RectTransform), typeof(Image));
            var overlayRect = (RectTransform)overlay.transform; overlayRect.SetParent(root.transform, false);
            overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one;
            overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
            overlay.GetComponent<Image>().color = new Color(.04f, .10f, .16f, .65f);
            var countdown = Label(overlay.transform, "CountdownText", "Продолжение через\n3", 64,
                new Vector2(650, 250), Vector2.zero); countdown.color = Color.white;
            overlay.SetActive(false);
            data.FindProperty("continueRewardedButton").objectReferenceValue = button;
            data.FindProperty("reviveStatusText").objectReferenceValue = status;
            data.FindProperty("reviveCountdownOverlay").objectReferenceValue = overlay;
            data.FindProperty("reviveCountdownText").objectReferenceValue = countdown;
            data.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
            EditorSceneManager.SaveScene(ui.gameObject.scene);
            return "Rewarded GameOver UI authored and saved";
        }
    }
}
