// Run with final index.html to verify the installed bridge as well as native semantics.
const fs = require('node:fs'), vm = require('node:vm'), assert = require('node:assert/strict');
const source = fs.readFileSync('Assets/Integrations/PluginYG/Purchases.js.txt', 'utf8').replace(/\r\n/g, '\n');
let code = source;
if (process.argv[2]) {
  const html = fs.readFileSync(process.argv[2], 'utf8').replace(/\r\n/g, '\n');
  assert(html.includes(source), 'Exact current purchase bridge in final build');
  assert(html.includes('function InitPayments(sendback) { return FPS_InitPayments(sendback); }'));
  assert(!html.includes('payments.getCatalog()\n                    .then(products'), 'Unsafe vendor startup removed');
}
const product = { id: 'skin_gold', title: 'Золотой', price: '17 TEST', priceCurrencyCode: 'TEST', getPriceCurrencyImage: () => 'currency.png' };
function fixture(overrides = {}) {
  const messages = [], timers = [], calls = [], receipts = [];
  let identity = 'A', auth = true;
  const service = { getCatalog: async () => [product], getPurchases: async () => receipts,
    purchase: async data => { calls.push(data); const p = { productID: data.id, purchaseToken: 'opaque' }; receipts.push(p); return p; },
    consumePurchase: () => assert.fail('Permanent receipts must never be consumed'), ...overrides };
  const context = vm.createContext({ NO_DATA: 'NO_DATA', payments: null, paymentsData: null,
    ysdk: { getPayments: async () => service, environment: { i18n: { lang: 'ru' } } },
    player: { getUniqueID: () => identity, isAuthorized: () => auth },
    ygGameInstance: { SendMessage: (go, method, json) => messages.push(JSON.parse(json)) },
    YG2Instance: (...args) => calls.push(args), setTimeout: fn => { timers.push(fn); return timers.length; },
    LibraryManager: { library: {} }, mergeInto: Object.assign, UTF8ToString: x => x });
  vm.runInContext(code, context);
  vm.runInContext(fs.readFileSync('Assets/Integrations/PluginYG/Plugins/Purchases.jslib', 'utf8'), context);
  const scope = { generation: 1, identity: 'A', authorized: true, ready: true };
  const set = () => context.FPSPurchases.setContext(JSON.stringify(scope)); set();
  let serial = 0;
  return { context, service, messages, receipts, calls, timers, scope, set, changeId: id => { identity = id; },
    request: (action = 'restore') => context.FPSPurchases.request(JSON.stringify({ request: ++serial, ...scope, action, product: action === 'buy' ? 'skin_gold' : '' })) };
}
const deferred = () => { let resolve, reject; const promise = new Promise((a,b) => { resolve=a; reject=b; }); return { promise, resolve, reject }; };
const tick = () => new Promise(r => setImmediate(r));
(async () => {
  let f = fixture(); await f.request(); assert.equal(f.messages[0].products[0].Title, 'Золотой'); assert.equal(f.messages[0].products[0].Price, '17 TEST');
  await f.request('buy'); assert.equal(f.calls[0].id, 'skin_gold'); assert.equal(f.receipts.length, 1); await f.request('buy'); assert.equal(f.calls.length, 1, 'Owned receipt prevents another charge');
  const restarted = fixture(); restarted.receipts.push(...f.receipts); await restarted.request();
  assert.deepEqual(Array.from(restarted.messages[0].owned), ['skin_gold'], 'Fresh page context restores a payment without any shop');
  f = fixture({ purchase: async () => { throw Error('cancel'); } }); await f.request('buy'); assert.equal(f.messages[0].ok, false); assert.equal(f.messages[0].owned.length, 0); assert.equal(f.messages[0].uncertain, true);
  f = fixture({ getCatalog: async () => { throw Error('offline catalog'); }, getPurchases: async () => [{ productID:'skin_gold', purchaseToken:'x' }, { productID:'unknown', purchaseToken:'y' }] });
  await f.request(); assert.equal(f.messages[0].ok, true); assert.equal(f.messages[0].catalogUnavailable, true); assert.deepEqual(Array.from(f.messages[0].owned), ['skin_gold', 'unknown']);
  f = fixture({ getCatalog: async () => [product, product] }); await f.request(); assert.equal(f.messages[0].catalogUnavailable, true);
  for (const method of ['getCatalog', 'getPurchases']) {
    f = fixture({ [method]: async () => { throw Error('reject'); } }); const result = await f.context.FPS_InitPayments(false);
    assert.equal(result, 'NO_DATA', 'Rejected ' + method + ' cannot hang startup'); assert.equal(f.calls.length, 1);
  }
  f = fixture(); assert.notEqual(await f.context.FPS_InitPayments(false), 'NO_DATA');
  f = fixture(); f.context.ysdk.getPayments = async () => { throw Error('payments unavailable'); };
  assert.equal(await f.context.FPS_InitPayments(false), 'NO_DATA');
  let held = deferred(); f = fixture({ getPurchases: () => held.promise }); const pending = f.request('buy'); await tick();
  await f.request('buy'); assert.equal(f.messages.length, 1, 'Busy request gets terminal rejection'); assert.equal(f.calls.length, 0);
  f.changeId('B'); held.resolve([]); await pending; assert.equal(f.calls.length, 0, 'Identity checked after await before charge'); assert.equal(f.messages[1].ok, false);
  held = deferred(); f = fixture({ getPurchases: () => held.promise }); const stale = f.request('buy'); await tick(); f.scope.generation++; f.set(); held.resolve([]); await stale; assert.equal(f.calls.length, 0, 'Generation checked before charge');
  held = deferred(); f = fixture({ purchase: () => held.promise }); const pay = f.request('buy'); await tick(); f.changeId('B'); held.resolve({ productID:'skin_gold', purchaseToken:'x' }); await pay; assert.equal(f.messages[0].ok, false, 'Foreign late grant rejected');
  f = fixture(); f.context.ygGameInstance = null; await f.request(); assert.equal(f.messages.length, 0); assert.equal(f.context.FPSPurchases.replies.length, 1);
  f.context.ygGameInstance = { SendMessage: (g,m,j) => f.messages.push(JSON.parse(j)) }; f.timers.shift()(); assert.equal(f.messages.length, 1, 'Real Unity instance receives queued terminal');
  assert.equal(typeof f.context.LibraryManager.library.FPS_PurchasesContext, 'function'); assert.equal(typeof f.context.LibraryManager.library.FPS_PurchasesRequest, 'function');
  console.log('PASS: permanent purchase/restore, no consume, SDK prices, duplicate catalog, startup reject paths, native single-flight, identity/generation at awaits, terminal delivery, jslib' + (process.argv[2] ? ', final HTML source match' : ''));
})().catch(e => { console.error(e); process.exitCode = 1; });
