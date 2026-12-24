// Search for 路隊 levels (a line of children behind you) with a counter-intuitive solution.
// node game/tools/line-search.js <base> <kids> <seconds> <seed> <out.json>
// What counts, learned from the levels the player liked: walking straight home can't work, the children change the
// solution, traffic changes it again, nearly every obstacle matters, and little of it is standing still.
const C = require('../core.js');
const M = { U: 'up', D: 'down', L: 'left', R: 'right', '.': null };
const gcd = (a, b) => b ? gcd(b, a % b) : a, lcm = (a, b) => a / gcd(a, b) * b;
function parse(d) { const L = C.parseLevel(d); L.period = L.light ? 840 : d.lanes.reduce((a, l) => lcm(a, l.spawn.length), 1); return L; }
function bfs(L, maxD, lim, filt) {
  const s0 = C.initState(L); let fr = [{ s: s0, p: '' }]; const seen = new Set([C.stateKey(L, s0)]);
  for (let d = 0; d < maxD && fr.length; d++) { const nx = [];
    for (const { s, p } of fr) for (const m of [null, 'left', 'up', 'down', 'right']) { const n = C.step(L, s, m); if (!n || (filt && !filt(s, n))) continue;
      const np = p + (m ? m[0].toUpperCase() : '.'); if (n.status === 'win') return np; if (n.status !== 'play') continue;
      const k = C.stateKey(L, n); if (seen.has(k)) continue; seen.add(k); nx.push({ s: n, p: np }); if (seen.size > lim) return undefined; }
    fr = nx; }
  return null;
}
function distMap(L) { let g; for (let y = 0; y < L.h; y++) for (let x = 0; x < L.w; x++) if (L.tiles[y][x] === 'G') g = [x, y];
  const OK = new Set(['r', 'Z', '.', 'P', 'G', '^']), dist = new Map([[g + '', 0]]), q = [g], wall = new Set(L.parked.map(p => p.x + ',' + p.y));
  while (q.length) { const [x, y] = q.shift(); for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const k = [x + dx, y + dy] + ''; if (wall.has(k) || !OK.has(C.tileAt(L, x + dx, y + dy)) || dist.has(k)) continue; dist.set(k, dist.get([x, y] + '') + 1); q.push([x + dx, y + dy]); } }
  return dist; }
function evaluate(d, full) {
  let L; try { L = parse(d); } catch (e) { return { f: -1e9 }; } if (!L.start) return { f: -1e9 };
  const sol = bfs(L, 44, 160000); if (!sol) return { f: -1e9 }; const n = sol.length, info = { par: n, sol }; let f = 0;
  const alone = bfs(parse({ ...d, kids: [] }), n, 60000); info.alone = alone ? alone.length : null; f += Math.min(alone ? n - alone.length : 0, 14) * .8; // the children matter
  let s = C.initState(L), pushes = 0; const xs = new Set(); for (const c of sol) { s = C.step(L, s, M[c]); if (s.pushed) pushes++; xs.add(s.p.x); } info.pushes = pushes; info.cols = xs.size; f += Math.min(pushes, 5) * 1.6 + Math.min(xs.size, L.w - 2) * .5;
  const waits = sol.split('.').length - 1, run = Math.max(0, ...sol.split(/[^.]+/).map(x => x.length)); info.waits = waits; info.run = run; f -= Math.max(0, waits - n * .22) * 1.2 + Math.max(0, run - 3) * 2;
  if (n < 16) f -= (16 - n) * 1.5; if (n > 38) f -= (n - 38) * 1.5;
  const dist = distMap(L), D = q => dist.get(q.p.x + ',' + q.p.y) ?? 99;
  const straight = bfs(L, n + 8, 120000, (a, b) => D(b) <= D(a)); info.straight = straight === null ? 'impossible' : straight === undefined ? '?' : straight.length; if (straight === null) f += 8;
  const calm = bfs(parse({ ...d, lanes: d.lanes.map(l => ({ ...l, spawn: '0' })) }), n, 90000); if (calm) { info.calm = calm.length; let t = C.initState(L); for (const c of calm) { t = C.step(L, t, M[c]); if (!t || t.status !== 'play') break; } info.calmFate = t ? t.status : 'blocked'; if (!t || t.status !== 'win') f += 4; f += Math.min(calm.length, 24) * .15; }
  if (full || f > 20) { const objs = []; d.map.forEach((row, y) => [...row].forEach((c, x) => { if ('snub^'.includes(c)) objs.push([x, y, c]); })); let key = 0; const idle = [];
    for (const [x, y, c] of objs) { const L2 = parse({ ...d, map: d.map.map((row, i) => i === y ? row.slice(0, x) + '.' + row.slice(x + 1) : row) }), s2 = bfs(L2, n, 160000); if (s2 === undefined) continue; const g = n - (s2 ? s2.length : n); if (g >= 3) key++; else if (!g) idle.push([x, y, c]); }
    info.key = key; info.idle = idle; f += Math.min(key, 4) * 3 - idle.length * 2; }
  else f -= 4;
  const all = d.map.join(''), side = [...all].filter(c => '.snubPG@'.includes(c)).length, junk = [...all].filter(c => 'snub'.includes(c)).length; if (junk / side > .34) f -= (junk / side - .34) * 90;
  info.f = +f.toFixed(2); return info;
}
module.exports = { evaluate, bfs, parse };
if (require.main !== module) return;

const [base, nk, secs, seed, file] = process.argv.slice(2); let q = (+seed * 2654435761) >>> 0 || 1; const r = () => (q = (Math.imul(q, 1664525) + 1013904223) >>> 0) / 4294967296, pick = a => a[Math.floor(r() * a.length)];
const two = [{ path: [[10, 3], [0, 3]], spawn: '100000', speed: 1 }, { path: [[0, 4], [10, 4]], spawn: '1000000', speed: 1 }];
const BASES = {
  cross: { map: ['###P###P###', '#.........#', '#.......@.#', 'rrrrrrrrrrr', 'rrrrrrrrrrr', '#.........#', '####G######'], lanes: two, rows: [1, 2, 5] }, // over the road, home in the far wall
  deep: { map: ['###P###P###', '#.........#', '#.......@.#', 'rrrrrrrrrrr', 'rrrrrrrrrrr', '#.........#', '#.........#', '####G######'], lanes: two, rows: [1, 2, 5, 6] },
  arcade: { map: ['###P###P###', '#.........#', '#.........#', 'rrrrrrrrrrr', '###########'], lanes: [{ path: [[10, 3], [0, 3]], spawn: '100000', speed: 1 }], rows: [1, 2], left: true }, // the same side, home at the left end
  island: { map: ['###P###P###', '#.........#', '#.......@.#', 'rrrrrrrrrrr', '.....H.....', 'rrrrrrrrrrr', '#.........#', '####G######'], lanes: [{ path: [[10, 3], [0, 3]], spawn: '100000', speed: 1 }, { path: [[0, 5], [10, 5]], spawn: '100000', speed: 2 }], rows: [1, 2, 6], mid: 4 },
};
const B = BASES[base], W = 11;
function chain(rows, k) { // a line of k children on free sidewalk, starting next to '@'
  let at; rows.forEach((row, y) => row.forEach((c, x) => { if (c === '@') at = [x, y]; })); if (!at) return null; const out = [], used = new Set([at + '']); let c = at;
  for (let i = 0; i < k; i++) { const o = [[1, 0], [-1, 0], [0, 1], [0, -1]].map(([a, b]) => [c[0] + a, c[1] + b]).filter(([x, y]) => rows[y] && rows[y][x] === '.' && !used.has([x, y] + '')); if (!o.length) return null; c = pick(o); used.add(c + ''); out.push(c); } return out; }
const okKids = (d, rows) => d.kids && d.kids.length === +nk && d.kids.every(([x, y]) => rows[y][x] === '.');
function seedLevel() { for (;;) { const rows = B.map.map(x => [...x]); if (B.left) { rows[pick([1, 2])][0] = 'G'; rows[pick([1, 2])][9] = '@'; }
  for (const y of B.rows) for (let x = 1; x < W - 1; x++) if (rows[y][x] === '.' && r() < .22) rows[y][x] = pick(['s', 's', 'n', 'b']); const d = { id: 900, who: 'ped', goal: '家', preview: 3, map: null, lanes: JSON.parse(JSON.stringify(B.lanes)) }; for (const l of d.lanes) tune(l); d.kids = chain(rows, +nk); if (!d.kids) continue; d.map = rows.map(x => x.join('')); return d; } }
function tune(l) { if (r() < .7) { const p = 4 + Math.floor(r() * 6), a = ['1', ...'0'.repeat(p - 1)]; if (p >= 6 && r() < .35) a[2 + Math.floor(r() * (p - 4))] = '1'; l.spawn = a.join(''); } else l.speed = 3 - l.speed; }
function mutate(d) { const m = JSON.parse(JSON.stringify(d)), rows = m.map.map(x => [...x]), k = r(), cells = []; for (const y of B.rows) for (let x = 1; x < W - 1; x++) cells.push([x, y]); const kid = new Set(m.kids.map(String)), free = cells.filter(([x, y]) => rows[y][x] === '.' && !kid.has(x + ',' + y)), junk = cells.filter(([x, y]) => 'snub'.includes(rows[y][x]));
  if (k < .2) tune(pick(m.lanes));
  else if (k < .3) { if (B.left) { const y = pick([1, 2]); rows[1][0] = rows[2][0] = '#'; rows[y][0] = 'G'; } else { const y = rows.length - 1; rows[y] = [...'#'.repeat(W)]; rows[y][1 + Math.floor(r() * 9)] = 'G'; } }
  else if (k < .38) { const x = 1 + Math.floor(r() * 9); rows[0][x] = rows[0][x] === 'P' ? '#' : 'P'; }
  else if (k < .44 && B.mid) { const x = Math.floor(r() * W); rows[B.mid][x] = rows[B.mid][x] === 'H' ? '.' : 'H'; }
  else if (k < .52) { const p = pick(free); cells.forEach(([x, y]) => { if (rows[y][x] === '@') rows[y][x] = '.'; }); rows[p[1]][p[0]] = '@'; m.kids = null; }
  else if (k < .57) m.kids = null;
  else if (k < .76 && junk.length) { const [a, b] = pick(junk), [x, y] = pick(free); rows[y][x] = rows[b][a]; rows[b][a] = '.'; }
  else if (k < .9) { const [x, y] = pick(free); rows[y][x] = pick(['s', 's', 'n', 'n', 'b']); } else if (junk.length) { const [a, b] = pick(junk); rows[b][a] = '.'; }
  if (!okKids(m, rows)) m.kids = chain(rows, +nk); if (!m.kids) return null; m.map = rows.map(x => x.join('')); return m; }
const T = Date.now() + secs * 1000, found = []; let tries = 0, rounds = 0;
while (Date.now() < T) { rounds++; let cur = null, ci = { f: -1e9 }; for (let i = 0; i < 40 && ci.f < -1e8 && Date.now() < T; i++) { cur = seedLevel(); ci = evaluate(cur); tries++; } if (ci.f < -1e8) continue; let since = 0;
  while (since < 130 && Date.now() < T) { let c = mutate(cur); if (c && r() < .35) c = mutate(c); if (!c) continue; const e = evaluate(c); tries++; since++; if (e.f > ci.f) since = 0; if (e.f >= ci.f) { cur = c; ci = e; } }
  found.push({ info: ci, level: cur }); found.sort((a, b) => b.info.f - a.info.f); found.length = Math.min(found.length, 6); require('fs').writeFileSync(file, JSON.stringify({ base, nk, seed, tries, rounds, found })); }
