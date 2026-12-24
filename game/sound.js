// Every sound of the 3D page, made on the spot with Web Audio (no recordings). build.js puts this file into the page.
// Rules: a sound either tells you something (from which side a car comes, that you stand where the next car will hit) or
// rewards you. The pram is a music box: every push plays the next note of one tune, and getting home plays it to the end.
// Phone speakers lose nearly everything under 300 Hz, so whatever matters has overtones above that.
const TUNE = [67, 72, 74, 76, 79, 76, 74, 72, 69, 72, 76, 74, 71, 74, 72, 67]; // our own lullaby, one note a push (MIDI numbers)
const HOMECOMING = [[76, 0, 1], [79, 1, 1], [84, 2, 2], [81, 4, 1], [79, 5, 1], [76, 6, 2], [74, 8, 1], [77, 9, 1], [74, 10, 1], [71, 11, 1], [72, 12, 4]]; // [note, beat, beats]
const HOME_BASS = [[48, 0], [55, 2], [53, 4], [48, 6], [50, 8], [55, 10], [48, 12]], HOME_HIGH = [[67, 0], [72, 2], [72, 4], [67, 6], [69, 8], [67, 10], [64, 12]];
const HOME_BEAT = .17, hz = n => 440 * 2 ** ((n - 69) / 12);

function makeSound(a) { // a: an audio context, live or offline
  const main = a.createGain(), room = a.createConvolver(), wet = a.createGain(), squash = a.createDynamicsCompressor(); let foot = 0, bed = null, beds = {}, nextBird = 0, nextFar = 0, lastCar = -9, lastPass = -9, loud = 1;
  squash.threshold.value = -14; squash.ratio.value = 5; squash.attack.value = .004; squash.release.value = .16; main.connect(squash).connect(a.destination); wet.gain.value = .5; room.connect(wet).connect(main);
  { const n = Math.floor(a.sampleRate * .7), b = a.createBuffer(2, n, a.sampleRate); for (let c = 0; c < 2; c++) { const d = b.getChannelData(c); for (let i = 0; i < n; i++) d[i] = (Math.random() * 2 - 1) * (1 - i / n) ** 4 * .5; } room.buffer = b; } // houses on both sides of a narrow street
  const hiss = a.createBuffer(1, a.sampleRate * 2, a.sampleRate); { const d = hiss.getChannelData(0); for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1; }
  const near = (v, lo, hi) => Math.min(hi, Math.max(lo, v)), vary = (v, by) => v * (1 + (Math.random() * 2 - 1) * by);
  function out(vol, at, pan, echo) { const g = a.createGain(); g.gain.value = vol * loud; let o = g; if (pan && a.createStereoPanner) { const p = a.createStereoPanner(); p.pan.value = near(pan, -.9, .9); g.connect(p); o = p; } o.connect(main); if (echo) { const e = a.createGain(); e.gain.value = echo; o.connect(e).connect(room); } return g; }
  // one voice: pitch [f0, f1], rises in `up` seconds and dies away in `dur`
  function voice(f0, f1, dur, { type = 'sine', vol = .1, at = 0, up = .004, pan = 0, echo = .15, cut = 0, q = 1, band = false, wob = 0, wobHz = 6 } = {}) {
    const t = a.currentTime + at, o = a.createOscillator(), g = a.createGain(); o.type = type; o.frequency.setValueAtTime(f0, t); if (f1 !== f0) o.frequency.exponentialRampToValueAtTime(f1, t + dur);
    if (wob) { const l = a.createOscillator(), m = a.createGain(); l.frequency.value = wobHz; m.gain.value = wob; l.connect(m).connect(o.frequency); l.start(t); l.stop(t + dur + .05); }
    g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(1, t + up); g.gain.setTargetAtTime(0, t + up, Math.max(.01, (dur - up) / 4.2));
    let n = o; if (cut) { const f = a.createBiquadFilter(); f.type = band ? 'bandpass' : 'lowpass'; f.frequency.value = cut; f.Q.value = q; o.connect(f); n = f; } n.connect(g).connect(out(vol, t, pan, echo)); o.start(t); o.stop(t + dur + .08);
  }
  // a breath of noise through a filter that slides from f0 to f1
  function air(f0, f1, dur, { vol = .1, at = 0, up = .004, pan = 0, pan1 = pan, echo = .12, type = 'bandpass', q = .8 } = {}) {
    const t = a.currentTime + at, s = a.createBufferSource(), f = a.createBiquadFilter(), g = a.createGain(); s.buffer = hiss; s.loop = true; f.type = type; f.Q.value = q; f.frequency.setValueAtTime(f0, t); f.frequency.exponentialRampToValueAtTime(f1, t + dur);
    g.gain.setValueAtTime(0, t); g.gain.linearRampToValueAtTime(1, t + up); g.gain.setTargetAtTime(0, t + up, Math.max(.008, (dur - up) / 4)); s.connect(f).connect(g); const o = out(vol, t, 0, echo);
    if (a.createStereoPanner && (pan || pan1)) { const p = a.createStereoPanner(); p.pan.setValueAtTime(near(pan, -.9, .9), t); p.pan.linearRampToValueAtTime(near(pan1, -.9, .9), t + dur); g.connect(p).connect(o); } else g.connect(o); s.start(t, Math.random()); s.stop(t + dur + .1);
  }
  const box_ = (n, at = 0, vol = .13, dur = 1.1) => { const f = vary(hz(n), .0012); voice(f, f, dur, { vol, at, echo: .5 }); voice(f * 3.01, f * 3.01, dur * .35, { vol: vol * .3, at, echo: .3 }); voice(f * 5.43, f * 5.43, .12, { vol: vol * .16, at, echo: .2 }); air(4200, 3000, .02, { vol: vol * .25, at }); }; // a steel tooth plucked by a pin
  const quack = (at = 0, vol = .16, up = 1) => { for (const [c, v] of [[950, 1], [1900, .5]]) voice(430 * up, 230 * up, .2, { type: 'sawtooth', cut: c * up, q: 4, band: true, vol: vol * v, at, up: .012, wob: 26, wobHz: 38 }); };
  const beep = (at, pan, vol, d = .11) => { for (const f of [520, 655]) voice(f, f * .995, d, { type: 'square', cut: 2100, vol: vol * .5, at, up: .006, pan, echo: .35 }); };
  const S = {
    main, box: i => box_(TUNE[i % TUNE.length], 0, .1),
    // rubber boots: left and right differ a little; the road sounds duller than the tiles
    step(road) { foot ^= 1; const p = (foot ? 1 : .88) * vary(1, .05); air((road ? 520 : 1150) * p, 260, .06, { vol: road ? .3 : .24, q: 1.1 }); voice(300 * p, 150, .07, { vol: .11 }); if (!road) voice(1500 * p, 1150 * p, .035, { type: 'triangle', vol: .022 }); },
    wait() { voice(1050, 1050, .05, { type: 'triangle', vol: .05 }); voice(790, 790, .07, { type: 'triangle', vol: .05, at: .11 }); }, // tick, tock
    bump() { voice(410, 190, .12, { type: 'triangle', vol: .2 }); air(700, 250, .07, { vol: .22 }); quack(.05, .035, 1.25); },
    push(kind, n, pan) { // n: how many pushes so far
      if (kind === 'stroller') { air(900, 1500, .17, { vol: .05, up: .05, pan }); box_(TUNE[n % TUNE.length], .02); }
      else if (kind === 'bin') { air(420, 620, .24, { vol: .42, up: .04, pan, q: 2 }); voice(165, 120, .2, { type: 'triangle', vol: .16, pan }); for (let i = 0; i < 3; i++) voice(vary(420, .1), 300, .03, { type: 'square', cut: 1400, vol: .035, at: .03 + i * .06, pan }); }
      else { air(2300, 1500, .2, { vol: .09, up: .03, pan, q: 3 }); voice(690, 640, .1, { type: 'triangle', vol: .05, pan }); voice(1730, 1700, .16, { vol: .018, pan, at: .02 }); } },
    hum(n, k) { const f = hz(TUNE[n % TUNE.length] + 12); for (let i = 0; i < Math.min(k, 3); i++) voice(f * (.97 + i * .006), f * (1 + i * .006), .13, { type: 'triangle', vol: .05 / Math.sqrt(k), at: .05 + i * .035, up: .02, echo: .3 }); }, // the children hum the tune as they walk
    back() { voice(420, 760, .1, { type: 'triangle', vol: .07 }); air(1200, 3200, .1, { vol: .04, up: .05 }); }, tap() { voice(880, 660, .05, { type: 'triangle', vol: .09 }); air(2600, 1800, .02, { vol: .08 }); },
    // traffic moves one place: you hear only the closest car, from its side of the screen
    car(d, pan) { if (a.currentTime - lastCar < .12) return; lastCar = a.currentTime; const v = near(1.25 - d * .3, 0, 1) ** 1.5; if (v < .04) return; voice(vary(92, .06), 128, .24, { type: 'sawtooth', cut: 640, vol: .085 * v, up: .07, pan, echo: .1 }); air(420, 640, .24, { vol: .085 * v, up: .08, pan }); },
    // right past your nose; when it happens step after step, the later ones are softer
    whoosh(p0, p1) { const t = a.currentTime; if (t - lastPass < 2.2) loud *= .4; lastPass = t; air(620, 2100, .16, { vol: .3, up: .1, pan: p0, pan1: (p0 + p1) / 2 }); air(1900, 380, .34, { vol: .3, at: .12, up: .03, pan: (p0 + p1) / 2, pan1: p1 }); voice(185, 118, .4, { type: 'sawtooth', cut: 720, vol: .07, up: .12, pan: p1 }); },
    // you stand where the next car goes: it honks once, and your heart is all you hear
    warn(pan) { beep(0, pan, .1); beep(.17, pan, .1, .15); }, heart() { for (const [t, v] of [[0, 1], [.19, .7]]) { voice(190, 80, .15, { vol: .24 * v, at: t, echo: 0 }); voice(560, 300, .07, { type: 'triangle', vol: .17 * v, at: t, echo: 0 }); air(900, 400, .05, { vol: .3 * v, at: t, echo: 0 }); } },
    crash(pan) { beep(0, pan, .3, .55); air(1500, 160, .4, { vol: .55, at: .16, type: 'lowpass' }); voice(170, 45, .35, { vol: .4, at: .16 }); quack(.3, .2, 1.1); quack(.52, .13, .9); for (let i = 0; i < 4; i++) voice(vary(2600, .3), 1700, .09, { vol: .025, at: .3 + i * .07 }); },
    brake(pan) { beep(0, pan, .3, .55); air(3400, 1700, .42, { vol: .3, at: .06 }); voice(1950, 1420, .4, { type: 'sawtooth', vol: .05, at: .06 }); voice(1310, 1010, .4, { type: 'sawtooth', vol: .035, at: .08 }); quack(.5, .16, 1.15); }, // tyres, no thud
    lose() { box_(67, 0, .09); box_(63, .22, .09, 1.4); },
    door() { voice(330, 520, .34, { type: 'sawtooth', cut: 1500, q: 7, band: true, vol: .05, up: .1, wob: 18, wobHz: 17 }); air(900, 300, .09, { vol: .2, at: .34 }); }, chime() { box_(79, 0, .1); box_(76, .2, .1); box_(72, .4, .1, 1.6); },
    hello() { voice(520, 760, .13, { type: 'triangle', vol: .08, up: .02, wob: 12, wobHz: 11, echo: .3 }); voice(800, 560, .24, { type: 'triangle', vol: .08, at: .15, up: .02, wob: 14, wobHz: 11, echo: .3 }); },
    giggle(at = 0) { for (let i = 0; i < 4; i++) voice(1080 + i * 60, 1420 + i * 40, .07, { type: 'triangle', vol: .045, at: at + i * .105, up: .015, echo: .3 }); },
    // the whole tune. A better walk gets a fuller band: 1 star the music box, 2 with bass, 3 with a second voice and bells
    win(stars) { for (const [n, t, l] of HOMECOMING) box_(n, t * HOME_BEAT, .14, .7 + l * .3); if (stars > 1) for (const [n, t] of HOME_BASS) { voice(hz(n), hz(n), .5, { type: 'triangle', vol: .13, at: t * HOME_BEAT, up: .012 }); voice(hz(n + 12), hz(n + 12), .3, { vol: .05, at: t * HOME_BEAT }); }
      if (stars > 2) { for (const [n, t] of HOME_HIGH) box_(n, t * HOME_BEAT + .008, .06); [84, 88, 91, 96].forEach((n, i) => box_(n, (12.5 + i * .5) * HOME_BEAT, .05, 1.5)); } },
    star(i, on) { if (on) { box_([72, 76, 79][i], 0, .16, 1.3); box_([84, 88, 91][i], .05, .07, 1.2); air(5200, 7800, .16, { vol: .035, up: .03 }); } else voice(240, 200, .06, { type: 'triangle', vol: .05 }); },
    paper() { for (let i = 0; i < 2; i++) { voice(320, 90, .09, { type: 'triangle', vol: .22, at: i * .12 }); air(2400, 700, .16, { vol: .22, at: i * .12 }); } },
    // what the place sounds like when nothing happens: a far road, now and then a sparrow or a scooter; rain; cicadas; the sea
    place(id) { if (bed === id) return; bed = id; nextBird = nextFar = 0; if (id && !beds[id]) { const g = beds[id] = a.createGain(); g.gain.value = 0; g.connect(main); const lay = (type, f, q, vol, lfo, depth) => { const s = a.createBufferSource(), b = a.createBiquadFilter(), v = a.createGain(); s.buffer = hiss; s.loop = true; b.type = type; b.frequency.value = f; b.Q.value = q; v.gain.value = vol; s.connect(b).connect(v).connect(g); s.start(a.currentTime, Math.random()); if (lfo) { const l = a.createOscillator(), m = a.createGain(); l.frequency.value = lfo; m.gain.value = depth; l.connect(m).connect(v.gain); l.start(); } };
        if (id === 'sea') { lay('lowpass', 620, .3, .075, .11, .055); lay('bandpass', 2600, .4, .012, .11, .011); } else { lay('bandpass', 330, .5, id === 'comic' ? .022 : .04, .07, .012); if (id === 'night') { lay('bandpass', 2600, .3, .05, .13, .008); lay('highpass', 6000, .3, .012); } if (id === 'sunny') { lay('bandpass', 5100, 9, .03, 19, .02); lay('bandpass', 4300, 11, .02, .21, .014); } } }
      for (const k in beds) beds[k].gain.setTargetAtTime(k === id ? 1 : 0, a.currentTime, .5); },
    tick() { const t = a.currentTime; if (bed !== 'street' && bed !== 'sunny') return; if (!nextBird) { nextBird = t + 2 + Math.random() * 3; nextFar = t + 9 + Math.random() * 8; }
      if (t > nextBird) { nextBird = t + 5 + Math.random() * 9; const p = Math.random() * 1.4 - .7, n = 2 + Math.floor(Math.random() * 3), f = vary(3300, .12); for (let i = 0; i < n; i++) voice(f * vary(1, .06), f * 1.28, .055, { vol: .016, at: i * .13, up: .012, pan: p, echo: .6 }); }
      if (t > nextFar) { nextFar = t + 16 + Math.random() * 18; const d = Math.random() < .5 ? 1 : -1; voice(118, 92, 2.6, { type: 'sawtooth', cut: 520, vol: .022, up: 1.1, pan: d * .7, echo: .5, wob: 3, wobHz: 23 }); } },
    mute(on) { main.gain.setTargetAtTime(on ? 0 : 1, a.currentTime, .03); },
  };
  // how loud each one is, set by measuring them (see docs/HANDOFF.md): small things you do are soft but clear on a phone
  const LOUD = { step: 5, wait: 3.6, bump: 3.6, push: 3, hum: 1.4, back: 5, tap: 6, car: 2.8, whoosh: 2.8, warn: 4, heart: 1.8, crash: 1.4, brake: 1.4, lose: 1.6, door: 4, chime: 1.4, hello: 3.2, giggle: 4.5, win: 1.4, star: 1.5, paper: 2.4, box: 1.6 };
  for (const k in LOUD) { const f = S[k]; S[k] = (...x) => { loud = k === 'push' ? { stroller: 1.6, bin: 3.4 }[x[0]] || 7 : LOUD[k]; f(...x); loud = 1; }; }
  return S;
}
