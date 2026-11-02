const fs = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const html = fs.readFileSync(process.argv[2] || 'Assets/Integrations/PluginYG/Rewarded.js.txt', 'utf8');
const begin = html.indexOf('// FPS_REWARDED_BEGIN'), end = html.indexOf('// FPS_REWARDED_END');
assert(begin >= 0 && end > begin, 'Tagged rewarded bridge missing');
const source = html.slice(begin, end);
function create(show) {
  const messages = [], requests = [], events = {}, focused = [];
  const ctx = vm.createContext({ ygGameInstance: { SendMessage: (owner, method, data) => {
    assert.equal(owner, 'YG Foundation'); assert.equal(method, 'RewardedResponse'); messages.push(JSON.parse(data));
  }}, document: { hidden: false, hasFocus: () => true, addEventListener: (name, fn) => events[name] = fn },
  window: { addEventListener: (name, fn) => events[name] = fn }, isPausedGame: false,
  FocusGame: () => focused.push(true), SetVisibility: value => assert.equal(value, true), setTimeout: fn => fn(),
  ysdk: { on: (name, fn) => events[name] = fn, adv: { showRewardedVideo: request => {
    requests.push(request.callbacks); show?.(request.callbacks);
  }}} });
  vm.runInContext(source, ctx);
  return { ctx, messages, requests, focused, events, call: id => vm.runInContext(`FPSRewarded(${id})`, ctx) };
}
const success = create(); success.call(1); const first = success.requests[0];
first.onOpen(); first.onRewarded(); first.onRewarded();
assert.deepEqual(success.messages.map(m => m.state), ['open', 'reward']);
success.call(2); assert.equal(success.requests.length, 1); assert.equal(success.messages[2].request, 2);
first.onClose(); first.onRewarded(); first.onOpen(); first.onClose(); first.onError();
assert.deepEqual(success.messages.map(m => m.state), ['open', 'reward', 'error', 'close']);
success.call(3); first.onRewarded(); first.onClose(); assert.equal(success.messages.length, 4);
success.requests[1].onClose(); assert.equal(success.messages[4].request, 3);
const early = create(); early.call(10); early.requests[0].onOpen(); early.requests[0].onClose(); early.requests[0].onRewarded();
assert.deepEqual(early.messages.map(m => m.state), ['open', 'close']);
const error = create(); error.call(11); error.requests[0].onError(); error.requests[0].onClose(); error.requests[0].onRewarded();
assert.deepEqual(error.messages.map(m => m.state), ['error']);
const thrown = create(() => { throw new Error('SDK'); }); thrown.call(12); assert.equal(thrown.messages[0].state, 'error');
const unavailable = create(); unavailable.ctx.ysdk = null; unavailable.call(13); assert.equal(unavailable.messages[0].state, 'error');
const sync = create(c => { c.onOpen(); c.onRewarded(); c.onClose(); }); sync.call(14);
assert.deepEqual(sync.messages.map(m => m.state), ['open', 'reward', 'close']);
const focus = create(); focus.call(15); focus.ctx.isPausedGame = true; focus.requests[0].onClose();
assert.equal(focus.focused.length, 0); focus.ctx.isPausedGame = false; focus.ctx.document.hidden = true;
focus.events.game_api_resume(); assert.equal(focus.focused.length, 0);
focus.ctx.document.hidden = false; focus.ctx.document.hasFocus = () => false; focus.events.visibilitychange();
assert.equal(focus.focused.length, 0); focus.ctx.document.hasFocus = () => true; focus.events.focus();
assert.equal(focus.focused.length, 1); focus.events.game_api_resume(); assert.equal(focus.focused.length, 1);
let bridge;
vm.runInNewContext(fs.readFileSync('Assets/Integrations/PluginYG/Plugins/Rewarded.jslib', 'utf8'), {
  LibraryManager: { library: {} }, mergeInto: (_, value) => bridge = value,
  FPSRewarded: id => assert.equal(id, 42)
});
bridge.FPS_Rewarded(42);
console.log('PASS: rewarded request IDs, confirmation/close separation, busy, cancel, errors, duplicates, late/synchronous callbacks, focus and jslib dispatch');
