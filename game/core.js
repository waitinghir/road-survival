// ===== CORE (pure game logic, no DOM) =====
const DIRS = { up: [0, -1], down: [0, 1], left: [-1, 0], right: [1, 0] };
const LEFT_OF = { up: 'left', left: 'down', down: 'right', right: 'up' };
const BACK_OF = { up: 'down', down: 'up', left: 'right', right: 'left' };
const JUNCTION = new Set(['I', 'Z', 'W']);
const PED_OK = new Set(['.', 'r', 'I', 'Z', 'X', 'M', 'W', 'G', 'P', '^']);
const RIDER_OK = new Set(['r', 'I', 'Z', 'X', 'M', 'W', 'G']);
const PUSH_OK = new Set(['.', 'P', 'M', 'r']);
// a stroller can roll onto the road (and get hit there), but not up or down a step
const STROLLER_OK = new Set(['.', 'P', 'r', 'Z', 'I', 'G']);
// entity chars -> [entity kind, underlying tile]
// fixed: s/S parked scooter, c/C parked car. pushable: n shop sign, u potted plant, b trash bin, o/q cone, B stroller
const ENT = {
  s: ['scooter', '.', 1], S: ['scooter', 'M', 1], c: ['car', 'r', 1], C: ['car', '.', 1],
  n: ['sign', '.'], u: ['plant', '.'], b: ['bin', '.'], o: ['cone', 'r'], q: ['cone', 'M'], B: ['stroller', '.'],
};

function parseLevel(def) {
  const h = def.map.length, w = def.map[0].length;
  const tiles = [], push = [], parked = [];
  let start = null;
  for (let y = 0; y < h; y++) {
    const row = [];
    for (let x = 0; x < w; x++) {
      const ch = def.map[y][x];
      if (ch === '@') { start = { x, y }; row.push(def.who === 'rider' ? (def.startTile || 'r') : (def.startTile || '.')); }
      else if (ENT[ch]) {
        const [k, t, fixed] = ENT[ch]; row.push(t);
        if (fixed) parked.push({ x, y, k }); else push.push({ x, y, k });
      } else row.push(ch);
    }
    tiles.push(row);
  }
  const lanes = (def.lanes || []).map((ln, li) => {
    const cells = [];
    for (let i = 0; i < ln.path.length - 1; i++) {
      let [x, y] = ln.path[i]; const [x2, y2] = ln.path[i + 1];
      const dx = Math.sign(x2 - x), dy = Math.sign(y2 - y);
      if (i === 0) cells.push([x, y]);
      while (x !== x2 || y !== y2) { x += dx; y += dy; cells.push([x, y]); }
    }
    // stop: { at: [x, y], wait: n } a bus pulls in at that cell and stands there n turns
    const stopAt = ln.stop ? cells.findIndex(([x, y]) => x === ln.stop.at[0] && y === ln.stop.at[1]) : -1;
    return { cells, spawn: ln.spawn, sweep: ln.sweep || null, kind: ln.kind || 'car', speed: ln.speed || 1, msg: ln.msg || ln.kind || 'car', msgJunction: ln.msgJunction, npc: !!ln.npc, id: li,
      stopAt, stopWait: ln.stop ? ln.stop.wait : 0, weave: ln.weave ?? null, gateAxis: ln.gateAxis || null };
  });
  // weave: scooters in this lane that find the way ahead blocked swerve into the lane next to them (鑽車縫).
  // weaveMap[i] = index of the cell in the other lane that sits right beside cells[i]
  for (const l of lanes) if (l.weave != null) {
    const o = lanes[l.weave];
    l.weaveMap = l.cells.map(([x, y]) => { const j = o.cells.findIndex(([a, b]) => Math.abs(a - x) + Math.abs(b - y) === 1); return j < 0 ? null : j; });
  }
  // zebra crossings, one id per connected run of Z cells: drivers stop for a pedestrian who is already on it
  const zebra = new Map();
  if (def.yieldZebra) { let id = 0;
    for (let y = 0; y < h; y++) for (let x = 0; x < w; x++) { if (tiles[y][x] !== 'Z' || zebra.has(x + ',' + y)) continue;
      const q = [[x, y]]; zebra.set(x + ',' + y, id);
      while (q.length) { const [a, b] = q.pop(); for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) { const k = (a + dx) + ',' + (b + dy);
        if (tiles[b + dy]?.[a + dx] === 'Z' && !zebra.has(k)) { zebra.set(k, id); q.push([a + dx, b + dy]); } } }
      id++; } }
  // which way traffic drives through each lane cell
  const flow = new Map();
  lanes.forEach(l => l.cells.forEach((c, i) => {
    const a = l.cells[Math.max(0, i - 1)], b = l.cells[Math.max(1, i)];
    const k = c.join(','); if (!flow.has(k)) flow.set(k, []); flow.get(k).push(dirOf(i ? a : c, i ? c : b));
  }));
  const laneCell = new Set();
  lanes.forEach(l => l.cells.forEach(([x, y]) => laneCell.add(x + ',' + y)));
  const doors = (def.doors || []).map(d => ({ ...d }));
  // kids: [[x, y], ...] a line of children holding hands behind you, nearest first (放學路隊). Each one steps onto the cell
  // the one in front just left. You can't walk or push anything onto them, and nobody goes in while one is still on the road
  const kids = (def.kids || []).map(([x, y]) => ({ x, y }));
  return { ...def, kids, w, h, tiles, start, push, parked, lanes, laneCell, flow, doors, zebra, stroller: push.some(p => p.k === 'stroller') };
}

function tileAt(L, x, y) { return (x < 0 || y < 0 || x >= L.w || y >= L.h) ? '#' : L.tiles[y][x]; }

function lightAt(L, tick) {
  if (!L.light) return { v: 'g', h: 'g', remain: 0, phase: -1 };
  const { g, r } = L.light, len = 2 * g + 2 * r;
  const t = ((tick + (L.light.offset || 0)) % len + len) % len;
  if (t < g) return { v: 'g', h: 'r', remain: g - t, phase: 0 };
  if (t < g + r) return { v: 'r', h: 'r', remain: g + r - t, phase: 1 };
  if (t < 2 * g + r) return { v: 'r', h: 'g', remain: 2 * g + r - t, phase: 2 };
  return { v: 'r', h: 'r', remain: len - t, phase: 3 };
}

// a parked car's door swinging open into the lane: d.open is a script, one character per turn ('1' = open)
function doorOpen(d, tick) { return d.open[((tick % d.open.length) + d.open.length) % d.open.length] === '1'; }
// spawn scripts: '0' nothing, '1' an ordinary vehicle, 'r' a driver who runs the red light
function spawnAt(lane, tick) { const sp = lane.spawn; if (!sp) return null; const ch = sp[tick % sp.length]; return ch && ch !== '0' ? ch : null; }

let CAR_ID = 1;
function dirOf(a, b) { return b[0] > a[0] ? 'right' : b[0] < a[0] ? 'left' : b[1] > a[1] ? 'down' : 'up'; }
function carCell(L, c) { return L.lanes[c.lane].cells[c.i]; }

function trafficTick(L, s, withPlayer) {
  const lt = lightAt(L, s.tick);
  const occ = new Set(s.cars.map(c => carCell(L, c).join(',')));
  const pushSet = new Set(s.push.filter(p => p.k !== 'stroller').map(p => p.x + ',' + p.y));
  const pram = s.push.find(p => p.k === 'stroller');
  const parkSet = new Set(L.parked.map(p => p.x + ',' + p.y));
  for (const d of L.doors) if (doorOpen(d, s.tick)) parkSet.add(d.x + ',' + d.y);
  const pAt = (x, y) => s.p.x === x && s.p.y === y;
  const kidAt = (x, y) => withPlayer && s.kids.some(k => k.x === x && k.y === y);
  const hit = msg => { if (withPlayer && s.status === 'play') { s.status = 'crash'; s.msg = msg; } };
  s.swept = [];
  const maxSp = Math.max(1, ...L.lanes.map(l => l.speed));
  for (let sub = 0; sub < maxSp; sub++) { const moved = new Set();
  for (const lane of L.lanes) {
    if (sub >= lane.speed) continue;
    const mine = s.cars.filter(c => c.lane === lane.id && !c.gone).sort((a, b) => b.i - a.i);
    for (const c of mine) {
      const cur = lane.cells[c.i];
      if (moved.has(c.id)) continue;
      if (c.i === lane.cells.length - 1) { occ.delete(cur.join(',')); c.gone = true; continue; }
      // a bus standing at its stop
      if (c.w > 0) { c.w--; continue; }
      const n = lane.cells[c.i + 1], nk = n.join(',');
      const curT = tileAt(L, cur[0], cur[1]), nT = tileAt(L, n[0], n[1]);
      // gateAxis: a car turning in from a side street goes on its own street's green (the same green as the people crossing)
      const axis = lane.gateAxis || (n[0] !== cur[0] ? 'h' : 'v');
      if (!JUNCTION.has(curT) && JUNCTION.has(nT) && lt[axis] !== 'g' && c.v !== 'r') continue;
      // scooters waiting in the 待轉區 leave only when the cross street turns green
      if (curT === 'W' && L.box && dirOf(cur, n) === L.box.dir && lt[L.box.axis] !== 'g') continue;
      // drivers stop before a zebra crossing while a pedestrian is on it, except the one in a hurry ('r')
      if (L.yieldZebra && nT === 'Z' && curT !== 'Z' && c.v !== 'r' && L.zebra.has(nk) && L.zebra.get(s.p.x + ',' + s.p.y) === L.zebra.get(nk)) continue;
      // a scooter that finds the way ahead blocked (a car, a bus at its stop, a rider in front) swerves into the lane beside it
      const follow = L.who === 'rider' && pAt(n[0], n[1]) && s.p.f === dirOf(cur, n) && !s.p.cut;
      if (lane.weaveMap && (occ.has(nk) || follow)) {
        const o = L.lanes[lane.weave], j = lane.weaveMap[c.i + 1];
        if (j == null) continue;
        const tg = o.cells[j], tk = tg.join(',');
        if (occ.has(tk) || pushSet.has(tk) || parkSet.has(tk)) continue;
        if (pAt(tg[0], tg[1])) hit('weave');
        if (withPlayer && pram && pram.x === tg[0] && pram.y === tg[1] && s.status === 'play') { s.status = 'crash'; s.msg = 'stroller'; }
        if (kidAt(tg[0], tg[1])) hit('kid');
        occ.delete(cur.join(',')); occ.add(tk); c.lane = o.id; c.i = j; moved.add(c.id);
        continue;
      }
      if (occ.has(nk) || pushSet.has(nk) || parkSet.has(nk)) continue;
      // while the 待轉區 waits for its light, traffic waits behind whoever is parked in it (also when previewing);
      // once the light turns green, whoever is still sitting there is in everybody's way
      if (nT === 'W' && pAt(n[0], n[1]) && !(L.box && lt[L.box.axis] === 'g')) continue;
      // a rider riding the same way as the traffic is traffic: whoever comes up behind slows down and follows.
      // Cutting in sideways (still facing across the lane) or sitting in the 待轉區 after it turns green is what gets you hit.
      if (L.who === 'rider' && pAt(n[0], n[1]) && s.p.f === dirOf(cur, n) && !s.p.cut && !(nT === 'W' && L.box && lt[L.box.axis] === 'g')) continue;
      if (pAt(n[0], n[1])) hit(nT === 'W' ? 'boxlate' : (JUNCTION.has(nT) && lane.msgJunction) || lane.msg);
      if (withPlayer && pram && pram.x === n[0] && pram.y === n[1] && s.status === 'play') { s.status = 'crash'; s.msg = 'stroller'; }
      if (kidAt(n[0], n[1])) hit('kid');
      occ.delete(cur.join(',')); occ.add(nk); c.i++;
      if (c.i === lane.stopAt && c.w === undefined) c.w = lane.stopWait;
      // a long truck turning: its rear wheels cut across the inside corner (內輪差)
      const sw = lane.sweep && lane.sweep[c.i];
      if (sw) for (const [x, y] of sw) { s.swept.push(x + ',' + y); if (pAt(x, y)) hit('truck'); if (kidAt(x, y)) hit('kid'); }
    }
  } }
  s.cars = s.cars.filter(c => !c.gone);
  // doors that swing open now hit whoever is beside the car
  for (const d of L.doors) if (!doorOpen(d, s.tick) && doorOpen(d, s.tick + 1)) { s.swept.push(d.x + ',' + d.y); if (pAt(d.x, d.y)) hit('door'); if (kidAt(d.x, d.y)) hit('kid'); }
  for (const lane of L.lanes) {
    const v = spawnAt(lane, s.tick);
    if (v) {
      const k = lane.cells[0].join(',');
      const onPlayer = withPlayer && s.p.x === lane.cells[0][0] && s.p.y === lane.cells[0][1];
      // a rider standing at the edge, riding the same way, is followed rather than hit (same as on the road)
      const c0 = lane.cells[0], c1 = lane.cells[1] || c0;
      const follows = L.who === 'rider' && pAt(c0[0], c0[1]) && s.p.f === dirOf(c0, c1) && !s.p.cut;
      if (!occ.has(k) && !follows) {
        s.cars.push({ lane: lane.id, i: 0, id: CAR_ID++, v }); occ.add(k);
        // a car driving in from off the map hits whoever stands at the edge
        if (kidAt(lane.cells[0][0], lane.cells[0][1])) hit('kid');
        if (onPlayer && s.status === 'play') { s.status = 'crash'; s.msg = lane.msg; }
        if (withPlayer && pram && pram.x === lane.cells[0][0] && pram.y === lane.cells[0][1] && s.status === 'play') { s.status = 'crash'; s.msg = 'stroller'; }
      }
    }
  }
  s.tick++;
}

function initState(L) {
  const s = { p: { ...L.start, f: L.facing || 'up' }, push: L.push.map(p => ({ ...p })), kids: L.kids.map(k => ({ ...k })), cars: [], tick: 0, status: 'play', msg: '', steps: 0, tickets: 0 };
  // warmAway: traffic warms up as if you weren't there yet (so a bus can already be ahead of you); a vehicle that
  // happens to sit on your start cell at the end is dropped
  if (L.warmAway) s.p = { x: -99, y: -99, f: s.p.f };
  for (let i = 0; i < (L.warm ?? 24); i++) trafficTick(L, s, false);
  if (L.warmAway) { s.p = { ...L.start, f: L.facing || 'up' }; s.cars = s.cars.filter(c => { const [x, y] = carCell(L, c); return x !== s.p.x || y !== s.p.y; }); }
  return s;
}

function cloneState(s) {
  return { p: { ...s.p }, push: s.push.map(p => ({ ...p })), kids: s.kids.map(k => ({ ...k })), cars: s.cars.map(c => ({ ...c })), tick: s.tick, status: s.status, msg: s.msg, steps: s.steps, tickets: s.tickets || 0 };
}

// returns new state, or null if the move is blocked (no turn spent)
function step(L, s0, dir) {
  if (s0.status !== 'play') return null;
  const s = cloneState(s0);
  const rider = L.who === 'rider';
  s.pushed = null; s.p.cut = false; s.ticketMsg = '';
  // softTickets levels: a ticket costs you (it is counted against the level's goals) instead of ending the level
  const ticket = m => { if (L.softTickets) { s.tickets++; s.ticketMsg = m; } else { s.status = 'ticket'; s.msg = m; } };
  if (dir) {
    const [dx, dy] = DIRS[dir];
    const fromT = tileAt(L, s.p.x, s.p.y);
    const nx = s.p.x + dx, ny = s.p.y + dy;
    const t = tileAt(L, nx, ny);
    const ok = rider ? (L.sidewalkTicket ? new Set([...RIDER_OK, '.']) : RIDER_OK) : PED_OK;
    // riding off the edge of the map: you went the wrong way and can't come back (that would be riding against traffic)
    if (rider && (nx < 0 || ny < 0 || nx >= L.w || ny >= L.h)) { s.status = 'lost'; s.msg = 'overshoot'; s.steps++; return s; }
    if (!ok.has(t)) return null;
    if (L.parked.some(p => p.x === nx && p.y === ny)) return null;
    if (s.kids.some(k => k.x === nx && k.y === ny)) return null;
    // nobody goes in at the door while a child is still on the road (after this move the line stands where you and all but the last stood)
    if (s.kids.length && !L.stroller && t === 'G' && [s.p, ...s.kids.slice(0, -1)].some(k => L.laneCell.has(k.x + ',' + k.y))) return null;
    if (L.doors.some(d => d.x === nx && d.y === ny && doorOpen(d, s.tick))) return null;
    const carHere = s.cars.some(c => { const [cx, cy] = carCell(L, c); return cx === nx && cy === ny; });
    if (carHere) return null;
    const pi = s.push.findIndex(p => p.x === nx && p.y === ny);
    if (pi >= 0) {
      const bx = nx + dx, by = ny + dy, bt = tileAt(L, bx, by);
      if (s.push[pi].k === 'stroller') { if (!STROLLER_OK.has(bt) || tileAt(L, nx, ny) === '^') return null; }
      else if (!PUSH_OK.has(bt) || L.laneCell.has(bx + ',' + by)) return null;
      if (s.push.some(p => p.x === bx && p.y === by) || s.kids.some(k => k.x === bx && k.y === by)) return null;
      if (L.parked.some(p => p.x === bx && p.y === by)) return null;
      if (L.doors.some(d => d.x === bx && d.y === by && doorOpen(d, s.tick))) return null;
      if (s.cars.some(c => { const [cx, cy] = carCell(L, c); return cx === bx && cy === by; })) return null;
      s.push[pi] = { ...s.push[pi], x: bx, y: by };
      s.pushed = s.push[pi];
    }
    // rider traffic rules
    if (rider) {
      const lt = lightAt(L, s.tick);
      if (t === 'X') ticket('nomoto');
      // riding into a lane against its traffic (junction U-turns are handled as left turns below)
      else if (t !== 'W' && (L.flow.get(nx + ',' + ny) || []).includes(BACK_OF[dir])) ticket('wrongway');
      else if (fromT === 'I' && (dir === LEFT_OF[s.p.f] || dir === BACK_OF[s.p.f])) ticket('leftturn');
      // inside a junction you may only go straight (or pull into the 待轉區): no lane changes, no turning off
      else if (L.box && fromT === 'I' && t === 'I' && dir !== s.p.f) ticket('junctionlane');
      else if (t === 'I' && fromT !== 'I') {
        const axis = dx !== 0 ? 'h' : 'v';
        if (lt[axis] !== 'g') ticket('redlight');
      }
    }
    // riding up onto the sidewalk to get round a jam, or crossing the road away from the zebra
    if (rider && L.sidewalkTicket && t === '.' && fromT !== '.') ticket('sidewalk');
    if (!rider && L.jaywalk && t === 'r' && fromT !== 'r') ticket('jaywalk');
    for (let i = s.kids.length - 1; i >= 0; i--) { const a = i ? s.kids[i - 1] : s.p; s.kids[i] = { x: a.x, y: a.y }; }
    s.p.x = nx; s.p.y = ny; s.p.f = dir; s.p.cut = false;
    // a rider changing lanes straightens up right away: they now face the way the lane flows,
    // but for this one turn they have cut in, so whoever was right behind can't stop in time
    if (rider && !JUNCTION.has(t)) {
      const fl = (L.flow.get(nx + ',' + ny) || []).filter(f => f !== dir);
      if (fl.length && !(L.flow.get(nx + ',' + ny) || []).includes(dir)) { s.p.f = fl[0]; s.p.cut = true; }
    }
  }
  s.steps++;
  if (s.status !== 'play') return s;
  if (L.stroller) { const pr = s.push.find(p => p.k === 'stroller'); if (tileAt(L, pr.x, pr.y) === 'G') { s.status = 'win'; return s; } }
  else if (tileAt(L, s.p.x, s.p.y) === 'G') { s.status = 'win'; return s; }
  trafficTick(L, s, true);
  // deadline: you have this many moves to get there (the bus leaves, you're late for work)
  if (L.deadline && s.status === 'play' && s.steps >= L.deadline) { s.status = 'lost'; s.msg = L.deadlineMsg || 'late'; }
  return s;
}


// cells that a car will drive into (or through) during the next traffic tick, i.e. cells where you would be hit
// if you ended your move there. A rider riding with the traffic isn't hit by whoever follows, so for a rider a cell
// only counts if you would be facing across the car's way there (or have just cut in).
function dangerCells(L, s) {
  const t = cloneState(s); t.status = 'play'; t.p.cut = false;
  const before = new Map(t.cars.map(c => [c.id, c.i]));
  trafficTick(L, t, false);
  const dirs = new Map(), out = new Set();
  const add = (k, d) => { if (!dirs.has(k)) dirs.set(k, new Set()); dirs.get(k).add(d); };
  const mark = (lane, from, to) => { for (let i = from; i <= to; i++) { const [x, y] = lane.cells[i]; add(x + ',' + y, i ? dirOf(lane.cells[i - 1], lane.cells[i]) : dirOf(lane.cells[0], lane.cells[1])); } };
  const after = new Map(t.cars.map(c => [c.id, c]));
  for (const c of t.cars) mark(L.lanes[c.lane], before.has(c.id) ? before.get(c.id) + 1 : 0, c.i);
  // cars that drove off the map this tick still crossed the cells up to the edge
  for (const c of s.cars) if (!after.has(c.id)) { const lane = L.lanes[c.lane]; mark(lane, c.i + 1, lane.cells.length - 1); }
  const lt = lightAt(L, s.tick), boxGo = L.box && lt[L.box.axis] === 'g';
  // which way would a rider face in cell k (if they stood still, or moved there in one step), and would they be cutting in?
  const facing = (x, y) => {
    if (x === s.p.x && y === s.p.y) return { f: s.p.f, cut: false };
    const m = Object.keys(DIRS).find(d => s.p.x + DIRS[d][0] === x && s.p.y + DIRS[d][1] === y);
    if (!m) return null;
    const t2 = tileAt(L, x, y), fl = L.flow.get(x + ',' + y) || [];
    if (!JUNCTION.has(t2) && fl.length && !fl.includes(m)) return null; // a lane change: you'd be cutting in
    return { f: m, cut: false };
  };
  for (const [k, ds] of dirs) {
    if (L.who === 'rider') {
      const [x, y] = k.split(',').map(Number), fc = facing(x, y);
      const greenBox = tileAt(L, x, y) === 'W' && boxGo;
      if (fc && !greenBox && [...ds].every(d => d === fc.f)) continue;
      // while the 待轉區 waits for its light, nobody drives into whoever is parked in it
      if (fc && tileAt(L, x, y) === 'W' && !greenBox) continue;
    }
    out.add(k);
  }
  for (const k of t.swept) out.add(k);
  // exact levels: for the cells you can actually end this turn in, play the turn out and mark exactly what would hit you
  // (zebra yielding and weaving scooters react to where you stand, so "if you stayed put" isn't the whole story there)
  if (L.exact && s.status === 'play') for (const m of [null, ...Object.keys(DIRS)]) {
    const n = step(L, s, m); if (!n || n.status === 'lost') continue;
    const k = n.p.x + ',' + n.p.y;
    if (n.status === 'crash' && n.msg !== 'stroller') out.add(k); else if (n.status !== 'crash') out.delete(k);
  }
  return out;
}


// for the next n traffic ticks (player standing still), the first tick at which a car drives into each cell
function dangerTimeline(L, s, n) {
  const out = new Map();
  let cur = cloneState(s); cur.status = 'play';
  for (let k = 1; k <= n; k++) {
    for (const key of dangerCells(L, cur)) if (!out.has(key)) out.set(key, k);
    const nx = cloneState(cur); trafficTick(L, nx, false); cur = nx;
  }
  return out;
}

function stateKey(L, s) {
  return s.p.x + ',' + s.p.y + ',' + (L.who === 'rider' ? s.p.f + (s.p.cut ? '*' : '') : '') + '|' +
    s.kids.map(k => k.x + ',' + k.y).join(';') + '|' + s.push.map(p => p.k[0] + p.x + ',' + p.y).sort().join(';') + '|' +
    s.cars.map(c => c.lane + ':' + c.i + (c.v === '1' ? '' : c.v) + (c.w ? '@' + c.w : '')).sort().join(';') + '|' + (s.tick % (L.period || 840));
}

// opts.legal: never take a ticket (on softTickets levels a ticket otherwise only costs a goal)
function solve(L, maxDepth = 80, limit = 400000, opts = {}) {
  const s0 = initState(L);
  let frontier = [{ s: s0, path: '' }];
  const seen = new Set([stateKey(L, s0)]);
  const moves = [null, 'left', 'up', 'down', 'right'];
  for (let d = 0; d < maxDepth && frontier.length; d++) {
    const next = [];
    for (const { s, path } of frontier) {
      for (const m of moves) {
        const n = step(L, s, m);
        if (!n) continue;
        if (opts.legal && n.tickets > (s.tickets || 0)) continue;
        const np = path + (m ? m[0].toUpperCase() : '.');
        if (n.status === 'win') return { steps: d + 1, path: np, explored: seen.size };
        if (n.status !== 'play') continue;
        const k = stateKey(L, n);
        if (seen.has(k)) continue;
        seen.add(k);
        next.push({ s: n, path: np });
      }
    }
    if (seen.size > limit) return { steps: -1, explored: seen.size, reason: 'limit' };
    frontier = next;
  }
  return { steps: -1, explored: seen.size };
}

if (typeof module !== 'undefined') module.exports = { doorOpen, spawnAt, stateKey, dirOf, dangerTimeline, dangerCells, parseLevel, initState, step, solve, lightAt, tileAt, carCell };
// ===== END CORE =====
