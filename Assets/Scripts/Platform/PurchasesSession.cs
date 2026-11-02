using System;
using System.Collections.Generic;

namespace FallingPlatformsSurvival.Platform
{
    public enum PurchasesState { Waiting, Restoring, Ready, Busy, Checking, Unavailable }
    public interface IPurchasesStatus
    {
        event Action Changed;
        PurchasesState State { get; }
        int ScopeGeneration { get; }
    }
    [Serializable] public sealed class PaymentRequest
    {
        public int request, generation;
        public string identity, action, product;
        public bool authorized;
    }
    [Serializable] public sealed class PaymentReply
    {
        public int request, generation;
        public string identity, action, product;
        public bool authorized, ok, cancelled, uncertain, catalogUnavailable;
        public ProductInfo[] products;
        public string[] owned;
    }

    // Single native request, tagged scope, immutable catalog copies, permanent set grants.
    // A timeout reports uncertainty but never proves a payment window has closed.
    public sealed class PurchasesSession : IPurchasesService, IPurchasesStatus
    {
        private readonly IntegrationSettings settings;
        private readonly ProfileService profile;
        private readonly ExternalRequestGate gate;
        private readonly Func<double> clock;
        private readonly Action<PaymentRequest> dispatch;
        private readonly List<Action<PlatformResult, IReadOnlyList<ProductInfo>>> catalogCallbacks = new();
        private readonly List<ProductInfo> catalog = new();
        private PaymentRequest active;
        private IDisposable lease, transport;
        private Action<PlatformResult> closed;
        private double deadline, nextRetry;
        private int serial;
        private bool ready, restored, uncertain;
        public string Identity { get; private set; } = "";
        public bool Authorized { get; private set; }
        public int ScopeGeneration { get; private set; }
        public PurchasesState State { get; private set; } = PurchasesState.Waiting;
        public event Action Changed;
        public event Action<string> PurchaseDelivered;
        public PurchasesSession(IntegrationSettings config, ProfileService persistence, ExternalRequestGate requests, Func<double> now, Action<PaymentRequest> send)
        { settings = config; profile = persistence; gate = requests; clock = now; dispatch = send; }
        private static void Safe(Action action) { try { action?.Invoke(); } catch (Exception) { UnityEngine.Debug.LogWarning("Payment observer failed; receipt retained."); } }
        private void Notify()
        { if (Changed != null) foreach (Action handler in Changed.GetInvocationList()) Safe(handler); }
        private void SetState(PurchasesState value) { if (State == value) return; State = value; Notify(); }
        public void SetContext(string identity, bool enabled, bool authorized)
        {
            identity ??= "";
            if (Identity == identity && ready == enabled && Authorized == authorized) return;
            Identity = identity; ready = enabled; Authorized = authorized; ScopeGeneration++;
            restored = false; catalog.Clear(); nextRetry = 0;
            // Old native requests retain their guard until terminal. Their results cannot grant.
            FlushCatalog(PlatformResult.Unavailable);
            SetState(active != null ? PurchasesState.Checking : ready ? PurchasesState.Restoring : PurchasesState.Waiting);
        }
        private bool Ready => ready && profile.CanWrite && settings != null && settings.ValidateSkinCatalog();
        public void Tick()
        {
            if (active != null)
            {
                if (clock() >= deadline && State != PurchasesState.Checking)
                { uncertain |= active.action == "buy"; SetState(PurchasesState.Checking); FlushCatalog(PlatformResult.Failed); }
                return;
            }
            if (Ready && !restored && clock() >= nextRetry && !gate.IsBusy && !gate.HasInFlightTransport) Restore();
        }
        public void Restore()
        {
            if (!Ready || active != null || gate.IsBusy || gate.HasInFlightTransport) return;
            Begin("restore", "");
        }
        public void LoadCatalog(Action<PlatformResult, IReadOnlyList<ProductInfo>> callback)
        {
            if (!Ready) { Safe(() => callback?.Invoke(PlatformResult.Unavailable, Array.Empty<ProductInfo>())); return; }
            if (State == PurchasesState.Checking)
            { Safe(() => callback?.Invoke(PlatformResult.Failed, Array.Empty<ProductInfo>())); return; }
            if (active == null && catalog.Count > 0 && restored)
            { Safe(() => callback?.Invoke(PlatformResult.Completed, Copies())); return; }
            catalogCallbacks.Add(callback);
            if (active == null) Restore();
        }
        public void Buy(string productId, Action<PlatformResult> callback)
        {
            string skin = settings != null ? settings.SkinForProduct(productId) : null;
            if (!Ready || !restored || uncertain || active != null || skin == null || profile.Owns(skin)
                || !catalog.Exists(p => p.ProductId == productId) || !gate.TryAcquire(out lease))
            { Safe(() => callback?.Invoke(PlatformResult.Unavailable)); return; }
            closed = callback; transport = gate.TrackTransport();
            Begin("buy", productId);
        }
        private void Begin(string action, string product)
        {
            if (action == "restore") restored = false;
            active = new PaymentRequest { request = ++serial, generation = ScopeGeneration, identity = Identity, authorized = Authorized, action = action, product = product };
            deadline = clock() + 45; SetState(action == "buy" ? PurchasesState.Busy : PurchasesState.Restoring);
            var sent = active;
            try { dispatch(sent); }
            catch (Exception)
            {
                // A bridge may throw after dispatching. Keep its guard until a genuine terminal.
                uncertain = true; SetState(PurchasesState.Checking); FlushCatalog(PlatformResult.Failed);
            }
        }
        public void Complete(PaymentReply reply)
        {
            var request = active;
            if (reply == null || request == null || reply.request != request.request || reply.generation != request.generation
                || reply.identity != request.identity || reply.authorized != request.authorized || reply.action != request.action || reply.product != request.product) return;
            bool valid = Ready && ScopeGeneration == request.generation && Identity == request.identity && Authorized == request.authorized;
            var result = PlatformResult.Failed;
            bool catalogValid = true;
            var callback = closed; closed = null;
            try
            {
                if (valid && reply.ok)
                {
                    // Receipt restoration is independent of catalog availability/validation.
                    var next = new List<ProductInfo>(); var ids = new HashSet<string>(StringComparer.Ordinal);
                    if (request.action == "restore")
                    {
                        catalogValid = !reply.catalogUnavailable && reply.products != null;
                        foreach (var item in reply.products ?? Array.Empty<ProductInfo>())
                        {
                            if (item == null || string.IsNullOrWhiteSpace(item.ProductId) || !ids.Add(item.ProductId)) { catalogValid = false; continue; }
                            if (settings.SkinForProduct(item.ProductId) == null) continue;
                            if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Price) || string.IsNullOrWhiteSpace(item.CurrencyCode)) { catalogValid = false; continue; }
                            next.Add(Copy(item));
                        }
                        if (next.Count == 0) catalogValid = false;
                    }
                    if (reply.owned == null || (request.action == "buy" && (reply.owned.Length != 1 || reply.owned[0] != request.product))) throw new InvalidOperationException();
                    bool any = false;
                    foreach (string product in new HashSet<string>(reply.owned))
                    {
                        // Context is checked again because a profile observer can invalidate it.
                        if (!Ready || ScopeGeneration != request.generation) throw new InvalidOperationException();
                        string skin = settings.SkinForProduct(product);
                        if (skin == null) continue; // Unknown permanent receipts remain on platform.
                        bool already = profile.Owns(skin);
                        if (!profile.GrantSkin(skin)) throw new InvalidOperationException();
                        any = true;
                        if (!Ready || ScopeGeneration != request.generation) throw new InvalidOperationException();
                        if (!already && PurchaseDelivered != null)
                            foreach (Action<string> handler in PurchaseDelivered.GetInvocationList()) Safe(() => handler(product));
                    }
                    if (!Ready || ScopeGeneration != request.generation) throw new InvalidOperationException();
                    if (any) profile.SaveCurrent(); // Retry memory-only grants after a prior failed save.
                    if (!Ready || ScopeGeneration != request.generation) throw new InvalidOperationException();
                    if (request.action == "restore")
                    { catalog.Clear(); if (catalogValid) catalog.AddRange(next); restored = catalogValid; uncertain = false; if (!catalogValid) nextRetry = clock() + 30; }
                    result = PlatformResult.Completed;
                }
                else if (valid && reply.cancelled) result = PlatformResult.Cancelled;
            }
            catch (Exception) { result = PlatformResult.Failed; }
            finally
            {
                active = null;
                // Only a tagged native terminal enters here. Subscriber/save errors cannot leak a lease.
                try { lease?.Dispose(); } finally { lease = null; transport?.Dispose(); transport = null; }
                if (request.action == "buy" || result != PlatformResult.Completed)
                { restored = false; nextRetry = clock() + (result == PlatformResult.Completed ? 0 : 5); }
                uncertain |= reply.uncertain;
                if (uncertain) { restored = false; nextRetry = clock(); }
                SetState(!Ready ? PurchasesState.Waiting : uncertain ? PurchasesState.Checking : result == PlatformResult.Completed && catalogValid ? PurchasesState.Ready : PurchasesState.Unavailable);
                FlushCatalog(catalogValid ? result : PlatformResult.Failed);
                Safe(() => callback?.Invoke(result));
            }
        }
        private static ProductInfo Copy(ProductInfo p) => new ProductInfo { ProductId = p.ProductId, Title = p.Title, Price = p.Price, CurrencyCode = p.CurrencyCode, CurrencyImageUrl = p.CurrencyImageUrl };
        private IReadOnlyList<ProductInfo> Copies() => catalog.ConvertAll(Copy);
        private void FlushCatalog(PlatformResult result)
        {
            var callbacks = catalogCallbacks.ToArray(); catalogCallbacks.Clear();
            foreach (var callback in callbacks) Safe(() => callback?.Invoke(result, result == PlatformResult.Completed ? Copies() : Array.Empty<ProductInfo>()));
        }
    }
}
