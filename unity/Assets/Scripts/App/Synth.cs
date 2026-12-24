using System;
using UnityEngine;

namespace RoadLife.App
{
    // Draws one short stereo sound into memory: voices (a pitch that slides) and air (noise through a filter that slides), in a narrow street that answers.
    // Same building blocks and numbers as voice() and air() in game/sound.js.
    public class Synth
    {
        public const int Rate = 44100;
        public enum Wave { Sine, Triangle, Square, Saw }
        readonly float[] l, r, send; readonly System.Random dice; readonly float loud;
        public Synth(float secs, float loud = 1, int seed = 1) { int n = (int)(secs * Rate); l = new float[n]; r = new float[n]; send = new float[n]; this.loud = loud; dice = new System.Random(seed); }
        public float Vary(float v, float by) => v * (1 + ((float)dice.NextDouble() * 2 - 1) * by);
        public static float Hz(float note) => 440 * Mathf.Pow(2, (note - 69) / 12f);

        static float Shape(float t, float up, float dur, float div, float min) => t < up ? t / up : Mathf.Exp(-(t - up) / Mathf.Max(min, (dur - up) / div));
        void Put(int i, float v, float pan, float echo) { if (i < 0 || i >= l.Length) return; float a = (pan + 1) * Mathf.PI / 4; l[i] += v * Mathf.Cos(a) * 1.414f; r[i] += v * Mathf.Sin(a) * 1.414f; send[i] += v * echo; }

        struct Filter // the usual two-pole filter
        {
            float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            public void Set(float hz, float q, bool band) { float w = 2 * Mathf.PI * Mathf.Min(hz, Rate * .45f) / Rate, c = Mathf.Cos(w), al = Mathf.Sin(w) / (2 * q), a0 = 1 + al; if (band) { b0 = al / a0; b1 = 0; b2 = -b0; } else { b1 = (1 - c) / a0; b0 = b2 = b1 / 2; } a1 = -2 * c / a0; a2 = (1 - al) / a0; }
            public float Run(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
        }

        public Synth Voice(float f0, float f1, float dur, Wave type = Wave.Sine, float vol = .1f, float at = 0, float up = .004f, float pan = 0, float echo = .15f, float cut = 0, float q = 1, bool band = false, float wob = 0, float wobHz = 6)
        {
            int s = (int)(at * Rate), n = (int)((dur + .08f) * Rate); double ph = 0; var f = new Filter(); if (cut > 0) f.Set(cut, band ? q : Mathf.Pow(10, q / 20), band); vol *= loud;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, hz = f0 * Mathf.Pow(f1 / f0, Mathf.Min(1, t / dur)) + (wob > 0 ? wob * Mathf.Sin(2 * Mathf.PI * wobHz * t) : 0); ph += hz / Rate; ph -= Math.Floor(ph); float p = (float)ph;
                float v = type == Wave.Sine ? Mathf.Sin(p * 2 * Mathf.PI) : type == Wave.Triangle ? 1 - 4 * Mathf.Abs(p - .5f) : type == Wave.Square ? (p < .5f ? 1 : -1) : 2 * p - 1;
                if (cut > 0) v = f.Run(v); Put(s + i, v * Shape(t, up, dur, 4.2f, .01f) * Mathf.Min(1, (n - i) / 400f) * vol, pan, echo);
            }
            return this;
        }
        public Synth Air(float f0, float f1, float dur, float vol = .1f, float at = 0, float up = .004f, float pan = 0, float? pan1 = null, float echo = .12f, bool low = false, float q = .8f)
        {
            int s = (int)(at * Rate), n = (int)((dur + .1f) * Rate); var f = new Filter(); vol *= loud;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, k = Mathf.Min(1, t / dur); if ((i & 15) == 0) f.Set(f0 * Mathf.Pow(f1 / f0, k), low ? Mathf.Pow(10, q / 20) : q, !low);
                Put(s + i, f.Run((float)dice.NextDouble() * 2 - 1) * Shape(t, up, dur, 4, .008f) * Mathf.Min(1, (n - i) / 400f) * vol, Mathf.Lerp(pan, pan1 ?? pan, k), echo);
            }
            return this;
        }
        // noise that goes on, for places
        public Synth Bed(float hz, float q, float vol) { var f = new Filter(); f.Set(hz, q, true); for (int i = -4000; i < l.Length; i++) { float v = f.Run((float)dice.NextDouble() * 2 - 1) * vol; Put(i, v, 0, 0); } return this; }

        // the houses on both sides: some eighty short answers, fading in half a second
        void Room()
        {
            var tap = new System.Random(7); foreach (var o in new[] { l, r }) for (int j = 0; j < 80; j++)
            {
                float t = (j + (float)tap.NextDouble()) / 80; int d = 400 + (int)(t * .6f * Rate); float g = Mathf.Pow(1 - t, 3) * (tap.Next(2) == 0 ? .042f : -.042f); if (Mathf.Abs(g) < .0015f) continue; for (int i = d; i < o.Length; i++) o[i] += send[i - d] * g;
            }
        }
        // loop: the end flows into the beginning
        public AudioClip Clip(string name, bool loop = false)
        {
            if (!loop) Room(); int n = l.Length, x = loop ? Rate / 2 : 0, m = n - x; var d = new float[m * 2];
            for (int i = 0; i < m; i++) { float a = l[i], b = r[i]; if (i < x) { float k = Mathf.Sqrt(i / (float)x), j = Mathf.Sqrt(1 - i / (float)x); a = a * k + l[m + i] * j; b = b * k + r[m + i] * j; } d[i * 2] = (float)Math.Tanh(a * 2); d[i * 2 + 1] = (float)Math.Tanh(b * 2); }
            var c = AudioClip.Create(name, m, 2, Rate, false); c.SetData(d, 0);
            if (Sound.Testing) { float top = 0, sum = 0; foreach (float v in d) { top = Mathf.Max(top, Mathf.Abs(v)); sum += v * v; } Debug.Log($"SOUND {name} {m / (float)Rate:0.00}s peak {20 * Mathf.Log10(top):0} dB, rms {10 * Mathf.Log10(sum / d.Length):0} dB"); }
            return c;
        }
    }
}
