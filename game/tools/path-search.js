// Finds layouts for the beginner levels (game/path-levels.js): node game/tools/path-search.js [id,id] [seconds each] [seed]
// Each spec below is one lesson: the ground it happens on, what may be put there, and what must be true of the result.
// What counts: the new thing really matters, no idle objects, little standing still, and simulated beginners get home (none may be stuck for good).
const os = require('os'), C = require('../core.js'), { Worker, isMainThread, parentPort, workerData } = require('worker_threads'), { parse, graph } = require('./review.js');
const MOVES = [null, 'left', 'up', 'down', 'right'];
// rows: '.' may hold things; at, goal, pram, kids: where they may be ('row' = anywhere on that row); put: letters to scatter and how many; nooks: shop doors in the top wall
// lanes: [row, direction, speeds, shortest and longest gap between cars]; par: wanted steps; push: something besides the stroller must be pushed; without: replacing that letter must change the shortest way
const top = '########', R = 'rrrrrrrr', side = '#......#';
const SPECS = {
  2: { rows: ['#######', '#.....#', 'rrrrrrr', '#.....#', '#######'], at: [1], goal: 4, lanes: [[2, -1, [1], 3, 5]], par: [6, 8] },
  4: { rows: [top, side, R, side, top], at: [1], goal: 4, lanes: [[2, 1, [2], 3, 6]], par: [7, 10], put: ['s', 0, 2] },
  5: { rows: [top, side, R, 'HHHHHHHH', R, side, top], gaps: [3, 1, 2], at: [1], goal: 6, lanes: [[2, -1, [1, 2], 3, 5], [4, 1, [1, 2], 3, 6]], par: [9, 14], put: ['s', 0, 2], rest: 3 },
  6: { rows: [top, side, '#ss.sss#', 'rrrZrrrr', 'HHH.HHHH', 'rrrZrrrr', side, top], at: [1], goal: 7, lanes: [[3, -1, [1, 2], 2, 4], [5, 1, [1, 2], 2, 5]], light: true, par: [10, 15] },
  8: { rows: [top, side, side, top], nooks: [1, 2], at: [1, 2], goal: 'left', put: ['nbs', 3, 5], lanes: [], par: [9, 15], push: true, key: 2 },
  9: { rows: [top, side, R, top], nooks: [1, 2], at: [1], goal: 'left', put: ['ns', 2, 4], lanes: [[2, 1, [1, 2], 4, 7]], par: [9, 14], push: true, key: 2 },
  10: { rows: [top, side, R, side, side, top], nooks: [0, 1], at: [1], goal: 5, put: ['nbs', 3, 6], lanes: [[2, -1, [1, 2], 3, 6]], par: [10, 16], push: true, key: 2 },
  11: { rows: [top, side, side, R, side, side, top], nooks: [1, 2], at: [1, 2], goal: 6, put: ['nbs', 4, 7], lanes: [[3, -1, [1, 2], 3, 6]], par: [14, 19], push: true, key: 3 },
  12: { rows: [top, side, side, side, top], at: [1, 2, 3], pram: [1, 2, 3], goal: 'left', put: ['s', 0, 2], lanes: [], par: [8, 12], key: 0 },
  13: { rows: [top, side, side, side, top], at: [1, 2, 3], pram: [1, 2, 3], goal: 'left', put: ['s^', 3, 5], lanes: [], par: [12, 17], without: '^', key: 2 },
  14: { rows: [top, side, side, R, side, top], at: [1, 2], pram: [1, 2], goal: 5, put: ['s', 0, 3], lanes: [[3, -1, [1], 4, 8]], par: [11, 16], key: 0 },
  15: { rows: [top, side, side, R, top], nooks: [0, 1], at: [1, 2], pram: [1, 2], goal: 'left', put: ['s^^n', 2, 5], lanes: [[3, -1, [1], 4, 8]], par: [14, 20], without: '^', key: 2 },
  16: { rows: [top, side, side, side, top], at: [1, 2, 3], kids: 2, goal: 'left', put: ['s', 2, 4], lanes: [], par: [8, 13], key: 1 },
  17: { rows: [top, side, side, R, side, top], at: [1, 2], kids: 2, goal: 5, put: ['s', 0, 3], lanes: [[3, -1, [1, 2], 5, 8]], par: [9, 14], key: 0 },
  18: { rows: [top, side, side, R, top], nooks: [1, 2], at: [1, 2], kids: 2, goal: 'left', put: ['nbs', 3, 5], lanes: [[3, 1, [1, 2], 5, 8]], par: [13, 19], push: true, key: 2 },
  19: { rows: [top, side, side, R, side, top], nooks: [1, 2], at: [1, 2], pram: [1, 2], goal: 5, put: ['nbs', 2, 5], lanes: [[3, -1, [1], 4, 8]], par: [18, 25], push: true, key: 2 },
  20: { rows: ['#########', '#.......#', '#.......#', 'rrrrrrrrr', 'HHHHHHHHH', 'rrrrrrrrr', '#.......#', '#########'], gaps: [4, 2, 3], nooks: [1, 2], at: [1, 2], kids: 3, goal: 7, put: ['nbs', 2, 5], lanes: [[3, -1, [1, 2], 6, 9], [5, 1, [1, 2], 6, 9]], par: [19, 26], push: true, key: 2 },
  // after the lessons (levels 21 and on): nothing new to learn, two known things together, on a little more ground
  21: { rows: [top, side, side, R, side, top], nooks: [1, 2], at: [1, 2], goal: 5, put: ['nbs', 3, 5], lanes: [[3, -1, [1, 2], 4, 7]], par: [10, 14], push: true, key: 2 },
  22: { rows: [top, side, side, R, side, top], at: [1, 2], kids: 1, goal: 5, put: ['nbs', 2, 4], nooks: [1, 2], lanes: [[3, 1, [1], 4, 7]], par: [11, 15], push: true, key: 2 },
  23: { rows: [top, side, side, side, top], nooks: [1, 2], at: [1, 2, 3], goal: 'left', put: ['nbs', 5, 7], lanes: [], par: [13, 18], push: true, key: 4 },
  24: { rows: [top, side, R, 'HHHHHHHH', R, side, side, top], gaps: [3, 1, 2], nooks: [1, 2], at: [1], goal: 7, put: ['nbs', 2, 5], lanes: [[2, -1, [1, 2], 4, 6], [4, 1, [1, 2], 4, 6]], par: [14, 19], push: true, key: 2 },
  26: { rows: [top, side, side, R, R, side, top], at: [1, 2], kids: 2, goal: 6, put: ['s', 1, 4], lanes: [[3, -1, [1], 6, 9], [4, 1, [2], 6, 9]], par: [12, 17], key: 1 },
  27: { rows: [top, side, side, R, side, side, top], nooks: [1, 2], at: [1, 2], pram: [1, 2], goal: 6, put: ['nbs', 2, 5], lanes: [[3, 1, [1], 5, 8]], par: [17, 22], push: true, key: 2 },
  28: { rows: [top, side, side, R, top], nooks: [1, 2], at: [1, 2], kids: 2, goal: 'left', put: ['nbs', 4, 6], lanes: [[3, -1, [1], 5, 8]], par: [15, 21], push: true, key: 3 },
  29: { rows: [top, side, side, R, R, side, top], nooks: [1, 2], at: [1, 2], pram: [1, 2], goal: 6, put: ['ns', 1, 4], lanes: [[3, -1, [1], 5, 8], [4, 1, [1], 5, 8]], par: [17, 23], key: 1 },
};
if (isMainThread) {
  const ids = (process.argv[2] || '').split(',').filter(Boolean), secs = +process.argv[3] || 50, seed = +process.argv[4] || 1, todo = (ids.length ? ids : Object.keys(SPECS)).map(Number), out = {}, count = todo.length;
  for (let i = 0; i < Math.min(6, count); i++) { const w = new Worker(__filename, { workerData: { secs, seed } }), next = () => todo.length ? w.postMessage(todo.shift()) : w.terminate();
    w.on('message', r => { out[r.id] = r.best; next(); if (Object.keys(out).length === count) for (const [id, best] of Object.entries(out)) for (const b of best) console.log(`${id}  f ${b.f.toFixed(1)}  ${JSON.stringify(b.info)}\n${b.d.map.map(m => '    ' + m).join('\n')}\n    ${JSON.stringify({ kids: b.d.kids, warm: b.d.warm, light: b.d.light, lanes: b.d.lanes.map(l => [l.path[0][0], l.path[0][1], l.spawn, l.speed]) })}`); }); w.on('error', e => { throw e; }); next(); }
} else if (workerData !== 'review') parentPort.on('message', id => {
  const S = SPECS[id]; let q = (id * 7919 + workerData.seed * 104729) >>> 0; const r = () => (q = (Math.imul(q, 1664525) + 1013904223) >>> 0) / 4294967296, int = (a, b) => a + Math.floor(r() * (b - a + 1)), pick = a => a[Math.floor(r() * a.length)], W = S.rows[0].length;
  const lane = l => { const gap = int(l[3], l[4]); return { spawn: '1' + '0'.repeat(gap - 1), speed: pick(l[2]) }; };
  // a design: the things and where they stand
  const spot = rows => [int(1, W - 2), pick(rows)], fresh = () => ({ at: spot(S.at), goal: S.goal === 'left' ? [0, pick([1, 2, 3].filter(y => S.rows[y] === S.rows[1] && S.rows[y][0] === '#' && y < S.rows.length - 1))] : [int(1, W - 2), S.goal], pram: S.pram ? spot(S.pram) : null, line: Array.from({ length: S.kids || 0 }, () => int(0, 3)), nooks: Array.from({ length: S.nooks ? int(...S.nooks) : 0 }, () => int(1, W - 2)), gaps: S.gaps ? Array.from({ length: int(S.gaps[1], S.gaps[2]) }, () => int(1, W - 2)) : [],
    put: S.put ? Array.from({ length: int(S.put[1], S.put[2]) }, thing) : [], lanes: S.lanes.map(lane), warm: int(24, 40), light: S.light ? { g: int(3, 5), r: 1, offset: int(0, 9) } : null });
  const free = S.rows.map((x, y) => x[1] === '.' ? y : 0).filter(Boolean), thing = () => [...spot(free), pick(S.put[0])];
  const mutate = g => { const n = JSON.parse(JSON.stringify(g)); for (let k = int(1, 2); k--;) { const w = r();
    if (w < .2) n.at = fresh().at; else if (w < .3) n.goal = fresh().goal; else if (w < .42 && n.pram) n.pram = spot(S.pram); else if (w < .5 && n.line.length) n.line = fresh().line; else if (w < .58 && S.nooks) n.nooks = fresh().nooks; else if (w < .64 && S.gaps) n.gaps = fresh().gaps;
    else if (w < .75 && n.lanes.length) { const i = int(0, n.lanes.length - 1); n.lanes[i] = lane(S.lanes[i]); } else if (w < .82) { n.warm = int(24, 40); if (S.light) n.light = fresh().light; }
    else if (S.put) { if (n.put.length < S.put[2] && r() < .4) n.put.push(thing()); else if (n.put.length > S.put[1] && r() < .5) n.put.splice(int(0, n.put.length - 1), 1); else if (n.put.length) n.put[int(0, n.put.length - 1)] = thing(); } } return n; };
  const level = g => { const m = S.rows.map(x => [...x]), set = (x, y, c) => { if (m[y][x] !== '.') return false; m[y][x] = c; return true; };
    for (const x of g.nooks) m[0][x] = 'P'; for (const x of g.gaps) m[S.gaps[0]][x] = '.'; m[g.goal[1]][g.goal[0]] = 'G'; if (!set(...g.at, '@')) return null; if (g.pram && !set(...g.pram, 'B')) return null; for (const [x, y, c] of g.put) if (!set(x, y, c)) return null;
    const kids = []; let [x, y] = g.at; for (const t of g.line) { const [a, b] = [[1, 0], [-1, 0], [0, 1], [0, -1]][t]; x += a; y += b; if (m[y]?.[x] !== '.' || !free.includes(y) || kids.some(k => k[0] === x && k[1] === y)) return null; kids.push([x, y]); }
    return { id, who: 'ped', preview: 3, map: m.map(a => a.join('')), kids, warm: g.lanes.length ? g.warm : 0, light: g.light || undefined, lanes: g.lanes.map((l, i) => { const [y, way] = S.lanes[i]; return { path: way > 0 ? [[0, y], [W - 1, y]] : [[W - 1, y], [0, y]], ...l }; }) }; };
  const swap = (d, x, y, c) => ({ ...d, map: d.map.map((m, i) => i === y ? m.slice(0, x) + c + m.slice(x + 1) : m) }), par = d => { const x = C.solve(parse(d), 40, 60000); return x.steps < 0 ? 99 : x.steps; }, isPram = p => p.k === 'stroller';
  function judge(d, own) {
    const L = parse(d), sol = C.solve(L, 40, 60000); if (sol.steps < 0) return null; const n = sol.steps, info = { par: n, path: sol.path }; let f = 0; const [lo, hi] = S.par; if (n < lo - 3 || n > hi + 3) return null; f -= Math.max(0, lo - n, n - hi) * 6;
    let s = C.initState(L), last = null, turns = 0, pushes = 0, rest = 0; for (const c of sol.path) { const m = { U: 'up', D: 'down', L: 'left', R: 'right', '.': null }[c]; s = C.step(L, s, m); if (s.pushed) pushes++; if (m && last && m !== last) turns++; if (m) last = m; if (S.rest && s.p.y === S.rest) rest++; }
    const waits = sol.path.split('.').length - 1, run = Math.max(...sol.path.split(/[^.]+/).map(x => x.length)); Object.assign(info, { turns, pushes, waits }); f += Math.min(turns, 8) * 1.2 + Math.min(pushes, 6) - Math.max(0, waits - 2) * 3 - Math.max(0, run - 2) * 4; if (S.rest) f += Math.min(rest, 3) * 4;
    if (S.lanes.length) { const calm = parse({ ...d, light: undefined, lanes: d.lanes.map(l => ({ ...l, spawn: '0' })) }), c = C.solve(calm, 40, 60000); if (c.steps < 0) return null; info.calm = c.steps; let t = C.initState(L); for (const m of c.path) { t = C.step(L, t, { U: 'up', D: 'down', L: 'left', R: 'right', '.': null }[m]); if (!t || t.status !== 'play') break; } info.fate = t ? t.status : 'blocked'; f += info.fate === 'win' ? -14 : 8; }
    if (S.kids) { info.alone = par({ ...d, kids: [] }); f += Math.min(6, n - info.alone) * 2; if (n - info.alone < 2) f -= 12; }
    if (S.push) { const no = parse(swapAll(d)); if (C.solve(no, n + 6, 60000).steps >= 0) return null; f += 8; }
    if (S.without) { const w = par({ ...d, map: d.map.map(m => m.replaceAll(S.without, '.')) }); info.flat = w; if (n - w < 3) return null; f += Math.min(8, n - w) * 1.5; }
    // things that change nothing are only in the way
    let key = 0, idle = 0; d.map.forEach((row, y) => [...row].forEach((c, x) => { if (!'snub^'.includes(c) || !own.has(x + ',' + y)) return; const w = Math.abs(n - par(swap(d, x, y, '.'))); if (w >= 2) key++; else if (!w) idle++; })); info.key = key; info.idle = idle; f += Math.min(key, 4) * 3 - idle * 4 - Math.max(0, (S.key || 0) - key) * 8;
    if (f < 0) return { f, info };
    // simulated beginners: look 3 steps ahead at the cars, know the way as if there were none
    const g = graph(L, 60000), base = graph(parse({ ...d, light: undefined, lanes: d.lanes.map(l => ({ ...l, spawn: '0' })) }), 60000); if (!g || !base) return null; const where = s => [s.p.x, s.p.y, s.kids.map(k => k.x + ',' + k.y), s.push.map(p => p.k + p.x + ',' + p.y).sort()].join('|'), far = new Map(base.states.map((s, i) => [where(s), base.dist[i] < 0 ? 999 : base.dist[i]]));
    const took = []; for (let k = 0; k < 16; k++) { let i = 0; const been = new Map(); for (let t = 1; t <= 90; t++) { const look = (j, dd) => { if (j === -1) return -50; if (j < 0) return 5000; const h = (far.get(where(g.states[j])) ?? 999) + (been.get(where(g.states[j])) || 0) * .8; if (!dd) return h; let b = 9999; for (const o of g.out[j]) if (o !== -3) b = Math.min(b, look(o, dd - 1)); return Math.min(4000, b + .5) + (b >= 4000 ? 1000 : 0); };
      let best = 1e9, to = -3; for (const o of g.out[i]) { if (o === -3) continue; const v = look(o, 2) + r() * 1.5; if (v < best) { best = v; to = o; } } if (to === -1) { took.push(t); break; } if (to < 0) break; i = to; const w = where(g.states[i]); been.set(w, (been.get(w) || 0) + 1); } }
    info.home = took.length + '/16'; took.sort((a, b) => a - b); info.took = took[took.length >> 1]; f += took.length - 16 + (took.length < 12 ? -12 : 0); return { f, info };
  }
  // the same street, where nothing but the stroller can be moved
  const swapAll = d => ({ ...d, map: d.map.map(m => m.replace(/[nbu]/g, 's')) });
  const end = Date.now() + workerData.secs * 1000, seen = new Map(), best = new Map(); let pool = [];
  while (Date.now() < end) { const g = pool.length < 30 || r() < .25 ? fresh() : mutate(pool[Math.floor(r() * r() * pool.length)].g), d = level(g); if (!d) continue; const key = JSON.stringify(d); if (seen.has(key)) continue; seen.set(key, 1); const j = judge(d, new Set(g.put.map(([x, y]) => x + ',' + y))); if (!j) continue; pool.push({ g, d, ...j }); pool.sort((a, b) => b.f - a.f); if (pool.length > 60) pool.pop(); }
  for (const p of pool) { const k = p.d.map.join('') ; if (!best.has(k)) best.set(k, p); } const got = []; for (const p of best.values()) { if (got.length < 3 && got.every(o => [...o.d.map.join('')].filter((c, i) => c !== p.d.map.join('')[i]).length > 5)) got.push(p); }
  parentPort.postMessage({ id, best: got.map(({ f, d, info }) => ({ f, d, info })) });
});
