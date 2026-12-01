using System;
using System.Collections;
using System.Collections.Generic;
using TurnOfBlood.UI;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>Llaves que Mateo lleva encima (las del auto cuelgan en la garita). Se vacían al empezar cada noche.</summary>
    public static class TOBKeys
    {
        private static readonly HashSet<string> held = new();
        public static bool Has(string id) => held.Contains(id);
        public static void Give(string id) => held.Add(id);
        public static void Clear() => held.Clear();
    }

    /// <summary>
    /// Alarma de un auto (objetos «TOB_Auto_*»). Suena fuerte y feo, parpadea y atrae a todo lo que oiga. Se apaga con las llaves de la garita
    /// (mantener E). Si pasan «warnSeconds» sin apagarla se dispara Expired (el director lanza la cacería) y sigue sonando.
    /// </summary>
    public sealed class TOBCarAlarm : MonoBehaviour
    {
        public static TOBCarAlarm Ringing { get; private set; }
        public static event Action<TOBCarAlarm, bool> Changed;
        public static event Action<TOBCarAlarm> Expired;
        public float warnSeconds = 25f;
        public bool IsRinging { get; private set; }
        public float RingTime { get; private set; }

        private AudioSource siren, sfx;
        private readonly List<Renderer> lamps = new();
        private readonly List<Light> glows = new();
        private TOBInteractable it; private bool expiredFired; private float nextNoise;
        private static AudioClip sirenClip;

        private void Awake()
        {
            it = GetComponent<TOBInteractable>() ?? gameObject.AddComponent<TOBInteractable>();
            it.available = () => IsRinging;
            it.use = p => TurnOff();
            foreach (var r in GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("Faro") || r.name.StartsWith("Piloto")) lamps.Add(r);
            foreach (var l in GetComponentsInChildren<Light>(true)) glows.Add(l);
            siren = gameObject.AddComponent<AudioSource>(); siren.clip = Siren(); siren.loop = true; siren.spatialBlend = 1f; siren.minDistance = 8f; siren.maxDistance = 110f; siren.rolloffMode = AudioRolloffMode.Linear; siren.volume = 1f; siren.playOnAwake = false;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 1f; sfx.playOnAwake = false;
            foreach (var g in glows) g.enabled = false;
        }

        public void Trigger()
        {
            if (IsRinging) return;
            IsRinging = true; RingTime = 0f; expiredFired = false; Ringing = this; nextNoise = 0f;
            siren.Play(); Changed?.Invoke(this, true);
        }

        public void TurnOff()
        {
            if (!IsRinging) return;
            if (!TOBKeys.Has("auto")) return;
            IsRinging = false; siren.Stop(); if (Ringing == this) Ringing = null;
            SetLamps(false);
            var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/CCTV_Resuelta"); if (c) sfx.PlayOneShot(c, 0.8f);
            Changed?.Invoke(this, false);
        }

        private void Update()
        {
            if (!IsRinging)
            {
                it.holdSeconds = 0f; return;
            }
            RingTime += Time.deltaTime;
            bool keys = TOBKeys.Has("auto");
            it.holdSeconds = keys ? 1.2f : 0f;
            it.prompt = keys ? (TOBLoc.Language == 0 ? "Mantén E — Apagar la alarma" : "Hold E — Turn off the alarm") : (TOBLoc.Language == 0 ? "Necesitas las llaves del auto (están en la garita)" : "You need the car keys (they are in the booth)");
            SetLamps(Mathf.Repeat(Time.time * 2f, 1f) < 0.5f);
            if (Time.time >= nextNoise) { nextNoise = Time.time + 2f; TOBNoise.Emit(transform.position, 60f, "alarma"); }
            if (!expiredFired && RingTime >= warnSeconds) { expiredFired = true; Expired?.Invoke(this); }
        }

        private void SetLamps(bool on)
        {
            foreach (var r in lamps)
            {
                if (!r) continue;
                var m = r.material; m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", on ? new Color(1f, 0.55f, 0.1f) * 3f : Color.black);
            }
            foreach (var g in glows) if (g) { g.enabled = on; g.color = new Color(1f, 0.55f, 0.15f); g.range = 7f; g.intensity = 3f; }
        }

        private static AudioClip Siren()
        {
            if (sirenClip) return sirenClip;
            const int sr = 22050; float len = 1.6f; var d = new float[(int)(sr * len)];
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr;
                float seg = Mathf.Repeat(t, 0.8f);
                float f = seg < 0.4f ? 720f : 960f;                                           // dos tonos que alternan
                float ph = 2f * Mathf.PI * f * t;
                float sq = Mathf.Sign(Mathf.Sin(ph)) * 0.5f + Mathf.Sin(ph * 2f) * 0.2f + Mathf.Sin(ph * 3.01f) * 0.1f;
                float pump = 0.65f + 0.35f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 7f * t));     // «pum pum» metálico
                float env = Mathf.Clamp01(Mathf.Min(seg, 0.4f - Mathf.Repeat(seg, 0.4f)) * 60f + 0.15f);
                d[i] = Mathf.Clamp(sq * pump * (0.5f + 0.5f * env), -1f, 1f) * 0.8f;
            }
            sirenClip = AudioClip.Create("TOB_Sirena", d.Length, 1, sr, false); sirenClip.SetData(d, 0); return sirenClip;
        }
    }

    /// <summary>
    /// Palanca y generador del sótano. Tras un apagón: 1) E sube la palanca; 2) mantener E (12 s) en el generador, que tose y va
    /// arrancando poco a poco; el motor hace ruido que se oye lejos. Si se suelta, se apaga y hay que repetir.
    /// </summary>
    public sealed class TOBPowerGear : MonoBehaviour
    {
        public const float StartSeconds = 12f;
        public static bool LeverUp { get; private set; }
        public static float Progress { get; private set; }
        public static TOBPowerGear Instance { get; private set; }

        private Transform leverRoot, handle, generator;
        private TOBInteractable leverIt, genIt;
        private AudioSource motor, sfx;
        private float nextNoise, tilt;
        private static AudioClip motorClip, clank;

        /// <summary>Busca los objetos «TOB_Palanca» y «TOB_Generador» de la escena y les da vida.</summary>
        public static void Wire(Transform host)
        {
            if (Instance) return;
            var lever = GameObject.Find("TOB_Palanca"); var gen = GameObject.Find("TOB_Generador");
            if (!lever || !gen) { Debug.LogWarning("[TOBPowerGear] faltan TOB_Palanca / TOB_Generador"); return; }
            var g = host.gameObject.AddComponent<TOBPowerGear>();
            g.Setup(lever.transform, gen.transform);
        }

        private void Setup(Transform lever, Transform gen)
        {
            Instance = this; leverRoot = lever; generator = gen; handle = lever.Find("Mango");
            TOBPower.Instance.GeneratorPosition = gen.position;
            leverIt = lever.GetComponent<TOBInteractable>() ?? lever.gameObject.AddComponent<TOBInteractable>();
            genIt = gen.GetComponent<TOBInteractable>() ?? gen.gameObject.AddComponent<TOBInteractable>();
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f; sfx.playOnAwake = false;
            motor = gen.gameObject.AddComponent<AudioSource>(); motor.clip = Motor(); motor.loop = true; motor.spatialBlend = 1f; motor.minDistance = 4f; motor.maxDistance = 70f; motor.rolloffMode = AudioRolloffMode.Linear; motor.volume = 0f; motor.playOnAwake = false;

            leverIt.available = () => !TOBPower.Online && !LeverUp;
            leverIt.prompt = TOBLoc.Language == 0 ? "E — Subir la palanca" : "E — Pull the lever up";
            leverIt.use = p => { LeverUp = true; if (clank) sfx.PlayOneShot(clank, 0.9f); else sfx.PlayOneShot(Clank(), 0.9f); TOBNight.Toast("Palanca arriba. Ahora arranca el generador.", "Lever up. Now start the generator."); };

            genIt.available = () => !TOBPower.Online;
            genIt.use = p => Finish();
            genIt.holding = (p, k) => Run(k);
            genIt.holdCancelled = p => { Progress = 0f; motor.volume = 0f; motor.Stop(); TOBNight.Toast("El motor se apagó. Mantén E para arrancarlo.", "The engine died. Hold E to start it."); sfx.PlayOneShot(Clank(), 0.6f); };
            TOBPower.Changed += OnPower;
        }

        private void OnDestroy() { TOBPower.Changed -= OnPower; if (Instance == this) { Instance = null; LeverUp = false; Progress = 0f; } }

        private void OnPower(bool on) { if (!on) { LeverUp = false; Progress = 0f; } }

        private void Update()
        {
            if (!genIt) return;
            if (!TOBPower.Online)
            {
                bool lever = LeverUp;
                genIt.holdSeconds = lever ? StartSeconds : 0f;
                genIt.prompt = lever ? (TOBLoc.Language == 0 ? "Mantén E — Arrancar el generador" : "Hold E — Start the generator") : (TOBLoc.Language == 0 ? "Primero sube la palanca" : "Pull the lever first");
                if (!lever) genIt.use = p => { };
                else genIt.use = p => Finish();
            }
            tilt = Mathf.MoveTowards(tilt, LeverUp ? 1f : 0f, Time.deltaTime / 0.6f);
            if (handle) handle.localRotation = Quaternion.Euler(Mathf.Lerp(40f, -40f, tilt), 0f, 0f);
        }

        private void Run(float k)
        {
            if (!LeverUp) return;
            Progress = k;
            if (!motor.isPlaying) motor.Play();
            // tose al principio y sube poco a poco: el volumen y el tono crecen con el progreso, con fallos de encendido
            float sputter = k < 0.7f ? (Mathf.PerlinNoise(Time.time * 9f, 3f) > 0.35f + 0.25f * k ? 1f : 0.2f) : 1f;
            motor.volume = Mathf.Lerp(0.25f, 1f, k) * sputter; motor.pitch = Mathf.Lerp(0.55f, 1.15f, k);
            if (Time.time >= nextNoise) { nextNoise = Time.time + 3f; TOBNoise.Emit(generator.position, 45f, "generador"); }
        }

        private void Finish()
        {
            if (!LeverUp || TOBPower.Online) return;
            Progress = 0f; motor.volume = 0f; motor.Stop();
            TOBPower.Restore();
            TOBNight.Toast("El generador arrancó. La luz vuelve.", "The generator is running. The lights are coming back.");
        }

        private static AudioClip Clank()
        {
            if (clank) return clank;
            const int sr = 22050; var d = new float[(int)(sr * 0.7f)]; var rng = new System.Random(3);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr;
                d[i] = Mathf.Clamp(Mathf.Sin(2f * Mathf.PI * 190f * t) * Mathf.Exp(-t * 11f) + Mathf.Sin(2f * Mathf.PI * 530f * t) * 0.5f * Mathf.Exp(-t * 17f) + ((float)rng.NextDouble() * 2f - 1f) * 0.4f * Mathf.Exp(-t * 90f), -1f, 1f);
            }
            clank = AudioClip.Create("TOB_Clank", d.Length, 1, sr, false); clank.SetData(d, 0); return clank;
        }

        private static AudioClip Motor()
        {
            if (motorClip) return motorClip;
            const int sr = 22050; var d = new float[sr * 2]; var rng = new System.Random(11);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)sr;
                float cyc = Mathf.Repeat(t * 18f, 1f);                                         // golpes del pistón
                float thud = Mathf.Sin(2f * Mathf.PI * 52f * t) * Mathf.Exp(-cyc * 7f);
                float saw = (Mathf.Repeat(t * 85f, 1f) * 2f - 1f) * 0.22f;
                float rattle = ((float)rng.NextDouble() * 2f - 1f) * 0.12f * (1f - cyc);
                d[i] = Mathf.Clamp(thud * 0.9f + saw + rattle, -1f, 1f);
            }
            // el bucle es de 2 s exactos y las ondas encajan: no suena el corte
            motorClip = AudioClip.Create("TOB_Motor", d.Length, 1, sr, false); motorClip.SetData(d, 0); return motorClip;
        }
    }

    /// <summary>Las llaves del auto, colgadas en la garita (objeto «TOB_Llaves_Auto»).</summary>
    public sealed class TOBKeyHook : MonoBehaviour
    {
        private void Start()
        {
            var it = GetComponent<TOBInteractable>() ?? gameObject.AddComponent<TOBInteractable>();
            it.available = () => !TOBKeys.Has("auto");
            it.prompt = TOBLoc.Language == 0 ? "E — Tomar las llaves del auto" : "E — Take the car keys";
            it.use = p =>
            {
                TOBKeys.Give("auto");
                TOBNight.Toast("Llaves del auto. Si suena una alarma, sal a apagarla.", "Car keys. If an alarm goes off, go turn it off.");
                var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/CCTV_Click"); if (c) AudioSource.PlayClipAtPoint(c, transform.position, 0.9f);
                gameObject.SetActive(false);
            };
        }
    }
}
