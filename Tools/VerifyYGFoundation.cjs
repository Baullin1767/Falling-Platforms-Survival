// Verify the actual postprocessed build, not a reimplementation of the cloud guard.
// node Tools/VerifyYGFoundation.cjs Builds/YGFoundation-WebGL/index.html
const fs = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const html = fs.readFileSync(process.argv[2], 'utf8').replace(/\r\n/g, '\n');
const start = html.indexOf('var cloudSaves = NO_DATA;');
const load = html.indexOf('function LoadCloud() {', start);
const end = html.indexOf('\n}\n', load) + 3;
assert(start >= 0 && load > start && end > load, 'Generated Storage module missing');
const code = html.slice(start, end);
assert(code.includes('fpsCloudLoadState = fpsReadOK ? 1 : -1'), 'Cloud guard was not injected');
const bridge = fs.readFileSync('Assets/Integrations/PluginYG/Plugins/Foundation.jslib', 'utf8');
function context(getData, ysdk = {}) {
  const calls = [];
  const ctx = vm.createContext({ NO_DATA: 'no data', ysdk, player: { getData },
    console: { error() {} }, YG2Instance: (...args) => calls.push(args),
    LibraryManager: { library: {} }, mergeInto: Object.assign });
  vm.runInContext(code, ctx);
  vm.runInContext(bridge, ctx);
  return { ctx, calls, state: () => vm.runInContext('fpsCloudLoadState', ctx) };
}
(async () => {
  for (const [name, response, expected] of [
    ['empty cloud', {}, 1],
    ['existing cloud', { saves: [JSON.stringify({ idSave: 4, survivalProfile: { schemaVersion: 1, selectedSkinId: 'blue' } })] }, 1],
    ['broken JSON', { saves: ['{broken'] }, -1],
    ['null JSON', { saves: ['null'] }, -1],
  ]) {
    const test = context(() => Promise.resolve(response));
    await vm.runInContext('LoadCloud()', test.ctx);
    assert.equal(test.state(), expected, name);
    assert.equal(test.calls.length, 1, name + ' callback count');
  }
  const rejected = context(() => Promise.reject(new Error('offline')));
  await vm.runInContext('LoadCloud()', rejected.ctx);
  assert.equal(rejected.state(), -1, 'Rejected cloud must never authorize writes');
  const unavailable = context(() => assert.fail('Must not call getData'), null);
  await vm.runInContext('LoadCloud()', unavailable.ctx);
  assert.equal(unavailable.state(), -1, 'Missing SDK');
  let release;
  const delayed = context(() => new Promise(resolve => { release = resolve; }));
  const pending = vm.runInContext('LoadCloud()', delayed.ctx);
  assert.equal(delayed.state(), 0, 'Pending load must not authorize writes');
  release({});
  await pending;
  assert.equal(delayed.state(), 1, 'Late load can recover');
  assert.equal(vm.runInContext('LibraryManager.library.FPS_CloudLoadState()', delayed.ctx), 1, 'Jslib reads build flag');
  const messages = [];
  let closeDialog;
  delayed.ctx.SendMessage = (...args) => messages.push(args);
  delayed.ctx.OpenAuthDialog = () => new Promise(resolve => { closeDialog = resolve; });
  vm.runInContext('LibraryManager.library.FPS_Authorize()', delayed.ctx);
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(messages.length, 0, 'Auth lease must wait for dialog close');
  closeDialog();
  await new Promise(resolve => setImmediate(resolve));
  assert.deepEqual(messages, [['YG Foundation', 'AuthorizationClosed', 'completed']]);
  console.log('PASS: generated cloud guard (7 scenarios), jslib flag, authorization dialog completion');
})().catch(error => { console.error(error); process.exitCode = 1; });
