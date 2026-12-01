using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// Sonidos de Mateo: pasos (caminar, correr, agachado), salto y caída, respiración agitada al correr,
    /// y el equipo (linterna, cámara, visión nocturna, zoom, pila, cuaderno). Sonidos en Resources/TOBSonidos/Mateo.
    /// Se añade solo a cualquier Mateo de la escena.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MateoAudio : MonoBehaviour
    {
        [SerializeField] private float walkStride = 0.75f, runStride = 1.15f, crouchStride = 0.6f;
        [SerializeField] private float volume = 1f;

        private CharacterController cc;
        private MateoPlayerController player;
        private MateoEquipment equipment;
        private AudioSource fx, steps, breath, hum, zoomSrc;
        private AudioClip[] walk, run;
        private readonly Dictionary<string, AudioClip> clips = new();
        private AudioClip jump, land;
        private float strideAcc, airTime, runTime, breathLevel, zoomUntil;
        private bool wasGrounded = true, jumpPlayed;
        /// <summary>Pasos reproducidos (para pruebas).</summary>
        public int StepsPlayed { get; private set; }
        private int lastStep = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => AttachAll();
            AttachAll();
        }

        private static void AttachAll()
        {
            foreach (var p in FindObjectsByType<MateoPlayerController>(FindObjectsSortMode.None))
                if (!p.GetComponent<MateoAudio>()) p.gameObject.AddComponent<MateoAudio>();
        }

        private static AudioClip L(string n) => Resources.Load<AudioClip>("TOBSonidos/Mateo/" + n);

        private AudioSource Source(bool loop, AudioClip clip = null)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0f; s.loop = loop; s.clip = clip;
            s.dopplerLevel = 0f;
            return s;
        }

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            player = GetComponent<MateoPlayerController>();
            equipment = GetComponentInChildren<MateoEquipment>();
            walk = new AudioClip[5]; run = new AudioClip[5];
            for (int i = 0; i < 5; i++) { walk[i] = L("Paso_" + i); run[i] = L("Paso_Correr_" + i); }
            jump = L("Salto"); land = L("Caida");
            foreach (string n in new[] { "Linterna_Sacar", "Linterna_Guardar", "Camara_Sacar", "Camara_Guardar", "Camara_Subir", "Camara_Bajar",
                                         "Cuaderno_Sacar", "Cuaderno_Guardar" })
                clips[n] = L(n);
            clips["luz_on"] = L("Linterna_On"); clips["luz_off"] = L("Linterna_Off");
            clips["nv_on"] = L("NV_On"); clips["nv_off"] = L("NV_Off");
            clips["pila"] = L("Pila"); clips["pila_vacia"] = L("Pila_Vacia");
            clips["cuaderno_pagina"] = L("Cuaderno_Pagina");

            fx = Source(false);
            steps = Source(false);
            breath = Source(true, L("Respiracion")); breath.volume = 0f;
            hum = Source(true, L("Camara_Zumbido")); hum.volume = 0f;
            zoomSrc = Source(true, L("Zoom")); zoomSrc.volume = 0f;

            // si la escena no tiene oído, se lo ponemos a la cámara del jugador
            if (!FindFirstObjectByType<AudioListener>() && player && player.PlayerCamera)
                player.PlayerCamera.gameObject.AddComponent<AudioListener>();
        }

        private void OnEnable() { if (equipment) equipment.Sound += OnEquipment; }
        private void OnDisable() { if (equipment) equipment.Sound -= OnEquipment; }

        private void OnEquipment(string ev)
        {
            if (ev == "zoom") { zoomUntil = Time.time + 0.22f; return; }
            if (!clips.TryGetValue(ev, out AudioClip c) || !c) return;
            float v = ev switch
            {
                "Camara_Subir" or "Camara_Bajar" => 0.55f,
                "nv_on" or "nv_off" => 0.7f,
                "cuaderno_pagina" => 0.6f,
                _ => 0.85f
            };
            fx.pitch = Random.Range(0.97f, 1.03f);
            fx.PlayOneShot(c, v * volume);
        }

        private void Update()
        {
            if (Time.timeScale <= 0f) return;
            float dt = Time.deltaTime;
            Vector3 v = cc.velocity; v.y = 0f;
            float speed = v.magnitude;
            bool grounded = cc.isGrounded;
            bool crouched = player && player.IsCrouched;
            bool running = speed > 1.9f && !crouched;

            // salto / caída
            if (!grounded && !jumpPlayed && cc.velocity.y > 1.5f) { Play(steps, jump, 0.7f); jumpPlayed = true; }
            if (grounded && cc.velocity.y <= 0.1f) jumpPlayed = false;
            if (!grounded) airTime += dt;
            else
            {
                if (!wasGrounded && airTime > 0.32f) { Play(steps, land, Mathf.Clamp(0.55f + airTime * 0.6f, 0.55f, 1f)); strideAcc = 0f; }
                else if (!wasGrounded && airTime > 0.15f) Step(running, crouched, 0.6f);
                airTime = 0f;
            }
            wasGrounded = grounded || airTime < 0.12f;   // ignora los parpadeos de isGrounded

            // pasos por distancia recorrida
            if (grounded && speed > 0.15f)
            {
                strideAcc += speed * dt;
                float stride = crouched ? crouchStride : running ? runStride : walkStride;
                if (strideAcc >= stride) { strideAcc -= stride; Step(running, crouched, 1f); }
            }
            else if (speed <= 0.15f) strideAcc = Mathf.Min(strideAcc, (crouched ? crouchStride : walkStride) * 0.6f);

            // respiración agitada: aparece tras correr un rato y se calma despacio
            runTime = running ? runTime + dt : Mathf.Max(0f, runTime - dt * 0.6f);
            float target = Mathf.Clamp01((runTime - 2.5f) / 4f) * 0.55f;
            breathLevel = Mathf.MoveTowards(breathLevel, target, dt * (target > breathLevel ? 0.25f : 0.07f));
            Loop(breath, 0f, 1f);   // sin respiración constante (sonaba a columpio)

            // zumbido de la cámara encendida y motor del zoom
            bool camOn = equipment && equipment.CamcorderView;
            Loop(hum, camOn ? 0.35f : 0f, 1f);
            Loop(zoomSrc, Time.time < zoomUntil ? 0.6f : 0f, 1f, 12f);
        }

        private void Step(bool running, bool crouched, float scale)
        {
            AudioClip[] set = running ? run : walk;
            int i;
            do { i = Random.Range(0, set.Length); } while (i == lastStep && set.Length > 1);
            lastStep = i;
            float v = crouched ? 0.22f : running ? 0.85f : 0.5f;
            steps.pitch = Random.Range(0.92f, 1.06f) * (crouched ? 0.95f : 1f);
            if (set[i]) { steps.PlayOneShot(set[i], v * scale * volume); StepsPlayed++; }
        }

        private void Play(AudioSource s, AudioClip c, float v)
        {
            if (!c) return;
            s.pitch = Random.Range(0.96f, 1.04f);
            s.PlayOneShot(c, v * volume);
        }

        private void Loop(AudioSource s, float vol, float pitch, float fade = 4f)
        {
            if (!s.clip) return;
            s.volume = Mathf.MoveTowards(s.volume, vol * volume, Time.deltaTime * fade);
            s.pitch = pitch;
            if (s.volume > 0.001f && !s.isPlaying) s.Play();
            else if (s.volume <= 0.001f && s.isPlaying) s.Stop();
        }
    }
}
