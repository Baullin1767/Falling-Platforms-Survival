using System;
using UIModule.Data.ScriptableObjects;
using UnityEngine;

namespace FallingPlatformsSurvival.Platform
{
    [CreateAssetMenu(menuName = "Falling Platforms/Platform Integration")]
    public sealed class IntegrationSettings : ScriptableObject
    {
        public bool interstitialEnabled = true;
        [Min(0)] public float interstitialInterval = 60;
        [Min(0)] public float firstInterstitialDelay = 60;
        public bool rewardedEnabled = true;
        [Tooltip("Numeric leaderboard, descending; unique platforms landed on, no decimal offset.")]
        public string leaderboardName = "platforms_passed";
        public SkinDatabaseSO skinDatabase;
        public static IntegrationSettings Current => Resources.Load<IntegrationSettings>("PlatformIntegration");

        public string SkinForProduct(string productId)
        {
            if (string.IsNullOrWhiteSpace(productId) || !ValidateSkinCatalog()) return null;
            string found = null;
            foreach (var skin in skinDatabase.skins)
            {
                if (skin == null || skin.unlocked || skin.productId != productId) continue;
                if (found != null || string.IsNullOrEmpty(skin.id)) return null;
                found = skin.id;
            }
            return found;
        }

        public bool ValidateSkinCatalog()
        {
            if (skinDatabase == null || skinDatabase.skins == null) return false;
            var ids = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            var products = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
            bool fallback = false;
            foreach (var skin in skinDatabase.skins)
            {
                if (skin == null || string.IsNullOrWhiteSpace(skin.id) || skin.id != skin.id.Trim() || !ids.Add(skin.id)) return false;
                if (skin.unlocked)
                {
                    if (!string.IsNullOrEmpty(skin.productId)) return false;
                    if (skin.id == "default") fallback = true;
                }
                else if (string.IsNullOrWhiteSpace(skin.productId) || skin.productId != skin.productId.Trim() || !products.Add(skin.productId)) return false;
            }
            return fallback;
        }
    }

    // Captures a single terminal result and reward, even if SDK events are duplicated.
    public sealed class RewardDecision
    {
        public bool Rewarded { get; private set; }
        public bool Closed { get; private set; }
        public void Confirm() { if (!Closed) Rewarded = true; }
        public bool Complete(PlatformResult result)
        {
            if (Closed) return false;
            Closed = true;
            return Rewarded && result == PlatformResult.Completed;
        }
    }
}
