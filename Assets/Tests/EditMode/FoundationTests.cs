using FallingPlatformsSurvival.Platform;
using NUnit.Framework;
using UIModule.Data.ScriptableObjects;
using UIModule.UI.Shop;
using UnityEngine;
using System.Collections.Generic;

namespace FallingPlatformsSurvival.Tests
{
    public sealed class FoundationTests
    {
        [Test]
        public void LoadingAndOfflineNeverWriteAndLateCloudWins()
        {
            var service = new ProfileService();
            Assert.That(service.GrantSkin("paid"), Is.False);
            service.UseOfflineFallback();
            Assert.That(service.SelectSkin("red", true), Is.False);
            int writes = 0;
            service.Load(new PlayerProfile { selectedSkinId = "blue", bestSurvivalMilliseconds = 4000 }, _ => writes++, 1);
            Assert.That(writes, Is.Zero);
            Assert.That(service.Snapshot.selectedSkinId, Is.EqualTo("blue"));
            Assert.That(service.RecordBest(3000), Is.False);
            Assert.That(service.RecordBest(5000), Is.True);
            Assert.That(writes, Is.EqualTo(1));
        }

        [Test]
        public void LegacyMigrationDoesNotGrantOwnershipOrRewriteCloudSelection()
        {
            var service = new ProfileService();
            service.Load(null, _ => { }, 2);
            Assert.That(service.Snapshot.selectedSkinId, Is.EqualTo("blue"));
            Assert.That(service.Owns("blue"), Is.False);
            service.Load(new PlayerProfile { selectedSkinId = "red" }, _ => { }, 2);
            Assert.That(service.Snapshot.selectedSkinId, Is.EqualTo("red"));
            service.Load(null, _ => { }, 900);
            Assert.That(service.Snapshot.selectedSkinId, Is.EqualTo("default"));
        }

        [Test]
        public void FutureSchemaIsReadOnlyAndSnapshotCannotMutateEntitlements()
        {
            var service = new ProfileService();
            service.Load(new PlayerProfile { schemaVersion = 2 }, _ => Assert.Fail("Must not write"));
            Assert.That(service.CanWrite, Is.False);
            Assert.That(service.GrantSkin("paid"), Is.False);
            service.Load(null, _ => { });
            service.Snapshot.ownedSkinIds.Add("paid");
            Assert.That(service.Owns("paid"), Is.False);
        }

        [Test]
        public void LockedSkinCannotBeRestoredOrSelectedUntilGranted()
        {
            var database = ScriptableObject.CreateInstance<SkinDatabaseSO>();
            try
            {
                database.skins = new List<SkinData> { new SkinData { id = "default" }, new SkinData { id = "paid", unlocked = false } };
                var profile = new ProfileService();
                profile.Load(new PlayerProfile { selectedSkinId = "paid" }, _ => { });
                var service = new SkinService(database, profile);
                service.Initialize();
                Assert.That(service.GetCurrentSkinIndex(), Is.Zero);
                service.SetCurrentSkinIndex(1);
                Assert.That(service.GetCurrentSkinIndex(), Is.Zero);
                profile.GrantSkin("paid");
                service.SetCurrentSkinIndex(1);
                Assert.That(service.GetCurrentSkinIndex(), Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(database); }
        }

        [Test]
        public void ExternalLeasePreservesManualPauseAndFocusBlocksNewRequests()
        {
            var lifecycle = new GameLifecycle { GameplayActive = true };
            var gate = new ExternalRequestGate(lifecycle);
            lifecycle.Set(PauseReason.Manual, true);
            Assert.That(gate.TryAcquire(out var lease), Is.True);
            Assert.That(gate.TryAcquire(out _), Is.False);
            lifecycle.Set(PauseReason.Focus, true);
            lease.Dispose(); lease.Dispose();
            lifecycle.Set(PauseReason.Focus, false);
            Assert.That(lifecycle.Reasons, Is.EqualTo(PauseReason.Manual));
            Assert.That(lifecycle.ShouldReportGameplay, Is.False);
            lifecycle.Set(PauseReason.Manual, false);
            Assert.That(lifecycle.ShouldReportGameplay, Is.True);
            lifecycle.Set(PauseReason.Focus, true);
            Assert.That(gate.TryAcquire(out _), Is.False);
        }
    }
}
