using System;
using System.Collections.Generic;

namespace Moonbase
{
    /// <summary>
    /// Every sound in the game, made from tones and noise as client/voice.js makes them, so there are no audio files.
    /// A sound is rendered once into a buffer of samples.
    /// </summary>
    public sealed class Synth
    {
        public const int Rate = 24000;
        readonly List<float> buf = new List<float>(); readonly Random rnd = new Random(7);

        void Grow(int n) { while (buf.Count < n) buf.Add(0); }
        static float Wave(string type, double phase)
        {
            double p = phase - Math.Floor(phase);
            switch (type) { case "square": return p < 0.5 ? 0.8f : -0.8f; case "sawtooth": return (float)(2 * p - 1) * 0.9f; case "triangle": return (float)(1 - 4 * Math.Abs(p - 0.5)); default: return (float)Math.Sin(2 * Math.PI * p); }
        }
        public Synth Tone(double f, double dur, double vol, string type = "sine", double at = 0)
        {
            int s = (int)(at * Rate), n = (int)(dur * Rate); Grow(s + n);
            for (int i = 0; i < n; i++) { double t = i / (double)n; buf[s + i] += (float)(vol * (t < 0.8 ? 1 : (1 - t) / 0.2) * Math.Min(1, i / 24.0)) * Wave(type, f * i / Rate); }
            return this;
        }
        public Synth Sweep(double f0, double f1, double dur, double vol, string type = "sawtooth")
        {
            int n = (int)(dur * Rate); Grow(n); double ph = 0;
            for (int i = 0; i < n; i++) { double t = i / (double)n; ph += f0 * Math.Pow(f1 / f0, t) / Rate; buf[i] += (float)(vol * (1 - t)) * Wave(type, ph); }
            return this;
        }
        public Synth Burst(double dur, double vol, string type, double freq, double at = 0)
        {
            int s = (int)(at * Rate), n = (int)(dur * Rate); Grow(s + n); var f = new Biquad(type, freq, 1, Rate); double k = Math.Log(0.001 / vol);
            for (int i = 0; i < n; i++) buf[s + i] += (float)(vol * Math.Exp(k * i / n)) * f.Next((float)(rnd.NextDouble() * 2 - 1));
            return this;
        }
        float[] Done()
        {
            var a = buf.ToArray(); buf.Clear();
            for (int i = 0; i < a.Length; i++) a[i] = Math.Max(-1, Math.Min(1, a[i] * 1.6f)); // the browser's levels are quiet: bring them up together
            return a;
        }

        public static readonly string[] Kinds = { "click", "solve", "refuse", "brush", "weld", "hit", "powerdown", "relay", "alert", "breaker", "restrike", "pop", "clank", "clang", "snap", "spark", "creak", "repress", "go", "hatch",
            "won", "lost", "scrape", "clink", "lid", "found", "dud", "lock", "drill", "tick", "core", "ping", "watch", "thud", "thud-heavy", "impact", "impact-dull", "impact-far", "keyup", "keydown", "quindar-in", "quindar-out", "rumble" };

        public float[] Make(string kind)
        {
            switch (kind)
            {
                case "click": Tone(900, 0.04, 0.06, "square"); break;
                case "solve": Tone(660, 0.1, 0.1).Tone(880, 0.1, 0.1, "sine", 0.1).Tone(1320, 0.2, 0.1, "sine", 0.2); break;
                case "refuse": Tone(140, 0.12, 0.14, "square").Tone(140, 0.12, 0.14, "square", 0.16); break;
                case "brush": Burst(0.12, 0.1, "bandpass", 3200); break;
                case "weld": Burst(0.14, 0.12, "highpass", 3000).Tone(110, 0.14, 0.05, "sawtooth"); break;
                case "hit": Burst(0.8, 0.8, "lowpass", 300).Tone(90, 0.5, 0.2, "sawtooth"); break;
                case "powerdown": Sweep(240, 35, 0.8, 0.12).Tone(1500, 0.03, 0.05, "square"); break;
                case "relay": Tone(70, 0.12, 0.22, "square").Tone(1700, 0.02, 0.05, "square"); break;
                case "alert": Tone(520, 0.18, 0.03).Tone(390, 0.25, 0.03, "sine", 0.22); break;
                case "breaker": Tone(90, 0.1, 0.2, "square").Tone(1200, 0.02, 0.05, "square").Sweep(40, 120, 0.9, 0.05); break;
                case "restrike": Tone(2400, 0.03, 0.04, "square").Tone(120, 0.08, 0.05); break;
                case "pop": Tone(1800, 0.02, 0.06, "square").Tone(1400, 0.02, 0.05, "square", 0.05); break;
                case "clank": Tone(180, 0.12, 0.12, "square").Burst(0.08, 0.12, "bandpass", 900); break;
                case "clang": Tone(310, 0.6, 0.1, "triangle").Tone(463, 0.45, 0.06, "triangle").Burst(0.1, 0.2, "lowpass", 400); break;
                case "snap": Burst(0.06, 0.25, "highpass", 2500).Tone(90, 0.12, 0.1, "square", 0.02); break;
                case "spark": Burst(0.11, 0.12, "highpass", 2900); break;
                case "creak": Sweep(220, 150, 0.8, 0.025, "triangle"); break;
                case "repress": Burst(1.2, 0.18, "bandpass", 1400).Burst(1.4, 0.1, "lowpass", 400, 0.1); break;
                case "go": Tone(587, 0.12, 0.08).Tone(880, 0.25, 0.08, "sine", 0.13); break;
                case "hatch": Sweep(150, 60, 0.35, 0.12, "square").Tone(55, 0.25, 0.18, "sine", 0.3); break;
                case "won": Tone(523, 0.2, 0.1).Tone(659, 0.2, 0.1, "sine", 0.2).Tone(784, 0.4, 0.1, "sine", 0.4); break;
                case "lost": Tone(392, 0.35, 0.08).Tone(311, 0.35, 0.08, "sine", 0.35).Tone(262, 0.8, 0.08, "sine", 0.7); break;
                case "scrape": Burst(0.18, 0.12, "bandpass", 700).Burst(0.08, 0.06, "highpass", 2600, 0.05); break;
                case "clink": Tone(1250, 0.12, 0.06, "triangle").Tone(1870, 0.08, 0.03, "triangle", 0.02); break;
                case "lid": Tone(95, 0.18, 0.2, "square").Burst(0.1, 0.16, "lowpass", 500); break;
                case "found": Tone(660, 0.14, 0.09).Tone(990, 0.3, 0.09, "sine", 0.15); break;
                case "dud": Tone(150, 0.45, 0.1, "square"); break;
                case "lock": Tone(120, 0.16, 0.2, "square").Burst(0.12, 0.22, "lowpass", 600).Tone(1600, 0.03, 0.05, "square", 0.13); break;
                case "drill": Burst(0.3, 0.07, "bandpass", 270).Tone(92, 0.3, 0.03, "sawtooth"); break;
                case "tick": Tone(1900, 0.02, 0.04, "square"); break;
                case "core": Sweep(180, 520, 0.45, 0.05, "triangle").Tone(1250, 0.12, 0.06, "triangle", 0.48).Tone(1870, 0.08, 0.03, "triangle", 0.5); break;
                case "ping": Tone(1400, 0.06, 0.05).Tone(1400, 0.25, 0.025, "sine", 0.07); break;
                case "watch": Tone(2100, 0.05, 0.03, "square").Tone(2100, 0.05, 0.03, "square", 0.12); break;
                case "thud": Burst(0.1, 0.3, "lowpass", 1000).Tone(300, 0.08, 0.08, "triangle"); break;
                case "thud-heavy": Burst(0.24, 0.3, "lowpass", 360).Tone(125, 0.08, 0.08, "triangle"); break;
                case "impact": Burst(0.5, 0.4, "lowpass", 240); break;
                case "impact-dull": Burst(0.5, 0.16, "lowpass", 110); break;
                case "impact-far": Burst(0.35, 0.12, "lowpass", 110); break;
                case "rumble": Burst(0.3, 0.05, "lowpass", 190); break;
                case "keydown": Tone(1400, 0.04, 0.05); break;
                case "keyup": Tone(1000, 0.04, 0.05); break;
                case "quindar-in": Tone(2525, 0.25, 0.12); break;
                case "quindar-out": Tone(2475, 0.25, 0.12); break;
                default: throw new ArgumentException("no sound called " + kind);
            }
            return Done();
        }

        /// <summary>Two seconds of steady sound that loops: "static" (the open radio), "air" (the hall's fans and mains hum), "leak" (escaping air).</summary>
        public float[] Loop(string kind)
        {
            int n = Rate * 2, fade = Rate / 10; var a = new float[n + fade];
            var f = kind == "static" ? new Biquad("bandpass", 1800, 0.5, Rate) : kind == "air" ? new Biquad("lowpass", 420, 1, Rate) : new Biquad("highpass", 2400, 1, Rate);
            for (int i = 0; i < a.Length; i++) a[i] = f.Next((float)(rnd.NextDouble() * 2 - 1)) * 0.5f;
            for (int i = 0; i < fade; i++) { float k = i / (float)fade; a[i] = a[i] * k + a[n + i] * (1 - k); } // the end runs into the start
            Array.Resize(ref a, n);
            if (kind == "air") for (int i = 0; i < n; i++) a[i] += 0.05f * (float)Math.Sin(2 * Math.PI * 60 * i / Rate) + 0.025f * (float)Math.Sin(2 * Math.PI * 120 * i / Rate);
            return a;
        }
    }

    /// <summary>A second-order filter, as the Web Audio API defines it.</summary>
    public sealed class Biquad
    {
        readonly float b0, b1, b2, a1, a2; float x1, x2, y1, y2;
        public Biquad(string type, double freq, double q, int rate)
        {
            double w = 2 * Math.PI * Math.Min(freq, rate * 0.45) / rate, c = Math.Cos(w), s = Math.Sin(w), al = s / (2 * (type == "bandpass" ? q : Math.Pow(10, q / 20))), a0 = 1 + al, B0, B1, B2;
            if (type == "lowpass") { B1 = 1 - c; B0 = B2 = B1 / 2; } else if (type == "highpass") { B1 = -(1 + c); B0 = B2 = (1 + c) / 2; } else { B0 = al; B1 = 0; B2 = -al; }
            b0 = (float)(B0 / a0); b1 = (float)(B1 / a0); b2 = (float)(B2 / a0); a1 = (float)(-2 * c / a0); a2 = (float)((1 - al) / a0);
        }
        public float Next(float x) { float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; return y; }
    }

    /// <summary>
    /// The other side's voice through a 1960s radio: a narrow band, overdriven. Chunks of 16 kHz samples go in as they
    /// arrive; the audio thread takes them out at its own rate. A short lead hides uneven arrival.
    /// </summary>
    public sealed class VoiceQueue
    {
        const int In = 16000, Cap = In * 20; readonly float[] ring = new float[Cap]; readonly object gate = new object();
        long write; double read; bool playing; readonly Biquad hp = new Biquad("highpass", 500, 1, In), lp = new Biquad("lowpass", 2600, 1, In);
        public void Put(byte[] pcm)
        {
            lock (gate)
                for (int i = 0; i + 1 < pcm.Length; i += 2)
                {
                    float x = lp.Next(hp.Next((short)(pcm[i] | pcm[i + 1] << 8) / 32768f));
                    ring[write++ % Cap] = (float)Math.Tanh(4 * x + 0.15) * 0.8f - 0.119f; // less the curve's own offset, which would click
                }
        }
        public void Take(float[] into, int channels, int rate)
        {
            lock (gate)
            {
                if (write - read > Cap - In) read = write - In; // far behind: catch up
                if (!playing && write - read >= In * 0.1) playing = true;
                double step = In / (double)rate;
                for (int i = 0; i + channels <= into.Length; i += channels)
                {
                    float v = 0;
                    if (playing) { if (read + 1 >= write) { playing = false; read = write; } else { long n = (long)read; float k = (float)(read - n); v = ring[n % Cap] * (1 - k) + ring[(n + 1) % Cap] * k; read += step; } }
                    for (int c = 0; c < channels; c++) into[i + c] = v;
                }
            }
        }
        public bool Waiting { get { lock (gate) return write - read >= 1; } }
    }
}
