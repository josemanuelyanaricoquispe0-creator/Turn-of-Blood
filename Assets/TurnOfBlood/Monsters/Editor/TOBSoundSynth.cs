using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Sintetiza por código los sonidos de monstruos, jugador, sangre, puertas y escondites (sin descargar nada, sin licencias).
    /// Turn of Blood → Monstruos → Generar sonidos.   Salida: Assets/TurnOfBlood/Monsters/Resources/TOBSonidos/Monstruos
    /// </summary>
    public static class TOBSoundSynth
    {
        private const int SR = 44100;
        public const string OutDir = "Assets/TurnOfBlood/Monsters/Resources/TOBSonidos/Monstruos";

        // ---------------------------------------------------------------- DSP básico
        private sealed class Bq
        {
            private float b0, b1, b2, a1, a2, x1, x2, y1, y2;
            private Bq() { }
            private static Bq Make(float b0, float b1, float b2, float a0, float a1, float a2)
            {
                return new Bq { b0 = b0 / a0, b1 = b1 / a0, b2 = b2 / a0, a1 = a1 / a0, a2 = a2 / a0 };
            }
            public static Bq LP(float f, float q = 0.707f) { float w = 2f * Mathf.PI * f / SR, c = Mathf.Cos(w), a = Mathf.Sin(w) / (2f * q); return Make((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + a, -2 * c, 1 - a); }
            public static Bq HP(float f, float q = 0.707f) { float w = 2f * Mathf.PI * f / SR, c = Mathf.Cos(w), a = Mathf.Sin(w) / (2f * q); return Make((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + a, -2 * c, 1 - a); }
            public static Bq BP(float f, float q = 1f) { float w = 2f * Mathf.PI * f / SR, c = Mathf.Cos(w), a = Mathf.Sin(w) / (2f * q); return Make(a, 0, -a, 1 + a, -2 * c, 1 - a); }
            public float P(float x)
            {
                float y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                if (float.IsNaN(y) || float.IsInfinity(y)) { y = 0f; x1 = x2 = y1 = y2 = 0f; }
                return y;
            }
        }

        private static float[] Buf(float sec) => new float[Mathf.Max(1, (int)(sec * SR))];
        private static float Sm(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
        private static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);

        private static void Add(float[] dst, float[] src, float atSec = 0f, float gain = 1f)
        {
            int o = (int)(atSec * SR);
            for (int i = 0; i < src.Length && o + i < dst.Length; i++) if (o + i >= 0) dst[o + i] += src[i] * gain;
        }

        private static float[] FilterNoise(float sec, Bq f, Func<float, float> env, int seed, float gain = 1f)
        {
            var b = Buf(sec); var r = new System.Random(seed);
            for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; b[i] = f.P(Noise(r)) * env(t) * gain; }
            return b;
        }

        private static float[] Thump(float sec, float f0, float f1, float decay, float gain)
        {
            var b = Buf(sec); float ph = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR; float f = Mathf.Lerp(f0, f1, 1f - Mathf.Exp(-t * 18f));
                ph += 2f * Mathf.PI * f / SR; b[i] = Mathf.Sin(ph) * Mathf.Exp(-t * decay) * gain;
            }
            return b;
        }

        private static void Soft(float[] b, float drive) { for (int i = 0; i < b.Length; i++) b[i] = (float)Math.Tanh(b[i] * drive); }

        private static void Fade(float[] b, float inSec, float outSec)
        {
            int ni = (int)(inSec * SR), no = (int)(outSec * SR);
            for (int i = 0; i < ni && i < b.Length; i++) b[i] *= i / (float)ni;
            for (int i = 0; i < no && i < b.Length; i++) b[b.Length - 1 - i] *= i / (float)no;
        }

        private static void Norm(float[] b, float peak = 0.9f)
        {
            float m = 0.0001f; foreach (float v in b) m = Mathf.Max(m, Mathf.Abs(v));
            float k = peak / m; for (int i = 0; i < b.Length; i++) b[i] *= k;
        }

        /// <summary>Reverb sencilla (varios retardos con realimentación) para dar cuerpo en pasillos.</summary>
        private static float[] Reverb(float[] x, float tailSec, float wet)
        {
            var o = new float[x.Length + (int)(tailSec * SR)];
            Array.Copy(x, o, x.Length);
            int[] d = { 1051, 1399, 1783, 2203, 2711 }; float[] g = { 0.62f, 0.56f, 0.5f, 0.45f, 0.4f };
            for (int k = 0; k < d.Length; k++)
                for (int i = d[k]; i < o.Length; i++) o[i] += o[i - d[k]] * g[k] * wet * 0.5f;
            return o;
        }

        // ---------------------------------------------------------------- voz (laringe sintética)
        private static float[] Voice(float sec, Func<float, float> f0, Func<float, float> amp, float[] formants, float[] fq, float breath, float drive, int seed, float vibHz = 6f, float vib = 0.04f, float jitter = 0.015f)
        {
            var b = Buf(sec); var r = new System.Random(seed);
            var bps = new Bq[formants.Length]; for (int k = 0; k < bps.Length; k++) bps[k] = Bq.BP(formants[k], fq[k]);
            float ph = 0f; float jit = 0f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR;
                jit = Mathf.Lerp(jit, Noise(r) * jitter, 0.002f);
                float f = f0(t) * (1f + vib * Mathf.Sin(2f * Mathf.PI * vibHz * t) + jit);
                ph += f / SR; ph -= Mathf.Floor(ph);
                float saw = 2f * ph - 1f; float src = saw * 0.8f + (ph < 0.5f ? 0.3f : -0.3f) + Noise(r) * breath;
                float y = 0f; for (int k = 0; k < bps.Length; k++) y += bps[k].P(src) * (k == 0 ? 1f : 0.6f / k);
                b[i] = y * amp(t);
            }
            Soft(b, drive); return b;
        }

        // ---------------------------------------------------------------- pasos
        private static float[] StepMonster1(int seed)
        {
            var r = new System.Random(seed);
            var o = Buf(0.55f);
            Add(o, Thump(0.4f, 95 + r.Next(0, 18), 36, 13f, 1.0f));
            Add(o, FilterNoise(0.14f, Bq.BP(850 + r.Next(-120, 160), 1.3f), t => Mathf.Exp(-t * 36f), seed + 1, 1.6f), 0.004f);
            // chapoteo húmedo: ruido con filtro que barre
            var sq = Buf(0.16f); var q = new System.Random(seed + 2);
            for (int i = 0; i < sq.Length; i++) { float t = i / (float)SR; var f = Bq.BP(Mathf.Lerp(260f, 1300f, t / 0.16f), 7f); sq[i] = f.P(Noise(q)) * Mathf.Exp(-t * 17f) * 3.2f; }
            Add(o, sq, 0.012f, 0.9f);
            Add(o, FilterNoise(0.5f, Bq.LP(180f), t => Mathf.Exp(-t * 9f), seed + 3, 1.2f), 0f);
            var rv = Reverb(o, 0.5f, 0.55f); Norm(rv, 0.92f); Fade(rv, 0.002f, 0.05f); return rv;
        }

        private static float[] StepMonster2(int seed)
        {
            var r = new System.Random(seed);
            var o = Buf(0.5f);
            Add(o, Thump(0.25f, 70, 42, 20f, 0.55f));
            // crujido de hojas secas: muchos granos agudos
            for (int k = 0; k < 34; k++)
            {
                float at = (float)(r.NextDouble() * 0.2); float fc = 2200f + (float)r.NextDouble() * 3800f;
                Add(o, FilterNoise(0.02f + (float)r.NextDouble() * 0.02f, Bq.BP(fc, 1.6f), t => Mathf.Exp(-t * 120f), seed * 31 + k, 1.5f), at, 0.35f + (float)r.NextDouble() * 0.5f);
            }
            // ramita que se parte
            if (r.NextDouble() < 0.7) Add(o, FilterNoise(0.03f, Bq.BP(3200f, 9f), t => Mathf.Exp(-t * 90f), seed + 99, 3f), 0.03f + (float)r.NextDouble() * 0.12f, 0.9f);
            var rv = Reverb(o, 0.4f, 0.3f); Norm(rv, 0.85f); Fade(rv, 0.002f, 0.05f); return rv;
        }

        // ---------------------------------------------------------------- respiración (bucles)
        private static float[] BreathLoop(float period, float depth, float rasp, float lowHz, float hiHz, int seed, float hold = 0f)
        {
            var b = Buf(period); var r = new System.Random(seed);
            var bp = Bq.BP((lowHz + hiHz) * 0.5f, 0.7f); var lp = Bq.LP(hiHz * 1.4f); var hp = Bq.HP(lowHz * 0.5f);
            float inhale = period * (0.38f - hold * 0.1f), gap = period * 0.06f, exhale = period * 0.46f;
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR; float env = 0f; float shift = 0f;
                if (t < inhale) { float u = t / inhale; env = Mathf.Sin(u * Mathf.PI); shift = u; }
                else if (t > inhale + gap && t < inhale + gap + exhale) { float u = (t - inhale - gap) / exhale; env = Mathf.Sin(u * Mathf.PI) * 0.9f; shift = 1f - u; }
                var f = Bq.BP(Mathf.Lerp(lowHz, hiHz, shift), 0.8f);
                float n = Noise(r);
                float y = lp.P(hp.P(bp.P(n))) * 2.2f;
                float rs = (Mathf.Sin(2f * Mathf.PI * 47f * t) * 0.5f + 0.5f) * rasp;
                b[i] = y * env * depth * (1f - rs * 0.6f);
            }
            Norm(b, 0.55f); Fade(b, 0.01f, 0.01f); return b;
        }

        private static float[] Heartbeat()
        {
            var b = Buf(1.0f);
            Add(b, Thump(0.35f, 62, 40, 15f, 1.0f), 0f); Add(b, Thump(0.35f, 55, 36, 17f, 0.8f), 0.21f);
            Add(b, FilterNoise(0.2f, Bq.LP(220f), t => Mathf.Exp(-t * 25f), 7, 0.5f), 0f);
            Norm(b, 0.9f); Fade(b, 0.003f, 0.02f); return b;
        }

        // ---------------------------------------------------------------- rugidos y gritos
        private static float[] Roar(float sec, float baseHz, float rise, int seed, float drive, bool screech)
        {
            var fm = new float[] { 650f, 1150f, 2400f }; var fq = new float[] { 3.5f, 4f, 5f };
            var v = Voice(sec, t => baseHz * (1f + rise * Sm(t / 0.35f) - 0.35f * Sm((t - sec * 0.7f) / (sec * 0.3f))), t => Sm(t / 0.07f) * (1f - Sm((t - sec * 0.78f) / (sec * 0.22f))) * (0.8f + 0.2f * Mathf.Sin(t * 31f)),
                          fm, fq, 0.35f, drive, seed, 5.5f, 0.07f, 0.03f);
            var sub = Buf(sec); float ph = 0f;
            for (int i = 0; i < sub.Length; i++) { float t = i / (float)SR; ph += 2f * Mathf.PI * (baseHz * 0.5f) / SR; sub[i] = Mathf.Sin(ph) * Sm(t / 0.1f) * (1f - Sm((t - sec * 0.8f) / (sec * 0.2f))) * 0.5f; }
            Add(v, sub);
            if (screech) { var hi = Voice(sec, t => 900f + 700f * Sm(t / 0.4f), t => Sm(t / 0.05f) * (1f - Sm((t - sec * 0.75f) / (sec * 0.25f))) * 0.7f, new float[] { 1800f, 3400f }, new float[] { 5f, 6f }, 0.5f, 3f, seed + 5, 9f, 0.06f, 0.04f); Add(v, hi, 0f, 0.7f); }
            var rv = Reverb(v, 1.2f, 0.6f); Norm(rv, 0.95f); Fade(rv, 0.003f, 0.15f); return rv;
        }

        private static float[] Scream(float sec, float f0, float f1, int seed, bool abruptEnd, float gurgle)
        {
            var fm = new float[] { 800f, 1250f, 2900f }; var fq = new float[] { 5f, 6f, 8f };
            var v = Voice(sec, t => Mathf.Lerp(f0, f1, Sm(t / 0.35f)) * (1f - (abruptEnd ? 0f : 0.25f) * Sm((t - sec * 0.7f) / (sec * 0.3f))),
                          t => Sm(t / 0.04f) * (abruptEnd ? 1f : 1f - Sm((t - sec * 0.85f) / (sec * 0.15f))) * (0.85f + 0.15f * Mathf.Sin(t * 45f)),
                          fm, fq, 0.45f, 3.5f, seed, 7.5f, 0.05f, 0.05f);
            if (gurgle > 0f)
            {
                var g = FilterNoise(sec * 0.4f, Bq.BP(420f, 2f), t => (0.5f + 0.5f * Mathf.Sin(t * 70f)) * Sm(t / 0.2f) * (1f - Sm((t - sec * 0.3f) / (sec * 0.1f))), seed + 3, 2.2f);
                Add(v, g, sec * 0.6f, gurgle);
            }
            var rv = Reverb(v, 0.9f, 0.5f); Norm(rv, 0.95f); Fade(rv, 0.002f, abruptEnd ? 0.012f : 0.2f); return rv;
        }

        private static float[] Grunt(float sec, float f0, int seed)
        {
            var v = Voice(sec, t => f0 * (1f - 0.35f * t / sec), t => Sm(t / 0.02f) * Mathf.Exp(-t * 6f), new float[] { 600f, 1000f }, new float[] { 3f, 4f }, 0.5f, 2.2f, seed, 5f, 0.03f, 0.04f);
            Norm(v, 0.9f); Fade(v, 0.002f, 0.05f); return v;
        }

        // ---------------------------------------------------------------- golpes, sangre, gore
        private static float[] Swish(float sec, int seed)
        {
            var b = Buf(sec); var r = new System.Random(seed);
            for (int i = 0; i < b.Length; i++) { float t = i / (float)SR; float u = t / sec; var f = Bq.BP(Mathf.Lerp(500f, 4200f, u * u), 1.5f); b[i] = f.P(Noise(r)) * Mathf.Sin(u * Mathf.PI) * 1.5f; }
            Norm(b, 0.8f); return b;
        }

        private static float[] FleshHit(int seed)
        {
            var o = Buf(0.5f);
            Add(o, Thump(0.3f, 110, 45, 16f, 1f));
            Add(o, FilterNoise(0.2f, Bq.BP(700f, 0.9f), t => Mathf.Exp(-t * 28f), seed, 1.6f), 0.003f);
            Add(o, FilterNoise(0.15f, Bq.BP(2600f, 2f), t => Mathf.Exp(-t * 55f), seed + 1, 1.1f), 0f, 0.5f);
            var rv = Reverb(o, 0.4f, 0.4f); Norm(rv, 0.95f); Fade(rv, 0.002f, 0.05f); return rv;
        }

        private static float[] BoneCrunch(int seed, float sec = 1.1f, int pops = 9)
        {
            var o = Buf(sec); var r = new System.Random(seed);
            Add(o, Thump(0.3f, 85, 40, 14f, 0.9f));
            for (int k = 0; k < pops; k++)
            {
                float at = 0.02f + (float)r.NextDouble() * (sec - 0.3f) * (1f - 0.3f * k / pops);
                float fc = 600f + (float)r.NextDouble() * 2200f;
                Add(o, FilterNoise(0.05f, Bq.BP(fc, 3f), t => Mathf.Exp(-t * 60f), seed * 17 + k, 3f), at, 0.7f + (float)r.NextDouble() * 0.5f);
                Add(o, Thump(0.08f, 160f + (float)r.NextDouble() * 120f, 60f, 60f, 0.6f), at, 0.6f);
            }
            var rv = Reverb(o, 0.5f, 0.45f); Norm(rv, 0.95f); Fade(rv, 0.002f, 0.12f); return rv;
        }

        private static float[] BloodBurst(int seed, float sec = 1.7f)
        {
            var o = Buf(sec); var r = new System.Random(seed);
            Add(o, Thump(0.5f, 70, 30, 7f, 1.2f));
            Add(o, FilterNoise(0.35f, Bq.LP(2200f), t => Mathf.Exp(-t * 9f), seed, 2.4f), 0f);
            for (int k = 0; k < 70; k++)
            {
                float u = (float)r.NextDouble(); float at = 0.04f + u * u * (sec - 0.25f);
                float fc = 700f + (float)r.NextDouble() * 2800f;
                Add(o, FilterNoise(0.03f + (float)r.NextDouble() * 0.04f, Bq.BP(fc, 2.2f), t => Mathf.Exp(-t * 55f), seed * 13 + k, 2f), at, (1f - u) * 0.9f + 0.15f);
            }
            // chapoteo líquido final
            Add(o, FilterNoise(0.4f, Bq.BP(380f, 3f), t => (0.5f + 0.5f * Mathf.Sin(t * 60f)) * Mathf.Exp(-t * 7f), seed + 7, 1.6f), 0.3f, 0.7f);
            var rv = Reverb(o, 0.7f, 0.5f); Norm(rv, 0.97f); Fade(rv, 0.002f, 0.2f); return rv;
        }

        private static float[] FleshTear(int seed, float sec = 2.4f)
        {
            var o = Buf(sec); var r = new System.Random(seed);
            // desgarro: ruido con modulación granular que aumenta
            var hp = Bq.HP(700f); var lp = Bq.LP(5200f);
            for (int i = 0; i < o.Length; i++)
            {
                float t = i / (float)SR; float u = t / sec;
                float g = (Mathf.Sin(2f * Mathf.PI * (28f + 70f * u) * t) * 0.5f + 0.5f); g = g * g;
                float env = Sm(u / 0.25f) * (1f - Sm((u - 0.8f) / 0.2f));
                o[i] = lp.P(hp.P(Noise(r))) * env * (0.35f + 0.65f * g) * 1.8f;
            }
            Add(o, FilterNoise(sec, Bq.BP(360f, 2.5f), t => (0.5f + 0.5f * Mathf.Sin(t * 33f)) * Sm(t / 0.4f) * (1f - Sm((t - sec * 0.8f) / (sec * 0.2f))), seed + 2, 1.8f), 0f, 0.8f);
            Add(o, Thump(0.6f, 55, 30, 5f, 0.9f), 0.05f);
            for (int k = 0; k < 5; k++) Add(o, FilterNoise(0.06f, Bq.BP(900f + k * 220f, 4f), t => Mathf.Exp(-t * 45f), seed * 7 + k, 3.2f), 1.0f + k * 0.12f + (float)r.NextDouble() * 0.05f, 0.9f);
            var rv = Reverb(o, 0.7f, 0.5f); Norm(rv, 0.97f); Fade(rv, 0.004f, 0.25f); return rv;
        }

        private static float[] WetSquelch(int seed)
        {
            var b = Buf(0.5f); var r = new System.Random(seed);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR; var f = Bq.BP(Mathf.Lerp(180f, 900f, Mathf.Sin(t * 10f) * 0.5f + 0.5f), 6f);
                b[i] = f.P(Noise(r)) * Mathf.Exp(-t * 6f) * 3f;
            }
            Norm(b, 0.85f); Fade(b, 0.003f, 0.08f); return b;
        }

        private static float[] BodyDrop(int seed)
        {
            var o = Buf(0.7f);
            Add(o, Thump(0.5f, 80, 34, 9f, 1.1f));
            Add(o, FilterNoise(0.25f, Bq.BP(500f, 0.8f), t => Mathf.Exp(-t * 18f), seed, 1.8f), 0.005f);
            var rv = Reverb(o, 0.5f, 0.5f); Norm(rv, 0.95f); Fade(rv, 0.002f, 0.08f); return rv;
        }

        // ---------------------------------------------------------------- puertas y taquillas
        private static float[] DoorCreak(float sec, float f0, int seed)
        {
            var b = Buf(sec); var r = new System.Random(seed); float ph = 0f;
            var res = Bq.BP(900f, 6f);
            for (int i = 0; i < b.Length; i++)
            {
                float t = i / (float)SR; float u = t / sec;
                float f = f0 * (1f + 0.35f * Mathf.Sin(u * 6.3f) + 0.15f * Noise(r) * 0.3f);
                ph += f / SR; ph -= Mathf.Floor(ph);
                float stick = (Mathf.Sin(2f * Mathf.PI * 13f * t) > 0.2f) ? 1f : 0.35f;
                float y = (ph < 0.1f ? 1f : -0.1f) + Noise(r) * 0.15f;
                b[i] = res.P(y) * Mathf.Sin(u * Mathf.PI) * stick * 2f;
            }
            Norm(b, 0.6f); Fade(b, 0.02f, 0.03f); return b;
        }

        private static float[] DoorClose(int seed)
        {
            var o = Buf(0.6f);
            Add(o, Thump(0.4f, 95, 48, 14f, 1f)); Add(o, FilterNoise(0.1f, Bq.BP(1200f, 1f), t => Mathf.Exp(-t * 50f), seed, 2f), 0f, 0.7f);
            var rv = Reverb(o, 0.6f, 0.55f); Norm(rv, 0.9f); Fade(rv, 0.002f, 0.1f); return rv;
        }

        private static float[] DoorSlam(int seed)
        {
            var o = Buf(0.9f);
            Add(o, Thump(0.6f, 70, 30, 8f, 1.3f)); Add(o, FilterNoise(0.2f, Bq.BP(900f, 0.8f), t => Mathf.Exp(-t * 22f), seed, 2.5f), 0f);
            Add(o, FilterNoise(0.5f, Bq.BP(2400f, 4f), t => Mathf.Exp(-t * 14f) * (0.6f + 0.4f * Mathf.Sin(t * 180f)), seed + 1, 1.3f), 0.01f, 0.5f);
            var rv = Reverb(o, 0.8f, 0.6f); Norm(rv, 0.97f); Fade(rv, 0.002f, 0.2f); return rv;
        }

        private static float[] LockerClunk(int seed, bool open)
        {
            var o = Buf(0.6f);
            Add(o, FilterNoise(0.35f, Bq.BP(open ? 1700f : 1200f, 14f), t => Mathf.Exp(-t * 11f), seed, 3f), 0f);
            Add(o, Thump(0.2f, 120, 70, 24f, 0.9f), open ? 0.18f : 0.02f);
            Add(o, FilterNoise(0.05f, Bq.HP(2500f), t => Mathf.Exp(-t * 80f), seed + 2, 1.5f), 0.01f, 0.6f);
            var rv = Reverb(o, 0.5f, 0.4f); Norm(rv, 0.85f); Fade(rv, 0.002f, 0.1f); return rv;
        }

        // ---------------------------------------------------------------- salida
        private static void Save(string name, float[] data)
        {
            Directory.CreateDirectory(OutDir);
            string path = Path.Combine(OutDir, name + ".wav");
            using var fs = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(fs);
            int n = data.Length;
            w.Write(new[] { 'R', 'I', 'F', 'F' }); w.Write(36 + n * 2); w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SR); w.Write(SR * 2); w.Write((short)2); w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' }); w.Write(n * 2);
            for (int i = 0; i < n; i++) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32768, 32767));
        }

        [MenuItem("Turn of Blood/Monstruos/Generar sonidos")]
        public static void GenerateAll()
        {
            for (int i = 0; i < 4; i++) { Save("M1_Paso_" + i, StepMonster1(11 + i * 5)); Save("M2_Paso_" + i, StepMonster2(21 + i * 7)); }
            Save("M1_Respira_Loop", BreathLoop(3.4f, 1f, 0.9f, 300f, 1500f, 3));
            Save("M2_Respira_Loop", BreathLoop(2.6f, 0.9f, 0.3f, 1500f, 5000f, 5));
            Save("M1_Alerta", Roar(1.9f, 78f, 0.9f, 31, 4f, false));
            Save("M2_Alerta", Roar(1.8f, 95f, 1.1f, 41, 3f, true));
            Save("M1_Ataque", Roar(0.7f, 85f, 0.6f, 33, 4.5f, false));
            Save("M2_Ataque", Roar(0.75f, 100f, 0.8f, 43, 3.2f, true));
            Save("M1_Kill_Rugido", Roar(2.8f, 70f, 1.0f, 35, 5f, false));
            Save("M2_Kill_Rugido", Roar(3.0f, 88f, 1.2f, 45, 3.5f, true));
            Save("Zarpazo_Swish", Swish(0.28f, 5));
            Save("Zarpazo_Impacto", FleshHit(9));
            Save("Zarpazo_Impacto_2", FleshHit(19));
            Save("Mateo_Golpe", Grunt(0.5f, 190f, 51));
            Save("Mateo_Grito_Corto", Scream(1.3f, 420f, 760f, 61, true, 0f));
            Save("Mateo_Grito_Largo", Scream(3.0f, 400f, 740f, 63, false, 1.2f));
            Save("Kill_Agarre", FleshHit(29));
            Save("Kill_Crujido_Craneo", BoneCrunch(71));
            Save("Kill_Explosion_Sangre", BloodBurst(81));
            Save("Kill_Atraviesa", FleshHit(39));
            Save("Kill_Desgarro", FleshTear(91));
            Save("Kill_Tripas", WetSquelch(93));
            Save("Kill_Cuerpo_Cae", BodyDrop(95));
            Save("Kill_Huesos", BoneCrunch(97, 0.8f, 6));
            Save("Jugador_Latido_Loop", Heartbeat());
            Save("Jugador_Respira_Escondido_Loop", BreathLoop(4.6f, 0.7f, 0.1f, 500f, 2400f, 8, 1f));
            Save("Jugador_Respira_Miedo_Loop", BreathLoop(1.6f, 1f, 0.2f, 450f, 2600f, 9));
            Save("Puerta_Chirrido_0", DoorCreak(1.5f, 190f, 101));
            Save("Puerta_Chirrido_1", DoorCreak(1.1f, 240f, 103));
            Save("Puerta_Cerrar", DoorClose(105));
            Save("Puerta_Golpe", DoorSlam(107));
            Save("Taquilla_Abrir", LockerClunk(111, true));
            Save("Taquilla_Cerrar", LockerClunk(113, false));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            foreach (string g in AssetDatabase.FindAssets("t:AudioClip", new[] { OutDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                var imp = (AudioImporter)AssetImporter.GetAtPath(p);
                var s = imp.defaultSampleSettings; s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.7f;
                imp.defaultSampleSettings = s; imp.forceToMono = true; imp.loadInBackground = false;
                imp.SaveAndReimport();
            }
            Debug.Log("[TOBSoundSynth] sonidos generados en " + OutDir);
        }
    }
}
