using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FallingPlatformsSurvival
{
    public sealed class UIManager : MonoBehaviour
    {
        private static readonly string[] ToxicLossPhrases =
        {
            "You lose it again.",
            "Gravity says skill issue.",
            "Nice fall. Very cinematic.",
            "The floor dodged you.",
            "Almost impressive. Almost.",
            "Your survival plan was bold.",
            "Down bad. Literally.",
            "That landing needs a sequel.",
            "Platforming is optional, apparently.",
            "The abyss has standards.",
            // "Ты снова проиграл.",
            // "Гравитация опять победила.",
            // "Платформа тебя не дождалась.",
            // "Падение засчитано. Навык нет.",
            // "Почти получилось, но нет.",
            // "Ты снова меня уронил.",
            // "Минус попытка, плюс опыт.",
            // "Упал я красиво. Бесполезно, но красиво.",
            // "Платформы сегодня не твои друзья.",
            // "Еще один полет без лицензии."
        };

        [SerializeField] private Canvas rootCanvas;
        [SerializeField] private GameObject gameplayHudRoot;
        [SerializeField] private GameObject touchControlsRoot;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private Text controlsText;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Text finalTimeText;
        [SerializeField] private TextMeshProUGUI restartHintText;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Button restartButtonPause;
        [SerializeField] private Button mainMenuButtonPause;
        [SerializeField] private Button pauseButton;
        [SerializeField] private Button resumeButton;
        [SerializeField] private PointerHoldButton moveLeftButton;
        [SerializeField] private PointerHoldButton moveRightButton;
        [SerializeField] private PointerHoldButton jumpButton;
        [Header("Rewarded Continue")]
        [SerializeField] private Button continueRewardedButton;
        [SerializeField] private Text reviveStatusText;
        [SerializeField] private GameObject reviveCountdownOverlay;
        [SerializeField] private Text reviveCountdownText;
        public Button ContinueRewardedButton => continueRewardedButton;

        private GameManager gameManager;
        private PlayerController playerController;
        private bool isConfigured;

        public bool IsGameOverVisible => gameOverPanel != null && gameOverPanel.activeSelf;
        public bool AreTouchControlsVisible => touchControlsRoot != null && touchControlsRoot.activeSelf;

        private void Awake()
        {
            EnsureConfigured();
        }

        public void Bind(GameManager owner, PlayerController player)
        {
            EnsureConfigured();

            gameManager = owner;
            playerController = player;
            if (continueRewardedButton != null)
            {
                continueRewardedButton.onClick.RemoveAllListeners();
                continueRewardedButton.onClick.AddListener(gameManager.RequestRewardedRevive);
            }

            restartButton.onClick.RemoveAllListeners();
            restartButton.onClick.AddListener(gameManager.RequestRestartRun);
            restartButtonPause.onClick.RemoveAllListeners();
            restartButtonPause.onClick.AddListener(gameManager.RequestRestartRun);
            
            pauseButton.onClick.RemoveAllListeners();
            pauseButton.onClick.AddListener(gameManager.Pause);
            
            resumeButton.onClick.RemoveAllListeners();
            resumeButton.onClick.AddListener(gameManager.Resume);
            
            mainMenuButton.onClick.RemoveAllListeners();
            mainMenuButton.onClick.AddListener(gameManager.GoMainMenu);
            mainMenuButtonPause.onClick.RemoveAllListeners();
            mainMenuButtonPause.onClick.AddListener(gameManager.GoMainMenu);

            moveLeftButton.Bind(
                () => playerController?.SetTouchMoveInput(-1f),
                () => playerController?.ClearTouchMoveInput(-1f));
            moveRightButton.Bind(
                () => playerController?.SetTouchMoveInput(1f),
                () => playerController?.ClearTouchMoveInput(1f));
            jumpButton.Bind(() => playerController?.QueueJumpPress());
        }

        public void ShowGameplay(int platforms)
        {
            EnsureConfigured();

            UpdateScore(platforms);
            controlsText.text = "Touch: Left / Right / Jump    Keyboard/Gamepad: A/D or arrows, Space / South Button";
            gameOverPanel.SetActive(false);
            HideReviveCountdown();
            if (pausePanel != null) pausePanel.SetActive(false);
            SetTouchControlsActive(true);

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        public void UpdateScore(int platforms)
        {
            EnsureConfigured();
            timerText.text = "PLATFORMS\n" + platforms;
        }

        public void ShowGameOver(int platforms)
        {
            EnsureConfigured();

            UpdateScore(platforms);
            finalTimeText.text = "PLATFORMS  " + platforms + "\nBEST  " + FallingPlatformsSurvival.Platform.PlatformServices.Profile.Snapshot.bestPlatformsPassed;
            restartHintText.text = ToxicLossPhrases[Random.Range(0, ToxicLossPhrases.Length)];
            SetTouchControlsActive(false);
            gameOverPanel.SetActive(true);
            bool hasRevive = FallingPlatformsSurvival.Platform.PlatformServices.Rewarded != null;
            if (continueRewardedButton != null) continueRewardedButton.gameObject.SetActive(hasRevive);
            if (reviveStatusText != null) reviveStatusText.gameObject.SetActive(hasRevive);
            if (reviveStatusText != null) reviveStatusText.text = gameManager != null && gameManager.ReviveUsed
                ? "Продолжение использовано" : "Один раз за забег · Рейтинг учитывает первую жизнь";

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(restartButton.gameObject);
            }
        }

        private void EnsureConfigured()
        {
            if (isConfigured)
            {
                return;
            }

            if (rootCanvas == null
                || gameplayHudRoot == null
                || touchControlsRoot == null
                || timerText == null
                || controlsText == null
                || gameOverPanel == null
                || finalTimeText == null
                || restartHintText == null
                || restartButton == null
                || mainMenuButton == null
                || moveLeftButton == null
                || moveRightButton == null
                || jumpButton == null)
            {
                throw new MissingReferenceException("UIManager requires all authored UI references to be assigned in the scene.");
            }

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                throw new MissingReferenceException("UIManager requires an EventSystem in the scene.");
            }

            ApplyVisualStyle();
            isConfigured = true;
        }

        // Keep all loss actions on the same authored bamboo skin as the HUD.
        private void ApplyVisualStyle()
        {
            var frame = moveLeftButton.GetComponent<Image>();
            var card = finalTimeText.transform.parent.GetComponent<Image>();
            card.sprite = frame.sprite;
            card.type = Image.Type.Sliced;
            card.pixelsPerUnitMultiplier = 4;
            card.color = Color.white;
            Place(card.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(720, 620));
            var title = card.transform.Find("GameOverTitle").GetComponent<Text>();
            StyleText(title, "GAME OVER", 50);
            Place(title.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 210), new Vector2(580, 70));
            StyleText(finalTimeText, "PLATFORMS  0\nBEST  0", 32);
            Place(finalTimeText.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 110), new Vector2(580, 100));
            restartHintText.fontSize = 30;
            restartHintText.enableAutoSizing = true;
            restartHintText.fontSizeMin = 20;
            restartHintText.fontSizeMax = 30;
            Place(restartHintText.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 10), new Vector2(570, 70));
            StyleAction(restartButton, "RETRY", frame);
            StyleAction(mainMenuButton, "MAIN MENU", frame);
            Place((RectTransform)restartButton.transform, new Vector2(.5f, .5f), new Vector2(0, -100), new Vector2(550, 100));
            Place((RectTransform)mainMenuButton.transform, new Vector2(.5f, .5f), new Vector2(0, -210), new Vector2(550, 100));

            var layout = moveLeftButton.transform.parent.GetComponent<HorizontalLayoutGroup>();
            layout.enabled = false;
            Place((RectTransform)layout.transform, new Vector2(.5f, 0), new Vector2(0, 28), new Vector2(1800, 150));
            Place((RectTransform)moveLeftButton.transform, new Vector2(0, 0), new Vector2(165, 0), new Vector2(260, 145));
            Place((RectTransform)moveRightButton.transform, new Vector2(0, 0), new Vector2(445, 0), new Vector2(260, 145));
            Place((RectTransform)jumpButton.transform, new Vector2(1, 0), new Vector2(-185, 0), new Vector2(300, 145));
            foreach (var label in layout.GetComponentsInChildren<TMP_Text>(true)) label.fontSize = 38;
            foreach (var image in layout.GetComponentsInChildren<Image>(true)) image.pixelsPerUnitMultiplier = 4;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(.5f, 0);
            if (anchor.y > 0) rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private void StyleText(Text label, string text, int size)
        {
            // Legacy UI text needs a runtime font in WebGL; editor-only Arial references render blank.
            label.font = controlsText.font != null ? controlsText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.black;
            label.raycastTarget = false;
        }

        private void StyleAction(Button button, string text, Image frame)
        {
            var image = button.GetComponent<Image>();
            image.sprite = frame.sprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 8;
            image.color = Color.white;
            foreach (var old in button.GetComponentsInChildren<Text>(true)) old.gameObject.SetActive(false);
            var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (label == null)
            {
                var go = new GameObject("ActionText", typeof(RectTransform));
                go.transform.SetParent(button.transform, false);
                label = go.AddComponent<TextMeshProUGUI>();
            }
            label.gameObject.SetActive(true);
            label.font = timerText.font;
            label.text = text;
            label.fontSize = 38;
            label.color = Color.black;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(30, 12);
            rect.offsetMax = new Vector2(-30, -12);
        }

        private void SetTouchControlsActive(bool active)
        {
            if (!active)
            {
                playerController?.ClearTouchMoveInput();
            }

            touchControlsRoot.SetActive(active);
        }

        public void ShowPause()
        {
            SetTouchControlsActive(false);
            pausePanel.SetActive(true);

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(restartButtonPause.gameObject);
            }
        }

        public void HidePause()
        {
            SetTouchControlsActive(gameManager != null && gameManager.RunState == GameRunState.Playing);
            pausePanel.SetActive(false);
        }

        public void SetTransitionPending(bool pending)
        {
            if (continueRewardedButton != null) continueRewardedButton.interactable = !pending && gameManager != null && gameManager.CanRequestRevive;
            restartButton.interactable = !pending;
            mainMenuButton.interactable = !pending;
            if (restartButtonPause != null) restartButtonPause.interactable = !pending;
            if (mainMenuButtonPause != null) mainMenuButtonPause.interactable = !pending;
            if (pauseButton != null) pauseButton.interactable = !pending;
            if (resumeButton != null) resumeButton.interactable = !pending;
            if (pending) SetTouchControlsActive(false);
        }
        private void Update()
        {
            if (continueRewardedButton != null && gameManager != null)
                continueRewardedButton.interactable = gameManager.CanRequestRevive;
        }
        public void SetReviveStatus(string status)
        {
            if (reviveStatusText != null) reviveStatusText.text = status;
        }
        public void ShowReviveCountdown(int seconds)
        {
            gameOverPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(false);
            SetTouchControlsActive(false);
            if (reviveCountdownOverlay != null) reviveCountdownOverlay.SetActive(true);
            if (reviveCountdownText != null) reviveCountdownText.text = "Продолжение через\n" + Mathf.Max(1, seconds);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        public void HideReviveCountdown()
        {
            if (reviveCountdownOverlay != null) reviveCountdownOverlay.SetActive(false);
        }
    }
}
