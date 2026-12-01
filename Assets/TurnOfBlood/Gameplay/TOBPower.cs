using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Energía del hospital. TriggerBlackout apaga todas las luces menos las de Mateo; Restore las devuelve una a una con parpadeos,
    /// de las más cercanas al generador a las más lejanas. Las luces se guardan en una lista al empezar (no se busca cada fotograma).
    /// </summary>
    public sealed class TOBPower : MonoBehaviour
    {
        public static bool Online { get; private set; } = true;
        public static event Action<bool> Changed;
        public static TOBPower Instance { get; private set; }

        private struct Saved { public Light light; public float intensity; public bool enabled; public TOBLightFlicker flicker; }
        private readonly List<Saved> lights = new();
        private AudioSource sfx;
        private Coroutine restoring;
        public Vector3 GeneratorPosition;

        public static void Ensure(Transform host)
        {
            if (Instance) return;
            host.gameObject.AddComponent<TOBPower>();
        }

        private void Awake()
        {
            Instance = this; Online = true;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f; sfx.playOnAwake = false;
        }

        private void OnDestroy() { if (Instance == this) { Instance = null; Online = true; } }

        private static bool Mine(Light l)
        {
            if (l.type == LightType.Directional) return true;                       // luna / cielo: no es del hospital
            string n = l.name;
            if (n == "Luz_Susto" || n == "TOB_LuzMuerte" || n == "luz_test") return true;
            var p = FindFirstObjectByType<MateoPlayerController>();
            if (p && l.transform.IsChildOf(p.transform)) return true;               // linterna e infrarroja
            if (l.GetComponentInParent<Camera>()) return true;
            return false;
        }

        private void Collect()
        {
            lights.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (!Mine(l)) lights.Add(new Saved { light = l, intensity = l.intensity, enabled = l.enabled, flicker = l.GetComponent<TOBLightFlicker>() });
        }

        public int LightsOff => lights.Count(s => s.light && s.enabled && !s.flicker && !s.light.enabled);   // las lámparas que parpadean por diseño se apagan a ratos solas
        public System.Collections.Generic.IEnumerable<string> StillOff() => lights.Where(s => s.light && s.enabled && !s.flicker && !s.light.enabled).Select(s => s.light.transform.parent ? s.light.transform.parent.name + "/" + s.light.name + " (activo=" + s.light.gameObject.activeInHierarchy + ")" : s.light.name);
        public int LightsTotal => lights.Count;

        public static void TriggerBlackout(string reason = "")
        {
            if (!Instance || !Online) return;
            Instance.StartCoroutine(Instance.Blackout());
        }

        public static void Restore()
        {
            if (!Instance || Online) return;
            if (Instance.restoring == null) Instance.restoring = Instance.StartCoroutine(Instance.RestoreRoutine());
        }

        private IEnumerator Blackout()
        {
            Collect();
            Online = false;
            foreach (var s in lights) if (s.light) { if (s.flicker) s.flicker.enabled = false; s.light.enabled = false; }
            Play(Breaker(), 1f);
            Changed?.Invoke(false);
            yield break;
        }

        private IEnumerator RestoreRoutine()
        {
            Play(Relay(), 0.9f);
            yield return new WaitForSeconds(0.6f);
            var ordered = lights.Where(s => s.light).OrderBy(s => (s.light.transform.position - GeneratorPosition).sqrMagnitude).ToList();
            int per = Mathf.Max(1, ordered.Count / 60), n = 0;                      // el reencendido dura unos 3 s
            foreach (var s in ordered)
            {
                StartCoroutine(Flicker(s));
                if (++n % per == 0) yield return new WaitForSeconds(0.05f);
            }
            yield return new WaitForSeconds(1.0f);
            Online = true; restoring = null;
            Changed?.Invoke(true);
        }

        private IEnumerator Flicker(Saved s)
        {
            if (!s.light) yield break;
            for (int i = 0; i < 3; i++) { s.light.enabled = s.enabled; yield return new WaitForSeconds(UnityEngine.Random.Range(0.03f, 0.12f)); s.light.enabled = false; yield return new WaitForSeconds(UnityEngine.Random.Range(0.04f, 0.2f)); }
            if (s.light) { s.light.enabled = s.enabled; s.light.intensity = s.intensity; }
            if (s.flicker) s.flicker.enabled = true;
        }

        private void Play(AudioClip c, float v) { if (c) sfx.PlayOneShot(c, v); }

        // ---------------------------------------------------------------- sonidos (se sintetizan una vez)
        private static AudioClip breaker, relay;
        private static AudioClip Breaker()
        {
            if (breaker) return breaker;
            const int sr = 22050; var d = new float[(int)(sr * 2.2f)]; var rng = new System.Random(5);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr;
                float thump = Mathf.Sin(2f * Mathf.PI * (55f - 20f * t) * t) * Mathf.Exp(-t * 6f);
                float clack = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 60f);
                float hum = Mathf.Sin(2f * Mathf.PI * 100f * t) * 0.25f * Mathf.Exp(-t * 1.6f) + Mathf.Sin(2f * Mathf.PI * 50f * t) * 0.3f * Mathf.Exp(-t * 1.2f);
                d[i] = Mathf.Clamp(thump * 1.2f + clack * 0.8f + hum, -1f, 1f);
            }
            breaker = AudioClip.Create("TOB_Breaker", d.Length, 1, sr, false); breaker.SetData(d, 0); return breaker;
        }

        private static AudioClip Relay()
        {
            if (relay) return relay;
            const int sr = 22050; var d = new float[(int)(sr * 3.2f)]; var rng = new System.Random(9);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr;
                float click = (t < 0.04f ? ((float)rng.NextDouble() * 2f - 1f) * (1f - t / 0.04f) : 0f);
                float rise = Mathf.Clamp01((t - 0.5f) / 1.6f);
                float hum = Mathf.Sin(2f * Mathf.PI * (60f + 40f * rise) * t) * 0.35f * rise * Mathf.Exp(-Mathf.Max(0f, t - 2f) * 2.4f);
                float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 120f * t)) * 0.08f * rise;
                d[i] = Mathf.Clamp(click + hum + buzz, -1f, 1f);
            }
            relay = AudioClip.Create("TOB_Relay", d.Length, 1, sr, false); relay.SetData(d, 0); return relay;
        }
    }
}
