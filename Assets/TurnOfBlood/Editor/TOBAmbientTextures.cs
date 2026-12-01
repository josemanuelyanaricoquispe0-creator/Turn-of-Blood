using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Genera por código las texturas de suciedad y sangre (con transparencia) que se pegan en el hospital.</summary>
    public static class TOBAmbientTextures
    {
        public const string Dir = "Assets/TurnOfBlood/Environment/Ambient";

        private sealed class Img
        {
            public readonly int w, h; public readonly float[] a; public readonly Color[] c;
            public Img(int w, int h) { this.w = w; this.h = h; a = new float[w * h]; c = new Color[w * h]; }
            public int I(int x, int y) => y * w + x;
        }

        private static float Fbm(float x, float y, float seed)
        {
            float v = 0f, amp = 0.5f, f = 1f;
            for (int i = 0; i < 4; i++) { v += amp * Mathf.PerlinNoise(x * f + seed, y * f + seed * 1.7f); amp *= 0.5f; f *= 2.1f; }
            return v;
        }

        private static void Blob(Img m, float cx, float cy, float rx, float ry, float rot, float strength, float noise, float seed)
        {
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            int x0 = Mathf.Max(0, (int)(cx - Mathf.Max(rx, ry) * 1.6f - 2)), x1 = Mathf.Min(m.w - 1, (int)(cx + Mathf.Max(rx, ry) * 1.6f + 2));
            int y0 = Mathf.Max(0, (int)(cy - Mathf.Max(rx, ry) * 1.6f - 2)), y1 = Mathf.Min(m.h - 1, (int)(cy + Mathf.Max(rx, ry) * 1.6f + 2));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx, dy = y - cy; float u = (dx * cs + dy * sn) / rx, v = (-dx * sn + dy * cs) / ry;
                    float d = Mathf.Sqrt(u * u + v * v);
                    d += (Fbm(x * 0.07f, y * 0.07f, seed) - 0.5f) * noise;
                    float val = Mathf.Clamp01((1f - d) * 3f) * strength;
                    int i = m.I(x, y); if (val > m.a[i]) m.a[i] = val;
                }
        }

        private static void Line(Img m, Vector2 p0, Vector2 p1, float w0, float w1, float strength)
        {
            int steps = Mathf.Max(2, (int)((p1 - p0).magnitude));
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps; var p = Vector2.Lerp(p0, p1, t); float w = Mathf.Lerp(w0, w1, t);
                Blob(m, p.x, p.y, w, w, 0f, strength, 0.15f, 3f + s * 0.01f);
            }
        }

        private static Color BloodColor(float shade) => Color.Lerp(new Color(0.42f, 0.02f, 0.025f), new Color(0.16f, 0f, 0.01f), shade);

        private static void Save(Img m, string name, Func<int, int, float, Color> color)
        {
            var tex = new Texture2D(m.w, m.h, TextureFormat.RGBA32, false);
            var px = new Color[m.w * m.h];
            for (int y = 0; y < m.h; y++) for (int x = 0; x < m.w; x++) { int i = m.I(x, y); var cc = color(x, y, m.a[i]); px[i] = new Color(cc.r, cc.g, cc.b, Mathf.Clamp01(m.a[i])); }
            tex.SetPixels(px); tex.Apply();
            Directory.CreateDirectory(Dir);
            string path = $"{Dir}/{name}.png"; File.WriteAllBytes(path, tex.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.sRGBTexture = true; ti.textureCompression = TextureImporterCompression.Compressed;
            ti.SaveAndReimport();
        }

        private static Color Blood(int x, int y, float a) => BloodColor(Mathf.Clamp01(a * 0.7f + Fbm(x * 0.04f, y * 0.04f, 9f) * 0.5f - 0.2f));

        public static void GenerateAll()
        {
            var rnd = new System.Random(2026);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            // ---- salpicaduras (4)
            for (int n = 0; n < 4; n++)
            {
                var m = new Img(256, 256); float cx = 128, cy = 128;
                Blob(m, cx, cy, R(26, 40), R(22, 36), R(0, 3), 1f, 0.5f, n * 7f);
                int drops = 26 + n * 6;
                for (int d = 0; d < drops; d++)
                {
                    float ang = R(0, 6.28f), dist = R(35, 112); float r = R(2, 9) * (1f - dist / 160f);
                    var p = new Vector2(cx + Mathf.Cos(ang) * dist, cy + Mathf.Sin(ang) * dist);
                    Blob(m, p.x, p.y, r * R(0.8f, 2.4f), r, ang, 1f, 0.2f, d);
                    if (d % 3 == 0) Line(m, new Vector2(cx, cy) + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * 38f, p, 2.2f, 1f, 0.95f);
                }
                Save(m, $"blood_splat_{n}", Blood);
            }
            // ---- charcos (2)
            for (int n = 0; n < 2; n++)
            {
                var m = new Img(256, 256);
                Blob(m, 128, 128, R(70, 95), R(55, 85), R(0, 3), 1f, 0.9f, 40f + n);
                for (int d = 0; d < 5; d++) Blob(m, R(60, 196), R(60, 196), R(10, 26), R(8, 20), R(0, 3), 0.9f, 0.6f, 50f + d);
                Save(m, $"blood_pool_{n}", (x, y, a) => Color.Lerp(BloodColor(0.2f), new Color(0.07f, 0f, 0f), Mathf.Clamp01(a)));
            }
            // ---- arrastre (2)
            for (int n = 0; n < 2; n++)
            {
                var m = new Img(512, 128); float y0 = 64; var prev = new Vector2(10, y0);
                for (int i = 1; i <= 40; i++)
                {
                    float t = i / 40f; var p = new Vector2(10 + t * 490f, 64 + Mathf.Sin(t * 5f + n) * 14f + (Fbm(t * 4f, n, 5f) - 0.5f) * 14f);
                    float w = Mathf.Lerp(26f, 9f, t) * R(0.8f, 1.1f); Line(m, prev, p, w, w, Mathf.Lerp(1f, 0.35f, t)); prev = p;
                }
                for (int d = 0; d < 8; d++) Blob(m, R(60, 440), R(20, 108), R(2, 6), R(2, 5), 0f, 0.9f, 0.3f, d);
                Save(m, $"blood_drag_{n}", Blood);
            }
            // ---- manos
            for (int n = 0; n < 2; n++)
            {
                var m = new Img(128, 128);
                Blob(m, 64, 40, 20, 24, 0f, 1f, 0.4f, n);
                for (int f = 0; f < 4; f++) { float ax = 40 + f * 15 + R(-2, 2); Blob(m, ax, 78 + (f == 1 || f == 2 ? 6 : 0) + R(-3, 3), 5.5f, 20f + R(-3, 4), R(-0.1f, 0.1f), 1f, 0.3f, f + 3); }
                Blob(m, 100, 52, 6, 16, 0.9f, 1f, 0.3f, 22f);
                // arrastre de los dedos
                Line(m, new Vector2(60, 8), new Vector2(66, 0), 10f, 4f, 0.8f);
                Save(m, $"blood_hand_{n}", Blood);
            }
            // ---- huellas
            {
                var m = new Img(128, 256);
                Blob(m, 64, 70, 24, 52, 0.1f, 1f, 0.3f, 1f);        // suela
                Blob(m, 64, 190, 20, 26, 0f, 1f, 0.3f, 2f);          // talón
                for (int k = 0; k < 6; k++) Blob(m, 40 + k * 9, 108 + R(-4, 4), 5, 8, 0f, 0.35f, 0.3f, k);
                Save(m, "blood_foot", Blood);
            }
            // ---- gotas en pared (2)
            for (int n = 0; n < 2; n++)
            {
                var m = new Img(128, 512);
                Blob(m, 64, 24, R(40, 54), 14, 0f, 1f, 0.5f, n);
                int streams = 5 + n;
                for (int s = 0; s < streams; s++)
                {
                    float x = R(20, 108), len = R(120, 470), w = R(3.5f, 7f);
                    Line(m, new Vector2(x, 24), new Vector2(x + R(-3, 3), len), w, w * 0.8f, 0.95f);
                    Blob(m, x, len + 4, w * 1.3f, w * 1.6f, 0f, 1f, 0.2f, s);
                }
                Save(m, $"blood_drips_{n}", Blood);
            }
            // ---- suciedad: manchas, humedad, borde sucio
            for (int n = 0; n < 3; n++)
            {
                var m = new Img(256, 256);
                for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
                {
                    float f = Fbm(x * 0.018f, y * 0.018f, 11f + n * 5f); float dx = (x - 128) / 128f, dy = (y - 128) / 128f; float rad = 1f - Mathf.Sqrt(dx * dx + dy * dy);
                    m.a[m.I(x, y)] = Mathf.Clamp01((f - 0.38f) * 2.4f) * Mathf.Clamp01(rad * 1.6f) * 0.8f;
                }
                Save(m, $"dirt_blotch_{n}", (x, y, a) => Color.Lerp(new Color(0.07f, 0.06f, 0.045f), new Color(0.15f, 0.12f, 0.07f), Fbm(x * 0.05f, y * 0.05f, 4f)));
            }
            {
                var m = new Img(512, 128);
                for (int y = 0; y < 128; y++) for (int x = 0; x < 512; x++)
                {
                    float up = y / 127f; float f = Fbm(x * 0.03f, 1f, 5f); float edge = Mathf.Clamp01((0.55f + f * 0.5f - up) * 2.2f);
                    m.a[m.I(x, y)] = edge * 0.75f * Mathf.Clamp01(Fbm(x * 0.09f, y * 0.09f, 8f) * 1.7f);
                }
                Save(m, "grime_edge", (x, y, a) => new Color(0.05f, 0.045f, 0.035f));
            }
            {
                var m = new Img(256, 256);
                for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
                {
                    float dx = (x - 128) / 128f, dy = (y - 128) / 128f; float d = Mathf.Sqrt(dx * dx + dy * dy) + (Fbm(x * 0.03f, y * 0.03f, 17f) - 0.5f) * 0.5f;
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(d - 0.62f) * 9f) * 0.55f + Mathf.Clamp01(1f - d * 1.1f) * 0.4f;
                    m.a[m.I(x, y)] = Mathf.Clamp01(ring) * 0.7f;
                }
                Save(m, "water_stain", (x, y, a) => new Color(0.22f, 0.17f, 0.08f));
            }
            // ---- papeles
            for (int n = 0; n < 3; n++)
            {
                var m = new Img(128, 128); float rot = R(-0.5f, 0.5f);
                for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
                {
                    float dx = x - 64, dy = y - 64; float u = dx * Mathf.Cos(rot) + dy * Mathf.Sin(rot), v = -dx * Mathf.Sin(rot) + dy * Mathf.Cos(rot);
                    bool inside = Mathf.Abs(u) < 36 && Mathf.Abs(v) < 48 - (u > 24 && v > 34 ? (u - 24) * 1.5f : 0);
                    if (inside) m.a[m.I(x, y)] = 1f;
                }
                Save(m, $"paper_{n}", (x, y, a) =>
                {
                    float line = (y % 7 == 3) && (x > 38 && x < 90) ? 0.42f : 1f;
                    return Color.Lerp(new Color(0.55f, 0.52f, 0.43f), new Color(0.78f, 0.74f, 0.64f), Fbm(x * 0.05f, y * 0.05f, 21f)) * line;
                });
            }
            // ---- cristales rotos
            {
                var m = new Img(256, 256);
                for (int s = 0; s < 55; s++)
                {
                    float cx = 128 + R(-100, 100), cy = 128 + R(-100, 100); float size = R(4, 16) * (1f - Mathf.Sqrt((cx - 128) * (cx - 128) + (cy - 128) * (cy - 128)) / 170f);
                    float ang = R(0, 6.28f);
                    for (int y = (int)(cy - size - 1); y <= cy + size + 1; y++) for (int x = (int)(cx - size - 1); x <= cx + size + 1; x++)
                    {
                        if (x < 0 || y < 0 || x >= 256 || y >= 256) continue;
                        float dx = x - cx, dy = y - cy; float u = dx * Mathf.Cos(ang) + dy * Mathf.Sin(ang), v = -dx * Mathf.Sin(ang) + dy * Mathf.Cos(ang);
                        if (u > -size * 0.6f && u < size && Mathf.Abs(v) < (size - u) * 0.45f) m.a[m.I(x, y)] = Mathf.Max(m.a[m.I(x, y)], 0.55f);
                    }
                }
                Save(m, "glass_shards", (x, y, a) => Color.Lerp(new Color(0.55f, 0.65f, 0.62f), new Color(0.9f, 0.95f, 0.95f), Mathf.PerlinNoise(x * 0.3f, y * 0.3f)));
            }
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }
    }
}
