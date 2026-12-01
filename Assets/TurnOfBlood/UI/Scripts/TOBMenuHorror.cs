using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace TurnOfBlood.UI
{
    /// <summary>
    /// Menú principal de terror: canales de cámara que cambian con interferencia, oscuridad con una linterna que sigue al
    /// ratón, tormenta con relámpagos que revelan a la figura, ojos en la oscuridad, sangre que gotea bajo el logo, susurros
    /// al pasar por las opciones y, si no tocas nada, algo que se acerca hasta ponerse en tu cara.
    /// </summary>
    public sealed class TOBMenuHorror : MonoBehaviour
    {
        private TOBUISkin skin;
        private RectTransform logo;
        private CanvasGroup menu;
        private RawImage photo, dark, flash, tint, grain, scan, faceImg;
        private RectTransform beam;
        private Text channel, whisperText;
        private Image dot;
        private readonly List<Image> drips = new(), eyes = new();
        private Texture2D[] art;
        private Texture video;
        private Texture2D faceTex, figureTex, grainTex, scanTex, beamTex;
        private AudioSource rain, sfx, murmur;
        private int shot = -1;
        private float shotTime, glitch, nextStorm = 9f, idle, nextEyes = 6f, mouseIdle, nextDrip;
        private Vector2 beamPos, lastMouse, logoHome;
        private string lastSelected = "";
        private bool busyScare, staged;

        public static TOBMenuHorror Build(Transform parent, TOBUISkin skin, Texture videoTexture, RectTransform logo, CanvasGroup menu)
        {
            var rt = TOBUI.Rect("Terror_Menu", parent).Stretch();
            var h = rt.gameObject.AddComponent<TOBMenuHorror>();
            h.skin = skin; h.video = videoTexture; h.logo = logo; h.menu = menu; h.Make(rt);
            return h;
        }

        private static RawImage Layer(Transform p, string name, Texture tex, Color color)
        {
            var rt = TOBUI.Rect(name, p).Stretch();
            var r = rt.gameObject.AddComponent<RawImage>(); r.texture = tex; r.color = color; r.raycastTarget = false;
            return r;
        }

        private void Make(RectTransform root)
        {
            art = Resources.LoadAll<Texture2D>("TOBCarga").OrderBy(t => t.name).ToArray();
            faceTex = art.FirstOrDefault(t => t.name.Contains("cara"));
            figureTex = art.FirstOrDefault(t => t.name.Contains("figura"));
            art = art.Where(t => t != faceTex).ToArray();

            photo = Layer(root, "Canal", video ? video : (art.Length > 0 ? art[0] : skin.loadingImage), Color.white);

            // oscuridad con un círculo de linterna
            beamTex = new Texture2D(256, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256 * 256];
            for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(127.5f, 127.5f)) / 127.5f;
                    float a = Mathf.SmoothStep(0.05f, 0.80f, Mathf.InverseLerp(0.03f, 0.22f, d));
                    px[y * 256 + x] = new Color32(0, 0, 0, (byte)(a * 255));
                }
            beamTex.SetPixels32(px); beamTex.Apply();
            var br = TOBUI.Rect("Linterna", root).Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(5200, 5200));
            dark = br.gameObject.AddComponent<RawImage>(); dark.texture = beamTex; dark.raycastTarget = false; beam = br;
            beamPos = new Vector2(380, -40);

            // ojos en la oscuridad
            for (int i = 0; i < 2; i++)
            {
                var e = TOBUI.Image(root, "Ojo", skin.dot, new Color(0.95f, 0.9f, 0.75f, 0f), false);
                e.rectTransform.Place(new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(11, 8)); eyes.Add(e);
            }

            // sombra a la izquierda para que se lean las opciones
            var shade = TOBUI.Image(root, "Sombra_Opciones", skin.fadeRight, new Color(1, 1, 1, 0.92f), false).rectTransform;
            shade.anchorMin = new Vector2(0, 0); shade.anchorMax = new Vector2(0.55f, 1); shade.offsetMin = shade.offsetMax = Vector2.zero;
            shade.localScale = new Vector3(-1, 1, 1);

            tint = Layer(root, "Tinte_Rojo", Texture2D.whiteTexture, new Color(0.5f, 0, 0, 0));

            var rnd = new System.Random(31);
            grainTex = new Texture2D(256, 256, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var g = new Color32[256 * 256];
            for (int i = 0; i < g.Length; i++) { byte b = (byte)rnd.Next(255); g[i] = new Color32(b, b, b, 7); }
            grainTex.SetPixels32(g); grainTex.Apply();
            grain = Layer(root, "Grano", grainTex, Color.white);
            scanTex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            scanTex.SetPixels32(new[] { new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 85), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0) }); scanTex.Apply();
            scan = Layer(root, "Lineas", scanTex, Color.white);

            var d2 = TOBUI.Image(root, "Punto_REC", skin.dot, new Color(0.9f, 0.08f, 0.05f), false);
            d2.rectTransform.Place(new Vector2(1, 1), new Vector2(-430, -52), new Vector2(18, 18)); dot = d2;
            channel = TOBUI.Text(root, "Canal_Texto", skin.bold, 26, new Color(0.85f, 0.83f, 0.78f), TextAnchor.MiddleLeft, 0.06f);
            channel.rectTransform.Place(new Vector2(1, 1), new Vector2(-190, -52), new Vector2(440, 36));
            whisperText = TOBUI.Text(root, "Susurro_Texto", skin.bold, 44, new Color(0.8f, 0.06f, 0.04f, 0f), TextAnchor.MiddleCenter, 0.3f);
            whisperText.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(240, 120), new Vector2(1100, 70));

            // sangre que baja desde el logo
            for (int i = 0; i < 9; i++)
            {
                var dr = TOBUI.Image(root, "Gota", skin.white, new Color(0.45f, 0.01f, 0.01f, 0.9f), false);
                dr.rectTransform.anchorMin = dr.rectTransform.anchorMax = new Vector2(0, 1);
                dr.rectTransform.pivot = new Vector2(0.5f, 1f);
                dr.rectTransform.sizeDelta = new Vector2(Random.Range(4f, 9f), 0f);
                dr.rectTransform.anchoredPosition = new Vector2(180 + i * 105 + Random.Range(-35f, 35f), -228 - Random.Range(0f, 22f));
                drips.Add(dr);
            }

            flash = Layer(root, "Relampago", Texture2D.whiteTexture, new Color(0.75f, 0.82f, 1f, 0f));
            faceImg = Layer(root, "Cara", faceTex, Color.white); faceImg.gameObject.SetActive(false);

            rain = gameObject.AddComponent<AudioSource>(); rain.clip = Resources.Load<AudioClip>("TOBSonidos/Hospital/Amb_Lluvia_Ventana_Loop");
            rain.loop = true; rain.spatialBlend = 0f; rain.volume = 0f; rain.playOnAwake = false; if (rain.clip) rain.Play();
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f; sfx.playOnAwake = false;
            murmur = gameObject.AddComponent<AudioSource>(); murmur.clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/Murmullos_Loop");
            murmur.loop = true; murmur.spatialBlend = 0f; murmur.volume = 0f; murmur.playOnAwake = false; if (murmur.clip) murmur.Play();
            if (logo) logoHome = logo.anchoredPosition;
            NextShot();
        }

        private void Play(string path, float volume)
        {
            var c = Resources.Load<AudioClip>(path); if (c && sfx) sfx.PlayOneShot(c, volume);
        }
        private void Voice(string n, float v)
        {
            Play("TOBSonidos/Monstruos/" + n, v);
            var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + n); if (c) TurnOfBlood.TOBSubtitles.Show(n, c.length);
        }

        private bool Active => menu && menu.alpha > 0.5f && menu.interactable;

        private void NextShot()
        {
            int count = art.Length + (video ? 1 : 0); if (count == 0) return;
            shot = (shot + 1) % count; shotTime = 0f; glitch = 0.5f; staged = false;
            bool isVideo = video && shot == 0;
            photo.texture = isVideo ? video : art[shot - (video ? 1 : 0)];
            Names();
        }

        // nombre del canal en el idioma elegido (cambia al momento si se cambia en Opciones)
        private void Names()
        {
            if (!channel || busyScare || shot < 0) return;
            string[] es = { "ENTRADA", "PASILLO SUR", "HABITACIÓN 203", "CORREDOR", "RECEPCIÓN", "SÓTANO" };
            string[] en = { "ENTRANCE", "SOUTH HALL", "ROOM 203", "CORRIDOR", "RECEPTION", "BASEMENT" };
            channel.text = $"CAM {shot + 1:00}  {(TOBLoc.Language == 0 ? es : en)[shot % es.Length]}";
        }

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f), t = Time.unscaledTime;
            var size = ((RectTransform)transform).rect.size;
            shotTime += dt; glitch = Mathf.MoveTowards(glitch, 0f, dt * 2f);
            grain.uvRect = new Rect(Random.value, Random.value, size.x / 512f, size.y / 512f);
            scan.uvRect = new Rect(0, t * 0.3f, 1, size.y / 6f);
            if (rain) rain.volume = Mathf.MoveTowards(rain.volume, 0.22f, dt * 0.15f);
            if (murmur) murmur.volume = Mathf.MoveTowards(murmur.volume, 0.12f + 0.2f * Mathf.Max(0f, Mathf.Sin(t * 0.23f)), dt * 0.08f);
            Names();

            // canales de cámara
            if (shotTime > 8f && !busyScare) NextShot();
            var pr = photo.rectTransform;
            float z = 1.03f + shotTime * 0.008f; pr.localScale = new Vector3(z, z, 1f);
            Vector2 jit = glitch > 0.1f && Random.value < 0.55f ? new Vector2(Random.Range(-70f, 70f), Random.Range(-16f, 16f)) * glitch : Vector2.zero;
            pr.anchoredPosition = jit;
            float flicker = Random.value < 0.02f ? 0.3f : 1f;
            if (!busyScare) photo.color = new Color(flicker, flicker, flicker, 1f);
            dot.enabled = Mathf.Repeat(t, 1.1f) < 0.7f;

            // linterna: sigue al ratón; si el ratón está quieto, busca sola
            var mouse = Mouse.current; Vector2 m = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            mouseIdle = (m - lastMouse).sqrMagnitude > 4f ? 0f : mouseIdle + dt; lastMouse = m;
            Vector2 target;
            if (mouseIdle < 2.5f && mouse != null && RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, m, null, out var local)) target = local;
            else target = new Vector2(300f + Mathf.Sin(t * 0.31f) * 480f, Mathf.Sin(t * 0.47f + 1f) * 220f - 20f);
            beamPos = Vector2.Lerp(beamPos, target, dt * 3.2f);
            beam.anchoredPosition = beamPos + Random.insideUnitCircle * 3f;
            float pulse = Random.value < 0.012f ? 1f : 0.9f + Mathf.Sin(t * 7f) * 0.025f;
            dark.color = new Color(1f, 1f, 1f, pulse);

            Drips(dt);
            Logo(t);
            Eyes(dt);
            Hover(dt);

            // tormenta
            if (!busyScare) { nextStorm -= dt; if (nextStorm <= 0f) { nextStorm = Random.Range(13f, 26f); StartCoroutine(Storm()); } }

            // si no tocas nada, algo se acerca
            var kb = Keyboard.current;
            bool input = mouseIdle <= 0f || (kb != null && kb.anyKey.isPressed) || (mouse != null && mouse.leftButton.isPressed);
            idle = input || !Active ? 0f : idle + dt;
            if (idle > 24f && !busyScare) { idle = 0f; StartCoroutine(Approach()); }
        }

        private void Drips(float dt)
        {
            bool show = logo && logo.GetComponent<CanvasGroup>() && logo.GetComponent<CanvasGroup>().alpha > 0.6f;
            for (int i = 0; i < drips.Count; i++)
            {
                var d = drips[i]; d.enabled = show;
                var s = d.rectTransform.sizeDelta;
                float speed = 7f + (i * 37 % 23);
                s.y += dt * speed;
                if (s.y > 50f + (i * 53 % 150)) { s.y = 0f; }
                d.rectTransform.sizeDelta = s;
            }
        }

        private void Logo(float t)
        {
            if (!logo) return;
            bool jump = Random.value < 0.015f;
            logo.anchoredPosition = logoHome + (jump ? new Vector2(Random.Range(-14f, 14f), Random.Range(-3f, 3f)) : Vector2.zero);
            var img = logo.GetComponent<Image>();
            if (img) img.color = jump ? new Color(1f, 0.25f, 0.2f) : Color.Lerp(Color.white, new Color(1f, 0.72f, 0.7f), 0.5f + 0.5f * Mathf.Sin(t * 1.3f));
        }

        // dos ojos que se abren en lo oscuro, parpadean y desaparecen
        private void Eyes(float dt)
        {
            nextEyes -= dt;
            if (nextEyes > 0f) return;
            nextEyes = Random.Range(8f, 17f);
            StartCoroutine(ShowEyes());
        }

        private IEnumerator ShowEyes()
        {
            var at = new Vector2(Random.Range(80f, 800f), Random.Range(-150f, 260f));
            eyes[0].rectTransform.anchoredPosition = at; eyes[1].rectTransform.anchoredPosition = at + new Vector2(34f, 0f);
            for (float t = 0f; t < 3.2f; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Clamp01(t * 1.5f) * (t > 1.7f && t < 1.85f ? 0f : 1f) * Mathf.Clamp01((3.2f - t) * 8f);
                if ((beamPos - at).sqrMagnitude < 200f * 200f) a = 0f;           // si los alumbras, ya no están
                foreach (var e in eyes) e.color = new Color(0.95f, 0.9f, 0.75f, a * 0.85f);
                yield return null;
            }
            foreach (var e in eyes) e.color = new Color(1, 1, 1, 0);
        }

        // cada opción responde de una forma
        private void Hover(float dt)
        {
            var es = EventSystem.current;
            string sel = es && es.currentSelectedGameObject ? es.currentSelectedGameObject.name : "";
            if (sel != lastSelected)
            {
                lastSelected = sel;
                if (Active)
                {
                    glitch = Mathf.Max(glitch, 0.22f);
                    if (sel == "Opcion_menu.quit") { Voice("Voz_nosalgas", 0.9f); StartCoroutine(Say(TOBLoc.Language == 0 ? "NO TE VAYAS" : "DO NOT LEAVE")); }
                    else if (sel == "Opcion_menu.continue" && Random.value < 0.6f) { Voice("Voz_mateo", 0.7f); }
                    else if (sel == "Opcion_menu.new" && Random.value < 0.35f) { Voice("Voz_veo", 0.6f); }
                }
            }
            float red = Active && sel == "Opcion_menu.quit" ? 0.24f + 0.06f * Mathf.Sin(Time.unscaledTime * 9f) : 0f;
            tint.color = new Color(0.55f, 0f, 0f, Mathf.MoveTowards(tint.color.a, red + glitch * 0.14f, dt * 1.5f));
        }

        private IEnumerator Say(string text)
        {
            whisperText.text = text;
            for (float t = 0f; t < 2.2f; t += Time.unscaledDeltaTime)
            {
                float a = Mathf.Clamp01(t * 4f) * Mathf.Clamp01((2.2f - t) * 2f) * (Random.value < 0.1f ? 0.3f : 1f);
                var c = whisperText.color; c.a = a; whisperText.color = c;
                yield return null;
            }
            var end = whisperText.color; end.a = 0f; whisperText.color = end;
        }

        /// <summary>Relámpago: por un instante todo se ilumina y se ve a alguien; luego el trueno.</summary>
        public IEnumerator Storm()
        {
            busyScare = true;
            var before = photo.texture;
            bool reveal = figureTex && Random.value < 0.75f;
            if (reveal) photo.texture = figureTex;
            for (int i = 0; i < 3; i++)
            {
                flash.color = new Color(0.75f, 0.82f, 1f, i == 1 ? 0.5f : 0.32f);
                dark.enabled = false; photo.color = new Color(1.5f, 1.5f, 1.6f, 1f);
                yield return new WaitForSecondsRealtime(0.07f);
                flash.color = new Color(0.75f, 0.82f, 1f, 0f); dark.enabled = true; photo.color = new Color(0.25f, 0.25f, 0.3f, 1f);
                yield return new WaitForSecondsRealtime(i == 1 ? 0.32f : 0.09f);
            }
            dark.enabled = false; photo.color = Color.white;
            yield return new WaitForSecondsRealtime(0.22f);
            dark.enabled = true; photo.texture = before; glitch = 0.5f;
            Play("TOBSonidos/Hospital/Amb_Trueno", 0.85f);
            busyScare = false;
        }

        /// <summary>Nadie toca nada: la figura aparece, se acerca a saltos y termina en tu cara.</summary>
        public IEnumerator Approach()
        {
            if (!figureTex || !faceTex) yield break;
            busyScare = true;
            var before = photo.texture;
            photo.texture = figureTex; channel.text = "CAM 12  ???";
            var pr = photo.rectTransform;
            Voice("Voz_nomires", 0.8f);
            for (int i = 0; i < 4; i++)
            {
                glitch = 0.4f;
                for (float t = 0f; t < 1.1f; t += Time.unscaledDeltaTime)
                {
                    float z = 1.05f + i * 0.42f + t * 0.03f; pr.localScale = new Vector3(z, z, 1f);
                    dark.enabled = false; photo.color = Color.white;
                    yield return null;
                }
                photo.color = Color.black; Play("TOBSonidos/Monstruos/Susto_Bajo_C", 0.35f);
                yield return new WaitForSecondsRealtime(0.28f);
                if (!Active || Mouse.current != null && (Mouse.current.position.ReadValue() - lastMouse).sqrMagnitude > 400f) break;
                if (i == 3)
                {
                    faceImg.gameObject.SetActive(true); Voice("Grito_Cara_1", 0.8f);
                    for (float t = 0f; t < 0.75f; t += Time.unscaledDeltaTime)
                    {
                        float z = 1.15f + t * 0.5f; faceImg.rectTransform.localScale = new Vector3(z, z, 1f);
                        faceImg.rectTransform.anchoredPosition = Random.insideUnitCircle * 22f;
                        yield return null;
                    }
                    faceImg.gameObject.SetActive(false);
                }
            }
            photo.texture = before; photo.color = Color.white; dark.enabled = true; glitch = 0.8f;
            busyScare = false;
        }

        private void OnDestroy()
        {
            foreach (var x in new Object[] { grainTex, scanTex, beamTex }) if (x) Destroy(x);
        }
    }
}
