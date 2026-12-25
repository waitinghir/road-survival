// How hard and how varied are the levels the app ships? One line per level: node game/tools/review.js [id,id]
// par: fewest steps; calm: the same without any cars; waits, pushes: in the shortest solution; swaps: how often it turns round
// tight: steps of it where every other move costs 3 or more steps, or the game; trap: how often a careful wanderer (never steps on red) gets into a position that can't be won any more, within 60 steps
// casual, planner: 30 simulated players who know the way as if there were no cars and look 3 or 6 steps ahead at the cars; how many get home within 150 steps, and in how many steps (median)
const fs = require('fs'), path = require('path'), os = require('os'), C = require('../core.js'), { Worker, isMainThread, parentPort, workerData } = require('worker_threads');
const MOVES = [null, 'left', 'up', 'down', 'right'], gcd = (a, b) => b ? gcd(b, a % b) : a, xy = a => (a || []).map(c => Array.isArray(c) ? c : [c.x, c.y]);
const parse = d => { const L = C.parseLevel({ ...d, who: 'ped', kids: xy(d.kids), light: d.light && d.light.g ? d.light : undefined, lanes: d.lanes.map(l => ({ ...l, path: xy(l.path), gateAxis: l.gateAxis || undefined })) }); const p = d.lanes.map(l => l.spawn.length); if (d.light && d.light.g) p.push(840); L.period = p.reduce((a, b) => a / gcd(a, b) * b, 1); return L; };
// every position that can be reached, and how far each is from home (-1: can't be won)
function graph(L, limit) {
  const id = new Map(), states = [], back = [], out = [], wins = []; const put = s => { const k = C.stateKey(L, s); let i = id.get(k); if (i === undefined) { i = states.length; id.set(k, i); states.push(s); back.push([]); } return i; }; put(C.initState(L));
  for (let i = 0; i < states.length; i++) { const o = []; for (const m of MOVES) { const n = C.step(L, states[i], m); if (!n) { o.push(-3); continue; } if (n.status === 'win') { o.push(-1); wins.push(i); continue; } if (n.status !== 'play') { o.push(-2); continue; } const j = put(n); o.push(j); back[j].push(i); } out.push(o); if (states.length > limit) return null; }
  const dist = new Int32Array(states.length).fill(-1); let q = [...new Set(wins)]; q.forEach(i => dist[i] = 1); for (let d = 2; q.length; d++) { const nx = []; for (const i of q) for (const b of back[i]) if (dist[b] < 0) { dist[b] = d; nx.push(b); } q = nx; } return { id, states, out, dist };
}
function review(d) {
  let seed = d.id; const rnd = () => (seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0) / 4294967296; const L = parse(d), g = graph(L, 3e6), r = { id: d.id, name: d.name, par: d.par }; if (!g) return { ...r, note: 'too large' }; r.states = g.states.length;
  const free = parse({ ...d, light: undefined, signals: undefined, lanes: d.lanes.map(l => ({ ...l, spawn: '0' })) }), f = graph(free, 3e6); r.calm = f.dist[0]; const where = s => [s.p.x, s.p.y, s.kids.map(k => k.x + ',' + k.y), s.push.map(p => p.k + p.x + ',' + p.y).sort()].join('|'), far = new Map(f.states.map((s, i) => [where(s), f.dist[i] < 0 ? 999 : f.dist[i]]));
  let at = 0, last = null; r.waits = r.pushes = r.tight = r.swaps = 0; const val = o => o === -1 ? 0 : o < 0 || g.dist[o] < 0 ? 999 : g.dist[o];
  while (at >= 0) { const v = g.out[at].map(val), b = Math.min(...v), m = v.indexOf(b), s = [...v].sort((x, y) => x - y); if (s[1] - b >= 3) r.tight++; if (m === 0) r.waits++; const nx = g.out[at][m]; if (nx >= 0 && where(g.states[nx]).split('|')[3] !== where(g.states[at]).split('|')[3]) r.pushes++; if (m && last && m !== last) r.swaps++; if (m) last = m; at = nx; }
  let trap = 0; for (let k = 0; k < 1000; k++) { let i = 0; for (let n = 0; n < 60; n++) { const red = C.dangerCells(L, g.states[i]), o = g.out[i].filter(j => j >= 0 && !red.has(g.states[j].p.x + ',' + g.states[j].p.y)); if (!o.length || g.out[i].includes(-1)) break; i = o[Math.floor(rnd() * o.length)]; if (g.dist[i] < 0) { trap++; break; } } } r.trap = Math.round(trap / 10);
  for (const [name, deep] of [['casual', 3], ['planner', 6]]) { const took = [];
    for (let k = 0; k < 30; k++) { let i = 0; const been = new Map(); for (let n = 1; n <= 150; n++) {
      const look = (j, dd) => { if (j === -1) return -50; if (j < 0) return 5000; const h = (far.get(where(g.states[j])) ?? 999) + (been.get(where(g.states[j])) || 0) * .8; if (!dd) return h; let b = 9999; for (const o of g.out[j]) if (o !== -3) b = Math.min(b, look(o, dd - 1)); return Math.min(4000, b + .5) + (b >= 4000 ? 1000 : 0); };
      let best = 1e9, to = -3; for (const o of g.out[i]) { if (o === -3) continue; const q = look(o, deep - 1) + rnd() * 1.5; if (q < best) { best = q; to = o; } } if (to === -1) { took.push(n); break; } if (to < 0) break; i = to; const w = where(g.states[i]); been.set(w, (been.get(w) || 0) + 1); } }
    took.sort((a, b) => a - b); r[name] = `${took.length}/30` + (took.length ? ` in ${took[took.length >> 1]}` : ''); }
  return r;
}
module.exports = { parse, graph, review };
if (workerData === 'review') parentPort.on('message', d => parentPort.postMessage(review(d)));
else if (isMainThread && require.main === module) {
  const res = f => JSON.parse(fs.readFileSync(path.join(__dirname, '../../unity/Assets/Resources', f), 'utf8')).levels, only = (process.argv[2] || '').split(',').filter(Boolean).map(Number), all = [...res('path.json'), ...res('levels.json')].filter(l => !only.length || only.includes(l.id)), todo = [...all], got = {};
  for (let i = 0; i < Math.min(5, os.cpus().length, all.length); i++) { const w = new Worker(__filename, { workerData: 'review', resourceLimits: { maxOldGenerationSizeMb: 6000 } }), next = () => todo.length ? w.postMessage(todo.shift()) : w.terminate(); w.on('message', r => { got[r.id] = r; next(); if (Object.keys(got).length === all.length) console.table(all.map(l => got[l.id])); }); w.on('error', e => { console.error(e); process.exitCode = 1; }); next(); }
}
