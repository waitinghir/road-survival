using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoadLife.App
{
    // Short sounds made in code; there are no audio files yet.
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

        const int Rate = 44100;
        static readonly int[] Tune = { 67, 72, 74, 76, 79, 76, 74, 72, 69, 72, 76, 74, 71, 74, 72, 67 }; // the pram's lullaby, one note a push
        AudioSource src; readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        void Awake() { src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; }

        AudioClip Clip(string key, float secs, Func<float, float> wave)
        {
            if (clips.TryGetValue(key, out var c)) return c;
            var d = new float[(int)(Rate * secs)]; for (int i = 0; i < d.Length; i++) { float t = i / (float)Rate; d[i] = wave(t) * Mathf.Clamp01(t / .004f) * Mathf.Clamp01((secs - t) / .02f); }
            c = AudioClip.Create(key, d.Length, 1, Rate, false); c.SetData(d, 0); return clips[key] = c;
        }
        static float Hz(int note) => 440 * Mathf.Pow(2, (note - 69) / 12f);
        static float Sin(float f, float t) => Mathf.Sin(2 * Mathf.PI * f * t);
        static float Bell(float f, float t) => (Sin(f, t) + .4f * Sin(f * 2, t) * Mathf.Exp(-t * 6) + .2f * Sin(f * 4.1f, t) * Mathf.Exp(-t * 14)) * Mathf.Exp(-t * 5);
        static float Noise(float t) { float s = Mathf.Sin(t * 91234.7f) * 43758.5f; return (s - Mathf.Floor(s)) * 2 - 1; }
        void Say(AudioClip c, float vol) { if (!Save.Data.muted) src.PlayOneShot(c, vol); }

        public void Tap() => Say(Clip("tap", .06f, t => Sin(720, t) * Mathf.Exp(-t * 60)), .3f);
        public void Step() => Say(Clip("step", .07f, t => (Sin(210, t) + .5f * Sin(520, t)) * Mathf.Exp(-t * 55)), .35f);
        public void Wait() => Say(Clip("wait", .09f, t => Sin(430, t) * Mathf.Exp(-t * 45)), .2f);
        public void Bump() => Say(Clip("bump", .1f, t => (Sin(130, t) + .6f * Sin(340, t)) * Mathf.Exp(-t * 34)), .4f);
        public void Back() => Say(Clip("back", .12f, t => Sin(620 - 1800 * t, t) * Mathf.Exp(-t * 26)), .25f);
        public void Push(bool pram, int n) { if (pram) { int m = Tune[n % Tune.Length]; Say(Clip("box" + m, .8f, t => Bell(Hz(m), t)), .4f); } else Say(Clip("push", .16f, t => (Noise(t) * .4f + Sin(170, t)) * Mathf.Exp(-t * 20)), .35f); }
        public void Crash() => Say(Clip("crash", .5f, t => t < .16f ? (Mathf.Sign(Sin(420, t)) + Mathf.Sign(Sin(524, t))) * .3f : (Noise(t) * .6f + Sin(90, t)) * Mathf.Exp(-(t - .16f) * 13)), .4f);
        public void Win(int stars) => Say(Clip("win" + stars, 1.9f, t => { float v = 0; for (int i = 0; i < 3 + stars * 2; i++) { float s = t - i * .13f; if (s > 0) v += Bell(Hz(new[] { 67, 72, 76, 79, 84, 83, 84, 88, 91 }[i]), s) * .5f; } return v; }), .45f);
        public void Unlock() => Say(Clip("unlock", 1.2f, t => { float v = 0; for (int i = 0; i < 4; i++) { float s = t - i * .09f; if (s > 0) v += Bell(Hz(72 + new[] { 0, 4, 7, 12 }[i]), s) * .5f; } return v; }), .4f);
    }
}
