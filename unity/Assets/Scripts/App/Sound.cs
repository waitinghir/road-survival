using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using W = RoadLife.App.Synth.Wave;

namespace RoadLife.App
{
    // Every sound is made in code when the app starts; there are no audio files. The recipes come from game/sound.js, which also says why each one is there:
    // a sound tells you something (from which side a car comes, that you stand where the next car will hit), rewards you, or makes the street a place.
    public class Sound : MonoBehaviour
    {
        public static bool Testing { get; private set; }
        // tests run without a sound: the Tour always, the simulator when it is started with ROAD_MUTE=1
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Quiet()
        {
            string on(string n) => System.Environment.GetEnvironmentVariable(n);
            Testing = !string.IsNullOrEmpty(on("ROAD_MUTE")) || !string.IsNullOrEmpty(on("ROAD_TOUR")); if (!Testing) return; AudioListener.volume = 0; Debug.Log("SOUND_OFF for a test");
        }

        static readonly int[] Tune = { 67, 72, 74, 76, 79, 76, 74, 72, 69, 72, 76, 74, 71, 74, 72, 67 }; // the pram's lullaby, one note a push
        static readonly (int n, int t, int l)[] Homecoming = { (76, 0, 1), (79, 1, 1), (84, 2, 2), (81, 4, 1), (79, 5, 1), (76, 6, 2), (74, 8, 1), (77, 9, 1), (74, 10, 1), (71, 11, 1), (72, 12, 4) };
        static readonly (int n, int t)[] HomeBass = { (48, 0), (55, 2), (53, 4), (48, 6), (50, 8), (55, 10), (48, 12) }, HomeHigh = { (67, 0), (72, 2), (72, 4), (67, 6), (69, 8), (67, 10), (64, 12) };
        const float Beat = .17f;

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(); readonly Dictionary<string, Func<Synth>> recipes = new Dictionary<string, Func<Synth>>();
        readonly AudioSource[] mouths = new AudioSource[12]; AudioSource street, train; int foot, mouth; float lastCar = -9, lastPass = -9, passLoud = 1, bird = 4, far = 11;

        static Synth Box(Synth s, float note, float at = 0, float vol = .13f, float dur = 1.1f) { float f = s.Vary(Synth.Hz(note), .0012f); return s.Voice(f, f, dur, vol: vol, at: at, echo: .5f).Voice(f * 3.01f, f * 3.01f, dur * .35f, vol: vol * .3f, at: at, echo: .3f).Voice(f * 5.43f, f * 5.43f, .12f, vol: vol * .16f, at: at, echo: .2f).Air(4200, 3000, .02f, vol * .25f, at); } // a steel tooth plucked by a pin
        static Synth Quack(Synth s, float at = 0, float vol = .16f, float up = 1) { foreach (var (c, v) in new[] { (950, 1f), (1900, .5f) }) s.Voice(430 * up, 230 * up, .2f, W.Saw, vol * v, at, .012f, cut: c * up, q: 4, band: true, wob: 26, wobHz: 38); return s; }
        static Synth Beep(Synth s, float at, float vol, float d = .11f) { foreach (float f in new[] { 520f, 655f }) s.Voice(f, f * .995f, d, W.Square, vol * .5f, at, .006f, cut: 2100, echo: .35f); return s; }

        void Awake()
        {
            for (int i = 0; i < mouths.Length; i++) { mouths[i] = gameObject.AddComponent<AudioSource>(); mouths[i].playOnAwake = false; }
            Write(); StartCoroutine(Make());
        }
        void Write()
        {
            var r = recipes;
            r["tap"] = () => new Synth(.4f, 1.3f).Voice(880, 660, .05f, W.Triangle, .09f).Air(2600, 1800, .02f, .08f);
            r["back"] = () => new Synth(.6f, 1.4f).Voice(420, 760, .1f, W.Triangle, .07f).Air(1200, 3200, .1f, .04f, up: .05f);
            r["dive"] = () => new Synth(3f, 1.1f).Air(240, 900, 1.3f, .12f, up: .7f, q: .6f).Air(1000, 280, 1.2f, .12f, 1.2f, .3f, q: .6f); // down through the cloud
            r["wait"] = () => new Synth(.6f, 1.8f).Voice(1050, 1050, .05f, W.Triangle, .05f).Voice(790, 790, .07f, W.Triangle, .05f, .11f); // tick, tock
            // rubber boots: left and right differ a little; the road sounds duller than the tiles
            for (int i = 0; i < 6; i++) foreach (bool road in new[] { true, false }) { int k = i; bool on = road; r[$"step{k}{on}"] = () => { var s = new Synth(.4f, 1.25f, 20 + k); float p = (k % 2 == 1 ? 1 : .88f) * s.Vary(1, .05f); s.Air((on ? 520 : 1150) * p, 260, .06f, on ? .3f : .24f, q: 1.1f).Voice(300 * p, 150, .07f, vol: .11f); return on ? s : s.Voice(1500 * p, 1150 * p, .035f, W.Triangle, .022f); }; }
            r["bump"] = () => Quack(new Synth(.8f, 1.1f).Voice(410, 190, .12f, W.Triangle, .2f).Air(700, 250, .07f, .22f), .05f, .035f, 1.25f);
            foreach (int n in Tune) { int m = n; r["box" + m] = () => Box(new Synth(1.5f, 1).Air(900, 1500, .17f, .05f, up: .05f), m, .02f); r["hum" + m] = () => { var s = new Synth(.8f, 1.4f); for (int i = 0; i < 3; i++) s.Voice(Synth.Hz(m + 12) * (.97f + i * .006f), Synth.Hz(m + 12) * (1 + i * .006f), .13f, W.Triangle, .03f, .05f + i * .035f, .02f, echo: .3f); return s; }; }
            r["bin"] = () => { var s = new Synth(.8f, 1.35f).Air(420, 620, .24f, .42f, up: .04f, q: 2).Voice(165, 120, .2f, W.Triangle, .16f); for (int i = 0; i < 3; i++) s.Voice(s.Vary(420, .1f), 300, .03f, W.Square, .035f, .03f + i * .06f, cut: 1400); return s; };
            r["push"] = () => new Synth(.8f, 2.5f).Air(2300, 1500, .2f, .09f, up: .03f, q: 3).Voice(690, 640, .1f, W.Triangle, .05f).Voice(1730, 1700, .16f, vol: .018f, at: .02f);
            for (int i = 0; i < 3; i++) { int k = i; r["car" + k] = () => { var s = new Synth(.6f, 1.1f, 40 + k); return s.Voice(s.Vary(92, .06f), 128, .24f, W.Saw, .085f, up: .07f, cut: 640, echo: .1f).Air(420, 640, .24f, .085f, up: .08f); }; }
            // right past your nose, from one side to the other
            foreach (int d in new[] { -1, 1 }) { int q = d; r["whoosh" + q] = () => new Synth(1.1f, 1.25f).Air(620, 2100, .16f, .3f, up: .1f, pan: -.8f * q, pan1: 0).Air(1900, 380, .34f, .3f, .12f, .03f, 0, .8f * q).Voice(185, 118, .4f, W.Saw, .07f, up: .12f, pan: .6f * q, cut: 720); }
            // you stand where the next car goes: it honks once, and your heart is all you hear
            r["warn"] = () => Beep(Beep(new Synth(.9f, 2f), 0, .1f), .17f, .1f, .15f);
            r["heart"] = () => { var s = new Synth(.5f, 0.9f); foreach (var (t, v) in new[] { (0, 1f), (.19f, .7f) }) s.Voice(190, 80, .15f, vol: .24f * v, at: t).Voice(560, 300, .07f, W.Triangle, .17f * v, t).Air(900, 400, .05f, .3f * v, t); return s; };
            r["quack"] = () => Quack(Quack(new Synth(.8f, 1.1f), 0, .11f, 1.35f), .17f, .13f, 1.55f);
            r["crash"] = () => { var s = Beep(new Synth(1.4f, 0.9f), 0, .3f, .55f).Air(1500, 160, .4f, .55f, .16f, low: true).Voice(170, 45, .35f, vol: .4f, at: .16f); Quack(Quack(s, .3f, .2f, 1.1f), .52f, .13f, .9f); for (int i = 0; i < 4; i++) s.Voice(s.Vary(2600, .3f), 1700, .09f, vol: .025f, at: .3f + i * .07f); return s; };
            r["brake"] = () => Quack(Beep(new Synth(1.4f, 0.7f), 0, .3f, .55f).Air(3400, 1700, .42f, .3f, .06f).Voice(1950, 1420, .4f, W.Saw, .05f, .06f).Voice(1310, 1010, .4f, W.Saw, .035f, .08f), .5f, .16f, 1.15f); // tyres, no thud
            r["lose"] = () => Box(Box(new Synth(2, 1f), 67, 0, .09f), 63, .22f, .09f, 1.4f);
            r["door"] = () => new Synth(.9f, 3.2f).Voice(330, 520, .34f, W.Saw, .05f, up: .1f, cut: 1500, q: 7, band: true, wob: 18, wobHz: 17).Air(900, 300, .09f, .2f, .34f);
            r["chime"] = () => Box(Box(Box(new Synth(2.4f, 0.9f), 79, 0, .1f), 76, .2f, .1f), 72, .4f, .1f, 1.6f);
            r["hello"] = () => new Synth(.9f, 1.8f).Voice(520, 760, .13f, W.Triangle, .08f, up: .02f, wob: 12, wobHz: 11, echo: .3f).Voice(800, 560, .24f, W.Triangle, .08f, .15f, .02f, wob: 14, wobHz: 11, echo: .3f);
            r["giggle"] = () => { var s = new Synth(1.1f, 2.8f); for (int i = 0; i < 4; i++) s.Voice(1080 + i * 60, 1420 + i * 40, .07f, W.Triangle, .045f, i * .105f, .015f, echo: .3f); return s; };
            r["paper"] = () => { var s = new Synth(.8f, 1.35f); for (int i = 0; i < 2; i++) s.Voice(320, 90, .09f, W.Triangle, .22f, i * .12f).Air(2400, 700, .16f, .22f, i * .12f); return s; };
            for (int i = 0; i < 3; i++) { int k = i; r["star" + k] = () => Box(Box(new Synth(1.8f, 1), new[] { 72, 76, 79 }[k], 0, .16f, 1.3f), new[] { 84, 88, 91 }[k], .05f, .07f, 1.2f).Air(5200, 7800, .16f, .035f, up: .03f); }
            r["unlock"] = () => { var s = new Synth(2, 0.8f); for (int i = 0; i < 4; i++) Box(s, new[] { 72, 76, 79, 84 }[i], i * .09f, .12f); return s; };
            // a gift: it lands, something in it wants out, it bursts open, and the new thing sits
            r["thud"] = () => new Synth(.6f, 1.2f).Voice(190, 70, .16f, vol: .3f).Air(700, 220, .1f, .3f, low: true).Voice(1050, 800, .05f, W.Triangle, .04f, .02f);
            r["drum"] = () => { var s = new Synth(1f, 1.1f).Air(300, 3600, .8f, .12f, up: .72f, q: 1.4f); for (int i = 0; i < 15; i++) { float k = i / 14f, at = .8f * (1 - Mathf.Pow(1 - k, .8f)) * .97f; s.Voice(210 + k * 260, 130 + k * 160, .06f, W.Triangle, .07f + k * .13f, at).Air(1700, 900, .035f, .05f + k * .1f, at); } return s; };
            r["burst"] = () =>
            {
                var s = new Synth(3.2f, .8f).Voice(240, 60, .25f, vol: .4f).Air(2600, 400, .3f, .45f).Air(5200, 8200, .9f, .05f, .05f, .06f); foreach (var (n, t, l) in new[] { (67, .06f, .5f), (72, .18f, .5f), (76, .3f, .5f), (79, .42f, .9f), (76, .66f, .4f), (79, .78f, 1.6f) }) { Box(s, n, t, .13f, l + .5f); Box(s, n + 12, t + .006f, .06f, l); }
                foreach (int n in new[] { 48, 55, 60, 64 }) s.Voice(Synth.Hz(n), Synth.Hz(n), 1.3f, W.Triangle, .07f, .78f, .02f, echo: .4f); for (int i = 0; i < 7; i++) Box(s, new[] { 84, 88, 91, 96, 91, 96, 100 }[i], 1f + i * .09f, .04f, .9f); return s;
            };
            r["worn"] = () => { var s = new Synth(2f, .95f).Voice(260, 880, .13f, W.Triangle, .16f, wob: 20, wobHz: 24); for (int i = 0; i < 5; i++) Box(s, new[] { 72, 76, 79, 84, 88 }[i], .08f + i * .06f, .11f, 1.1f); return Quack(Quack(s, .5f, .1f, 1.4f), .66f, .12f, 1.6f); };
            // the whole tune. A better walk gets a fuller band
            for (int i = 1; i < 4; i++)
            {
                int stars = i; r["win" + stars] = () =>
                {
                    var s = new Synth(4.4f, 1); foreach (var (n, t, l) in Homecoming) Box(s, n, t * Beat, .14f, .7f + l * .3f); if (stars > 1) foreach (var (n, t) in HomeBass) s.Voice(Synth.Hz(n), Synth.Hz(n), .5f, W.Triangle, .13f, t * Beat, .012f).Voice(Synth.Hz(n + 12), Synth.Hz(n + 12), .3f, vol: .05f, at: t * Beat);
                    if (stars > 2) { foreach (var (n, t) in HomeHigh) Box(s, n, t * Beat + .008f, .06f); for (int k = 0; k < 4; k++) Box(s, new[] { 84, 88, 91, 96 }[k], (12.5f + k * .5f) * Beat, .05f, 1.5f); } return s;
                };
            }
            // the place itself: now and then a sparrow, or a scooter some streets away
            for (int i = 0; i < 3; i++) { int k = i; r["bird" + k] = () => { var s = new Synth(1.1f, 1.6f, 60 + k); float f = s.Vary(3300, .12f); for (int j = 0; j < 2 + k; j++) s.Voice(f * s.Vary(1, .06f), f * 1.28f, .055f, vol: .02f, at: j * .13f, up: .012f, echo: .8f); return s; }; }
            r["scooter"] = () => new Synth(3.2f, 1.5f).Voice(118, 92, 2.6f, W.Saw, .03f, up: 1.1f, cut: 520, echo: .5f, wob: 3, wobHz: 23);
        }
        // one a frame, so that starting the app doesn't stop for it
        IEnumerator Make()
        {
            var order = new List<string>(recipes.Keys);
            yield return null; street = Loop(new Synth(9, 1, 3).Bed(330, .5f, .045f).Bed(900, .4f, .008f).Clip("street", true)); yield return null;
            // the train: wheels over the joints, two and two, as often as a carriage goes by
            { const float car = 4 / 7f; var s = new Synth(car * 8 + .5f, 1, 5).Bed(420, .6f, .05f).Bed(150, 1, .05f); for (int i = 0; i < 10; i++) foreach (var (t, v) in new[] { (0, 1f), (.13f, .8f) }) s.Air(1500, 480, .06f, .16f * v, i * car + t).Voice(310, 150, .08f, W.Triangle, .06f * v, i * car + t); train = Loop(s.Clip("train", true)); }
            foreach (var k in order) { yield return null; Get(k); }
            if (Testing) Debug.Log("SOUNDS_READY " + clips.Count);
        }
        AudioSource Loop(AudioClip c) { var a = gameObject.AddComponent<AudioSource>(); a.clip = c; a.loop = true; a.volume = 0; a.Play(); return a; }
        AudioClip Get(string k) => clips.TryGetValue(k, out var c) ? c : clips[k] = recipes[k]().Clip(k);
        public static Action<string, AudioClip, float, float, float> Heard; // for the film: what sounds, how loud, from which side, after how long
        void Say(string k, float vol = 1, float pan = 0, float at = 0) { if (Save.Data.muted || vol < .02f) return; var m = Array.Find(mouths, x => !x.isPlaying); if (!m) m = mouths[mouth = (mouth + 1) % mouths.Length]; m.Stop(); m.clip = Get(k); Heard?.Invoke(k, m.clip, vol, Mathf.Clamp(pan, -.9f, .9f), at); m.volume = vol; m.panStereo = Mathf.Clamp(pan, -.9f, .9f); if (at > 0) m.PlayDelayed(at); else m.Play(); }

        public void Tap() => Say("tap");
        public void Hello() => Say("quack");
        public void Dive() => Say("dive");
        public void Step(bool road) => Say($"step{foot = (foot + 1) % 6}{road}");
        public void Wait() => Say("wait");
        public void Bump() => Say("bump");
        public void Back() => Say("back");
        public void Push(bool pram, bool bin, int n, float pan) => Say(pram ? "box" + Tune[n % Tune.Length] : bin ? "bin" : "push", 1, pan * .7f);
        public void Hum(int n) => Say("hum" + Tune[n % Tune.Length]); // the children hum the tune as they walk
        // traffic moves one place: you hear only the closest car, from its side of the screen
        public void Car(float d, float pan) { if (Time.time - lastCar < .12f) return; lastCar = Time.time; Say("car" + UnityEngine.Random.Range(0, 3), Mathf.Pow(Mathf.Clamp01(1.25f - d * .2f), 1.5f), pan); }
        // when it happens step after step, the later ones are softer
        public void Whoosh(bool toRight) { passLoud = Time.time - lastPass < 2.2f ? Mathf.Max(.25f, passLoud * .5f) : 1; lastPass = Time.time; Say("whoosh" + (toRight ? 1 : -1), passLoud); }
        public void Warn(float pan) => Say("warn", 1, pan);
        public void Heart() => Say("heart");
        public void Crash(bool gentle, float pan) => Say(gentle ? "brake" : "crash", 1, pan * .6f);
        public void Lose() => Say("lose");
        public void Win(int stars, bool metro, bool child) { Say(metro ? "chime" : "door"); Say("win" + stars, 1, 0, .3f); Say("paper", 1, 0, .55f); if (!metro) Say("hello", 1, .3f, .95f); if (child) Say("giggle", 1, 0, 1.75f); }
        public void Star(int i) => Say("star" + i);
        public void Thud() => Say("thud");
        public void Drum() => Say("drum");
        public void Burst() => Say("burst");
        public void Worn() => Say("worn");
        public void Unlock() => Say("unlock");

        // what the street sounds like when nothing happens. x: where the train is along its bridge, 0 straight ahead
        public void Place(float dt, float x)
        {
            if (!train) return; bool on = !Save.Data.muted; float t = Time.time; street.volume = Mathf.MoveTowards(street.volume, on ? .65f + .15f * Mathf.Sin(t * .44f) : 0, dt);
            float near = Mathf.Clamp01(1.15f - Mathf.Abs(x) / 30); train.volume = Mathf.MoveTowards(train.volume, on ? near * near * .8f : 0, dt * 2); train.panStereo = Mathf.Clamp(x / 26, -.8f, .8f); if (!on) return;
            if ((bird -= dt) < 0) { bird = UnityEngine.Random.Range(5f, 14f); Say("bird" + UnityEngine.Random.Range(0, 3), 1, UnityEngine.Random.Range(-.7f, .7f)); }
            if ((far -= dt) < 0) { far = UnityEngine.Random.Range(16f, 34f); Say("scooter", 1, UnityEngine.Random.value < .5f ? -.7f : .7f); }
        }
    }
}
