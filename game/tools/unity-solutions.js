// Solves every level the Unity app ships (levels.json and tutorial.json) with the web rules, for the app's own play-through:
// writes unity/Tests~/obj/solutions.txt, one "id|moves" per line. Fails if a level can't be solved or its par is wrong.
const fs = require('fs'), path = require('path'), os = require('os'), core = require('../core.js'), { Worker, isMainThread, parentPort } = require('worker_threads');
const dir = path.join(__dirname, '../../unity'), res = f => JSON.parse(fs.readFileSync(path.join(dir, 'Assets/Resources', f), 'utf8')).levels, xy = a => (a || []).map(c => [c.x, c.y]);
const parse = d => core.parseLevel({ ...d, who: 'ped', kids: xy(d.kids), light: d.light && d.light.g ? d.light : undefined, lanes: d.lanes.map(l => ({ ...l, path: xy(l.path), gateAxis: l.gateAxis || undefined })) });
if (!isMainThread) parentPort.on('message', d => { const r = core.solve(parse(d), 80, 3e6); parentPort.postMessage({ id: d.id, steps: r.steps, path: r.path }); });
else {
  const all = [...res('tutorial.json'), ...res('levels.json')], todo = [...all].sort((a, b) => b.par - a.par), got = {}; let bad = 0;
  for (let i = 0; i < Math.max(1, Math.min(4, os.cpus().length - 1)); i++) {
    const w = new Worker(__filename), next = () => todo.length ? w.postMessage(todo.shift()) : w.terminate();
    w.on('message', r => { got[r.id] = r; next(); }); w.on('error', e => { throw e; }); next();
  }
  process.on('exit', () => {
    for (const d of all) { const r = got[d.id]; if (!r || r.steps !== d.par) { bad++; console.error(`${d.id} ${d.name}: par ${d.par}, solver ${r && r.steps}`); } }
    const out = path.join(dir, 'Tests~/obj'); fs.mkdirSync(out, { recursive: true }); fs.writeFileSync(path.join(out, 'solutions.txt'), all.filter(d => got[d.id]).map(d => d.id + '|' + got[d.id].path).join('\n') + '\n');
    console.log(`${all.length - bad} of ${all.length} levels solved at par`); if (bad) process.exitCode = 1;
  });
}
