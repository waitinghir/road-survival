// Solve every level, record its minimum steps as par, and inline everything into the playable pages.
// Usage: node game/build.js  (writes game/index.html, game/clay3d.html and game/proto.html)
const fs = require('fs'), path = require('path');
const here = f => path.join(__dirname, f);
const C = require('./core.js');
const { LEVELS } = require('./levels.js');
const PROTO = require('./proto-levels.js').LEVELS;

function solveAll(list, period) {
  const pars = {}, legal = {};
  for (const d of list) {
    const L = C.parseLevel(d); L.period = period;
    const r = C.solve(L, 100, 4000000);
    if (r.steps < 0) throw new Error('level ' + d.id + ' is unsolvable');
    pars[d.id] = r.steps; console.log(d.id, d.name, r.steps, r.path);
    // softTickets levels: also the fewest steps without taking a single ticket
    if (d.softTickets) {
      const g = C.solve(L, 100, 4000000, { legal: true });
      if (g.steps < 0) throw new Error('level ' + d.id + ' cannot be done without a ticket');
      legal[d.id] = g.steps; console.log(d.id, d.name, 'no tickets', g.steps, g.path);
    }
  }
  return { pars, legal };
}
const main = solveAll(LEVELS, 840), proto = solveAll(PROTO, 720);

const strip = s => s.replace(/if \(typeof module !== 'undefined'\) module\.exports = .*\n/, '');
const levelsJs = (file, { pars, legal }) => strip(fs.readFileSync(here(file), 'utf8')) +
  '\n// par = minimum steps, found by the solver at build time (parLegal: without any ticket)\nLEVELS.forEach(l => { l.par = ' + JSON.stringify(pars) + '[l.id]; l.parLegal = ' + JSON.stringify(legal) + '[l.id]; });\n';
// template.html -> index.html (2D, every level) and proto.html (2D, the vehicle-behaviour prototype levels);
// template3d.html + sound.js + looks3d.js + look-street.js + island.js -> clay3d.html (3D version of the prototype levels in four looks, mobile first)
for (const [src, out, file, sol] of [['template.html', 'index.html', 'levels.js', main], ['template3d.html', 'clay3d.html', 'proto-levels.js', proto], ['template.html', 'proto.html', 'proto-levels.js', proto]]) {
  let t = fs.readFileSync(here(src), 'utf8');
  t = t.replace('/*__CORE__*/', () => strip(fs.readFileSync(here('core.js'), 'utf8')))
    .replace('/*__LEVELS__*/', () => levelsJs(file, sol))
    .replace('/*__SOUND__*/', () => fs.readFileSync(here('sound.js'), 'utf8'))
    .replace('/*__ISLAND__*/', () => fs.readFileSync(here('island.js'), 'utf8'))
    .replace('/*__LOOKS__*/', () => strip(fs.readFileSync(here('looks3d.js'), 'utf8')) + fs.readFileSync(here('look-street.js'), 'utf8'));
  if (t.includes('module.exports')) throw new Error('an export statement leaked into ' + out);
  fs.writeFileSync(here(out), t);
  console.log('wrote game/' + out);
}
