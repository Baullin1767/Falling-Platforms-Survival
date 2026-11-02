using System;
using System.Collections;
using System.Runtime.InteropServices;
using FallingPlatformsSurvival.Platform;
using UnityEngine;
using YG;

namespace FallingPlatformsSurvival.Integrations
{
    public sealed class YGRewardedAdapter : MonoBehaviour, IRewardedService
    {
        private RewardedSession session;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void FPS_Rewarded(int request);
#endif
        [Serializable] private sealed class Response { public int request; public string state; }
        private void Start()
        {
            session = new RewardedSession(PlatformServices.Requests, PlatformServices.Lifecycle,
                () => Time.realtimeSinceStartupAsDouble, () =>
                {
                    var ads = PlatformServices.Ads as YGAdsAdapter;
                    if (ads != null) ads.SuppressAfterRewarded();
                });
            PlatformServices.Rewarded = this;
        }
        public bool IsAvailable
        {
            get
            {
#if RewardedAdv_yg && (UNITY_EDITOR || UNITY_WEBGL)
                var settings = IntegrationSettings.Current;
                return session != null && session.CanRequest && settings != null && settings.rewardedEnabled
                    && YG2.isSDKEnabled && !YG2.nowAdsShow && !YG2.isPauseGame && YG2.isFocusWindowGame
                    && !PlatformServices.Requests.IsBusy && !PlatformServices.Requests.HasInFlightTransport;
#else
                return false;
#endif
            }
        }
        public void ShowRewarded(string placementId, Action reward, Action<PlatformResult> closed)
        {
            if (session == null || placementId != "revive") { closed?.Invoke(PlatformResult.Unavailable); return; }
            session.Show(IsAvailable, Dispatch, reward, closed);
        }
        private void Dispatch(int id)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            FPS_Rewarded(id);
#elif UNITY_EDITOR
            StartCoroutine(Simulate(id));
#else
            session.Failed(id);
#endif
        }
#if UNITY_EDITOR
        private IEnumerator Simulate(int id)
        {
            var simulation = YG2.infoYG.Simulation;
            yield return new WaitForSecondsRealtime(Mathf.Max(0, simulation.loadAdv));
            if (simulation.testFailAds) { session.Failed(id); yield break; }
            session.Opened(id);
            yield return new WaitForSecondsRealtime(Mathf.Max(0, simulation.durationAdv));
            session.Confirm(id);
            yield return null; // Explicitly exercise reward arriving before closure.
            session.Closed(id);
        }
#endif
        public void RewardedResponse(string json)
        {
            var response = JsonUtility.FromJson<Response>(json);
            if (response == null || session == null) return;
            switch (response.state)
            {
                case "open": session.Opened(response.request); break;
                case "reward": session.Confirm(response.request); break;
                case "close": session.Closed(response.request); break;
                case "error": session.Failed(response.request); break;
            }
        }
        private void Update() => session?.Tick();
        private void OnDestroy()
        {
            session?.Dispose();
            if (ReferenceEquals(PlatformServices.Rewarded, this)) PlatformServices.Rewarded = null;
        }
    }
}
