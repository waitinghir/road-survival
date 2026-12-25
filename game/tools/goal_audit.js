// like audit.js + timeline_audit.js, but the random player mostly heads for the goal and never takes a ticket,
// so levels where random play dies early (junctions, 待轉區) still get checked deep inside
const C = require('../core.js'); const LEVELS = [...require('../levels.js').LEVELS, ...require('../proto-levels.js').LEVELS, ...require('../path-levels.js').LEVELS];
const RUNS = +(process.argv[2] || 600);
for (const d of LEVELS) {
  const L = C.parseLevel(d); L.period = 840;
  const OK = new Set(['r', 'I', 'Z', 'M', 'W', 'G', '.', 'P', '^']);
  let tgt; for (let y = 0; y < L.h; y++) for (let x = 0; x < L.w; x++) if (L.tiles[y][x] === 'G') tgt = [x, y];
  const dist = new Map([[tgt + '', 0]]), q = [tgt];
  while (q.length) { const [x, y] = q.shift(); for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const k = [x + dx, y + dy] + ''; if (!OK.has(C.tileAt(L, x + dx, y + dy)) || dist.has(k)) continue; dist.set(k, dist.get([x, y] + '') + 1); q.push([x + dx, y + dy]); } }
  const far = s => dist.get(s.p.x + ',' + s.p.y) ?? 99;
  let n = 0, redSafe = 0, miss = 0, tlOk = 0, tlBad = 0;
  for (let r = 0; r < RUNS; r++) {
    let s = C.initState(L);
    for (let i = 0; i < 120; i++) {
      const dz = C.dangerCells(L, s);
      const cand = ['up', 'down', 'left', 'right', null].map(m => C.step(L, s, m)).filter(x => x && x.status !== 'ticket');
      if (!cand.length) break;
      const nx = Math.random() < .6 ? cand.sort((a, b) => far(a) - far(b))[0] : cand[Math.floor(Math.random() * cand.length)];
      n++;
      const key = nx.p.x + ',' + nx.p.y, pr = nx.push.find(p => p.k === 'stroller'), prk = pr && pr.x + ',' + pr.y;
      const kd = nx.kids.map(k => k.x + ',' + k.y); if ([key, ...kd].some(k => dz.has(k)) && nx.status === 'play') redSafe++;
      if (nx.status === 'crash' && !dz.has(key) && !(nx.msg === 'stroller' && dz.has(prk)) && !(nx.msg === 'kid' && kd.some(k => dz.has(k)))) miss++;
      if (nx.status !== 'play') break;
      s = nx;
      const tl = C.dangerTimeline(L, s, 3), spr = s.push.find(p => p.k === 'stroller');
      const c = [...s.kids.map(k => tl.get(k.x + ',' + k.y)), tl.get(s.p.x + ',' + s.p.y), spr && tl.get(spr.x + ',' + spr.y)].filter(Boolean), want = c.length ? Math.min(...c) : 0;
      let w = s, got = 0;
      for (let k = 1; k <= 3; k++) { w = C.step(L, w, null); if (w.status === 'crash') { got = k; break; } if (w.status !== 'play') break; }
      if (w.status === 'play' || w.status === 'crash') want === got ? tlOk++ : tlBad++;
    }
  }
  console.log(d.id, 'goal-seeking moves', n, 'red-but-safe', redSafe, 'unmarked-but-hit', miss, 'timeline ok', tlOk, 'mismatch', tlBad);
  if (redSafe || miss || tlBad) process.exitCode = 1;
}
