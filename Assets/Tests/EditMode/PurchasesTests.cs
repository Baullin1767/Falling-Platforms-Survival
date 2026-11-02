using System;
using System.Collections.Generic;
using FallingPlatformsSurvival.Platform;
using NUnit.Framework;
using UIModule.Data.ScriptableObjects;
using UIModule.UI.Shop;
using UnityEngine;

namespace FallingPlatformsSurvival.Tests
{
    public sealed class PurchasesTests
    {
        private IntegrationSettings settings;
        private SkinDatabaseSO database;
        private ProfileService profile;
        private ExternalRequestGate gate;
        private PurchasesSession session;
        private readonly List<PaymentRequest> sent = new();
        private double now;
        private int saves;
        private bool failSave;
        [SetUp] public void Setup()
        {
            settings = ScriptableObject.CreateInstance<IntegrationSettings>(); database = ScriptableObject.CreateInstance<SkinDatabaseSO>(); settings.skinDatabase = database;
            database.skins = new List<SkinData> { new() { id = "default" }, new() { id = "gold", productId = "skin_gold", unlocked = false }, new() { id = "violet", productId = "skin_violet", unlocked = false } };
            sent.Clear(); now = 0; saves = 0; failSave = false;
            profile = new ProfileService(); profile.Load(null, _ => { if (failSave) throw new InvalidOperationException(); saves++; });
            gate = new ExternalRequestGate(new GameLifecycle());
            session = new PurchasesSession(settings, profile, gate, () => now, r => sent.Add(r)); session.SetContext("A", true, true);
        }
        [TearDown] public void TearDown() { UnityEngine.Object.DestroyImmediate(settings); UnityEngine.Object.DestroyImmediate(database); }
        private PaymentReply Reply(bool ok = true, params string[] owned)
        {
            var r = sent[sent.Count - 1];
            return new PaymentReply { request = r.request, generation = r.generation, identity = r.identity, authorized = r.authorized, product = r.product, action = r.action, ok = ok, owned = owned,
                products = new[] { new ProductInfo { ProductId = "skin_gold", Title = "Localized gold", Price = "123 TEST", CurrencyCode = "TEST" } } };
        }
        private void Ready() { session.Restore(); session.Complete(Reply()); }
        [Test] public void RestoreBeforeShopGrantsPermanentSetAndPersists()
        {
            session.Tick(); var reply = Reply(true, "skin_gold", "skin_gold", "unknown"); session.Complete(reply); session.Complete(reply);
            Assert.That(profile.Snapshot.ownedSkinIds, Is.EquivalentTo(new[] { "gold" })); Assert.That(saves, Is.GreaterThan(0)); Assert.That(session.State, Is.EqualTo(PurchasesState.Ready));
        }
        [Test] public void CatalogCopiesAndConcurrentLoadsDoNotOverwriteAvailability()
        {
            int callbacks = 0; session.LoadCatalog((r, p) => { callbacks++; p[0].ProductId = "corrupted"; }); session.LoadCatalog((r, p) => { callbacks++; Assert.That(p[0].ProductId, Is.EqualTo("skin_gold")); });
            Assert.That(sent.Count, Is.EqualTo(1)); session.Complete(Reply()); Assert.That(callbacks, Is.EqualTo(2));
            session.Buy("skin_gold", null); Assert.That(gate.IsBusy, Is.True);
        }
        [Test] public void BuyBlocksDoubleClickAndTimeoutRetainsBothGuards()
        {
            Ready(); session.Buy("skin_gold", null); int calls = sent.Count; session.Buy("skin_gold", null);
            now = 100; session.Tick(); Assert.That(sent.Count, Is.EqualTo(calls)); Assert.That(session.State, Is.EqualTo(PurchasesState.Checking));
            Assert.That(gate.IsBusy && gate.HasInFlightTransport, Is.True); Assert.That(gate.TryAcquire(out _), Is.False);
            session.Complete(Reply(true, "skin_gold")); Assert.That(gate.IsBusy || gate.HasInFlightTransport, Is.False);
        }
        [Test] public void CancelAndFailedNeverGrant()
        {
            Ready(); session.Buy("skin_gold", null); var reply = Reply(false, "skin_gold"); reply.cancelled = true; session.Complete(reply);
            Assert.That(profile.Owns("gold"), Is.False); Assert.That(gate.IsBusy || gate.HasInFlightTransport, Is.False);
        }
        [Test] public void ThrowingPersistenceAndObserverCannotLeakTerminalGuardsAndRecoveryRetriesSave()
        {
            Ready(); session.PurchaseDelivered += _ => throw new InvalidOperationException(); session.Changed += () => throw new InvalidOperationException();
            session.Buy("skin_gold", _ => throw new InvalidOperationException()); failSave = true; session.Complete(Reply(true, "skin_gold"));
            Assert.That(gate.IsBusy || gate.HasInFlightTransport, Is.False); failSave = false; now = 10; session.Restore(); session.Complete(Reply(true, "skin_gold"));
            Assert.That(saves, Is.GreaterThan(0)); Assert.That(profile.Owns("gold"), Is.True);
        }
        [Test] public void IdentityChangeRejectsOldSuccessButReleasesOnlyItsTerminal()
        {
            Ready(); session.Buy("skin_gold", null); var old = Reply(true, "skin_gold"); session.SetContext("B", false, true);
            profile.WaitForLoad(); profile.Load(null, _ => saves++); session.SetContext("B", true, true);
            Assert.That(gate.IsBusy, Is.True); session.Complete(old); Assert.That(profile.Owns("gold"), Is.False); Assert.That(gate.IsBusy, Is.False);
        }
        [Test] public void BadTagCannotReleasePaymentAndOldCatalogCannotClearNewOne()
        {
            session.Restore(); var old = Reply(); session.Complete(old); session.Buy("skin_gold", null);
            session.Complete(old); Assert.That(gate.IsBusy, Is.True);
            var wrong = Reply(true, "skin_gold"); wrong.identity = "foreign"; session.Complete(wrong); Assert.That(gate.IsBusy, Is.True);
            session.Complete(Reply(true, "skin_gold")); Assert.That(gate.IsBusy, Is.False);
        }
        [Test] public void DuplicateSdkCatalogIsRejectedAndNoBuyCanOpen()
        {
            session.Restore(); var r = Reply(); r.products = new[] { r.products[0], r.products[0] }; session.Complete(r); session.Buy("skin_gold", null);
            Assert.That(session.State, Is.EqualTo(PurchasesState.Unavailable)); Assert.That(gate.IsBusy, Is.False);
        }
        [Test] public void ExplicitRefreshWaitsForNewCatalogAndCheckingConsumersFinishImmediately()
        {
            Ready(); session.Restore(); bool done = false; string title = null;
            session.LoadCatalog((r, p) => { done = true; title = p.Count > 0 ? p[0].Title : ""; }); Assert.That(done, Is.False);
            var reply = Reply(); reply.products[0].Title = "New localized name"; session.Complete(reply); Assert.That(title, Is.EqualTo("New localized name"));
            session.Restore(); now = 100; session.Tick(); bool ended = false;
            session.LoadCatalog((r, p) => { ended = true; Assert.That(r, Is.EqualTo(PlatformResult.Failed)); }); Assert.That(ended, Is.True);
        }
        [TestCase(true)] [TestCase(false)] public void ReceiptRecoveryDoesNotDependOnCatalogOrPrice(bool unavailable)
        {
            session.Restore(); var reply = Reply(true, "skin_gold"); reply.catalogUnavailable = unavailable;
            if (!unavailable) reply.products[0].Price = "";
            session.Complete(reply); Assert.That(profile.Owns("gold"), Is.True); Assert.That(saves, Is.GreaterThan(0));
            Assert.That(session.State, Is.EqualTo(PurchasesState.Unavailable)); session.Buy("skin_gold", null); Assert.That(gate.IsBusy, Is.False);
        }
        [Test] public void EmptySdkCatalogIsUnavailableButStillRestoresEntitlement()
        {
            session.Restore(); var reply = Reply(true, "skin_gold"); reply.products = Array.Empty<ProductInfo>(); session.Complete(reply);
            Assert.That(profile.Owns("gold"), Is.True); Assert.That(session.State, Is.EqualTo(PurchasesState.Unavailable));
        }
        [Test] public void ProfileObserverChangingScopeStopsRemainingGrants()
        {
            session.Restore(); profile.Changed += () => session.SetContext("B", false, true);
            session.Complete(Reply(true, "skin_gold", "skin_violet"));
            Assert.That(profile.Owns("gold"), Is.True); Assert.That(profile.Owns("violet"), Is.False); Assert.That(session.State, Is.EqualTo(PurchasesState.Waiting));
        }
        [TestCase("product")] [TestCase("skin")] [TestCase("null")] [TestCase("free")] [TestCase("fallback")] [TestCase("blank")]
        public void InvalidMappingDisablesPurchases(string defect)
        {
            if (defect == "product") database.skins[2].productId = "skin_gold";
            if (defect == "skin") database.skins[2].id = "gold";
            if (defect == "null") database.skins.Add(null);
            if (defect == "free") database.skins[1].unlocked = true;
            if (defect == "fallback") database.skins[0].unlocked = false;
            if (defect == "blank") database.skins[1].productId = " ";
            Assert.That(settings.SkinForProduct("skin_gold"), Is.Null); session.Restore(); Assert.That(sent, Is.Empty);
        }
        [Test] public void LockedSavedAndDirectIndexCannotSelectPremiumAndReorderKeepsIdentity()
        {
            profile.Load(new PlayerProfile { selectedSkinId = "gold" }, _ => saves++);
            var skins = new SkinService(database, profile); skins.Initialize(); Assert.That(skins.GetCurrentSkin().id, Is.EqualTo("default"));
            skins.SetCurrentSkinIndex(1); Assert.That(skins.GetCurrentSkin().id, Is.EqualTo("default"));
            profile.GrantSkin("gold"); skins.SetCurrentSkinIndex(1); database.skins.Reverse(); skins.Initialize(); Assert.That(skins.GetCurrentSkin().id, Is.EqualTo("gold"));
        }
        [Test] public void ProfileLoadingNeverDispatchesOrWritesAndOwnItemNeverBuysAgain()
        {
            profile.WaitForLoad(); session.SetContext("A", false, true); session.Tick(); session.Buy("skin_gold", null); Assert.That(sent, Is.Empty);
            profile.Load(new PlayerProfile { ownedSkinIds = new List<string> { "gold" } }, _ => saves++); session.SetContext("A", true, true); Ready(); int count = sent.Count; session.Buy("skin_gold", null); Assert.That(sent.Count, Is.EqualTo(count));
        }
    }
}
