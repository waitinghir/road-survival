// The three looks of the 3D page. The engine (template3d.html) lays out the level and calls into the current look for
// colours, houses, light (GLSL), sky and the final picture. Rule for all of them: yellow, blue, red and green are taken
// (you / can be pushed / will hit you / the goal), so a look keeps them out of its houses, plants and cars' surroundings.

// ---------- 1. night rain: everything is dark except what matters. The road is wet and really mirrors the town ----------
const NIGHT = {
  id: 'night', name: '夜雨', tag: '霓虹倒影', R: 22, sun: [-.4, .8, .5], shadows: false, blob: true, mirror: true, spill: true, bloom: .85, bloomCut: .95, round: .03, min: 1.25, gap: 2.15, wild: .5,
  veil: '#1c1536', pin: 1.5,
  signGlow: .75, trainGlow: 1.7, beam: ['#4dffa8', .55], hullYou: '#fff3b0', hullPush: '#7cc4ff', hullGlow: 1.15,
  signs: [['#2a0f3f', '#ff7ae0'], ['#35122b', '#ffb27a'], ['#ffe9d2', '#5b1746'], ['#e8469f', '#fff2fa'], ['#1f1746', '#c9a6ff'], ['#ff9a5c', '#3a1024']],
  decal: { cR: ['#ff1e14', 1.5], cR2: ['#ff3a1e', 2.4], cStep: ['#ffffff', .8], cPush: ['#5ab4ff', 2.2], cYou: ['#ffc81f', 1.5], cGoal: ['#19e07f', 1.1] },
  c: { road: '#24263a', road2: '#222437', line: '#8a88a6', zebra: '#b9b9d6', walkBase: '#2c2c44', walk: ['#403f5e', '#3b3a58', '#454465'], kerb: '#7f7cab', step: '#5d5a83', stepTop: '#77739f', bed: '#34304f', leaf: ['#31506a', '#3b4f78', '#2b4560'], nook: '#8a7fb0', trim: '#4b4670', dark: '#16172a', wall: ['#2b2d52', '#3a2b52', '#27395a', '#332c4a', '#2d2647'], home: '#6a5a86', scoot: ['#7f84b0', '#8d80ab', '#7488a8'], rail: '#383a5c', rail2: '#4a4c75', train: '#7c80ab', trainLine: '#ff7ae0', trainWin: '#ffe2ae', ground: '#1b1c33', puff: ['#cfe0ff', '#9fc0ff'] },
  car: { body: ['#59607f', '#6d5a78', '#4d6076', '#77707f'], dark: '#101120', glass: '#1c2440', trim: '#8f93ad', glow: 1.7 },
  tall: (x, y) => 1.25 + .5 * (1 + Math.floor(hash(x * 5, y + 3) * 4) + (x < -1 || x > 12 ? 2 + Math.floor(hash(x, y + 8) * 4) : 0)),
  glsl: `
uniform sampler2D uSpill, uRefl; uniform vec4 uBox, uBeam[10];
vec3 pool(vec3 p){ return texture2D(uSpill,(p.xz-uBox.xy)/uBox.zw).rgb*2.7; }
// headlights: each car throws a cone of light forward, on the road and on whoever stands in it
vec3 beams(vec3 p, vec3 n, float flatw){ float s=0.; for(int i=0;i<10;i++){ vec4 b=uBeam[i]; vec2 d=p.xz-b.xy; float a=dot(d,b.zw), l=abs(d.x*b.w-d.y*b.z); s+=smoothstep(-.05,.5,a)*exp(-a*.5)*smoothstep(.26+a*.3,.02+a*.1,l)*mix(clamp(dot(n.xz,-b.zw)*.9+.2,0.,1.),1.,flatw); } return min(s,1.6)*vec3(.8,.72,.58)*exp(-max(p.y-.3,0.)*1.6); }
vec3 haze(){ return vec3(.10,.045,.15); }
vec3 mist(vec3 c){ return mix(c,haze(),smoothstep(.5,1.35,vA)*.86*uFog); }
vec3 lamp(vec3 p, vec3 n){ vec3 d=p-uHero; return vec3(1.,.74,.36)*(.55/(1.+dot(d,d)*1.5)); }
vec3 shade(vec3 c, float e, vec3 n, vec3 nb, vec3 p, vec3 v, float sh){
  float nv=max(dot(nb,v),0.); vec3 amb=mix(vec3(.035,.03,.085),vec3(.085,.11,.26),n.y*.5+.5), key=max(dot(n,normalize(vec3(-.5,.6,.65))),0.)*vec3(.10,.13,.27);
  vec3 far=mix(vec3(.06,.06,.17),vec3(0.),uFog);
  vec3 l=amb+key+far+pool(p+n*.45)*exp(-abs(p.y)*.5)*(n.y*.25+.75)+beams(p,n,0.)*1.5+lamp(p,n)*.55;
  vec3 r=reflect(-v,n); vec3 o=c*l+pool(p+vec3(r.x,0.,r.z)*1.3)*pow(1.-nv,3.)*.45+vec3(.25,.36,.9)*pow(1.-nv,4.)*.16*max(n.y+.3,0.);
  return mist(o+c*e*mix(2.6,1.5,uFog));
}
float ring(vec2 x, float t){ vec2 i=floor(x); float o=0.; for(int a=0;a<2;a++) for(int b=0;b<2;b++){ vec2 g=i+vec2(a,b)-.0; float h=h21(g), k=fract(t*(.7+h*.5)+h*7.); vec2 c=g+vec2(h,fract(h*17.))*.8; float d=length(x-c)-k*.55; o+=smoothstep(.07,.0,abs(d))*(1.-k)*sign(d); } return o; }
vec3 ground(vec3 c, float e, vec3 n, vec3 nb, vec3 p, vec3 v, float sh){
  if(e>1.5){ return mist(c*(.55+.5*(1.-uFog))+pool(p)*.08); }
  float wet=e; vec2 rp=vec2(ring(p.xz*3.1,uTime*1.5),ring(p.xz*3.1+31.7,uTime*1.5))*.8+(vec2(noise(p.xz*7.+uTime),noise(p.xz*7.-uTime+9.))-.5)*.35;
  float pud=smoothstep(.42,.6,fbm(p.xz*.62+3.)), nv=max(dot(nb,v),0.), grit=noise(p.xz*26.)*.35+.8; vec2 uv=gl_FragCoord.xy/uRes+rp*vec2(.010,.016)*(n.y>.5?1.:0.);
  float bl=mix(2.6,.2,pud); vec3 rf=texture2D(uRefl,uv,bl).rgb*.4+texture2D(uRefl,uv+vec2(0.,.012),bl+.6).rgb*.35+texture2D(uRefl,uv-vec2(0.,.016),bl+1.2).rgb*.25;
  vec3 l=mix(vec3(.035,.03,.085),vec3(.085,.11,.26),n.y*.5+.5)+pool(p)*1.15+beams(p,n,step(.5,n.y))*2.2+lamp(p,n)*1.1;
  float fr=mix(.34,1.,pow(1.-nv,2.2))*mix(.5,1.15,pud)*mix(.8,1.,step(.8,wet))*step(.5,n.y);
  return mist(c*l*mix(grit,.62,pud*wet)+rf*fr*2.3+vec3(.5,.6,.9)*max(rp.x,0.)*.05*wet);
}`,
  // from above: the lights are where the villages really are
  isle: `vec3 isle(float h, float coast, float lit, float glow, vec3 n, vec3 p, vec3 v, float line){
      float moon=max(dot(n,normalize(vec3(-.75,.45,-.35))),0.), sea=1.-smoothstep(-.03,.03,coast); vec3 c=mix(vec3(.018,.022,.07),vec3(.10,.12,.30),moon)*(1.+h*2.4)+vec3(.20,.24,.52)*pow(moon,2.)*smoothstep(.05,.6,h);
      vec2 q=p.xz*mix(6.5,26.,step(.45,uZoom)); vec2 i=floor(q), f=fract(q)-.5; float r=h21(i), dens=lit*lit*1.15+lit*.25; f+=(vec2(h21(i+3.),h21(i+7.))-.5)*.4; float d=step(1.-dens,r)*smoothstep(.42,.12,length(f))*(.7+.5*sin(uTime*(1.+r*3.)+r*60.)*.35);
      vec3 warm=mix(vec3(1.,.55,.22),vec3(1.,.85,.62),h21(i+11.)); warm=mix(warm,vec3(1.,.45,.85),step(.9,h21(i+19.))); c+=warm*d*(1.5+lit*2.2)*(1.-.45*uZoom)+vec3(1.,.46,.22)*(glow*glow*1.1+lit*lit*.55)*(1.-.72*uZoom);
      float w=noise(p.xz*1.6+uTime*.12)*noise(p.xz*3.1-uTime*.1); vec3 s=mix(vec3(.010,.016,.05),vec3(.035,.06,.16),w)+vec3(.10,.20,.48)*exp(-max(-coast,0.)*9.)*.5+vec3(1.,.5,.3)*glow*.30*(.6+w); c=mix(c,s,sea);
      return c+vec3(1.,.62,.25)*line*1.1; }
    vec4 puffs(vec2 p){ float k=fbm(p*.13+vec2(uTime*.02,-uTime*.008))+.35*noise(p*.9+uTime*.03)-.17; k=smoothstep(.56,.86,k); return vec4(vec3(.13,.13,.27)+.08*k,k*.55); }`,
  sky: `vec3 sky(vec2 q){ if(uFlip<0.) q.y=2.*uHy-q.y; float a=uRes.x/uRes.y, y=(q.y-uHy)/(1.-min(uHy,.9)); vec2 u=vec2((q.x-.5)*a,q.y);
    float rg=ridge(q.x*2.,3.)*2.; vec3 c=mix(vec3(.16,.06,.22),vec3(.018,.026,.085),smoothstep(-.1,1.,y)); c+=vec3(1.,.30,.36)*exp(-max(y,0.)*4.6)*.7*(1.-abs(q.x-.5)*1.4);
    float cl=fbm(u*vec2(3.,7.)+vec2(uTime*.015,0.)); c*=.75+cl*.6; if(uHy>1.05){ c=vec3(.02,.025,.07)+vec3(.13,.07,.2)*fbm(u*2.4); float s=h21(floor(gl_FragCoord.xy/2./uDpr)); c+=step(.9965,s)*(.35+.4*sin(uTime*2.+s*900.)); }
    float bx=floor(q.x*26.), hgt=.10+.22*h21(vec2(bx,3.))+.12*h21(vec2(floor(q.x*11.),9.)); if(y<hgt&&uHy<1.05){ c=mix(vec3(.10,.07,.2),c,.45); vec2 w=vec2(fract(q.x*26.*3.),fract(q.y*uRes.y/uDpr/7.)); c+=vec3(1.,.7,.42)*step(.35,w.x)*step(.5,w.y)*step(.62,h21(floor(vec2(q.x*78.,q.y*uRes.y/uDpr/7.))))*.4; }
    float tw=tower(q,uHy)*step(uHy,1.05); if(tw>0.){ vec2 w=vec2(q.x*uRes.x,q.y*uRes.y)/uDpr/3.; c=mix(vec3(.16,.12,.30),vec3(1.,.72,.45)*.9,step(.45,h21(floor(w)))*step(.3,fract(w.y))); } return uFlip<0.?c*c*2.2+c*.25:c; }`,
  final: `vec3 finish(vec2 q){ vec2 d=q-.5; float ab=dot(d,d)*.0035+uHit*.006; vec3 c=vec3(texture2D(tMain,q+d*ab*2.).r,texture2D(tMain,q).g,texture2D(tMain,q-d*ab*2.).b); c+=texture2D(tBloom,q).rgb*uBloom*.085; c*=1.15; c=c*(2.4*c+.03)/(c*(2.3*c+.62)+.14); c=mix(vec3(dot(c,vec3(.3,.59,.11))),c,1.12); c+=vec3(.012,.008,.03); c*=1.-dot(d,d)*.62; c=mix(c,vec3(1.,.95,.9),uHit*uHit*.55); return c; }`,
  house(k, o) {
    const r = n => hash(o.seed, n + 11), wall = pick(this.c.wall, r(1)), h = o.h, warm = o.side > 0, glow = pick(warm ? ['#ffc07a', '#ffd9a0', '#ffab66'] : ['#ff86d2', '#c99aff', '#ff9ac0'], r(2)), neon = pick(warm ? ['#ff8a3c', '#ffae52', '#ff6a5c'] : ['#ff3fc0', '#a85cff', '#ff5a9e'], r(13)), c = this.c;
    k.add(box(1, h, 1.5), wall, 0, h / 2, -.75).add(pane(.84, .62), glow, 0, .37, .012, { e: o.far ? .8 : 1.05 }); if (!o.far) shine(k.M, 0, 0, .55, 1.7, glow, .9);
    for (const x of [-.21, .21]) k.add(box(.03, .66, .03), wall, x, .35, .02); k.add(box(.84, .03, .03), wall, 0, .42, .02).add(box(.5, .16, .02), c.dark, -.1, .14, .02);
    if (!o.far && !o.nook) addSign(hsign(Math.floor(r(3) * 6)), k.M, 0, .87, .03); k.add(box(1.02, .05, .34), c.trim, 0, 1.03, .13);
    for (let y = 1.32, f = 0; y < h - .2; y += .5, f++) { for (const x of [-.3, 0, .3]) { const q = r(40 + f * 3 + x * 10), on = q < .5; k.add(pane(.2, .28), on ? (q < .16 ? '#b9a8ff' : q < .22 ? '#ff9ad8' : '#ffcf8f') : '#1b1d3a', x, y, .012, { e: on ? .75 : 0 }); } if (!o.far && r(60 + f) < .5) k.add(box(.24, .16, .16), c.trim, .3 * (r(70 + f) < .5 ? -1 : 1), y - .22, .08); }
    k.add(box(1.02, .08, .08), c.trim, 0, h, 0); if (r(12) < .55) { const nc = neon; k.add(box(1.0, .035, .035), nc, 0, h + .05, .05, { e: 2.2 }); if (r(14) < .5) k.add(box(.03, h - 1.05, .03), nc, .49 * (r(15) < .5 ? -1 : 1), (h + 1.05) / 2, .05, { e: 2 }); shine(k.M, 0, 0, .7, 1.7, nc, .45); } if (r(5) < .4) k.add(cyl(.17, .17, .3, 12), c.trim, .15, h + .3, -.7).add(box(.3, .12, .3), c.dark, .15, h + .08, -.7); if (r(6) < .3) k.add(cyl(.012, .012, .7, 5), c.trim, -.3, h + .35, -.4).add(ball(.03, 6), '#ff5ac8', -.3, h + .72, -.4, { e: 2.2 });
    // blade signs and neon tubes only away from the board, where they can't cover anyone
    if (!o.near && r(7) < .8) { const i = Math.floor(r(8) * 16), sx = .3 * -o.side, y = 1.5 + r(9) * Math.max(0, Math.min(h, 3) - 1.8); k.add(box(.05, .8, .34), c.dark, sx, y, .22); for (const s of [-1, 1]) addSign(vsign(i), k.M, sx + s * .03, y, .22, s * Math.PI / 2); if (!o.far) shine(k.M, sx, 0, .8, 1.9, neon, .8); }
  },
  low(k, o) { // a row of glowing vending machines, low enough to look over
    const h = Math.max(.16, Math.min(o.h, .95)), c = this.c; if (h < .55) { k.add(box(.96, h, .9), c.trim, 0, h / 2, -.5).add(box(.9, .03, .06), '#c9a6ff', 0, h + .01, -.08, { e: 1.2 }); return; }
    for (const s of [-1, 1]) { const g = pick(['#ffd9f2', '#ffe9c8', '#e6dcff'], hash(o.seed, s + 4)); k.add(box(.45, h, .5, .02), pick(['#8a3f78', '#5b4a8f', '#8f5a4a'], hash(o.seed, s + 9)), s * .24, h / 2, -.32).add(pane(.36, h * .5), g, s * .24, h * .66, -.06, { e: 1.1 }); for (let i = 0; i < 4; i++) k.add(box(.05, .1, .02), pick(['#8a3f78', '#ff9a5c', '#5b4a8f'], hash(o.seed, i * 3 + s)), s * .24 - .12 + i * .08, h * .7, -.05); }
    k.add(box(.98, .3, .5), c.trim, 0, .15, -.8); shine(k.M, 0, 0, .4, 1.5, o.side > 0 ? '#ffb56a' : '#ff7ad0', 1);
  },
  lamp(k, x, y, z, s) { k.add(cyl(.025, .04, 2.3, 6), '#3a3c5e', x, y + 1.15, z).add(box(.5, .04, .06), '#3a3c5e', x + s * .22, y + 2.28, z).add(box(.3, .035, .1), '#ffd9a0', x + s * .32, y + 2.25, z, { e: 2.6 }); spill.push([x + s * .4, z, 3, '#ffb469', .9]); (this.cones ||= []).push([x + s * .32, y, z]); },
  fill(E, spots) {
    const kinds = [0, 1, 2].map(v => { const k = new Kit(), w = this.c.wall[v]; k.add(box(1.5, 1, 1.5), w, 0, .5, 0).add(box(1.56, .03, 1.56), this.c.trim, 0, 1, 0); for (let s = 0; s < 4; s++) for (let y = 0; y < 5; y++) for (let x = 0; x < 4; x++) { const q = hash(x + s * 7 + v * 31, y * 5 + v); if (q < .55) { const a = s * Math.PI / 2, u = -.54 + x * .36; k.add(pane(.2, .11), q < .1 ? '#ff8ad4' : q < .2 ? '#b9a8ff' : '#ffc987', Math.cos(a) * u + Math.sin(a) * .756, .14 + y * .18, -Math.sin(a) * u + Math.cos(a) * .756, { ry: a, e: .8 }); } } return k.bake(); });
    copies(kinds, spots.filter(s => s[2] < .93), ([x, z, j]) => [x, 0, z, 0, 1, 1.4 + 3.2 * hash(j * 99 | 0, 3) + (Math.hypot(x, z) > 9 ? hash(j * 77 | 0, 5) * 2.2 : 0), 1], () => '#ffffff');
    { const g = new THREE.CylinderGeometry(.08, .75, 2.2, 14, 4, true); const m = new THREE.InstancedMesh(g, SHAFT('#ffb469', .22, 1.6), this.cones.length); this.cones.forEach((c, i) => m.setMatrixAt(i, m1.makeTranslation(c[0], c[1] + 1.12, c[2]))); m.frustumCulled = false; m.renderOrder = 6; world.add(m); this.cones = []; }
    // rain: streaks that live in front of the camera
    const n = 420, g = new THREE.InstancedBufferGeometry(), a = new Float32Array(n * 4); g.setAttribute('position', new THREE.Float32BufferAttribute([-.5, 0, 0, .5, 0, 0, .5, 1, 0, -.5, 0, 0, .5, 1, 0, -.5, 1, 0], 3)); for (let i = 0; i < n * 4; i++) a[i] = Math.random(); g.setAttribute('seed', new THREE.InstancedBufferAttribute(a, 4)); g.instanceCount = n;
    const m = new THREE.Mesh(g, new THREE.ShaderMaterial({ vertexShader: `attribute vec4 seed; uniform float uTime, uFog; varying float a; void main(){ float d=4.+seed.z*16.; float y=fract(seed.y-uTime*(1.1+seed.w*.6)*7./d*1.2); vec3 p=vec3((seed.x-.5)*d*1.1,(y-.5)*d*1.7,-d); p.x+=(position.x*.008+(position.y-.5)*.03)*(.6+d*.08); p.y+=position.y*(.35+d*.03); a=uFog*(.10+.16*seed.w)*position.y; gl_Position=projectionMatrix*vec4(p,1.); }`, fragmentShader: 'varying float a; void main(){ gl_FragColor=vec4(vec3(.7,.8,1.)*a,a); }', uniforms: { uTime: U.uTime, uFog: U.uFog }, transparent: true, depthWrite: false, depthTest: false, blending: THREE.AdditiveBlending })); m.frustumCulled = false; m.renderOrder = 9; world.add(m);
  },
  carExtra(E, g, front) { const m = this._cone || null, geo = new THREE.BufferGeometry(); const v = [], u = []; for (const s of [-1, 1]) { const a = [s * .24, .36, front], b = [s * .24 - .34, .06, front + 1.7], c = [s * .24 + .34, .06, front + 1.7]; v.push(...a, ...b, ...c); u.push(0, 1, 0, 0, 1, 0); } geo.setAttribute('position', new THREE.Float32BufferAttribute(v, 3)); geo.setAttribute('uv', new THREE.Float32BufferAttribute(u, 2)); geo.setAttribute('normal', new THREE.Float32BufferAttribute(v.map((_, i) => i % 3 === 1 ? 1 : 0), 3)); const mesh = new THREE.Mesh(geo, SHAFT('#ffe6b0', .42, 1.2)); mesh.frustumCulled = false; mesh.renderOrder = 4; g.add(mesh); },
  tick() {},
};
// many copies of a few baked shapes. place(spot) -> [x, y, z, turn, sx, sy, sz]
function copies(shapes, spots, place, tintOf, mat = SOLID, shadow = false) {
  // only what stands near the street needs to cast a shadow
  if (shadow) { const near = s => Math.abs(s[0]) < 12 && Math.abs(s[1]) < 17; copies(shapes.map(g => g.clone()), spots.filter(s => !near(s)), place, tintOf, mat, false); spots = spots.filter(near); }
  shapes.forEach((g, v) => { const list = spots.filter((_, i) => i % shapes.length === v); if (!list.length) return; const m = new THREE.InstancedMesh(g, mat, list.length); list.forEach((s, i) => { const [x, y, z, t, a, b, c] = place(s); m1.compose(ps1.set(x, y, z), q1.setFromEuler(e1.set(0, t, 0)), sc1.set(a, b, c)); m.setMatrixAt(i, m1); m.setColorAt(i, col.set(tintOf(s))); }); if (shadow) m.layers.enable(1); m.frustumCulled = false; world.add(m); });
}

// ---------- 2. a clear day on the island: a pale, soft world, so the few strong colours are the game ----------
const SUNNY = {
  id: 'sunny', name: '晴天', tag: '柔和明亮', veil: '#fff6f4', you: ['#ffe640', '#ffd21a'], R: 20, sun: [-.62, .72, .3], shadows: true, soft: .0013, bloom: .5, bloomCut: 1.0, round: .05, min: 1.0, gap: 1.75, wild: 1.1,
  signGlow: .1, trainGlow: .1, beam: ['#6dffb0', .5], hullYou: '#ffffff', hullPush: '#ffffff',
  signs: [['#ffffff', '#8b83c4'], ['#efe6ff', '#7a6fb8'], ['#ffe9ef', '#b06a8c'], ['#8f88c8', '#ffffff']],
  decal: { cR: ['#ff3a30'], cR2: ['#ff6e60'], cStep: ['#ffffff'], cPush: ['#2583ff'], cYou: ['#ffcf00'], cGoal: ['#19c877'] },
  c: { road: '#9793c6', road2: '#928ec2', line: '#ffffff', zebra: '#ffffff', walkBase: '#d9d0e6', walk: ['#f7f1f5', '#f3ebf3', '#fbf6f8'], kerb: '#ffffff', step: '#e2d3e6', stepTop: '#fffafc', bed: '#e6d3e2', leaf: ['#cdb4ee', '#dcc8f6', '#bda0e4', '#ecdcfa'], nook: '#c9b8e0', trim: '#ffffff', dark: '#6f6a96', wall: ['#fff8f4', '#f6efff', '#fff0f0', '#f1f3ff'], home: '#fffdf6', scoot: ['#d5cfe6', '#cbc4df', '#ddd2e4'], rail: '#ffffff', rail2: '#e4dcf2', train: '#ffffff', trainLine: '#b9a8e6', trainWin: '#8f88c8', ground: '#ffffff', puff: ['#ffffff', '#ffe6f0'] },
  car: { body: ['#ff6f61', '#ff8a70', '#f2566b', '#ff9a8c'], dark: '#5a5480', glass: '#5b5f94', trim: '#fff4f0', glow: .5 },
  tall: (x, y) => .95 + .5 * Math.floor(hash(x * 5, y + 3) * 2.5),
  glsl: `
float cloudy(vec3 p){ return smoothstep(.52,.72,fbm(p.xz*.13+vec2(uTime*.05,uTime*.02))); }
vec3 mist(vec3 c){ return mix(c,vec3(1.,.90,.88),smoothstep(.45,1.3,vA)*.62*uFog); }
vec3 shade(vec3 c, float e, vec3 n, vec3 nb, vec3 p, vec3 v, float sh){
  float d=dot(n,uSun)*.5+.5, l=smoothstep(.36,.74,d)*mix(.0,1.,sh); l*=1.-.45*cloudy(p); float nv=max(dot(nb,v),0.);
  vec3 cool=mix(vec3(.46,.42,.74),vec3(.58,.60,.90),n.y*.5+.5), warm=vec3(1.0,.93,.84); vec3 o=c*mix(cool,warm,l); o+=vec3(1.,.86,.8)*pow(1.-nv,3.)*.22; o+=c*vec3(.16,.05,.1)*smoothstep(.4,0.,p.y)*(1.-n.y);
  return mist(o+c*e);
}
vec3 ground(vec3 c, float e, vec3 n, vec3 nb, vec3 p, vec3 v, float sh){
  if(e>1.5){ float h=.8-.5*smoothstep(14.,20.,-p.x+5.*noise(vec2(p.z*.2,3.)));
    vec3 g=mix(vec3(.86,.70,.86),vec3(.93,.82,.92),noise(p.xz*1.3)); vec3 sea=mix(vec3(.30,.44,.86),vec3(.50,.68,.98),smoothstep(.2,.45,h)); sea+=smoothstep(.75,.9,noise(p.xz*2.6+vec2(uTime*.35,0.)))*.10; float foam=smoothstep(.03,.0,abs(h-.452+.012*sin(uTime*1.4+p.x)));
    c=mix(sea,vec3(1.,.95,.86),smoothstep(.44,.46,h)); c=mix(c,g,smoothstep(.485,.51,h)); c=mix(c,vec3(1.),foam*.8); }
  else c*=.985+.03*noise(p.xz*9.);
  return shade(c,0.,n,nb,p,v,sh);
}`,
  isle: `vec3 isle(float h, float coast, float lit, float glow, vec3 n, vec3 p, vec3 v, float line){
      float d=dot(n,normalize(vec3(-.7,.55,-.4)))*.5+.5, l=smoothstep(.45,.92,d), cs=smoothstep(.5,.75,fbm((p.xz+vec2(1.6,1.2))*.13+vec2(uTime*.02,-uTime*.008))+.35*noise((p.xz+vec2(1.6,1.2))*.9+uTime*.03)-.17)*.35; l*=1.-cs;
      vec3 c=mix(vec3(.80,.86,.60),vec3(.42,.66,.50),smoothstep(.004,.06,h)); c=mix(c,vec3(.40,.52,.62),smoothstep(.10,.38,h)); c=mix(c,vec3(.98,.96,1.),smoothstep(.50,.78,h)); c=mix(c,vec3(1.,.90,.80),smoothstep(.12,.55,lit)*.85);
      c*=mix(vec3(.50,.48,.82),vec3(1.10,1.03,.93),l); float w=noise(p.xz*1.3+uTime*.25), dp=max(-coast,0.); vec3 s=mix(vec3(.45,.80,.92),vec3(.22,.45,.86),smoothstep(0.,.75,dp)); s+=smoothstep(.78,.9,w)*.10; s=mix(s,vec3(1.),smoothstep(.06,.0,abs(dp-.10-.05*sin(uTime*.9+w*3.)))*.55); s*=1.-cs*.5;
      c=mix(vec3(1.,.95,.82),c,smoothstep(.0,.10,coast)); c=mix(s,c,smoothstep(-.03,.03,coast)); return mix(c,vec3(1.),line*.95); }
    vec4 puffs(vec2 p){ float k=fbm(p*.13+vec2(uTime*.02,-uTime*.008))+.35*noise(p*.9+uTime*.03)-.17; k=smoothstep(.56,.72,k); return vec4(vec3(1.,.98,.98)-.08*(1.-k),k*.78); }`,
  sky: `vec3 sky(vec2 q){ float a=uRes.x/uRes.y, y=clamp((q.y-min(uHy,.0+uHy))/(1.-min(uHy,.8)),-1.,1.); vec2 u=vec2((q.x-.5)*a,q.y); if(uHy>1.05) y=q.y*1.1-.1;
    vec3 c=mix(vec3(1.,.88,.84),vec3(.42,.66,1.),smoothstep(-.05,.75,y)); c=mix(c,vec3(.30,.52,.98),smoothstep(.7,1.4,y+.2)); vec2 s=u-vec2(-.13,uHy>1.05?.86:uHy+.10); c+=vec3(1.,.8,.6)*exp(-dot(s,s)*60.)*.55; c=mix(c,vec3(1.,.985,.95),smoothstep(.052,.049,length(s)));
    float k=fbm(u*vec2(4.,9.)+vec2(uTime*.02,0.)); c=mix(c,vec3(1.,.97,.98),smoothstep(.5,.72,k)*.75); if(uHy<1.05){ float z=q.y-uHy; c=mix(c,vec3(.72,.76,.98),step(z,ridge(q.x*1.4,2.)*1.25)*.8); c=mix(c,vec3(.80,.80,.96),tower(q,uHy)); c=mix(c,vec3(.80,.80,.97),step(z,ridge(q.x*2.,7.)*.75)); } return c; }`,
  final: `vec3 finish(vec2 q){ vec2 d=q-.5; vec3 c=texture2D(tMain,q).rgb; c+=texture2D(tBloom,q).rgb*uBloom*.10; c=mix(c,vec3(1.,.9,.88),uHit*.4); c=c/(1.+max(c-1.,0.)); c=mix(vec3(dot(c,vec3(.3,.59,.11))),c,1.26); c=pow(c,vec3(1.22)); c*=1.-dot(d,d)*.16; return c; }`,
  // a townhouse as they are here: arcade below, balconies with plants, water tank or a tin shed on the flat roof
  house(k, o) {
    const c = this.c, r = n => hash(o.seed, n + 11), w = pick(c.wall, r(1)), h = o.h, a = pick(['#c9bfee', '#e9bfd3', '#d6ccf4', '#f0cbd8'], r(2)), D = '#8f88bf';
    k.add(box(.98, h, 1.3, .03), w, 0, h / 2, -.7).add(box(.84, .6, .03), D, 0, .34, -.04).add(box(.5, .56, .03), pick(['#efe9fb', '#d8d0f0', '#fbe9f0'], r(3)), -.14, .33, -.03); for (let i = 0; i < 4; i++) k.add(box(.5, .015, .02), '#c4bae4', -.14, .14 + i * .12, -.01); for (const s of [-.45, .45]) k.add(box(.09, .7, .12), w, s, .35, 0);
    k.add(box(1, .2, .08, .02), a, 0, .8, .01).add(box(.6, .05, .02), '#ffffff', 0, .8, .055);
    for (let y = 1.16, f = 0; y < h - .12; y += .5, f++) { k.add(box(.78, .3, .03), D, 0, y, -.045).add(box(.04, .3, .04), '#ffffff', 0, y, -.03).add(box(.86, .05, .2), '#ffffff', 0, y - .2, .03).add(box(.86, .02, .02), '#ffffff', 0, y - .06, .12); for (let i = 0; i < 5; i++) k.add(box(.015, .13, .015), '#ffffff', -.4 + i * .2, y - .12, .12); if (r(20 + f) < .7) for (let i = 0; i < 3; i++) k.add(ball(.07, 7), c.leaf[(i + f) & 3], (r(30 + f) - .5) * .5 + i * .1, y - .1, .07); if (r(40 + f) < .5) k.add(box(.8, .02, .2), a, 0, y + .2, .04, { rx: .4 }); }
    k.add(box(1, .1, .05), '#ffffff', 0, h + .03, -.07).add(box(.05, .1, 1.3), '#ffffff', .475, h + .03, -.7).add(box(.05, .1, 1.3), '#ffffff', -.475, h + .03, -.7);
    if (r(5) < .5) k.add(box(.8, .3, .7), '#efe8f8', 0, h + .15, -.85).add(box(.94, .04, .9), a, 0, h + .36, -.8, { rx: .16 }); else { k.add(cyl(.17, .17, .34, 14), '#e4e2f2', .16, h + .36, -.8).add(cyl(.02, .17, .08, 14), '#cfcbe8', .16, h + .57, -.8); for (const x of [-.1, .1]) k.add(box(.03, .2, .22), D, .16 + x, h + .1, -.8); k.add(ball(.13, 8), c.leaf[1], -.26, h + .1, -.4).add(ball(.1, 8), c.leaf[3], -.2, h + .1, -.62); }
  },
  low(k, o) { const h = Math.max(.14, Math.min(o.h, .8)); k.add(box(.96, h, .8, .06), '#ffffff', 0, h / 2, -.5); for (let i = 0; i < 5; i++) { const q = .7 + hash(o.seed, i) * .75; k.add(ball(.16, 9), this.c.leaf[(i + o.seed) & 3], -.36 + (i % 3) * .34 + hash(o.seed, i + 7) * .08, h + .04, -.28 - Math.floor(i / 3) * .4, { sx: q, sy: q, sz: q }); } if (hash(o.seed, 9) < .5) k.add(ball(.05, 6), '#ffffff', .1, h + .24, -.3); },
  lamp(k, x, y, z) { k.add(cyl(.025, .035, 1.1, 8), '#ffffff', x, y + .55, z).add(ball(.11, 12), '#fff2cf', x, y + 1.14, z, { e: .35 }); },
  fill(E, spots, o) {
    const tree = c => { const k = new Kit(); k.add(cyl(.05, .07, .5, 6), '#b79bb8', 0, .25, 0).add(ball(.36, 10), c[0], 0, .72, 0).add(ball(.26, 9), c[1], .22, .58, .1).add(ball(.24, 9), c[2], -.2, .6, -.08).add(ball(.2, 8), c[3], .02, 1.0, .04); return k.bake(); };
    const land = ([x]) => x > -14, far = spots.filter(land); copies([tree(this.c.leaf), tree(['#fbd3e2', '#fff3f7', '#f5bcd2', '#ffe3ec'])], far.filter(s => s[2] < .22), ([x, z, j]) => { const s = .75 + hash(j * 999 | 0, 2) * .8; return [x, -.08, z, j * 9, s, s, s]; }, () => '#ffffff', SOLID, true);
    const kinds = [0, 1, 2].map(v => { const h = new Kit(); h.add(box(1.5, 1, 1.4), '#ffffff', 0, .5, 0).add(box(1.56, .05, 1.46), '#ffffff', 0, 1, 0); for (let s = 0; s < 4; s++) for (let y = 0; y < 3; y++) for (let x = 0; x < 3; x++) { const a = s * Math.PI / 2, u = -.46 + x * .46, q = s % 2 ? .755 : .705; h.add(pane(.28, .16), '#a7a1da', Math.cos(a) * u + Math.sin(a) * q, .2 + y * .28, -Math.sin(a) * u + Math.cos(a) * q, { ry: a }); } if (v < 2) h.add(v ? box(1.1, .16, .8) : cyl(.25, .25, .22, 12), v ? '#dccdf2' : '#e4e2f2', .1, 1.1, 0); return h.bake(); });
    copies(kinds, far.filter(s => s[2] >= .22 && s[2] < .97), ([x, z, j]) => [x, -.05, z, 0, 1, 1 + hash(j * 99 | 0, 3) * 2.1, 1], ([, , j]) => pick(['#fff6f2', '#ece4ff', '#ffe6ee', '#e6eaff', '#fff0e2'], j * 3.3), SOLID, true);
    // wind turbines on the coast, drifting clouds, balloons and a flock of birds: the island is never still
    this.mv = []; for (const [x, z] of [[-o.span / 2 - 11.5, -7], [-o.span / 2 - 11, -17], [-o.span / 2 - 12, 4]]) { new Kit().at(x, 0, z).add(cyl(.05, .11, 5, 10), '#ffffff', 0, 2.5, 0).add(box(.16, .16, .4, .05), '#ffffff', 0, 5, .05).mesh(); const g = new THREE.Group(), b = new Kit(); for (let i = 0; i < 3; i++) { const a = i * Math.PI * 2 / 3; b.add(box(.13, 1.9, .03), '#ffffff', -Math.sin(a) * .95, Math.cos(a) * .95, 0, { rz: a }); } b.mesh(SOLID, g); g.position.set(x, 5, z + .3); world.add(g); this.mv.push(t => { g.rotation.z = t * 1.1 + x; }); }
    const cl = i => { const k = new Kit(); for (let a = 0; a < 6; a++) k.add(ball(.5, 10), '#ffffff', (a - 2.5) * .46, hash(a, i) * .25, (hash(a, i + 4) - .5) * .5, { sx: .7 + hash(a, i + 8) * .5, sy: .55 + hash(a, i + 9) * .35, sz: .9, e: .1 }); const m = k.mesh(SOLID, world); return m; };
    for (let i = 0; i < 13; i++) { const m = cl(i), r = o.span / 2 + 4.5 + hash(i, 2) * 15, a0 = i * 2.4, y = 3.2 + hash(i, 5) * 3.4, s = .9 + hash(i, 7) * 1.3; m.scale.setScalar(s); this.mv.push(t => { const a = a0 + t * .016 * (i % 2 ? 1 : .7); let x = Math.cos(a) * r, z = Math.sin(a) * r - 2; if (Math.abs(x) < o.span / 2 + 2.6 && z > o.zv - 3) x = Math.sign(x || 1) * (o.span / 2 + 2.6); m.position.set(x, y + Math.sin(t * .4 + i) * .2, z); }); }
    ['#cdbcf5', '#f5b8d0', '#ffd9c4'].forEach((c, i) => { const g = new THREE.Group(), k = new Kit(); k.add(ball(.8, 18), c, 0, 1.5, 0, { sy: 1.12 }); for (let j = 0; j < 4; j++) k.add(ball(.806, 18), '#ffffff', 0, 1.5, 0, { sx: .28, sy: 1.12, ry: j * Math.PI / 4 }); k.add(box(.34, .26, .34, .05), '#c7a6a0', 0, .2, 0); for (const s of [-1, 1]) k.add(box(.015, .6, .015), '#ffffff', s * .15, .55, 0); k.mesh(SOLID, g); world.add(g); const p = [[-o.span / 2 - 2.2, 3.8, o.end - 7], [o.span / 2 + 3, 4.6, o.end - 10], [o.span / 2 + 6, 3.6, 2]][i]; this.mv.push(t => { g.position.set(p[0] + Math.sin(t * .13 + i) * .8, p[1] + Math.sin(t * .5 + i * 2) * .3, p[2]); g.rotation.y = t * .1; }); });
    const flock = new THREE.Group(); world.add(flock); const wings = []; for (let i = 0; i < 7; i++) { const b = new THREE.Group(); b.position.set((i - 3) * .55, 0, Math.abs(i - 3) * .5); const w = [-1, 1].map(s => { const m = new Kit().add(box(.34, .02, .13), '#ffffff', s * .17, 0, 0, { e: .15 }).mesh(SOLID, b, true); return m; }); flock.add(b); wings.push(w); } this.mv.push(t => { const a = (t * .055) % 1; flock.position.set(-14 + a * 28, 3.4 + Math.sin(t * .5) * .3, o.end - 3 + a * 6); flock.rotation.y = -Math.PI / 2 + .2; flock.scale.setScalar(.7); wings.forEach((w, i) => { const f = Math.sin(t * 9 + i) * .6; w[0].rotation.z = -f; w[1].rotation.z = f; }); });
  },
  tick(t) { for (const f of this.mv) f(t); },
};

// ---------- 3. comic: ink lines, dots and sound words. The town is printed in one ink; only the game is in colour ----------
const COMIC = {
  id: 'comic', name: '漫畫', tag: '墨線網點', veil: '#ffffff', R: 22, sun: [-.7, .75, .35], shadows: true, soft: .0004, jitter: 0, edges: true, round: 0, min: 1.25, gap: 2.2, wild: .4, words: true, pose: 12,
  signGlow: 0, trainGlow: 0, beam: ['#35ff9a', .45], hullYou: '#14142b', hullPush: '#ffffff', hullCar: '#14142b',
  signs: [['#ffffff', '#1b1c3a'], ['#1b1c3a', '#ffffff'], ['#d3dcf2', '#1b1c3a'], ['#ffffff', '#1b1c3a']],
  decal: { cR: ['#f5121f'], cR2: ['#ff6b5e'], cStep: ['#14142b'], cPush: ['#1479ff'], cYou: ['#ffcf00'], cGoal: ['#12c46b'] },
  c: { road: '#9aa3c4', road2: '#9aa3c4', line: '#ffffff', zebra: '#ffffff', walkBase: '#ffffff', walk: ['#ffffff', '#fbfbff', '#f4f5ff'], kerb: '#ffffff', step: '#dfe4f6', stepTop: '#ffffff', bed: '#c5cce6', leaf: ['#ffffff', '#e7ebfa', '#cfd7f0'], nook: '#c5cce6', trim: '#ffffff', dark: '#22244a', wall: ['#ffffff', '#dfe5f7', '#c9d2ee', '#eef1fc'], home: '#ffffff', scoot: ['#c2cae4', '#dfe4f6', '#aeb8d8'], rail: '#ffffff', rail2: '#c5cce6', train: '#ffffff', trainLine: '#22244a', trainWin: '#22244a', ground: '#dfe5f7', puff: ['#ffffff', '#ffffff'] },
  car: { body: ['#ff4a3d', '#ff6a3d', '#f23a5e'], dark: '#1b1c3a', glass: '#2b2e5c', trim: '#ffffff', glow: 0 },
  tall: (x, y) => 1.3 + .55 * Math.floor(1 + hash(x * 5, y + 3) * 3 + (x < -1 || x > 12 ? 2 : 0)),
  glsl: `
const vec3 INK=vec3(.010,.011,.045), SKYC=vec3(.23,.62,1.);
float dots(float k){ vec2 q=mat2(.707,.707,-.707,.707)*gl_FragCoord.xy/(4.6*uDpr); return smoothstep(-.12,.12,k*.78-length(fract(q)-.5)); }
vec3 mist(vec3 c){ return mix(c,vec3(.62,.82,1.),smoothstep(.45,1.2,vA)*.8*uFog); }
vec3 shade(vec3 c, float e, vec3 n, vec3 nb, vec3 p, vec3 v, float sh){
  float d=dot(n,uSun), s=max(max(d,0.),e)*mix(.0,1.,step(.5,sh)); vec3 dk=mix(c*vec3(.34,.36,.62),INK*3.+vec3(.05,.07,.22),.35), o;
  float lit=smoothstep(.10,.14,s); float k=mix(.9,.0,smoothstep(.10,.46,s)); o=mix(dk,c,lit); o=mix(o,mix(c*vec3(.45,.5,.8),o,.15),dots(k)*lit); o=mix(o,dk*1.7,(1.-lit)*dots(.45));
  o+=step(.93,dot(reflect(-v,nb),uSun))*.35*lit; return mist(o+c*e*.2);
}
vec3 ground(vec3 c, float e, vec3 n, vec3 nb, vec3 p, vec3 v, float sh){
  float lit=n.y>.5?step(.5,sh):step(.5,sh)*step(.1,dot(n,uSun)); vec3 dk=c*vec3(.42,.46,.78); vec3 o=mix(mix(dk,c,dots(.42)*.35),c,lit); if(e>.8&&e<1.5) o=mix(o,o*.86,dots(.34)*lit); return mist(o);
}`,
  isle: `vec3 isle(float h, float coast, float lit, float glow, vec3 n, vec3 p, vec3 v, float line){
      vec3 ink=vec3(.010,.011,.045); float d=dot(n,normalize(vec3(-.7,.5,-.45))), k=smoothstep(.62,.02,d)*smoothstep(.0,.02,h); vec2 q=mat2(.707,.707,-.707,.707)*gl_FragCoord.xy/(4.2*uDpr); float dt=smoothstep(-.12,.12,k*.95-length(fract(q)-.5));
      vec3 c=mix(vec3(1.),vec3(.34,.40,.78),dt); c=mix(c,ink,smoothstep(.20,-.12,d)*.9*smoothstep(.02,.08,h)); vec2 g=abs(fract(p.xz*3.2)-.5); c=mix(c,ink,step(.30,lit)*step(max(g.x,g.y),.26));
      float dp=max(-coast,0.), wv=sin(dp*26.-uTime*1.2+noise(p.xz)*3.); vec3 s=mix(vec3(.10,.50,.98),vec3(1.),smoothstep(.86,.95,wv)*exp(-dp*2.2)); s=mix(s,vec3(1.),smoothstep(-.12,.12,.30*(1.-dp)-length(fract(q*.6)-.5))*.5);
      float px=fwidth(coast)+.006; c=mix(s,c,smoothstep(-px,px,coast)); c=mix(c,ink,smoothstep(.055+px,.055,abs(coast))); return mix(c,vec3(1.,.16,.12),line); }
    vec4 puffs(vec2 p){ float k=fbm(p*.13+vec2(uTime*.02,-uTime*.008))+.35*noise(p*.9+uTime*.03)-.17; float a=smoothstep(.62,.63,k); return vec4(mix(vec3(.010,.011,.045),vec3(1.),smoothstep(.645,.65,k)),a*.96); }`,
  sky: `vec3 sky(vec2 q){ float a=uRes.x/uRes.y; vec2 u=vec2((q.x-.5)*a,q.y-(uHy>1.05?.5:uHy-.03)); float an=atan(u.x,u.y)+uTime*.04, r=length(u), s=step(.5,fract(an*3.8197)); vec3 c=mix(vec3(.06,.42,.95),vec3(.18,.62,1.),s);
    vec2 g=mat2(.707,.707,-.707,.707)*gl_FragCoord.xy/(9.*uDpr); float d=length(fract(g)-.5); c=mix(c,vec3(1.),step(d,.62-r*1.7)); if(uHy<1.05){ float z=q.y-uHy, h=ridge(q.x*1.6,2.)*1.35, w=2.2*uDpr/uRes.y; if(z<h) c=mix(vec3(.80,.86,.98),vec3(.55,.64,.92),step(d,.30-z*2.)); if(abs(z-h)<w) c=vec3(.010,.011,.045); float t=tower(q,uHy); vec2 e=vec2(2.2*uDpr)/uRes; float o=max(max(tower(q+vec2(e.x,0.),uHy),tower(q-vec2(e.x,0.),uHy)),tower(q-vec2(0.,e.y),uHy)); if(o>.5) c=vec3(.010,.011,.045); if(t>.5) c=vec3(1.); } return c; }`,
  // ink: lines where depth or colour jumps, thicker near the camera, and a slightly misprinted colour plate
  final: `float lz(vec2 q){ float d=texture2D(tDepth,q).r*2.-1.; return 2.*uNear*uFar/(uFar+uNear-d*(uFar-uNear)); }
    vec3 finish(vec2 q){ vec2 px=uDpr*.9/uRes, d=q-.5; vec2 mis=d*length(d)*.006; vec3 c=texture2D(tMain,q).rgb; c.r=texture2D(tMain,q+mis).r; c.b=texture2D(tMain,q-mis).b;
      float z=lz(q), zl=lz(q-vec2(px.x,0.)), zr=lz(q+vec2(px.x,0.)), zu=lz(q+vec2(0.,px.y)), zd=lz(q-vec2(0.,px.y)); float e=(abs(zl+zr-2.*z)+abs(zu+zd-2.*z))/z; float ln=smoothstep(.0022,.0075,e);
      vec3 a=texture2D(tMain,q+px*.8).rgb-texture2D(tMain,q-px*.8).rgb, b=texture2D(tMain,q+vec2(px.x,-px.y)*.8).rgb-texture2D(tMain,q-vec2(px.x,-px.y)*.8).rgb; 
      if(z<uFar*.6){ ln*=smoothstep(70.,24.,z)*.6+.4; c=mix(c,vec3(.010,.011,.045),ln); }
      if(uHit>0.){ float an=atan(d.x,d.y*uRes.y/uRes.x), w=h21(vec2(floor(an*24.),floor(uTime*14.))); c=mix(c,vec3(1.),step(.34+w*.2,length(d*vec2(uRes.x/uRes.y,1.)))*step(.45,w)*step(.02,uHit)); }
      c*=.975+.05*h21(floor(gl_FragCoord.xy/uDpr)); return c; }`,
  house(k, o) {
    const c = this.c, r = n => hash(o.seed, n + 11), w = pick(c.wall, r(1)), h = o.h, D = c.dark;
    k.add(box(1, h, 1.5), w, 0, h / 2, -.75).add(box(.8, .62, .03), D, 0, .36, .01).add(box(.36, .5, .03), '#ffffff', .17, .36, .025).add(box(.28, .4, .03), '#8f9bc6', .17, .37, .035); if (!o.nook) addSign(hsign(Math.floor(r(3) * 6), .8, .22), k.M, 0, .84, .05); k.add(box(.86, .27, .05), '#ffffff', 0, .84, .015);
    for (let i = 0; i < 6; i++) k.add(box(.165, .03, .32), i % 2 ? '#ffffff' : '#7f8cbd', -.41 + i * .165, 1.02, .15, { rx: .35 });
    for (let y = 1.42, f = 0; y < h - .15; y += .55, f++) for (const x of [-.25, .25]) { k.add(box(.3, .34, .05), '#ffffff', x, y, .01).add(box(.22, .26, .05), r(30 + f * 2 + x) < .35 ? '#ffffff' : D, x, y, .02).add(box(.34, .04, .1), '#ffffff', x, y - .19, .04); }
    k.add(box(1.08, .1, .18), '#ffffff', 0, h, -.02); if (r(5) < .45 && !o.near) { k.add(cyl(.26, .26, .4, 12), '#dfe5f7', 0, h + .55, -.7).add(cyl(.02, .3, .2, 12), '#8f9bc6', 0, h + .85, -.7); for (const s of [-1, 1]) k.add(box(.04, .4, .04), D, s * .17, h + .2, -.6); }
    if (!o.near && r(7) < .7) { const i = Math.floor(r(8) * 16), sx = .3 * -o.side; k.add(box(.05, .8, .34), D, sx, 1.62, .22); for (const s of [-1, 1]) addSign(vsign(i), k.M, sx + s * .03, 1.62, .22, s * Math.PI / 2); }
  },
  low(k, o) { const h = Math.max(.16, Math.min(o.h, .9)); if (h < .5) { k.add(box(.94, h, .8), '#dfe5f7', 0, h / 2, -.5); return; } k.add(box(.5, h, .5), '#ffffff', -.22, h / 2, -.4).add(box(.4, h * .7, .4), '#c9d2ee', .26, h * .35, -.36).add(box(.06, h, .52), '#7f8cbd', -.22, h / 2, -.4); },
  lamp(k, x, y, z, s) { k.add(cyl(.03, .04, 2.0, 6), '#22244a', x, y + 1, z).add(box(.4, .06, .1), '#ffffff', x + s * .18, y + 2, z); },
  fill(E, spots) { const kinds = [0, 1, 2].map(v => { const k = new Kit(); k.add(box(1.55, 1, 1.55), '#ffffff', 0, .5, 0); for (let s = 0; s < 4; s++) for (let y = 0; y < 4; y++) for (let x = 0; x < 3; x++) if (hash(x + s * 7 + v * 31, y * 5 + v) < .8) { const a = s * Math.PI / 2, u = -.46 + x * .46; k.add(pane(.24, .13), '#22244a', Math.cos(a) * u + Math.sin(a) * .78, .17 + y * .22, -Math.sin(a) * u + Math.cos(a) * .78, { ry: a }); } if (v === 1) k.add(cyl(.3, .3, .2, 10), '#c9d2ee', 0, 1.1, 0); return k.bake(); }); copies(kinds, spots.filter(s => s[2] < .95), ([x, z, j]) => [x, 0, z, 0, 1, 1.3 + 3 * hash(j * 99 | 0, 3), 1], ([, , j]) => pick(['#ffffff', '#dfe5f7', '#c9d2ee', '#eef1fc'], j * 7.7), SOLID, false); },
  // speed lines behind anything that moves
  carExtra(E, g, front) { const k = new Kit(); for (const [x, y, l] of [[-.26, .3, .9], [.05, .62, 1.2], [.28, .42, .7]]) k.add(box(.035, .035, l), '#ffffff', x, y, -front - l / 2 - .1, { e: 1 }); const m = k.mesh(SOLID, g, false); m.name = 'speed'; },
  carTick(v, s) { const m = v.speed || (v.speed = v.g.getObjectByName('speed')); m.visible = s > .15; m.scale.z = Math.max(.05, s); },
  tick() {},
};
const LOOKS = [NIGHT, SUNNY, COMIC];
if (typeof module !== 'undefined') module.exports = {};
