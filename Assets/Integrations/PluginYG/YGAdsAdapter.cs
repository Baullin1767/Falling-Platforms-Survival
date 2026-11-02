using System;
using System.Collections;
using System.Runtime.InteropServices;
using FallingPlatformsSurvival.Platform;
using UnityEngine;
using YG;

namespace FallingPlatformsSurvival.Integrations
{
    // Official v1.02 events have no request ID. Use the same initialized SDK with
    // tagged callbacks instead of attributing a late global event to a new request.
    public sealed class YGAdsAdapter : MonoBehaviour, IAdsService
    {
        private InterstitialSession session;
        private IntegrationSettings settings;
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void FPS_Interstitial(int request);
#endif
        [Serializable] private sealed class Response { public int request; public string state; public bool shown; }
        private void Start()
        {
            settings = IntegrationSettings.Current;
            session = new InterstitialSession(PlatformServices.Requests, PlatformServices.Lifecycle,
                () => Time.realtimeSinceStartupAsDouble, settings != null ? settings.firstInterstitialDelay : 60,
                settings != null ? settings.interstitialInterval : 60);
            PlatformServices.Ads = this;
        }
        public bool IsAvailable
        {
            get
            {
#if UNITY_EDITOR || UNITY_WEBGL
                return session != null && session.CanRequest && settings != null && settings.interstitialEnabled
                    && YG2.isSDKEnabled && !YG2.nowAdsShow && !YG2.isPauseGame && YG2.isFocusWindowGame
                    && YG2.isTimerAdvCompleted;
#else
                return false;
#endif
            }
        }
        public void ShowInterstitial(Action<PlatformResult> closed)
        {
            if (session == null) { closed?.Invoke(PlatformResult.Unavailable); return; }
            session.Show(IsAvailable, Dispatch, closed);
        }
        public void SuppressAfterRewarded() => session?.SuppressAfterRewarded();
        private void Dispatch(int request)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            FPS_Interstitial(request);
#elif UNITY_EDITOR
            if (!YG2.infoYG.Simulation.enableInterAdv) { session.Closed(request, false); return; }
            StartCoroutine(Simulate(request));
#else
            session.Closed(request, false);
#endif
        }
#if UNITY_EDITOR
        private IEnumerator Simulate(int request)
        {
            // Preserve configured timing without the vendor's error-then-open bug.
            var simulation = YG2.infoYG.Simulation;
            yield return new WaitForSecondsRealtime(Mathf.Max(0, simulation.loadAdv));
            if (simulation.testFailAds) { session.Failed(request); yield break; }
            session.Opened(request);
            yield return new WaitForSecondsRealtime(Mathf.Max(0, simulation.durationAdv));
            if (session.Closed(request, true)) YG.Insides.YGInsides.SetTimerInterAdv();
        }
#endif
        // SendMessage on the persistent YG Foundation object, never on a scene UI.
        public void InterstitialResponse(string json)
        {
            var value = JsonUtility.FromJson<Response>(json);
            if (value == null || session == null) return;
            if (value.state == "open") session.Opened(value.request);
            else if (value.state == "close")
            {
                if (session.Closed(value.request, value.shown) && value.shown)
                    YG.Insides.YGInsides.SetTimerInterAdv();
            }
            else if (value.state == "error") session.Failed(value.request);
        }
        private void Update() => session?.Tick();
        private void OnDestroy()
        {
            session?.Dispose();
            if (ReferenceEquals(PlatformServices.Ads, this)) PlatformServices.Ads = null;
        }
    }
}
