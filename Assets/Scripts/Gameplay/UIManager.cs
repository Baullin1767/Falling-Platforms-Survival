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

        public void ShowGameplay(float elapsedTime)
        {
            EnsureConfigured();

            UpdateTimer(elapsedTime);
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

        public void UpdateTimer(float elapsedTime)
        {
            EnsureConfigured();
            timerText.text = "Survival Time  " + FallingPlatformsSurvival.Platform.SurvivalScore.Format(FallingPlatformsSurvival.Platform.SurvivalScore.FromSeconds(elapsedTime));
        }

        public void ShowGameOver(float elapsedTime)
        {
            EnsureConfigured();

            UpdateTimer(elapsedTime);
            finalTimeText.text = "Final Time  " + FallingPlatformsSurvival.Platform.SurvivalScore.Format(FallingPlatformsSurvival.Platform.SurvivalScore.FromSeconds(elapsedTime));
            restartHintText.text = ToxicLossPhrases[Random.Range(0, ToxicLossPhrases.Length)];
            SetTouchControlsActive(false);
            gameOverPanel.SetActive(true);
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

            isConfigured = true;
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
