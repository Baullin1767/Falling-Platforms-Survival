using System.Collections;
using System;
using System.Runtime.InteropServices;
using FallingPlatformsSurvival.Platform;
using UnityEngine;
using UnityEngine.SceneManagement;
using YG;

namespace FallingPlatformsSurvival.Integrations
{
    [DefaultExecutionOrder(10000)]
    public sealed class YGFoundationBootstrap : MonoBehaviour, IAuthorizationService
    {
        private static YGFoundationBootstrap instance;
        private bool subscribed, readySent, holdingPause;
        private float previousScale;
        private bool previousAudio, previousCursor;
        private CursorLockMode previousLock;
        private string accountId;
        private float loadDeadline;
        private IDisposable authLease;
        private Action<PlatformResult> authClosed;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int FPS_CloudLoadState();
        [DllImport("__Internal")] private static extern void FPS_Authorize();
#endif
        public bool IsAuthorized
        {
            get
            {
#if Authorization_yg
                return YG2.isSDKEnabled && YG2.player.auth;
#else
                return false;
#endif
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (instance != null) return;
            var owner = new GameObject("YG Foundation");
            DontDestroyOnLoad(owner);
            instance = owner.AddComponent<YGFoundationBootstrap>();
        }
        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            PlatformServices.Authorization = this;
            gameObject.AddComponent<YGAdsAdapter>();
            gameObject.AddComponent<YGRewardedAdapter>();
            gameObject.AddComponent<YGLeaderboardAdapter>();
            gameObject.AddComponent<YGPurchasesAdapter>();
            loadDeadline = Time.realtimeSinceStartup + 12f;
            PlatformServices.Lifecycle.Set(PauseReason.Loading, true);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        private IEnumerator Start()
        {
            // YG resets static event delegates during its own BeforeSceneLoad initialization.
            Subscribe();
            if (YG2.isSDKEnabled) ReceiveProfile();
            while (PlatformServices.Profile.State == ProfileState.Loading && Time.realtimeSinceStartup < loadDeadline)
                yield return null;
            if (PlatformServices.Profile.State == ProfileState.Loading)
            {
                PlatformServices.Profile.UseOfflineFallback();
                Debug.LogWarning("YG profile unavailable: offline session, cloud writes disabled. A later successful load can recover.");
            }
            PlatformServices.Lifecycle.Set(PauseReason.Loading, false);
            yield return null; // Allow scene/UI Start methods to finish before GameReady.
            TryGameReady();
        }
        private void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            YG2.onGetSDKData += ReceiveProfile;
            YG2.onPauseGame += SetPlatformPause;
            YG2.onFocusWindowGame += SetFocus;
            SetPlatformPause(YG2.isPauseGame);
            SetFocus(YG2.isFocusWindowGame);
        }
        private void ReceiveProfile()
        {
            if (!YG2.isSDKEnabled) return;
#if Storage_yg && Authorization_yg
            // An SDK data event can also be emitted by auth; it is not proof of a cloud read.
            if (accountId != null && accountId != YG2.player.id) BeginProfileReload();
            accountId = YG2.player.id;
#if UNITY_WEBGL && !UNITY_EDITOR
            int cloudState = FPS_CloudLoadState();
            if (cloudState != 1)
            {
                if (cloudState < 0)
                {
                    PlatformServices.Profile.UseOfflineFallback();
                    PlatformServices.Lifecycle.Set(PauseReason.Loading, false);
                }
                else if (PlatformServices.Profile.State != ProfileState.Loading) BeginProfileReload();
                return;
            }
#endif
            if (YG2.saves == null) return;
            PlatformServices.Profile.Load(YG2.saves.survivalProfile, SaveProfile,
                PlayerPrefs.GetInt("selected_skin_index", -1));
            PlatformServices.Lifecycle.Set(PauseReason.Loading, false);
#else
            PlatformServices.Profile.UseOfflineFallback();
            PlatformServices.Lifecycle.Set(PauseReason.Loading, false);
#endif
        }
        private static void SaveProfile(PlayerProfile profile)
        {
#if Storage_yg
            if (!YG2.isSDKEnabled || !PlatformServices.Profile.CanWrite) return;
#if UNITY_WEBGL && !UNITY_EDITOR
            if (FPS_CloudLoadState() != 1) return;
#endif
            YG2.saves.survivalProfile = profile;
            YG2.SaveProgress();
#endif
        }
        public static void BeginProfileReload()
        {
            PlatformServices.Profile.WaitForLoad();
            PlatformServices.Lifecycle.Set(PauseReason.Loading, true);
            if (instance != null) instance.loadDeadline = Time.realtimeSinceStartup + 12f;
        }
        public void Request(Action<PlatformResult> closed)
        {
#if Authorization_yg && Storage_yg
            if (!YG2.isSDKEnabled || authLease != null || !PlatformServices.Requests.TryAcquire(out authLease))
            {
                closed?.Invoke(PlatformResult.Unavailable);
                return;
            }
            authClosed = closed;
            BeginProfileReload(); // Revoke writes before the account/dialog can change.
#if UNITY_WEBGL && !UNITY_EDITOR
            FPS_Authorize();
#elif UNITY_EDITOR
            YG2.OpenAuthDialog();
            AuthorizationClosed("completed");
#else
            AuthorizationClosed("failed");
#endif
#else
            closed?.Invoke(PlatformResult.Unavailable);
#endif
        }
        // Called only after the native dialog promise settles, never on an early data event.
        public void AuthorizationClosed(string result)
        {
            if (authLease == null) return;
            authLease.Dispose(); authLease = null;
            var callback = authClosed; authClosed = null;
#if Storage_yg
            BeginProfileReload();
            YG.Insides.YGInsides.LoadProgress();
#endif
            callback?.Invoke(result == "completed" && IsAuthorized ? PlatformResult.Completed : PlatformResult.Cancelled);
        }
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PlatformServices.Lifecycle.GameplayActive = false;
            PlatformServices.Lifecycle.Set(PauseReason.Manual, false);
        }
        private void SetPlatformPause(bool paused) => PlatformServices.Lifecycle.Set(PauseReason.Platform, paused);
        private void SetFocus(bool focused) => PlatformServices.Lifecycle.Set(PauseReason.Focus, !focused);
        private void OnApplicationFocus(bool focused) => PlatformServices.Lifecycle.Set(PauseReason.NativeFocus, !focused);
        private void OnApplicationPause(bool paused) => PlatformServices.Lifecycle.Set(PauseReason.ApplicationSuspended, paused);
        private void TryGameReady()
        {
            if (readySent || !YG2.isSDKEnabled || !PlatformServices.CanStart) return;
            readySent = true;
            YG2.GameReadyAPI();
        }
        private void LateUpdate()
        {
            var lifecycle = PlatformServices.Lifecycle;
            if (PlatformServices.Profile.State == ProfileState.Loading && Time.realtimeSinceStartup >= loadDeadline)
            {
                PlatformServices.Profile.UseOfflineFallback();
                lifecycle.Set(PauseReason.Loading, false);
            }
            if (lifecycle.IsPaused && !holdingPause)
            {
                previousScale = Time.timeScale; previousAudio = AudioListener.pause;
                previousCursor = Cursor.visible; previousLock = Cursor.lockState;
                holdingPause = true;
            }
            if (holdingPause)
            {
                Time.timeScale = lifecycle.IsPaused ? 0 : previousScale;
                AudioListener.pause = lifecycle.IsPaused || previousAudio;
                Cursor.visible = lifecycle.IsPaused || previousCursor;
                Cursor.lockState = lifecycle.IsPaused ? CursorLockMode.None : previousLock;
                if (!lifecycle.IsPaused) holdingPause = false;
            }
            if (!YG2.isSDKEnabled) return;
            // YG PauseGame(false) may auto-resume its remembered gameplay; reconcile every frame.
            if (lifecycle.ShouldReportGameplay) YG2.GameplayStart(); else YG2.GameplayStop();
            TryGameReady();
        }
        private void OnDestroy()
        {
            if (instance != this) return;
            authLease?.Dispose();
            PlatformServices.Authorization = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            YG2.onGetSDKData -= ReceiveProfile;
            YG2.onPauseGame -= SetPlatformPause;
            YG2.onFocusWindowGame -= SetFocus;
            if (holdingPause) { Time.timeScale = previousScale; AudioListener.pause = previousAudio; Cursor.visible = previousCursor; Cursor.lockState = previousLock; }
            instance = null;
        }
    }
}
