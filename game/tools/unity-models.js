// Takes the models of the street-corner look (game/look-street.js) out of the web page and writes them down for Unity:
//   unity/Assets/Resources/Art/models.bytes  every model, with its moving parts, colours and material codes
//   unity/Assets/Resources/Art/paper.png     everything lettered: shop signs, number plates, paint on the road
// Usage: node game/tools/unity-models.js, then open the address it prints in a browser. It stops by itself when the files are written.
const http = require('http'), fs = require('fs'), path = require('path');
const out = path.join(__dirname, '../../unity/Assets/Resources/Art'), PORT = 8124;

// runs inside the page's own module, so it can use everything the page can
const inPage = async () => {
  const say = t => { document.title = t; document.body.dataset.models = t; };
  try {
    setLook('street'); loadLevel(LEVELS.findIndex(l => l.id === 213), true); // builds the street once: materials, lettering, instanced town
    const models = [], blobs = []; let size = 0;
    const put = a => { const b = new Uint8Array(a.buffer, a.byteOffset, a.byteLength), at = size; blobs.push(b); size += b.length; const pad = (4 - size % 4) % 4; if (pad) { blobs.push(new Uint8Array(pad)); size += pad; } return at; };
    const S8 = v => Math.max(-127, Math.min(127, Math.round(v * 127))), enc = c => Math.round(255 * Math.min(1, Math.max(0, c <= .0031308 ? c * 12.92 : 1.055 * c ** (1 / 2.4) - .055)));
    // one mesh: equal corners are stored once. Unity's x runs the other way
    const pack = g => {
      if (!g || !g.attributes.position.count) return { count: 0, tris: 0 };
      const q = g.index ? g.toNonIndexed() : g, P = q.attributes.position.array, N = q.attributes.normal.array, C = q.attributes.color && q.attributes.color.array, E_ = q.attributes.glow && q.attributes.glow.array, T_ = q.attributes.uv && q.attributes.uv.array, n = P.length / 3;
      let far = .001; for (const v of P) far = Math.max(far, Math.abs(v)); const k = 32000 / far, seen = new Map(), idx = [], pos = [], nor = [], col8 = [], uv = [];
      for (let i = 0; i < n; i++) {
        const p = [Math.round(-P[i * 3] * k), Math.round(P[i * 3 + 1] * k), Math.round(P[i * 3 + 2] * k)], m = [S8(-N[i * 3]), S8(N[i * 3 + 1]), S8(N[i * 3 + 2])], e = E_ ? E_[i] : 0, c = C ? [enc(C[i * 3]), enc(C[i * 3 + 1]), enc(C[i * 3 + 2]), 128 + (e < 0 ? Math.round(e) : Math.min(100, Math.round(e * 40)))] : [255, 255, 255, 128], t = !C && T_ ? [Math.round(T_[i * 2] * 65535), Math.round(T_[i * 2 + 1] * 65535)] : [0, 0];
        const key = p + ',' + m.map(v => v >> 2) + ',' + c + ',' + t; let j = seen.get(key); if (j === undefined) { j = seen.size; seen.set(key, j); pos.push(...p); nor.push(...m, 0); col8.push(...c); uv.push(...t); } idx.push(j);
      }
      const tri = []; for (let i = 0; i < idx.length; i += 3) { const [a, b, c] = [idx[i], idx[i + 2], idx[i + 1]]; if (a !== b && b !== c && a !== c) tri.push(a, b, c); }
      const vn = seen.size, wide = vn > 65535; return { count: vn, tris: tri.length, wide, scale: 1 / k, at: [put(new Int16Array(pos)), put(new Int8Array(nor)), put(new Uint8Array(col8)), put(new Uint16Array(uv)), put(wide ? new Uint32Array(tri) : new Uint16Array(tri))] };
    };
    const node = (name, parent, p, s, solid, print) => ({ name, parent, x: -p.x, y: p.y, z: p.z, sx: s.x, sy: s.y, sz: s.z, solid: pack(solid), print: pack(print) });
    const ONE = V3(1, 1, 1), ZERO = V3();
    // a model made with one Kit
    const kit = (name, make) => { const k = new Kit(); paperParts.length = 0; signParts.length = 0; cats = name === 'cat' ? 0 : 1; make(k); /* one cat to a street: it is a model of its own */ for (const g of signParts) { const U_ = g.attributes.uv; for (let i = 0; i < U_.count; i++) U_.setXY(i, U_.getX(i) / 2, 1 - (1900 + ((1 - U_.getY(i)) * 1024 - 768)) / 2048); paperParts.push(g); } models.push({ name, nodes: [node('body', -1, ZERO, ONE, k.parts.length ? k.bake() : null, paperParts.length ? mergeGeometries(paperParts) : null)] }); };
    // a model with parts that move: every named group is a node, the meshes in it are baked together
    const tree = (name, root, names) => { const nodes = []; const walk = (o, parent) => { const mine = [], next = []; for (const c of o.children) if (c.isMesh && !names.has(c) && !c.children.length) mine.push(c.geometry); else next.push(c); if (o.isMesh) mine.push(o.geometry); nodes.push(node(names.get(o) || 'part', parent, parent < 0 ? ZERO : o.position, o.scale, mine.length ? mergeGeometries(mine.map(g => { const q = g.clone(); return q; })) : null, null)); const me = nodes.length - 1; for (const c of next) walk(c, me); }; walk(root, -1); models.push({ name, nodes }); };

    { const g = paperTex.image.getContext('2d'); g.drawImage(signTex.image, 0, 768, 512, 128, 0, 1900, 512, 128); }
    for (const child of [0, 1, 2, 3]) { const p = makePlayer(child); p.eyes.scale.set(1, 1, 1); tree(child ? 'kid' + child : 'you', p.g, new Map([[p.g, 'root'], [p.body, 'body'], [p.head, 'head'], [p.eyes, 'eyes'], [p.happy, 'happy'], [p.mouth, 'mouth'], [p.arms[0], 'arm0'], [p.arms[1], 'arm1'], [p.legs[0], 'leg0'], [p.legs[1], 'leg1']])); }
    for (const kind of ['stroller', 'sign', 'bin', 'cone', 'plant']) { const v = makeMover(kind); tree(kind, v.g, new Map([[v.g, 'root'], [v.body, 'body'], ...(v.baby ? [[v.baby, 'baby']] : [])])); }
    // grandma behind the door
    homeM = new THREE.Matrix4(); makeWelcome(); { const G = welcome.gran; G.g.position.set(0, 0, 0); tree('gran', G.g, new Map([[G.g, 'root'], [G.body, 'body'], [G.arms[0], 'arm0'], [G.arms[1], 'arm1']])); }
    for (const s of [-1, 1]) kit(s < 0 ? 'door0' : 'door1', k => LOOK.doors(k, s));
    kit('home', k => LOOK.home(k, false)); kit('metro', k => LOOK.home(k, 'stairs')); kit('lift', k => LOOK.home(k, 'lift')); kit('slide', k => LOOK.slide(k));
    for (const n in WEAR) kit('wear-' + n, WEAR[n]);
    for (let i = 0; i < 8; i++) kit('scooter' + i, k => streetScooter(k, 0, 0, 0, i * .73 + .1, 0));
    ['taxi', 'sedan', 'truck', 'mini'].forEach(t => LOOK.car.body.forEach((c, i) => kit('car-' + t + i, k => streetCar(k, t, c))));
    for (const w of [2, 3]) for (const t of ['noodle', 'tools', 'moto']) [2.0, 2.76].forEach((h, i) => kit(`shop-${t}-${w}-${i}`, k => SHOPS[t](k, w, h, w * 3 + i * 5 + 4)));
    for (const w of [1, 2, 3]) for (const t of ['house', 'closed']) [2.0, 2.76].forEach((h, i) => kit(`shop-${t}-${w}-${i}`, k => SHOPS[t](k, w, h, w * 7 + i * 11 + 3)));
    for (const w of [1, 2, 3]) { for (let i = 0; i < 5; i++) if (w > 1 || i > 2) kit(`low-roof${i}-${w}`, k => { LOW.turn = i - 1; LOW.roof(k, w, .42, w * 5 + i * 3 + 2); }); for (const t of ['plot', 'tin', 'yard']) kit(`low-${t}-${w}`, k => LOW[t](k, w, .5, w * 5 + 3)); }
    kit('cat', k => cat(k, 0, 0, 0, 0));
    kit('nook', k => LOOK.nook(k, 1, 0, 0));
    for (let i = 0; i < 4; i++) { kit('bush' + i, k => bush(k, 0, 0, 0, 1, i * 7 + 1)); kit('bed' + i, k => { k.add(box(.84, .24, .84, .02), LOOK.c.bed, 0, .12, 0); bush(k, 0, .24, 0, 1.15, i * 5 + 2); }); }
    kit('pole', k => { k.add(cyl(.055, .085, 3.3, 9), '#a7a294', 0, 1.65, 0, { e: M_WALL }).add(box(.05, .05, .9), '#6b665b', 0, 3.05, 0).add(box(.05, .05, .6), '#6b665b', 0, 2.8, 0).add(cyl(.11, .11, .32, 12), '#8f8f86', -.16, 2.45, 0, { e: M_PAINT }); for (const a of [-.4, -.13, .13, .4]) k.add(cyl(.018, .025, .07, 6), '#d9d2be', 0, 3.11, a); for (let i = 0; i < 4; i++) k.add(box(.175 + i * .002, .1, .01), i % 2 ? '#d9d0b8' : '#3a3733', 0, .4 + i * .1, -.083).add(box(.175 + i * .002, .1, .01), i % 2 ? '#d9d0b8' : '#3a3733', 0, .4 + i * .1, .083); });
    kit('signal', k => k.add(cyl(.035, .045, 1.5, 10), LOOK.c.dark, 0, .69, 0).add(box(.3, .52, .16, .04), LOOK.c.dark, 0, 1.44, 0));
    kit('red', k => k.add(cyl(.095, .095, .02, 18), '#ff4a35', 0, 0, 0, { rx: Math.PI / 2, e: 1.6 })); kit('green', k => k.add(cyl(.095, .095, .02, 18), '#35ee90', 0, 0, 0, { rx: Math.PI / 2, e: 1.6 }));
    kit('manhole', k => k.add(cyl(.2, .2, .012, 18), '#5b5850', 0, 0, 0, { e: M_STEEL }));
    for (const [id, w, h] of [['slow', .7, 1.35]]) kit(id, k => paper(k, id, w, h, 0, 0, 0, { rx: -Math.PI / 2 }));
    kit('rope', k => k.add(cyl(.022, .022, 1, 7), '#fff6dc', 0, 0, .5, { rx: Math.PI / 2 }));
    // the houses and trees of the rest of the town, as the page itself made them
    { const seen = new Set(); let i = 0; world.traverse(o => { if (o.isInstancedMesh && o !== decals && o !== bitsMesh && o.geometry.attributes.glow && !seen.has(o.geometry)) { seen.add(o.geometry); models.push({ name: 'town' + i++, nodes: [node('body', -1, ZERO, ONE, o.geometry, null)] }); } }); }

    const head = new TextEncoder().encode(JSON.stringify({ models })), all = new Uint8Array(4 + head.length + (4 - head.length % 4) % 4 + size); new DataView(all.buffer).setUint32(0, head.length, true); all.set(head, 4); let at = all.length - size; for (const b of blobs) { all.set(b, at); at += b.length; }
    await fetch('/save/models.bytes', { method: 'POST', body: all }); const png = await new Promise(r => paperTex.image.toBlob(r, 'image/png')); await fetch('/save/paper.png', { method: 'POST', body: png });
    const sum = m => m.nodes.reduce((a, n) => a + n.solid.tris / 3 + n.print.tris / 3, 0); await fetch('/done', { method: 'POST', body: models.map(m => `${m.name} ${sum(m)}`).join('\n') }); say('models written');
  } catch (e) { say('failed: ' + e.stack); await fetch('/failed', { method: 'POST', body: String(e.stack) }); }
};

let page = fs.readFileSync(path.join(__dirname, '../clay3d.html'), 'utf8'); const swap = (a, b) => { if (!page.includes(a)) throw new Error('not in the page any more: ' + a); page = page.replace(a, () => b); };
swap("const W = 2048, H = 1024;", "const W = 2048, H = 2048;"); swap("document.body.dataset.ready = '1';", `document.body.dataset.ready = '1'; await (${inPage})();`);
const server = http.createServer((q, r) => {
  if (q.method === 'GET') { r.writeHead(q.url === '/' ? 200 : 404, { 'content-type': 'text/html; charset=utf-8' }); r.end(q.url === '/' ? '<!doctype html><html><head><meta charset="utf-8"></head><body>' + page + '</body></html>' : ''); return; }
  const parts = []; q.on('data', d => parts.push(d)); q.on('end', () => {
    const b = Buffer.concat(parts), f = { '/save/models.bytes': 'models.bytes', '/save/paper.png': 'paper.png' }[q.url]; r.end('ok');
    if (f) { fs.mkdirSync(out, { recursive: true }); fs.writeFileSync(path.join(out, f), b); console.log(f, (b.length / 1e6).toFixed(2) + ' MB'); }
    else { console.log(b.toString()); if (q.url === '/done') { console.log('MODELS_OK'); setTimeout(() => process.exit(0), 200); } else process.exit(1); }
  });
}).listen(PORT, '127.0.0.1', () => console.log(`open http://localhost:${PORT}/`));
