const fs = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const html = fs.readFileSync(process.argv[2] || 'Assets/Integrations/PluginYG/Interstitial.js.txt', 'utf8');
const begin = html.indexOf('// FPS_INTERSTITIAL_BEGIN');
const end = html.indexOf('// FPS_INTERSTITIAL_END');
assert(begin >= 0 && end > begin, 'Tagged bridge missing');
const source = html.slice(begin, end);
function create(show) {
  const messages = [], requests = [], events = {}, focused = [];
  const ctx = vm.createContext({ ygGameInstance: { SendMessage: (owner, method, data) => {
    assert.equal(owner, 'YG Foundation'); assert.equal(method, 'InterstitialResponse');
    messages.push(JSON.parse(data));
  }}, document: { hidden: false, hasFocus: () => true, addEventListener: (name, fn) => events[name] = fn },
  window: { addEventListener: (name, fn) => events[name] = fn },
  isPausedGame: false, FocusGame: () => focused.push(true), SetVisibility: value => assert.equal(value, true),
  setTimeout: fn => fn(), ysdk: { on: (name, fn) => events[name] = fn,
    adv: { showFullscreenAdv: request => { requests.push(request.callbacks); show?.(request.callbacks); }}} });
  vm.runInContext(source, ctx);
  return { ctx, messages, requests, focused, events, call: id => vm.runInContext(`FPSInterstitial(${id})`, ctx) };
}
for (const shown of [true, false]) {
  const x = create(); x.call(1); x.requests[0].onOpen(); x.call(2);
  assert.deepEqual(x.messages.map(m => m.state), ['open', 'close']);
  assert.equal(x.messages[1].request, 2); assert.equal(x.messages[1].shown, false);
  x.requests[0].onClose(shown); x.requests[0].onError(); x.requests[0].onOpen();
  assert.equal(x.messages.length, 3); assert.equal(x.messages[2].shown, shown);
  x.call(3); x.requests[0].onClose(true); assert.equal(x.messages.length, 3);
  x.requests[1].onClose(false); assert.equal(x.messages[3].request, 3);
}
const errors = create(); errors.call(10); errors.requests[0].onError(); errors.requests[0].onClose(true);
assert.deepEqual(errors.messages.map(m => m.state), ['error']);
const crash = create(() => { throw new Error('SDK'); }); crash.call(11);
assert.equal(crash.messages[0].state, 'error');
const missing = create(); missing.ctx.ysdk = null; missing.call(12);
assert.equal(missing.messages[0].shown, false);
const pending = create(); pending.call(13); pending.call(14);
assert.equal(pending.requests.length, 1); assert.equal(pending.messages[0].request, 14);
const focus = create(); focus.call(15); focus.ctx.isPausedGame = true; focus.requests[0].onClose(true);
assert.equal(focus.focused.length, 0);
focus.ctx.isPausedGame = false; focus.ctx.document.hidden = true; focus.events.game_api_resume();
assert.equal(focus.focused.length, 0);
focus.ctx.document.hidden = false; focus.ctx.document.hasFocus = () => false; focus.events.visibilitychange();
assert.equal(focus.focused.length, 0);
focus.ctx.document.hasFocus = () => true; focus.events.focus(); assert.equal(focus.focused.length, 1);
focus.events.game_api_resume(); assert.equal(focus.focused.length, 1);
console.log('PASS: tagged success/no-fill/error/throw/unavailable/busy/duplicate/late callbacks; focus waits for SDK resume and visible focused tab');
