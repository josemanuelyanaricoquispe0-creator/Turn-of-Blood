using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace TurnOfBlood
{
    /// <summary>
    /// Efecto de daño estilo Outlast: viñeta roja que se queda según los golpes, destello rojo, manchas de sangre sobre la
    /// «lente» que chorrean y las rendijas del armario. Todo generado por código (sin imágenes externas).
    /// </summary>
    public sealed class TOBDamageFX : MonoBehaviour
    {
        private static TOBDamageFX inst;
        private static TOBDamageFX Instance
        {
            get
            {
                if (!inst) { var g = new GameObject("TOB_DanoFX"); inst = g.AddComponent<TOBDamageFX>(); }
                return inst;
            }
        }

        private sealed class Splat { public RawImage img; public float born, life, startA; public float drip; public Vector2 basePos; }

        private RawImage vignette, flash, slits;
        private Texture2D vigTex, whiteTex, slitTex;
        private Texture2D[] splatTex;
        private readonly List<Splat> splats = new();
        private float flashA, vigA, vigTarget, slitsA, slitsTarget;
        private static readonly float[] Base = { 0f, 0.16f, 0.30f, 0.44f };

        public static void Hit(int level) => Instance.DoHit(level);
        public static void Burst(float strength) => Instance.DoBurst(strength);
        public static void Slits(bool on) => Instance.slitsTarget = on ? 1f : 0f;
        public static void ClearAll() { if (inst) inst.Clear(); }
        /// <summary>Al empezar una muerte: quita las manchas de los golpes para que se vea la escena.</summary>
        public static void SoftReset() { var i = Instance; i.flashA = 0f; i.vigTarget = 0.12f; foreach (var s in i.splats) if (s.img) Destroy(s.img.gameObject); i.splats.Clear(); i.slitsTarget = 0f; }
        public static void Visible(bool on) { Instance.GetComponent<Canvas>().enabled = on; }
        public static void SetVignette(float a) { Instance.vigTarget = a; }
        /// <summary>Solo pruebas: dibuja el efecto en la cámara para poder capturarlo.</summary>
        public static void CaptureMode(Camera c) { var cv = Instance.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceCamera; cv.worldCamera = c; cv.planeDistance = 0.31f; }
        public static void CaptureModeOff() { var cv = Instance.GetComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; }

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            whiteTex = new Texture2D(1, 1); whiteTex.SetPixel(0, 0, Color.white); whiteTex.Apply();
            vigTex = MakeVignette(256);
            slitTex = MakeSlits(256);
            splatTex = new Texture2D[5];
            for (int i = 0; i < splatTex.Length; i++) splatTex[i] = MakeSplat(256, 100 + i * 17);

            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 250;
            var sc = gameObject.AddComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            vignette = Layer("Vineta", vigTex, new Color(0.55f, 0f, 0f, 0f));
            slits = Layer("Rendijas", slitTex, new Color(0f, 0f, 0f, 0f));
            flash = Layer("Destello", whiteTex, new Color(0.7f, 0f, 0f, 0f));
        }

        private RawImage Layer(string n, Texture2D t, Color c)
        {
            var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(transform, false);
            var r = g.AddComponent<RawImage>(); r.texture = t; r.color = c; r.raycastTarget = false;
            var rt = r.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return r;
        }

        // ------------------------------------------------------------------ texturas
        private static Texture2D MakeVignette(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false); var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x / (n - 1f) - 0.5f) * 2f, dy = (y / (n - 1f) - 0.5f) * 2f;
                    float d = Mathf.Sqrt(dx * dx * 0.85f + dy * dy);
                    float a = Mathf.SmoothStep(0.35f, 1.15f, d); a *= a * 0.5f + 0.5f;
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            t.SetPixels(px); t.wrapMode = TextureWrapMode.Clamp; t.Apply(); return t;
        }

        // Vista desde dentro de la taquilla (como Outlast): todo oscuro salvo 4 rendijas finas y en punta, en una ventanita centrada
        private static Texture2D MakeSlits(int n)
        {
            n = 512;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false); var px = new Color[n * n];
            float[] rows = { 0.705f, 0.655f, 0.605f, 0.555f };
            const float x0 = 0.27f, x1 = 0.69f, half = 0.011f;
            float mid = (x0 + x1) * 0.5f, hw = (x1 - x0) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x / (n - 1f), fy = y / (n - 1f), open = 0f;
                    float u = Mathf.Abs(fx - mid) / hw;
                    if (u < 1f)
                    {
                        float th = half * (1f - Mathf.Pow(u, 6f));             // las puntas se estrechan
                        foreach (var r in rows) open = Mathf.Max(open, Mathf.Clamp01(1f - Mathf.Abs(fy - r) / Mathf.Max(th, 0.0005f)) * 1.6f);
                    }
                    // plancha oscura casi opaca con un poco de forma alrededor de la ventanita
                    float dx = (fx - mid) * 1.6f, dy = (fy - 0.63f) * 2.2f; float glow = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)) * 0.06f;
                    float a = Mathf.Clamp01(0.985f - glow) * (1f - Mathf.Clamp01(open));
                    px[y * n + x] = new Color(0.02f, 0.02f, 0.018f, a);
                }
            t.SetPixels(px); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; t.Apply(); return t;
        }

        private static Texture2D MakeSplat(int n, int seed)
        {
            var r = new System.Random(seed);
            var a = new float[n * n];
            int blobs = 5 + r.Next(0, 4);
            for (int b = 0; b < blobs; b++)
            {
                float cx = n * (0.25f + (float)r.NextDouble() * 0.5f), cy = n * (0.35f + (float)r.NextDouble() * 0.45f);
                float rad = n * (0.05f + (float)r.NextDouble() * 0.10f);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / rad;
                        if (d < 1.2f) a[y * n + x] = Mathf.Max(a[y * n + x], 1f - Mathf.SmoothStep(0.75f, 1.2f, d));
                    }
                int drips = 2 + r.Next(0, 3);
                for (int k = 0; k < drips; k++)
                {
                    float dx = cx + ((float)r.NextDouble() - 0.5f) * rad * 1.4f; float len = n * (0.12f + (float)r.NextDouble() * 0.3f); float w0 = 2f + (float)r.NextDouble() * 4f;
                    for (int yy = 0; yy < len; yy++)
                    {
                        float w = w0 * (1f - yy / len * 0.6f); int py = (int)(cy - yy); if (py < 0) break;
                        for (int xx = -(int)w - 1; xx <= (int)w + 1; xx++)
                        {
                            int px = (int)dx + xx; if (px < 0 || px >= n) continue;
                            float v = 1f - Mathf.Abs(xx) / (w + 1f); a[py * n + px] = Mathf.Max(a[py * n + px], v);
                        }
                    }
                    // gota al final
                    int ey = (int)(cy - len);
                    for (int yy = -4; yy <= 4; yy++) for (int xx = -4; xx <= 4; xx++)
                    { int px = (int)dx + xx, py = ey + yy; if (px >= 0 && px < n && py >= 0 && py < n && xx * xx + yy * yy < 17) a[py * n + px] = Mathf.Max(a[py * n + px], 0.95f); }
                }
            }
            // salpicaduras pequeñas alrededor
            for (int i = 0; i < 70; i++)
            {
                float cx = (float)r.NextDouble() * n, cy = (float)r.NextDouble() * n, rad = 1.5f + (float)r.NextDouble() * 5f;
                for (int y = (int)(cy - rad - 1); y <= cy + rad + 1; y++)
                    for (int x = (int)(cx - rad - 1); x <= cx + rad + 1; x++)
                    { if (x < 0 || y < 0 || x >= n || y >= n) continue; float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / rad; if (d < 1f) a[y * n + x] = Mathf.Max(a[y * n + x], 1f - d * 0.4f); }
            }
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true); var px2 = new Color[n * n];
            for (int i = 0; i < px2.Length; i++) px2[i] = new Color(0.30f, 0.0f, 0.01f, Mathf.Clamp01(a[i] * 1.1f));
            t.SetPixels(px2); t.wrapMode = TextureWrapMode.Clamp; t.Apply(); return t;
        }

        // ------------------------------------------------------------------ efectos
        private void AddSplat(float life, float size, float alpha, Vector2 anchor)
        {
            var g = new GameObject("Mancha", typeof(RectTransform)); g.transform.SetParent(transform, false);
            g.transform.SetSiblingIndex(1);
            var r = g.AddComponent<RawImage>(); r.texture = splatTex[Random.Range(0, splatTex.Length)]; r.raycastTarget = false;
            r.color = new Color(1f, 1f, 1f, alpha);
            var rt = r.rectTransform; rt.sizeDelta = new Vector2(size, size);
            rt.anchorMin = rt.anchorMax = new Vector2(Random.Range(0.12f, 0.88f), Random.Range(0.25f, 0.85f));
            rt.anchoredPosition = anchor; rt.localRotation = Quaternion.Euler(0, 0, Random.Range(-18f, 18f));
            splats.Add(new Splat { img = r, born = Time.unscaledTime, life = life, startA = alpha, basePos = anchor });
        }

        private void DoHit(int level)
        {
            level = Mathf.Clamp(level, 1, 3);
            flashA = 0.35f + 0.08f * level;
            vigTarget = Base[level];
            for (int i = 0; i < level; i++) AddSplat(5f + level * 2f, Random.Range(380f, 680f), 0.7f, Vector2.zero);
        }

        private void DoBurst(float s)
        {
            flashA = Mathf.Clamp01(0.8f * s + 0.1f);
            vigTarget = 0.6f;
            int n = Mathf.RoundToInt(2 + 3 * s);
            for (int i = 0; i < n; i++) AddSplat(60f, Random.Range(420f, 820f), 0.85f, Vector2.zero);
        }

        private void Clear()
        {
            flashA = 0f; vigTarget = 0f; vigA = 0f; slitsTarget = 0f; slitsA = 0f;
            foreach (var s in splats) if (s.img) Destroy(s.img.gameObject);
            splats.Clear();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (!TurnOfBlood.UI.TOBPlayerDeath.Active)
                vigTarget = Mathf.Max(vigTarget * 0f, Base[Mathf.Clamp(TOBPlayerHealth.Hits, 0, 3)]) * (TOBPlayerHealth.Hits > 0 ? 1f : 0f);
            vigA = Mathf.MoveTowards(vigA, vigTarget, 0.5f * dt * (vigTarget > vigA ? 4f : 1f));
            float throb = TOBPlayerHealth.Hits > 0 ? 0.05f * Mathf.Sin(Time.unscaledTime * 6f) * vigA : 0f;
            vignette.color = new Color(0.55f, 0f, 0f, Mathf.Clamp01(vigA + throb));
            flashA = Mathf.MoveTowards(flashA, 0f, 1.5f * dt);
            flash.color = new Color(0.72f, 0f, 0f, flashA * 0.55f);
            slitsA = Mathf.MoveTowards(slitsA, slitsTarget, 4f * dt);
            slits.color = new Color(0f, 0f, 0f, slitsA);
            for (int i = splats.Count - 1; i >= 0; i--)
            {
                var s = splats[i];
                if (!s.img) { splats.RemoveAt(i); continue; }
                float age = Time.unscaledTime - s.born; float u = age / s.life;
                if (u >= 1f) { Destroy(s.img.gameObject); splats.RemoveAt(i); continue; }
                float a = s.startA * (u < 0.55f ? 1f : 1f - (u - 0.55f) / 0.45f);
                s.img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                s.img.rectTransform.anchoredPosition = s.basePos + new Vector2(0f, -Mathf.Min(age, 6f) * 5f);   // chorrea despacio
            }
        }
    }
}
