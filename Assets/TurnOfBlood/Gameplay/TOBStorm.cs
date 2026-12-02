using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Lluvia y tormenta de cada noche. Empieza seca, se va nublando, llueve y hacia el final cae una tormenta eléctrica con relámpagos y
    /// truenos fuertes; las noches avanzadas empiezan a llover antes y truenan más seguido. Adentro la lluvia se oye amortiguada por las
    /// ventanas. Con un relámpago fuerte, a veces, aparece un cuerpo colgado en el pasillo (solo durante el destello).
    /// </summary>
    public sealed class TOBStorm : MonoBehaviour
    {
        public static TOBStorm Instance { get; private set; }
        public static float Rain { get; private set; }
        public static float StormLevel => Mathf.Clamp01((Rain - 0.55f) / 0.4f);
        public static float Flash { get; private set; }
        public static int Strikes, Reveals;
        public static float LastThunderAt = -999f;
        public bool Enabled = true;

        // cuándo empieza a llover (fracción de la noche) y cuánto llueve al máximo, por noche
        private static readonly float[] DryUntil = { 0.30f, 0.24f, 0.18f, 0.12f, 0.06f };
        private static readonly float[] Peak = { 0.88f, 0.92f, 0.96f, 1f, 1f };

        private MateoPlayerController player;
        private ParticleSystem rain;
        private AudioSource outdoor, indoorSrc, thunder;
        private AudioLowPassFilter thunderLp;
        private Light flashLight;
        private AudioClip[] cracks, rumbles;
        private float indoor, nextThunder = 40f, nextReveal = 20f;
        private float target; private bool snap;
        /// <summary>Solo pruebas: la lluvia salta a su valor de este instante.</summary>
        public void DebugSnap() { snap = true; }
        private readonly List<Transform> hung = new();
        private static AudioClip synthRain, synthThunder;

        private static readonly Vector3 HMin = new(-51f, -6.5f, -37f), HMax = new(1.6f, 15f, 1.8f);
        public static bool Inside(Vector3 p) => p.x > HMin.x && p.x < HMax.x && p.y > HMin.y && p.y < HMax.y && p.z > HMin.z && p.z < HMax.z;

        private void Awake()
        {
            Instance = this; Rain = 0f; Flash = 0f;
            player = GetComponent<MateoPlayerController>();
            outdoor = Loop("Clima/lluvia"); indoorSrc = Loop("Clima/ventana");
            var tg = new GameObject("TOB_Trueno"); tg.transform.SetParent(transform, false);        // el filtro grave afecta solo al trueno
            thunder = tg.AddComponent<AudioSource>(); thunder.spatialBlend = 0f; thunder.playOnAwake = false;
            thunderLp = tg.AddComponent<AudioLowPassFilter>();
            cracks = Resources.LoadAll<AudioClip>("TOBSonidos/Clima/Truenos").Where(c => c.name.StartsWith("Trueno_")).ToArray();
            rumbles = Resources.LoadAll<AudioClip>("TOBSonidos/Clima/Truenos").Where(c => c.name.StartsWith("Lejano_")).ToArray();
            var fl = new GameObject("TOB_Relampago"); fl.transform.SetParent(transform, false); fl.transform.rotation = Quaternion.Euler(52f, -30f, 0f);
            flashLight = fl.AddComponent<Light>(); flashLight.type = LightType.Directional; flashLight.color = new Color(0.72f, 0.82f, 1f); flashLight.intensity = 0f; flashLight.shadows = LightShadows.None;
            BuildRain();
        }

        private void OnDestroy() { if (Instance == this) { Instance = null; Rain = 0f; Flash = 0f; } }

        private AudioSource Loop(string path)
        {
            var a = gameObject.AddComponent<AudioSource>(); a.loop = true; a.spatialBlend = 0f; a.playOnAwake = false; a.volume = 0f;
            a.clip = Resources.Load<AudioClip>("TOBSonidos/" + path) ?? SynthRain();
            return a;
        }

        private void BuildRain()
        {
            var go = new GameObject("TOB_Lluvia"); go.transform.SetParent(transform, false);
            rain = go.AddComponent<ParticleSystem>();
            var main = rain.main; main.loop = true; main.playOnAwake = false; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.55f; main.startSpeed = 21f; main.startSize = 0.025f; main.maxParticles = 2500; main.gravityModifier = 0f;
            main.startColor = new Color(0.78f, 0.85f, 0.95f, 0.5f);
            var em = rain.emission; em.rateOverTime = 0f;
            var sh = rain.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(26f, 26f, 0.2f); sh.rotation = new Vector3(90f, 0f, 0f);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.6f; r.velocityScale = 0.04f; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.sharedMaterial = Resources.Load<Material>("TOB_Lluvia") ?? new Material(Shader.Find("Sprites/Default"));
            go.transform.localPosition = Vector3.zero;
        }

        // ------------------------------------------------------------------ cada fotograma
        private void Update()
        {
            var night = TOBNight.Instance; if (!night || !player) return;
            int idx = TOBNight.Index; float t = Mathf.Clamp01(night.Elapsed / TOBNight.NightSeconds);
            target = 0f;
            if (Enabled && t > DryUntil[idx])
            {
                float x = (t - DryUntil[idx]) / (1f - DryUntil[idx]);
                float breaks = Mathf.Lerp(0.55f, 1f, Mathf.PerlinNoise(t * 7f + idx * 11f, 3f));      // claros y chaparrones
                target = Mathf.Clamp01((0.12f + 0.88f * Mathf.Pow(x, 1.5f)) * Mathf.Lerp(breaks, 1f, Mathf.SmoothStep(0f, 1f, (x - 0.7f) / 0.3f)) * Peak[idx]);
                if (x > 0.02f && target < 0.08f) target = 0.08f;
            }
            Rain = snap ? target : Mathf.MoveTowards(Rain, target, Time.deltaTime * 0.06f); snap = false;

            Vector3 pp = player.transform.position; bool inside = Inside(pp);
            indoor = Mathf.MoveTowards(indoor, inside ? 1f : 0f, Time.deltaTime * 0.8f);
            bool mute = MateoPlayerController.MenuOpen && !UI.TOBPlayerDeath.Active;
            SetLoop(outdoor, Rain * 0.95f * (1f - indoor) * (mute ? 0.4f : 1f));
            SetLoop(indoorSrc, Rain * 0.75f * indoor * (mute ? 0.4f : 1f));
            thunderLp.cutoffFrequency = Mathf.Lerp(22000f, 1700f, indoor);

            var em = rain.emission; em.rateOverTime = Rain > 0.02f && indoor < 0.5f ? 1500f * Rain * (1f - indoor) : 0f;
            if (rain.transform.parent) rain.transform.position = (player.PlayerCamera ? player.PlayerCamera.transform.position : pp) + Vector3.up * 9f;
            if (Rain > 0.02f && !rain.isPlaying) rain.Play(); else if (Rain <= 0.02f && rain.isPlaying) rain.Stop();

            if (!night.over && Rain > 0.3f && Time.time >= nextThunder && !MateoPlayerController.MenuOpen)
            {
                Strike(false);
                float gap = Mathf.Lerp(75f, 11f, StormLevel) * Random.Range(0.7f, 1.3f) / (1f + 0.12f * idx);
                nextThunder = Time.time + gap;
            }
        }

        private static void SetLoop(AudioSource a, float v)
        {
            a.volume = Mathf.MoveTowards(a.volume, v, Time.deltaTime * 0.3f);
            if (a.volume > 0.005f && !a.isPlaying) a.Play(); else if (a.volume <= 0.005f && a.isPlaying) a.Stop();
        }

        // ------------------------------------------------------------------ relámpago y trueno
        /// <summary>Un relámpago con su trueno. «reveal» fuerza que aparezca un cuerpo colgado (para pruebas).</summary>
        public void Strike(bool reveal)
        {
            Strikes++;
            bool close = reveal || (StormLevel > 0.25f && Random.value < 0.35f + 0.55f * StormLevel);
            StartCoroutine(StrikeRoutine(close, reveal));
        }

        private IEnumerator StrikeRoutine(bool close, bool forceReveal)
        {
            float[] pat = close ? new[] { 1f, 0.15f, 0.95f, 0f, 0.55f, 0.1f, 0.8f, 0f } : new[] { 0.55f, 0.1f, 0.35f, 0f };
            float[] dur = close ? new[] { 0.05f, 0.05f, 0.09f, 0.07f, 0.06f, 0.05f, 0.1f, 0.1f } : new[] { 0.06f, 0.06f, 0.08f, 0.1f };
            bool revealed = false;
            for (int i = 0; i < pat.Length; i++)
            {
                Flash = pat[i]; flashLight.intensity = Flash * (close ? 2.4f : 1.1f);
                if (i == 0 && close) TryReveal(forceReveal, ref revealed);
                yield return new WaitForSeconds(dur[i]);
            }
            Flash = 0f; flashLight.intensity = 0f;
            if (close && Random.value < 0.5f) TOBSanity.Hit(0.8f, "relampago");
            // el sonido llega después del destello; cuanto más lejos, más tarde y más grave
            yield return new WaitForSeconds(close ? Random.Range(0.04f, 0.35f) : Random.Range(1.6f, 3.6f));
            var set = close ? cracks : rumbles;
            AudioClip c = set != null && set.Length > 0 ? set[Random.Range(0, set.Length)] : SynthThunder();
            if (!c) yield break;
            LastThunderAt = Time.time;
            thunder.pitch = close ? Random.Range(0.92f, 1.05f) : Random.Range(0.85f, 1f);
            thunder.PlayOneShot(c, close ? 1f : 0.75f);
            if (revealed) { yield return new WaitForSeconds(0.1f); }
        }

        // ------------------------------------------------------------------ los colgados solo se ven con el relámpago
        private void TryReveal(bool force, ref bool revealed)
        {
            if (!force && (Time.time < nextReveal || !Inside(player.transform.position) || TOBHidingSpot.PlayerHidden || TOBGuardPost.Active || Random.value > 0.5f)) return;
            if (hung.Count == 0 || hung.Any(h => !h)) { hung.Clear(); foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == "TOB_Colgado") hung.Add(t); }
            var cam = player.PlayerCamera; if (!cam) return;
            Transform best = null; float bd = 99f;
            foreach (var h in hung)
            {
                Vector3 d = h.position + Vector3.up * 1.2f - cam.transform.position;
                if (Mathf.Abs(d.y) > 2.5f) continue;
                float flat = new Vector2(d.x, d.z).magnitude; if (flat < 4.2f || flat > 15f) continue;
                if (Vector3.Angle(cam.transform.forward, d) > 55f) continue;
                if (Physics.Raycast(cam.transform.position, d.normalized, out RaycastHit hit, d.magnitude - 0.4f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (flat < bd) { bd = flat; best = h; }
            }
            if (!best) return;
            revealed = true; Reveals++; nextReveal = Time.time + 28f;
            StartCoroutine(Show(best));
        }

        private IEnumerator Show(Transform body)
        {
            body.gameObject.SetActive(true);
            var s = Resources.Load<AudioClip>("TOBSonidos/Monstruos/Susto_Bajo_B");
            if (s) AudioSource.PlayClipAtPoint(s, player.transform.position, 0.9f);
            TOBSanity.Hit(3f, "colgado"); TOBMateoVoice.Say(0.7f, 0.9f);
            yield return new WaitForSeconds(0.55f);                                  // se queda un instante después del destello
            if (body) body.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ OnGUI: el destello llena la pantalla
        private void OnGUI()
        {
            if (Flash <= 0.01f) return;
            GUI.depth = -90;
            GUI.color = new Color(0.8f, 0.88f, 1f, Mathf.Clamp01(Flash) * (indoor > 0.5f ? 0.32f : 0.48f));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ respaldo si faltan las grabaciones
        private static AudioClip SynthRain()
        {
            if (synthRain) return synthRain;
            const int sr = 22050; var d = new float[sr * 4]; var rng = new System.Random(8); float lp = 0f, lp2 = 0f;
            for (int i = 0; i < d.Length; i++) { float n = (float)rng.NextDouble() * 2f - 1f; lp += (n - lp) * 0.35f; lp2 += (lp - lp2) * 0.5f; d[i] = lp2 * 0.5f; }
            for (int i = 0; i < sr / 10; i++) d[i] *= i / (sr / 10f);
            synthRain = AudioClip.Create("TOB_LluviaSint", d.Length, 1, sr, false); synthRain.SetData(d, 0); return synthRain;
        }

        private static AudioClip SynthThunder()
        {
            if (synthThunder) return synthThunder;
            const int sr = 22050; var d = new float[sr * 4]; var rng = new System.Random(4); float lp = 0f;
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr; float n = (float)rng.NextDouble() * 2f - 1f; lp += (n - lp) * 0.04f;
                d[i] = Mathf.Clamp(lp * 3f * Mathf.Exp(-t * 0.9f) * (1f + 0.6f * Mathf.Sin(t * 17f)), -1f, 1f);
            }
            synthThunder = AudioClip.Create("TOB_TruenoSint", d.Length, 1, sr, false); synthThunder.SetData(d, 0); return synthThunder;
        }
    }
}
