using NUnit.Framework;
using UnityEngine;
using FallingPlatformsSurvival.Platform;

namespace FallingPlatformsSurvival.Tests
{
    public sealed class PlatformScoreTests
    {
        [Test]
        public void LandingScoresOnceUntilPooledPlatformIsActivatedAgain()
        {
            var go = new GameObject("Score platform");
            try
            {
                var platform = go.AddComponent<PlatformBehaviour>();
                platform.Activate(Vector2.zero, Vector2.one, 1, 1);
                Assert.That(platform.TryScoreLanding(), Is.True);
                Assert.That(platform.TryScoreLanding(), Is.False);
                platform.Activate(Vector2.up, Vector2.one, 1, 1);
                Assert.That(platform.TryScoreLanding(), Is.True);
                go.SetActive(false);
                Assert.That(platform.TryScoreLanding(), Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void PlatformRecordIsIndependentOfLegacyTimeAndPreservesSkins()
        {
            PlayerProfile saved = null;
            var profile = new ProfileService();
            profile.Load(new PlayerProfile { bestSurvivalMilliseconds = 60000, selectedSkinId = "red" }, p => saved = p);
            Assert.That(profile.Snapshot.bestPlatformsPassed, Is.Zero);
            Assert.That(profile.RecordBestPlatforms(3), Is.True);
            Assert.That(profile.RecordBestPlatforms(2), Is.False);
            Assert.That(profile.RecordBestPlatforms(-1), Is.False);
            Assert.That(saved.bestPlatformsPassed, Is.EqualTo(3));
            Assert.That(saved.bestSurvivalMilliseconds, Is.EqualTo(60000));
            Assert.That(saved.selectedSkinId, Is.EqualTo("red"));
        }
    }
}
