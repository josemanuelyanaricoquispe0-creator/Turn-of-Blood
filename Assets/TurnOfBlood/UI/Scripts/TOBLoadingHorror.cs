using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace TurnOfBlood.UI
{
    /// <summary>
    /// Pantalla de carga de terror con aspecto de cinta de videocámara: fotos del propio juego que se acercan despacio,
    /// cortes con interferencia, grano y líneas, REC y hora, frases escritas a máquina, un electrocardiograma que se acelera
    /// con la carga y, cerca del final, una cara que aparece un instante. En modo créditos solo dibuja el fondo y la cinta.
    /// </summary>
    public sealed class TOBLoadingHorror : MonoBehaviour
    {
        private TOBUISkin skin;
        private bool credits;
        private RawImage back, grain, scan, red;
        private Text rec, clock, battery, tip, percent;
        private Image dot;
        private RawImage ecg;
        private Texture2D ecgTex, grainTex, scanTex, vignetteTex;
        private Color32[] ecgPix;
        private Texture2D[] art = new Texture2D[0];
        private Texture2D face;
        private int shot, tipIndex = -1;
        private float time, shotTime, tipTime, glitch, beatPhase, sampleCarry, flashed = -1f;
        private int ecgX;
        private AudioSource heart, fx;
        private float progress;

        private const int EcgW = 720, EcgH = 96;

        private static readonly (string es, string en)[] Tips =
        {
            ("Si golpean la puerta, no abras.", "If someone knocks, do not open."),
            ("Los pacientes fueron trasladados. Todos.", "The patients were moved. All of them."),
            ("El guardia anterior dejó de contestar a las 3:13.", "The last guard stopped answering at 3:13."),
            ("Si oyes pasos cuando te detienes, no mires atrás.", "If the steps go on when you stop, do not look back."),
            ("La habitación 203 sigue ocupada.", "Room 203 is still occupied."),
            ("No todo lo que sale en las cámaras está en las cámaras.", "Not everything on the cameras is on the cameras."),
        };

        public static TOBLoadingHorror Build(Transform parent, TOBUISkin skin, bool creditsMode = false)
        {
            var rt = TOBUI.Rect(creditsMode ? "Fondo_Terror" : "Carga_Terror", parent).Stretch();
            var h = rt.gameObject.AddComponent<TOBLoadingHorror>();
            h.skin = skin; h.credits = creditsMode; h.Make(rt);
            return h;
        }

        private RawImage Layer(Transform p, string name, Texture tex, Color color)
        {
            var rt = TOBUI.Rect(name, p).Stretch();
            var r = rt.gameObject.AddComponent<RawImage>(); r.texture = tex; r.color = color; r.raycastTarget = false;
            return r;
        }

        private Text Label(Transform p, string name, int size, Color c, TextAnchor anchor, Vector2 a, Vector2 pos, Vector2 box, bool bold = false)
        {
            var t = TOBUI.Text(p, name, bold ? skin.bold : skin.regular, size, c, anchor, 0.06f);
            t.rectTransform.Place(a, pos, box);
            return t;
        }

        private void Make(RectTransform root)
        {
            art = Resources.LoadAll<Texture2D>("TOBCarga").OrderBy(t => t.name).ToArray();
            face = art.FirstOrDefault(t => t.name.Contains("cara"));
            var blackBg = Layer(root, "Negro_Base", Texture2D.whiteTexture, Color.black);
            back = Layer(root, "Foto", art.Length > 0 ? art[0] : skin.loadingImage, Color.white);
            red = Layer(root, "Tinte", Texture2D.whiteTexture, new Color(0.5f, 0f, 0f, 0f));

            vignetteTex = new Texture2D(128, 72, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var v = new Color32[128 * 72];
            for (int y = 0; y < 72; y++)
                for (int x = 0; x < 128; x++)
                {
                    float dx = (x - 63.5f) / 64f, dy = (y - 35.5f) / 36f;
                    float a = Mathf.Clamp01((Mathf.Sqrt(dx * dx + dy * dy) - 0.45f) * 1.1f);
                    if (y < 20) a = Mathf.Max(a, Mathf.Clamp01((20 - y) / 18f) * 0.85f);
                    v[y * 128 + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            vignetteTex.SetPixels32(v); vignetteTex.Apply();
            Layer(root, "Vineta", vignetteTex, Color.white);

            var rnd = new System.Random(13);
            grainTex = new Texture2D(256, 256, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var g = new Color32[256 * 256];
            for (int i = 0; i < g.Length; i++) { byte b = (byte)rnd.Next(255); g[i] = new Color32(b, b, b, 12); }
            grainTex.SetPixels32(g); grainTex.Apply();
            grain = Layer(root, "Grano", grainTex, Color.white);
            scanTex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            scanTex.SetPixels32(new[] { new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 80), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0) }); scanTex.Apply();
            scan = Layer(root, "Lineas", scanTex, Color.white);
            if (credits) return;

            Color bone = new Color(0.86f, 0.84f, 0.78f), blood = new Color(0.85f, 0.1f, 0.08f);
            var d = TOBUI.Image(root, "Punto_REC", skin.dot, blood, false);
            d.rectTransform.Place(new Vector2(0, 1), new Vector2(66, -62), new Vector2(22, 22)); dot = d;
            rec = Label(root, "REC", 30, bone, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(96, -45), new Vector2(200, 40), true);
            rec.rectTransform.pivot = new Vector2(0, 1); rec.text = "REC";
            clock = Label(root, "Hora", 26, bone, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(66, -88), new Vector2(600, 36));
            clock.rectTransform.pivot = new Vector2(0, 1);
            battery = Label(root, "Pila", 26, bone, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(-66, -45), new Vector2(420, 40));
            battery.rectTransform.pivot = new Vector2(1, 1);
            tip = Label(root, "Frase", 34, bone, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(1500, 60), true);
            percent = Label(root, "Porcentaje", 24, new Color(0.65f, 0.62f, 0.58f), TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(700, 34));

            ecgTex = new Texture2D(EcgW, EcgH, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            ecgPix = new Color32[EcgW * EcgH]; ecgTex.SetPixels32(ecgPix); ecgTex.Apply();
            var er = TOBUI.Rect("Pulso", root).Place(new Vector2(0.5f, 0), new Vector2(0, 130), new Vector2(EcgW, EcgH));
            ecg = er.gameObject.AddComponent<RawImage>(); ecg.texture = ecgTex; ecg.raycastTarget = false;

            heart = gameObject.AddComponent<AudioSource>(); heart.clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/Jugador_Latido_Loop"); heart.loop = true; heart.spatialBlend = 0f; heart.playOnAwake = false;
            fx = gameObject.AddComponent<AudioSource>(); fx.spatialBlend = 0f; fx.playOnAwake = false;
        }

        /// <summary>Reinicia la secuencia; se llama al mostrar la pantalla.</summary>
        public void Begin()
        {
            time = shotTime = tipTime = 0f; shot = 0; tipIndex = -1; flashed = -1f; progress = 0f; glitch = 0.4f;
            if (art.Length > 0) back.texture = art[0];
            if (heart && heart.clip) { heart.volume = 0.35f * TOBSettingsVolume; heart.Play(); }
            Play("Voz_mateo", 0.7f);
        }

        public void SetProgress(float p) => progress = Mathf.Clamp01(p);
        private static float TOBSettingsVolume => 1f;

        private void Play(string clip, float volume)
        {
            if (!fx) return;
            var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + clip); if (c) { fx.PlayOneShot(c, volume); TurnOfBlood.TOBSubtitles.Show(clip, c.length); }
        }

        private void OnDisable() { if (heart) heart.Stop(); }

        private void OnDestroy()
        {
            foreach (var t in new Object[] { ecgTex, grainTex, scanTex, vignetteTex }) if (t) Destroy(t);
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            time += dt; shotTime += dt; tipTime += dt;
            var size = ((RectTransform)transform).rect.size;
            grain.uvRect = new Rect(Random.value, Random.value, size.x / 512f, size.y / 512f);
            scan.uvRect = new Rect(0, time * 0.35f, 1, size.y / 6f);
            glitch = Mathf.MoveTowards(glitch, 0f, dt * 2.2f);

            // cambio de foto con corte e interferencia (en créditos, más pausado)
            int last = credits ? art.Length : art.Length - (face ? 1 : 0);
            if (last > 1 && shotTime > (credits ? 7f : 2.7f))
            {
                shotTime = 0f; shot = (shot + 1) % last; back.texture = art[shot]; glitch = 0.45f;
            }
            float z = 1.03f + shotTime * (credits ? 0.008f : 0.03f);
            var rt = back.rectTransform; rt.localScale = new Vector3(z, z, 1f);
            Vector2 jitter = glitch > 0.1f && Random.value < 0.6f ? new Vector2(Random.Range(-60f, 60f), Random.Range(-14f, 14f)) * glitch : Vector2.zero;
            rt.anchoredPosition = new Vector2(Mathf.Sin(time * 0.37f) * 9f, Mathf.Cos(time * 0.29f) * 6f) + jitter;
            float flicker = Random.value < 0.035f ? 0.35f : 1f;
            float b = credits ? 0.34f : flicker * Mathf.Clamp01(shotTime * 3f);
            back.color = new Color(b, b, b, 1f);
            red.color = new Color(0.55f, 0f, 0f, glitch * 0.35f + (credits ? 0.06f : 0.03f * Mathf.Max(0f, Mathf.Sin(time * 3f))));
            if (credits) return;

            // la cara: un parpadeo cuando la carga va avanzada
            if (flashed < 0f && face && progress > 0.72f) { flashed = 0.16f; Play("Grito_Cara_0", 0.55f); }
            if (flashed > 0f)
            {
                flashed -= dt;
                back.texture = face; back.color = Color.white; rt.localScale = Vector3.one * 1.18f;
                red.color = new Color(0.6f, 0f, 0f, 0.28f);
                if (flashed <= 0f) { flashed = 0f; back.texture = art[shot]; glitch = 0.8f; Play("Voz_nomires", 0.9f); }
            }

            // cinta
            dot.enabled = Mathf.Repeat(time, 1f) < 0.62f;
            clock.text = $"CAM 04   03:13:{(7 + (int)(time * 1f)) % 60:00}";
            battery.text = progress < 0.72f ? "PILA ▮▮▯▯" : "PILA ▮▯▯▯";

            // frase escrita a máquina
            int idx = (int)(time / 3.4f) % Tips.Length;
            if (idx != tipIndex) { tipIndex = idx; tipTime = 0f; }
            string full = TOBLoc.Language == 0 ? Tips[idx].es : Tips[idx].en;
            string shown = full.Substring(0, Mathf.Clamp((int)(tipTime * 26f), 0, full.Length));
            if (glitch > 0.5f) { shown = TOBLoc.Language == 0 ? "N O   E N T R E S" : "D O   N O T   E N T E R"; tip.color = new Color(0.9f, 0.08f, 0.05f); }
            else tip.color = new Color(0.86f, 0.84f, 0.78f);
            tip.text = shown;
            percent.text = $"{TOBLoc.T("loading").ToUpperInvariant()}  {Mathf.RoundToInt(progress * 100f):000}%";

            Heartbeat(dt);
            if (heart && heart.isPlaying) { heart.pitch = 0.85f + progress * 0.6f; heart.volume = 0.3f + progress * 0.45f; }
        }

        // electrocardiograma que avanza; late más rápido cuanto más cargado está
        private void Heartbeat(float dt)
        {
            float bpm = 55f + progress * 105f;
            sampleCarry += dt * 260f;
            int n = Mathf.Min((int)sampleCarry, 40); sampleCarry -= n;
            for (int i = 0; i < n; i++)
            {
                beatPhase = Mathf.Repeat(beatPhase + bpm / 60f / 260f, 1f);
                float p = beatPhase;
                float v = progress >= 0.999f ? 0f
                    : p < 0.08f ? Mathf.Sin(p / 0.08f * Mathf.PI) * 0.12f
                    : p < 0.16f ? 0f
                    : p < 0.19f ? -(p - 0.16f) / 0.03f * 0.2f
                    : p < 0.23f ? -0.2f + (p - 0.19f) / 0.04f * 1.2f
                    : p < 0.28f ? 1f - (p - 0.23f) / 0.05f * 1.45f
                    : p < 0.32f ? -0.45f + (p - 0.28f) / 0.04f * 0.45f
                    : p > 0.5f && p < 0.66f ? Mathf.Sin((p - 0.5f) / 0.16f * Mathf.PI) * 0.22f : 0f;
                int y = Mathf.Clamp((int)(EcgH * 0.36f + v * EcgH * 0.58f), 2, EcgH - 3);
                for (int c = 0; c < EcgH; c++) { ecgPix[c * EcgW + ecgX] = default; ecgPix[c * EcgW + (ecgX + 14) % EcgW] = default; }
                int prevY = lastY < 0 ? y : lastY;
                for (int c = Mathf.Min(prevY, y) - 1; c <= Mathf.Max(prevY, y) + 1; c++) ecgPix[Mathf.Clamp(c, 0, EcgH - 1) * EcgW + ecgX] = new Color32(222, 34, 24, 255);
                lastY = y; ecgX = (ecgX + 1) % EcgW;
            }
            if (n > 0) { ecgTex.SetPixels32(ecgPix); ecgTex.Apply(false); }
        }

        private int lastY = -1;
    }
}
