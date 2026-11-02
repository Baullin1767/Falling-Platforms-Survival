using FallingPlatformsSurvival.Platform;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace FallingPlatformsSurvival.Tests
{
    public sealed class LocalProfileStorageTests
    {
        private bool hadProfile, hadLegacy;
        private string originalProfile;
        private int originalLegacy;

        [SetUp]
        public void SetUp()
        {
            hadProfile = PlayerPrefs.HasKey(LocalProfileStorage.Key);
            originalProfile = PlayerPrefs.GetString(LocalProfileStorage.Key);
            hadLegacy = PlayerPrefs.HasKey("selected_skin_index");
            originalLegacy = PlayerPrefs.GetInt("selected_skin_index");
            PlayerPrefs.DeleteKey(LocalProfileStorage.Key);
            PlayerPrefs.DeleteKey("selected_skin_index");
        }

        [TearDown]
        public void TearDown()
        {
            if (hadProfile) PlayerPrefs.SetString(LocalProfileStorage.Key, originalProfile);
            else PlayerPrefs.DeleteKey(LocalProfileStorage.Key);
            if (hadLegacy) PlayerPrefs.SetInt("selected_skin_index", originalLegacy);
            else PlayerPrefs.DeleteKey("selected_skin_index");
            PlayerPrefs.Save();
        }

        [Test]
        public void NewProfileStartsImmediatelyAndChangesSurviveReload()
        {
            var profile = new ProfileService();
            LocalProfileStorage.Load(profile);
            Assert.That(profile.State, Is.EqualTo(ProfileState.Ready));
            Assert.That(PlayerPrefs.HasKey(LocalProfileStorage.Key), Is.False);
            profile.SelectSkin("red", true);
            profile.RecordBest(12345);
            var reloaded = new ProfileService();
            LocalProfileStorage.Load(reloaded);
            Assert.That(reloaded.Snapshot.selectedSkinId, Is.EqualTo("red"));
            Assert.That(reloaded.Snapshot.bestSurvivalMilliseconds, Is.EqualTo(12345));
        }

        [Test]
        public void LegacySelectionMigratesWithoutWritingOnLoad()
        {
            PlayerPrefs.SetInt("selected_skin_index", 2);
            var profile = new ProfileService();
            LocalProfileStorage.Load(profile);
            Assert.That(profile.Snapshot.selectedSkinId, Is.EqualTo("blue"));
            Assert.That(PlayerPrefs.HasKey(LocalProfileStorage.Key), Is.False);
        }

        [Test]
        public void CorruptProfileRemainsIntactAndDoesNotBlockStart()
        {
            PlayerPrefs.SetString(LocalProfileStorage.Key, "broken json");
            LogAssert.Expect(LogType.Warning, "Local profile could not be read; saving is disabled for this session.");
            var profile = new ProfileService();
            LocalProfileStorage.Load(profile);
            Assert.That(profile.State, Is.EqualTo(ProfileState.Offline));
            Assert.That(profile.RecordBest(1000), Is.False);
            Assert.That(PlayerPrefs.GetString(LocalProfileStorage.Key), Is.EqualTo("broken json"));
        }
    }
}
