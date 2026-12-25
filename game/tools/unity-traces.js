// Plays every level in game/core.js (the shortest solution, then many half-random games) and writes down each step,
// so that unity/Tests~ can play the same moves with the C# rules and compare. Line: level|move|result
const fs = require('fs'), path = require('path'), C = require('../core.js');
const levels = ['levels', 'path'].flatMap(f => require(`../../unity/Assets/Resources/${f}.json`).levels), LEVELS = [...require('../proto-levels.js').LEVELS, ...require('../path-levels.js').LEVELS];
let q = 12345; const r = () => (q = (Math.imul(q, 1664525) + 1013904223) >>> 0) / 4294967296; // same games every time
const DIR = { U: 'up', D: 'down', L: 'left', R: 'right', '.': null }, out = [];
const show = (L, s) => { const tl = C.dangerTimeline(L, s, 3);
  return [s.status, s.msg || '-', s.steps, s.tick, s.p.x + ',' + s.p.y, s.kids.map(k => k.x + ',' + k.y).join(' '), s.push.map(p => p.k + p.x + ',' + p.y).join(' '),
    s.cars.map(c => c.lane + ':' + c.i).sort().join(' '), [...tl].map(([k, v]) => k + '=' + v).sort().join(' ')].join(';'); };
for (const d of LEVELS) {
  if (!levels.find(l => l.id === d.id)) throw new Error('run npm run build first');
  const L = C.parseLevel(d); L.period = 720; const sol = C.solve(L, 100, 4000000).path;
  for (let g = 0; g < 150; g++) {
    let s = C.initState(L); out.push(`${d.id}|start|${show(L, s)}`);
    for (let i = 0; i < 90 && s.status === 'play'; i++) {
      // game 0 is the solution; the others follow it for a while and then wander, so every part of the level is visited
      const m = i < sol.length * g / 150 || g === 0 ? sol[i] : 'UDLR.'[Math.floor(r() * 5)]; if (!m) break;
      const n = C.step(L, s, DIR[m]); out.push(`${d.id}|${m}|${n ? show(L, n) : 'blocked'}`); if (n) s = n;
    }
    if (g === 0 && (s.status !== 'win' || s.steps !== levels.find(l => l.id === d.id).par)) throw new Error('solution of ' + d.id + ' is off');
  }
}
const f = path.join(__dirname, '../../unity/Tests~/obj/traces.txt'); fs.mkdirSync(path.dirname(f), { recursive: true }); fs.writeFileSync(f, out.join('\n')); console.log(out.length, 'lines');
