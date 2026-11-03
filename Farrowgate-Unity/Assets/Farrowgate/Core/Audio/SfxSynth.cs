// Every sound is synthesised at start-up, so the slice ships with audio
// feedback and no audio files. Replace entries with real recordings later;
// callers only know the names.
using System;
using System.Collections.Generic;

namespace Farrowgate
{
    public static class SfxSynth
    {
        public const int Rate = 22050;

        /// All sounds as mono samples in -1..1.
        public static Dictionary<string, float[]> BuildAll()
        {
            var s = new Dictionary<string, float[]>();
            s["shot"] = Mix(Noise(0.10f, 0.8f, 0.5f), Tone(180f, 0.08f, 0.5f, -90f));
            s["shotgun"] = Mix(Noise(0.24f, 1.0f, 0.25f), Tone(90f, 0.2f, 0.7f, -40f));
            s["rifle"] = Mix(Noise(0.08f, 0.8f, 0.7f), Tone(240f, 0.06f, 0.4f, -120f));
            s["empty"] = Tone(900f, 0.03f, 0.3f, 0f, 1);
            s["reload"] = Concat(Tone(500f, 0.03f, 0.35f, 0f, 1), Silence(0.05f), Tone(700f, 0.03f, 0.35f, 0f, 1));
            s["clean"] = Concat(Tone(880f, 0.07f, 0.4f), Tone(1320f, 0.14f, 0.4f));
            s["jam"] = Tone(110f, 0.16f, 0.5f, -30f, 1);
            s["hit"] = Mix(Noise(0.04f, 0.5f, 0.9f), Tone(320f, 0.04f, 0.3f, -100f));
            s["hurt"] = Tone(160f, 0.2f, 0.6f, -80f, 1);
            s["kill"] = Mix(Noise(0.18f, 0.5f, 0.3f), Tone(260f, 0.18f, 0.4f, -200f));
            s["pickup"] = Concat(Tone(660f, 0.04f, 0.3f), Tone(990f, 0.06f, 0.3f));
            s["coin"] = Concat(Tone(1200f, 0.04f, 0.3f), Tone(1600f, 0.09f, 0.3f));
            s["till"] = Mix(Noise(0.09f, 0.6f, 0.15f), Tone(120f, 0.08f, 0.4f, -40f));
            s["water"] = Noise(0.22f, 0.35f, 0.6f);
            s["plant"] = Tone(420f, 0.07f, 0.35f, 120f);
            s["harvest"] = Concat(Tone(520f, 0.05f, 0.3f), Tone(660f, 0.05f, 0.3f), Tone(880f, 0.1f, 0.3f));
            s["chop"] = Mix(Noise(0.06f, 0.7f, 0.3f), Tone(200f, 0.06f, 0.5f, -60f));
            s["build"] = Concat(Tone(300f, 0.04f, 0.4f, 0f, 1), Tone(240f, 0.06f, 0.4f, 0f, 1));
            s["ui"] = Tone(740f, 0.03f, 0.2f);
            s["ui_move"] = Tone(980f, 0.018f, 0.1f);
            s["ui_back"] = Concat(Tone(620f, 0.03f, 0.18f), Tone(440f, 0.05f, 0.18f));
            s["ui_error"] = Concat(Tone(190f, 0.06f, 0.25f, 0f, 1), Silence(0.02f), Tone(160f, 0.08f, 0.25f, 0f, 1));
            s["ui_open"] = Concat(Tone(520f, 0.03f, 0.16f), Tone(780f, 0.05f, 0.16f));
            // the Aether Studios crystal: a bright fifth over a low bell
            s["chime"] = Mix(Mix(Tone(1318.5f, 1.6f, 0.22f), Tone(1975.5f, 1.4f, 0.12f)), Mix(Tone(659.3f, 1.8f, 0.2f), Concat(Silence(0.12f), Tone(2637f, 1.0f, 0.06f))));
            s["roll"] = Noise(0.16f, 0.3f, 0.2f);
            s["swing"] = Noise(0.09f, 0.3f, 0.45f);
            s["roar"] = Mix(Tone(70f, 0.8f, 0.8f, -25f, 1), Noise(0.8f, 0.4f, 0.08f));
            s["levelup"] = Concat(Tone(523f, 0.08f, 0.35f), Tone(659f, 0.08f, 0.35f), Tone(784f, 0.08f, 0.35f), Tone(1046f, 0.2f, 0.35f));
            s["gate"] = Mix(Tone(220f, 0.7f, 0.4f, 440f), Tone(331f, 0.7f, 0.3f, 300f));
            s["break"] = Mix(Noise(0.3f, 0.8f, 0.2f), Tone(140f, 0.25f, 0.5f, -70f, 1));
            s["spit"] = Tone(380f, 0.12f, 0.35f, -200f);
            foreach (var k in new List<string>(s.Keys))
            {
                var a = s[k];
                for (int i = 0; i < a.Length; i++) a[i] = Mth.Clamp(a[i], -1f, 1f) * 0.9f;
            }
            return s;
        }

        /// wave 0 = sine, 1 = square. slide is the pitch change in Hz over the sound.
        static float[] Tone(float freq, float dur, float vol, float slide = 0f, int wave = 0)
        {
            int n = (int)(dur * Rate);
            var o = new float[n];
            double phase = 0;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                float f = freq + slide * t;
                phase += Math.PI * 2.0 * f / Rate;
                float v = (float)Math.Sin(phase);
                if (wave == 1) v = v > 0f ? 0.6f : -0.6f;
                float env = (1f - t) * (1f - t);
                if (i < 40) env *= i / 40f;
                o[i] = v * vol * env;
            }
            return o;
        }

        /// Noise with a simple one-pole low-pass. smooth near 1 = bright, near 0 = dull.
        static float[] Noise(float dur, float vol, float smooth)
        {
            int n = (int)(dur * Rate);
            var o = new float[n];
            var rng = new Rng(12345 + n);
            float last = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / n;
                last = Mth.Lerp(last, rng.Range(-1f, 1f), smooth);
                float env = 1f - t;
                o[i] = last * vol * env * env;
            }
            return o;
        }

        static float[] Silence(float dur) => new float[(int)(dur * Rate)];

        static float[] Concat(params float[][] parts)
        {
            int n = 0;
            foreach (var p in parts) n += p.Length;
            var o = new float[n];
            int at = 0;
            foreach (var p in parts)
            {
                Array.Copy(p, 0, o, at, p.Length);
                at += p.Length;
            }
            return o;
        }

        static float[] Mix(float[] a, float[] b)
        {
            var o = new float[Math.Max(a.Length, b.Length)];
            for (int i = 0; i < o.Length; i++)
                o[i] = (i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] : 0f);
            return o;
        }
    }
}
