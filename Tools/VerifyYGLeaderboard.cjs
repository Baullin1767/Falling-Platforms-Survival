const fs = require('fs'), vm = require('vm'), assert = require('assert/strict');
const sourcePath = 'Assets/Integrations/PluginYG/Leaderboard.js.txt';
let source = fs.readFileSync(sourcePath, 'utf8');
if (process.argv[2]) {
    const html = fs.readFileSync(process.argv[2], 'utf8').replace(/\r\n/g, '\n');
    const start = html.indexOf('// Tagged requests to the SDK already initialized by PluginYG.');
    const end = html.indexOf('function SetLeaderboard(name, score, extraData)', start);
    assert(start >= 0 && end > start, 'final HTML contains tagged bridge');
    source = html.slice(start, end).trim();
    assert.equal(source, fs.readFileSync(sourcePath, 'utf8').replace(/\r\n/g, '\n').trim(), 'built bridge matches source');
}
function fixture(options = {}) {
    let clock = 0, saved = options.saved || 0;
    const timers = [], messages = [], calls = [], writes = [];
    const meta = { name: 'survival_time_ms', description: { invert_sort_order: false, score_format: { type: 'numeric', options: { decimal_offset: 3 } } } };
    const owner = { isAuthorized: () => options.guest !== true, getUniqueID: () => 'A' };
    const entry = () => ({ score: saved, rank: 23, player: { uniqueID: 'A', publicName: '<b>Player</b>' } });
    const context = {
        performance: { now: () => clock }, console, Promise,
        setTimeout: (cb, ms) => { timers.push({ cb, at: clock + ms }); return timers.length; },
        ysdk: { isAvailableMethod: async () => true, leaderboards: {
            getDescription: async () => { calls.push(['description', clock]); return options.description ? options.description(meta) : meta; },
            getPlayerEntry: async () => { calls.push(['own', clock]); if (options.read) return await options.read(entry); if (!saved) throw { code: 'LEADERBOARD_PLAYER_NOT_PRESENT' }; return entry(); },
            setScore: async (board, score) => { calls.push(['set', clock]); writes.push(score); if (options.set) await options.set(score); if (!options.unconfirmed) saved = score; },
            getEntries: async (board, opts) => { calls.push(['entries', clock]); assert.equal(opts.quantityTop, 10); if (options.entries) return await options.entries(); return { entries: saved ? [entry()] : [] }; }
        } }, player: owner,
        ygGameInstance: { SendMessage: (object, method, json) => { assert.equal(object, 'YG Foundation'); assert.equal(method, 'LeaderboardResponse'); messages.push(JSON.parse(json)); } }
    };
    vm.createContext(context); vm.runInContext(source, context);
    const bridge = context.FPSLeaderboard;
    const scope = (id = 'A', generation = 1, ready = true, authorized = !options.guest) => bridge.setContext(JSON.stringify({ identity: id, generation, ready, authorized }));
    scope();
    const request = (action = 'submit', score = 12345, request = 1, generation = 1, identity = 'A') => bridge.request(JSON.stringify({ action, score, request, generation, identity, board: 'survival_time_ms' }));
    async function turns(n = 25) { for (let i = 0; i < n; i++) await Promise.resolve(); }
    async function step() { await turns(); if (timers.length) { timers.sort((a,b) => a.at-b.at); const t = timers.shift(); clock = Math.max(clock, t.at); t.cb(); } await turns(); }
    async function run(promise) {
        let done = false, error; promise.then(() => { done = true; }, e => { error = e; done = true; });
        for (let i = 0; i < 1000 && !done; i++) {
            await turns();
            if (!done && timers.length) { timers.sort((a,b) => a.at-b.at); const t = timers.shift(); clock = Math.max(clock, t.at); t.cb(); }
        }
        assert(done, 'native promise reached terminal'); if (error) throw error;
    }
    return { bridge, context, scope, request, run, turns, step, timers, messages, calls, writes, entry };
}
function deferred() { let resolve, reject; const promise = new Promise((a,b) => { resolve=a; reject=b; }); promise.catch(()=>{}); return { promise, resolve, reject }; }
(async () => {
    let f = fixture(); await f.run(f.request()); assert.deepEqual(f.writes, [12345]); assert.equal(f.messages[0].score, 12345); assert.equal(f.messages[0].ok, true);
    assert(f.calls.every((c,i,a) => i === 0 || c[1]-a[i-1][1] >= 1050), 'all native starts rate limited');
    assert(f.calls[3][1]-f.calls[1][1] >= 5050, 'own read rate limit');
    f = fixture({ saved: 60000 }); await f.run(f.request()); assert.equal(f.writes.length, 0); assert.equal(f.messages[0].score, 60000);
    f = fixture({ saved: 12345 }); await f.run(f.request()); assert.equal(f.writes.length, 0);
    f = fixture({ saved: 60000 }); await f.run(f.request('submit', 0)); assert.equal(f.messages[0].score, 60000); assert.equal(f.writes.length, 0);
    f = fixture({ read: async () => { throw { code: 'NETWORK_ERROR' }; } }); await f.run(f.request()); assert.equal(f.messages[0].ok, false); assert.equal(f.writes.length, 0);
    f = fixture({ unconfirmed: true }); await f.run(f.request()); assert.equal(f.messages[0].ok, false, 'no false success before readback');
    f = fixture({ description: m => { m.description.score_format.type = 'time'; return m; } }); await f.run(f.request()); assert.equal(f.messages[0].ok, false); assert.equal(f.writes.length, 0);
    const pending = deferred(); f = fixture({ read: async () => await pending.promise });
    const first = f.request('submit', 10000); for(let i=0;i<10 && !f.calls.some(c=>c[0]==='own');i++) await f.step();
    assert(f.calls.some(c=>c[0]==='own'), 'held own read actually started');
    await f.run(f.request('submit', 20000, 2)); assert.equal(f.messages[0].ok, false); assert.equal(f.bridge.active.request, 1);
    f.scope('B', 2); f.context.player = { isAuthorized: () => true, getUniqueID: () => 'B' };
    pending.reject({ code: 'LEADERBOARD_PLAYER_NOT_PRESENT' }); await f.run(first); assert.equal(f.writes.length, 0, 'identity revoked before delayed write');
    const sameAccount = deferred(); f = fixture({ read: () => sameAccount.promise }); const oldGeneration = f.request();
    for(let i=0;i<10 && !f.calls.some(c=>c[0]==='own');i++) await f.step();
    f.scope('A',2); sameAccount.reject({ code: 'LEADERBOARD_PLAYER_NOT_PRESENT' });
    await f.run(oldGeneration); assert.equal(f.writes.length,0,'same identity with old generation cannot write');
    f = fixture({ read: async () => ({ score: 50000, rank: 1, player: {uniqueID:'B'} }) });
    await f.run(f.request()); assert.equal(f.messages[0].ok,false); assert.equal(f.writes.length,0,'foreign own entry rejected');
    f = fixture(); f.context.ysdk.isAvailableMethod = async () => false;
    await f.run(f.request()); assert.equal(f.messages[0].ok,false); assert.equal(f.writes.length,0);
    const held = deferred(); f = fixture({ set: () => held.promise }); const write = f.request();
    // Advance only until setScore actually started, then leave its Promise unresolved.
    for (let i=0; i<40 && f.writes.length === 0; i++) await f.step();
    assert.equal(f.writes.length, 1); assert(f.bridge.active, 'unsettled native write retains single-flight');
    await f.run(f.request('submit',20000,2)); assert.equal(f.writes.length,1);
    held.resolve(); await f.run(write); assert.equal(f.messages.at(-1).ok,true);
    f = fixture({ guest: true }); await f.run(f.request('load', 0)); assert.equal(f.messages[0].ok, true); assert.equal(f.messages[0].entries.length, 0);
    await f.run(f.request('submit', 100, 2)); assert.equal(f.messages[1].ok, false); assert.equal(f.writes.length, 0);
    f = fixture({ saved: 12345 }); await f.run(f.request('load', 0)); assert.equal(f.messages[0].entries[0].DisplayName, '<b>Player</b>'); assert.equal(f.messages[0].entries[0].Rank, 23);
    await f.run(f.request('load', 0, 2)); const reads = f.calls.filter(c=>c[0]==='entries'); assert(reads[1][1]-reads[0][1] >= 15050);
    const load = deferred(); f = fixture({ entries: () => load.promise }); const stale = f.request('load',0); await f.turns();
    f.scope('A', 2, false); load.resolve({ entries: [] }); await f.run(stale); assert.equal(f.messages[0].ok, false);
    f = fixture(); const unity = f.context.ygGameInstance; f.context.ygGameInstance = null; await f.run(f.request('load',0));
    assert.equal(f.messages.length, 0); assert.equal(f.bridge.replies.length, 1); f.context.ygGameInstance = unity; f.bridge.flush(); assert.equal(f.messages.length, 1);
    const library = {}; vm.runInNewContext(fs.readFileSync('Assets/Integrations/PluginYG/Plugins/Leaderboard.jslib','utf8'), { LibraryManager: {library}, mergeInto: Object.assign });
    assert.equal(typeof library.FPS_LeaderboardRequest, 'function'); assert.equal(typeof library.FPS_LeaderboardContext, 'function');
    console.log('PASS leaderboard: metadata, max/equal/zero sync, read errors, confirmation, tagged single-flight, stale identity/load, guest, rate limits, delivery, jslib' + (process.argv[2] ? ', final HTML' : ''));
})().catch(e => { console.error(e); process.exitCode=1; });
