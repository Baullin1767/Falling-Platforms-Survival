using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using System.Collections;
using FallingPlatformsSurvival.Platform;

namespace FallingPlatformsSurvival
{
    public sealed class GameManager : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private PlatformManager platformManager;
        [SerializeField] private UIManager uiManager;
        [SerializeField] private CameraFollow2D cameraFollow;
        [SerializeField] private DeathZoneFollower deathZoneFollower;
        [SerializeField] private InfiniteVerticalBackground _infiniteVerticalBackground;

        [Header("Runtime Prefabs")]
        [SerializeField] private GameObject playerPrefab;

        private PlayerController playerController;
        private InputAction submitAction;

        private GameRunState runState = GameRunState.Waiting;
        private float elapsedSurvivalTime;
        public int PlatformsPassed { get; private set; }
        private bool transitionPending, transitionReady, transitionToMenu;
        private int transitionVersion, transitionFrame = -1;
        private int runId, reviveVersion, countdownFrame;
        private bool revivePending, reviveUsed, reviveAbandoned, firstLifeRecorded;
        private float countdownRemaining, firstLifeTime;
        private RevivePlacement revivePlacement;
        public int RunId => runId;
        public bool ReviveUsed => reviveUsed;
        public bool IsRevivePending => revivePending;
        public float FirstLifeSurvivalTime => firstLifeTime;
        public bool IsRankingEligible => !reviveUsed;
        public event System.Action<int> CompetitiveRunEnded;
        public bool CanRequestRevive => runState == GameRunState.GameOver && !reviveUsed && !revivePending
            && !reviveAbandoned && !transitionPending && PlatformServices.Rewarded != null
            && PlatformServices.Rewarded.IsAvailable && !PlatformServices.Lifecycle.IsPaused;

        public GameRunState RunState => runState;
        public float ElapsedSurvivalTime => elapsedSurvivalTime;
        public bool IsTransitionPending => transitionPending;

        private void Awake()
        {
            ValidateConfiguration();
        }

        private void OnEnable()
        {
            var actionAsset = InputSystem.actions;
            if (actionAsset != null)
            {
                submitAction = actionAsset.FindAction("Submit", false);
                submitAction?.Enable();
            }
        }

        private void OnDisable()
        {
            InvalidateRevive();
            transitionVersion++;
            if (transitionPending && uiManager != null) uiManager.SetTransitionPending(false);
            transitionPending = transitionReady = false;
            submitAction?.Disable();
            PlatformServices.Lifecycle.GameplayActive = false;
        }

        private IEnumerator Start()
        {
            while (!PlatformServices.CanStart) yield return null;
            RestartRun();
        }

        private void Update()
        {
            if (runState == GameRunState.ReviveCountdown)
            {
                if ((PlatformServices.Lifecycle.Reasons & ~PauseReason.Revive) == PauseReason.None
                    && Time.frameCount > countdownFrame)
                    countdownRemaining = Mathf.Max(0, countdownRemaining - Time.unscaledDeltaTime);
                uiManager.ShowReviveCountdown(Mathf.CeilToInt(countdownRemaining));
                if (countdownRemaining <= 0) CompleteRevive();
                return;
            }
            if (runState == GameRunState.Playing)
            {
                if (!PlatformServices.Lifecycle.IsPaused) elapsedSurvivalTime += Time.deltaTime;
                uiManager.UpdateScore(PlatformsPassed);
                return;
            }

            if (runState == GameRunState.GameOver && IsRestartPressedThisFrame())
            {
                RequestRestartRun();
            }
        }

        public void RestartRun()
        {
            if (transitionPending || revivePending || Application.isPlaying && !PlatformServices.CanStart) return;
            ResetRunCore();
        }

        private void ResetRunCore()
        {
            InvalidateRevive();
            runId++;
            reviveUsed = reviveAbandoned = firstLifeRecorded = false;
            firstLifeTime = 0;
            ValidateConfiguration();
            EnsurePlayerInstance();

            runState = GameRunState.Waiting;
            elapsedSurvivalTime = 0f;
            PlatformsPassed = 0;

            platformManager.SetPlayer(playerController);
            platformManager.SetSimulationActive(true);

            var spawnPosition = platformManager.ResetPlatforms();
            playerController.ResetForRun(spawnPosition, platformManager.StartGroundCollider, HandlePlayerDeath);

            cameraFollow.SetTarget(playerController.transform);
            cameraFollow.FollowingEnabled = true;
            cameraFollow.SnapToTarget();

            deathZoneFollower.SetGameManager(this);
            deathZoneFollower.SetFollowTarget(cameraFollow.transform);
            deathZoneFollower.SnapToTarget();

            uiManager.Bind(this, playerController);
            uiManager.ShowGameplay(PlatformsPassed);

            runState = GameRunState.Playing;
            _infiniteVerticalBackground?.ResetBG();
            PlatformServices.Lifecycle.Set(PauseReason.Manual, false);
            PlatformServices.Lifecycle.GameplayActive = true;
        }

        public void HandlePlayerDeath()
        {
            if (runState != GameRunState.Playing)
            {
                return;
            }

            runState = GameRunState.GameOver;
            PlatformServices.Lifecycle.GameplayActive = false;
            if (!firstLifeRecorded)
            {
                firstLifeRecorded = true;
                firstLifeTime = elapsedSurvivalTime;
                PlatformServices.Profile.RecordBestPlatforms(PlatformsPassed);
                CompetitiveRunEnded?.Invoke(PlatformsPassed);
            }
            playerController.HandleDeath();
            platformManager.SetSimulationActive(false);
            cameraFollow.FollowingEnabled = false;
            uiManager.ShowGameOver(PlatformsPassed);
        }

        public void RequestRewardedRevive()
        {
            if (!CanRequestRevive) return;
            if (!platformManager.TryPlanRevive(cameraFollow.transform.position.y, deathZoneFollower.Top, out revivePlacement))
            { uiManager.SetReviveStatus("Нет безопасного места для продолжения."); return; }
            if (!IsRevivePlacementSafe())
            {
                platformManager.CancelRevivePlan(revivePlacement); revivePlacement = null;
                uiManager.SetReviveStatus("Нет безопасного места для продолжения."); return;
            }
            revivePending = true;
            int version = ++reviveVersion, currentRun = runId;
            bool confirmed = false;
            uiManager.SetTransitionPending(true);
            uiManager.SetReviveStatus("Ожидание рекламы…");
            System.Action<PlatformResult> closed = result =>
            {
                if (this == null || !isActiveAndEnabled || version != reviveVersion || currentRun != runId || !revivePending) return;
                revivePending = false;
                if (result == PlatformResult.Completed && confirmed && !reviveAbandoned && IsRevivePlacementSafe())
                {
                    // Reserve the single revive before any countdown or physics change.
                    reviveUsed = true;
                    PlatformServices.Lifecycle.Set(PauseReason.Revive, true);
                    playerController.PrepareRevive(revivePlacement.PlayerPosition, revivePlacement.Support);
                    cameraFollow.SnapToTarget();
                    deathZoneFollower.SnapToTarget();
                    Physics2D.SyncTransforms();
                    runState = GameRunState.ReviveCountdown;
                    countdownRemaining = 3; countdownFrame = Time.frameCount;
                    uiManager.ShowReviveCountdown(3);
                }
                else
                {
                    platformManager.CancelRevivePlan(revivePlacement); revivePlacement = null;
                    uiManager.SetTransitionPending(false);
                    uiManager.SetReviveStatus(result == PlatformResult.Cancelled
                        ? "Просмотр не завершён. Продолжение не получено." : "Реклама недоступна. Попробуйте позже.");
                }
            };
            try
            {
                PlatformServices.Rewarded.ShowRewarded("revive", () =>
                {
                    if (this != null && version == reviveVersion && currentRun == runId && revivePending) confirmed = true;
                }, closed);
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("Rewarded request failed: " + exception.GetType().Name);
                closed(PlatformResult.Failed);
            }
        }
        private bool IsRevivePlacementSafe()
        {
            if (revivePlacement == null || revivePlacement.Support == null || !revivePlacement.Support.IsSafeReviveSupport) return false;
            var position = revivePlacement.PlayerPosition;
            var bounds = new Bounds(position + playerController.CollisionOffset, playerController.CollisionSize);
            if (bounds.min.y <= deathZoneFollower.Top + .5f) return false;
            foreach (var platform in platformManager.GetComponentsInChildren<PlatformBehaviour>())
            {
                if (platform == revivePlacement.Support || platform.CollapseState == PlatformCollapseState.Vanished) continue;
                if (platform.WorldBounds.Intersects(bounds)) return false;
            }
            return true;
        }
        private void CompleteRevive()
        {
            if (runState != GameRunState.ReviveCountdown || (PlatformServices.Lifecycle.Reasons & ~PauseReason.Revive) != PauseReason.None) return;
            platformManager.SetSimulationActive(true);
            playerController.CommitRevive();
            revivePlacement = null; // Added normal platforms now follow ordinary pool/recycle rules.
            cameraFollow.FollowingEnabled = true;
            runState = GameRunState.Playing;
            PlatformServices.Lifecycle.Set(PauseReason.Revive, false);
            PlatformServices.Lifecycle.GameplayActive = true;
            uiManager.SetTransitionPending(false);
            uiManager.ShowGameplay(PlatformsPassed);
        }
        private void InvalidateRevive()
        {
            reviveVersion++;
            revivePending = false;
            if (platformManager != null) platformManager.CancelRevivePlan(revivePlacement);
            revivePlacement = null;
            PlatformServices.Lifecycle.Set(PauseReason.Revive, false);
            if (uiManager != null) uiManager.HideReviveCountdown();
        }

        public GameRuntimeSnapshot GetRuntimeSnapshot()
        {
            return new GameRuntimeSnapshot(
                runState,
                elapsedSurvivalTime,
                playerController.GetRuntimeState(),
                platformManager.GetActivePlatformStates(playerController.CurrentPlatform));
        }

        private void EnsurePlayerInstance()
        {
            if (playerController != null)
            {
                return;
            }

            var spawnedPlayer = Instantiate(playerPrefab);
            spawnedPlayer.name = playerPrefab.name;
            playerController = spawnedPlayer.GetComponent<PlayerController>();
            if (playerController == null)
            {
                throw new MissingComponentException("Player prefab must include a PlayerController component.");
            }
            playerController.PlatformLanded += HandlePlatformLanded;
        }

        private void HandlePlatformLanded(PlatformBehaviour platform)
        {
            if (runState != GameRunState.Playing || PlatformServices.Lifecycle.IsPaused || !platform.TryScoreLanding()) return;
            PlatformsPassed++;
            uiManager.UpdateScore(PlatformsPassed);
        }

        private void ValidateConfiguration()
        {
            if (platformManager == null)
            {
                throw new MissingReferenceException("GameManager requires a PlatformManager scene reference.");
            }

            if (uiManager == null)
            {
                throw new MissingReferenceException("GameManager requires a UIManager scene reference.");
            }

            if (cameraFollow == null)
            {
                throw new MissingReferenceException("GameManager requires a CameraFollow2D scene reference.");
            }

            if (deathZoneFollower == null)
            {
                throw new MissingReferenceException("GameManager requires a DeathZoneFollower scene reference.");
            }

            if (playerPrefab == null)
            {
                throw new MissingReferenceException("GameManager requires a Player prefab reference.");
            }

            if (playerPrefab.GetComponent<PlayerController>() == null)
            {
                throw new MissingComponentException("GameManager player prefab reference must point to a prefab with PlayerController.");
            }
        }

        private bool IsRestartPressedThisFrame()
        {
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) return true;
            // Let EventSystem route Submit to the selected action (including Continue/Menu).
            // Otherwise Update order can turn an Enter on Continue into a restart.
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null
                && events.currentSelectedGameObject.GetComponent<UnityEngine.UI.Button>() != null) return false;
            return submitAction != null && submitAction.WasPressedThisFrame();
        }

        public void GoMainMenu()
        {
            RequestTransition(true);
        }

        public void RequestRestartRun() => RequestTransition(false);

        private void RequestTransition(bool toMenu)
        {
            if (transitionPending || revivePending || PlatformServices.Requests.IsBusy
                || Application.isPlaying && transitionFrame == Time.frameCount) return;
            reviveAbandoned = true;
            InvalidateRevive();
            transitionPending = true;
            transitionReady = false;
            transitionToMenu = toMenu;
            transitionFrame = Time.frameCount;
            int version = ++transitionVersion;
            uiManager.SetTransitionPending(true);
            playerController?.ClearTouchMoveInput();
            System.Action<PlatformResult> closed = _ =>
            {
                if (this == null || version != transitionVersion || !transitionPending) return;
                transitionReady = true;
                // Existing EditMode scene tests use a synchronous unavailable service.
                if (!Application.isPlaying) CommitTransition();
            };
            var ads = PlatformServices.Ads;
            if (runState != GameRunState.GameOver || ads == null || !ads.IsAvailable)
                closed(PlatformResult.Unavailable);
            else
            {
                try { ads.ShowInterstitial(closed); }
                catch (System.Exception exception)
                {
                    Debug.LogWarning("Interstitial request failed: " + exception.GetType().Name);
                    closed(PlatformResult.Failed);
                }
            }
        }

        private void LateUpdate()
        {
            // Drain after the SDK callback stack and the input frame have finished.
            if (transitionPending && transitionReady && Time.frameCount > transitionFrame)
                CommitTransition();
        }

        private void CommitTransition()
        {
            if (!transitionPending || !transitionReady) return;
            bool toMenu = transitionToMenu;
            transitionPending = transitionReady = false;
            transitionVersion++;
            uiManager.SetTransitionPending(false);
            if (!toMenu) { ResetRunCore(); return; }
            PlatformServices.Lifecycle.GameplayActive = false;
            PlatformServices.Lifecycle.Set(PauseReason.Manual, false);
            SceneManager.LoadScene("MainMenuScene");
        }

        public void Pause()
        {
            if (transitionPending || PlatformServices.Requests.IsBusy || runState != GameRunState.Playing) return;
            PlatformServices.Lifecycle.Set(PauseReason.Manual, true);
            uiManager.ShowPause();
        }

        public void Resume()
        {
            if (transitionPending || PlatformServices.Requests.IsBusy) return;
            PlatformServices.Lifecycle.Set(PauseReason.Manual, false);
            uiManager.HidePause();
        }
    }
}
