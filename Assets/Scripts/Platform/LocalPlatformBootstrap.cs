using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FallingPlatformsSurvival.Platform
{
    public static class LocalProfileStorage
    {
        public const string Key = "survival_profile_v1";

        public static void Load(ProfileService profile)
        {
            PlayerProfile saved = null;
            try
            {
                if (PlayerPrefs.HasKey(Key))
                {
                    saved = JsonUtility.FromJson<PlayerProfile>(PlayerPrefs.GetString(Key));
                    if (saved == null) throw new ArgumentException("Empty profile");
                }
            }
            catch (Exception)
            {
                // Preserve the damaged value for recovery instead of silently overwriting it.
                profile.UseOfflineFallback();
                Debug.LogWarning("Local profile could not be read; saving is disabled for this session.");
                return;
            }
            profile.Load(saved, Save, PlayerPrefs.GetInt("selected_skin_index", -1));
        }

        private static void Save(PlayerProfile profile)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(profile));
            PlayerPrefs.Save();
        }
    }

    [DefaultExecutionOrder(10000)]
    public sealed class LocalPlatformBootstrap : MonoBehaviour
    {
        private bool holdingPause;
        private float previousScale;
        private bool previousAudio, previousCursor;
        private CursorLockMode previousLock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            LocalProfileStorage.Load(PlatformServices.Profile);
            var owner = new GameObject("Local Platform");
            DontDestroyOnLoad(owner);
            owner.AddComponent<LocalPlatformBootstrap>();
        }

        private void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PlatformServices.Lifecycle.GameplayActive = false;
            PlatformServices.Lifecycle.Set(PauseReason.Manual, false);
        }

        private void OnApplicationFocus(bool focused) => PlatformServices.Lifecycle.Set(PauseReason.NativeFocus, !focused);
        private void OnApplicationPause(bool paused) => PlatformServices.Lifecycle.Set(PauseReason.ApplicationSuspended, paused);

        private void LateUpdate()
        {
            bool paused = PlatformServices.Lifecycle.IsPaused;
            if (paused && !holdingPause)
            {
                previousScale = Time.timeScale;
                previousAudio = AudioListener.pause;
                previousCursor = Cursor.visible;
                previousLock = Cursor.lockState;
                holdingPause = true;
            }
            if (!holdingPause) return;
            Time.timeScale = paused ? 0 : previousScale;
            AudioListener.pause = paused || previousAudio;
            Cursor.visible = paused || previousCursor;
            Cursor.lockState = paused ? CursorLockMode.None : previousLock;
            if (!paused) holdingPause = false;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (!holdingPause) return;
            Time.timeScale = previousScale;
            AudioListener.pause = previousAudio;
            Cursor.visible = previousCursor;
            Cursor.lockState = previousLock;
        }
    }
}
