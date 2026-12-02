using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TurnOfBlood
{
    /// <summary>
    /// Equipo de Mateo (capa "Equipo" del Animator, solo torso y brazos):
    /// 1 = linterna, 2 = camara nocturna, 3 = cuaderno, clic derecho (mantener) = camara a los ojos (vision nocturna),
    /// F = encender/apagar linterna. Los objetos cambian de socket en los fotogramas de evento exportados de Blender.
    /// </summary>
    public sealed class MateoEquipment : MonoBehaviour
    {
        public enum Item { None, Linterna, Camara, Cuaderno }

        [SerializeField] private Animator animator;
        [SerializeField] private MateoPlayerController player;
        [SerializeField] private int layer = 1;
        [SerializeField] private float layerFadeSpeed = 6f;

        // eventos (fotograma base 1, 30 fps) — EVENTOS_EQUIPO_V015.json
        private static readonly Dictionary<string, (int frames, (int f, string ev)[] events)> Clips = new()
        {
            ["Linterna_Sacar"] = (39, new[] { (14, "agarre"), (37, "encender") }),
            ["Linterna_Guardar"] = (39, new[] { (4, "apagar"), (29, "soltar") }),
            ["Camara_Sacar"] = (45, new[] { (17, "agarre") }),
            ["Camara_Guardar"] = (45, new[] { (34, "soltar") }),
            ["Camara_Subir"] = (36, new[] { (9, "mano_izq"), (18, "mano_lateral"), (31, "ojos") }),
            ["Camara_Bajar"] = (36, new[] { (5, "ojos_fin"), (18, "mano_izq"), (27, "mano_arriba") }),
            ["Cuaderno_Sacar"] = (45, new[] { (14, "agarre") }),
            ["Cuaderno_Guardar"] = (45, new[] { (33, "soltar") }),
        };

        private sealed class Prop
        {
            public Transform obj, holster;
            public Vector3 pos, scale;
            public Quaternion rot;
            public Renderer[] renderers;
        }

        private readonly Dictionary<Item, Prop> props = new();
        private readonly Dictionary<string, Transform> sockets = new();
        private Item current = Item.None, pending = Item.None;
        private string playing;
        private float lastNorm;
        private bool busy, atEyes, lightOn;
        private Light flashlight, irLight;
        private Volume nightVision;
        private float nvTarget;

        public void Configure(Animator anim, MateoPlayerController ctrl) { animator = anim; player = ctrl; }

        private void Awake()
        {
            if (player == null) player = GetComponent<MateoPlayerController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("SOCKET")) sockets[t.name] = t;
            Register(Item.Linterna, "GEO-Linterna", "SOCKET_GUARDADO_Linterna");
            Register(Item.Camara, "GEO-Camara_Nocturna", "SOCKET_GUARDADO_Camara_Nocturna");
            Register(Item.Cuaderno, "GEO-Cuaderno", "SOCKET_GUARDADO_Cuaderno");
            CreateLights();
            CreateNightVision();
        }

        private void Register(Item item, string objName, string holster)
        {
            Transform o = null;
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == objName) { o = t; break; }
            if (o == null || !sockets.TryGetValue(holster, out Transform h)) { Debug.LogWarning($"Mateo: falta {objName}/{holster}"); return; }
            props[item] = new Prop { obj = o, holster = h, pos = o.localPosition, rot = o.localRotation, scale = o.localScale, renderers = o.GetComponentsInChildren<Renderer>() };
        }

        private void Attach(Item item, string socket)
        {
            if (!props.TryGetValue(item, out Prop p)) return;
            Transform target = socket == null ? p.holster : (sockets.TryGetValue(socket, out Transform s) ? s : null);
            if (target == null) { Debug.LogWarning("Mateo: falta socket " + socket); return; }
            p.obj.SetParent(target, false);
            p.obj.localPosition = p.pos; p.obj.localRotation = p.rot; p.obj.localScale = p.scale;
        }

        private TOBInteraccion interaction;
        private bool wasInteracting;

        // Las animaciones de puerta, silla y armario reinician el Animator al acabar; si habia un objeto sacandose, la capa del
        // equipo se quedaba «ocupada» para siempre y las teclas 1 y 2 dejaban de responder. Aqui se vuelve a un estado sano.
        public void Resync()
        {
            bool putAway = playing != null && playing.EndsWith("_Guardar");
            busy = false; queued = false; raiseAfterDraw = false; lowerAfterRaise = false; holsterAfterLower = false; nextAfterHolster = Item.None;
            if (atEyes) { atEyes = false; SetNightVision(false); }
            else if (nvTarget > 0.5f) SetNightVision(false);
            if (putAway && current != Item.None) { Attach(current, null); current = Item.None; }
            if (current != Item.None)
            {
                Attach(current, current switch { Item.Linterna => "SOCKET_MANO_Linterna_L", Item.Camara => "SOCKET_MANO_Camara_Arriba", _ => "SOCKET_MANO_Cuaderno" });
                playing = current + "_Sostener";
                animator.SetLayerWeight(layer, 1f);
                animator.Play(playing, layer, 0f);
            }
            else
            {
                playing = null;
                animator.Play("Vacio", layer, 0f);
            }
        }

        private void Update()
        {
            if (!interaction) interaction = GetComponent<TOBInteraccion>();
            bool interacting = interaction && interaction.Holding;
            if (wasInteracting && !interacting) Resync();
            wasInteracting = interacting;
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            if (k != null && m != null && player != null && player.InputEnabled && !interacting)
            {
                if (k.digit1Key.wasPressedThisFrame) Request(Item.Linterna);
                if (k.digit2Key.wasPressedThisFrame) Request(Item.Camara);
                // (la tecla 3 y su cuaderno se quitaron: la lista de tareas se ve manteniendo Tab)
                if (k.fKey.wasPressedThisFrame && current == Item.Linterna && !busy) SetLight(!lightOn);
                // clic derecho: sacar la camara (si hace falta) y subirla a los ojos; clic izquierdo: bajarla
                if (m.rightButton.wasPressedThisFrame) RequestEyes();
                if (m.leftButton.wasPressedThisFrame) RequestLower();
                // zoom con la rueda mientras se mira por la camara
                float scroll = m.scroll.ReadValue().y;
                if (atEyes && Mathf.Abs(scroll) > 0.01f) { float z0 = zoom; zoom = Mathf.Clamp01(zoom + Mathf.Sign(scroll) * 0.1f); if (zoom != z0) Sound?.Invoke("zoom"); }
                // R: cambiar pila
                if (k.rKey.wasPressedThisFrame && spareBatteries > 0 && battery < 0.999f) { spareBatteries--; battery = 1f; Sound?.Invoke("pila"); }
            }
            Tick();
            float w = (current != Item.None || busy) ? 1f : 0f;
            animator.SetLayerWeight(layer, Mathf.MoveTowards(animator.GetLayerWeight(layer), w, layerFadeSpeed * Time.deltaTime));
            UpdateCamcorder();
        }

        private Renderer[] hiddenBody;

        // al subir o bajar la videocamara, ella y la mano cruzan por delante de los ojos y tapaban la vista: en ese tramo no se dibujan
        private void HideBodyNearEyes()
        {
            // con la camara en los ojos se mira a traves del visor: tampoco se dibujan manos ni brazos (tapaban los lados)
            bool block = player && player.FirstPerson && atEyes && playing != "Camara_Bajar";
            if (player && player.FirstPerson && animator && (playing == "Camara_Subir" || playing == "Camara_Bajar"))
            {
                AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(layer);
                if (st.IsName(playing)) block = playing == "Camara_Subir" ? st.normalizedTime > 0.42f : st.normalizedTime < 0.78f;
                else block = playing == "Camara_Bajar";
            }
            if (block == (hiddenBody != null)) return;
            if (block)
            {
                var list = new List<Renderer>();
                foreach (var r in GetComponentsInChildren<Renderer>()) if (!r.forceRenderingOff) { r.forceRenderingOff = true; list.Add(r); }
                hiddenBody = list.ToArray();
            }
            else
            {
                foreach (var r in hiddenBody) if (r) r.forceRenderingOff = false;
                hiddenBody = null;
            }
        }

        private void LateUpdate()
        {
            HideBodyNearEyes();
            if (flashlight && props.TryGetValue(Item.Linterna, out Prop p) && player && player.PlayerCamera)
                flashlight.transform.SetPositionAndRotation(p.obj.position, player.PlayerCamera.transform.rotation);
            if (irLight && player && player.PlayerCamera)
                irLight.transform.SetPositionAndRotation(player.PlayerCamera.transform.position, player.PlayerCamera.transform.rotation);
        }

        // ---------------------------------------------------------------- camara de vision nocturna
        [Header("Camara nocturna")]
        [SerializeField] private float batterySeconds = 240f;
        [SerializeField] private int spareBatteries = 3;
        [SerializeField] private float zoomFov = 22f;
        private float battery = 1f, zoom, recordStart, baseFov = -1f;
        private bool raiseAfterDraw, lowerAfterRaise;

        /// <summary>Vista a traves de la camara (para el HUD).</summary>
        public bool CamcorderView => atEyes && nvTarget > 0.5f;
        public float CamcorderBlend => nightVision ? nightVision.weight : 0f;
        public float Zoom01 => zoom;
        public float Battery01 => battery;
        public int SpareBatteries => spareBatteries;
        public float RecordSeconds => Time.time - recordStart;
        /// <summary>Momentos con sonido: "Linterna_Sacar", "luz_on", "nv_on", "zoom", "pila", "pila_vacia"... (lo escucha MateoAudio).</summary>
        public event System.Action<string> Sound;
        public bool AtEyes => atEyes;
        public bool LightOn => lightOn;
        public Item Current => current;

        private void RequestEyes()
        {
            lowerAfterRaise = false;
            if (busy) { if (current == Item.Camara || queuedItem == Item.Camara) raiseAfterDraw = true; return; }
            if (current == Item.Camara) { if (!atEyes) PlayOneShot("Camara_Subir"); return; }
            raiseAfterDraw = true;
            Request(Item.Camara);
        }

        private void RequestLower()
        {
            raiseAfterDraw = false;
            if (busy && playing == "Camara_Subir") { lowerAfterRaise = true; return; }
            if (!busy && atEyes) PlayOneShot("Camara_Bajar");
        }

        private void UpdateCamcorder()
        {
            Camera cam = player ? player.PlayerCamera : null;
            if (cam != null && baseFov < 0f) baseFov = cam.fieldOfView;
            bool on = nvTarget > 0.5f;
            if (on && battery > 0f) { battery = Mathf.Max(0f, battery - Time.deltaTime / batterySeconds); if (battery <= 0f) Sound?.Invoke("pila_vacia"); }
            float target = on && battery > 0f ? 1f : 0f;
            if (on && battery > 0f && battery < 0.1f && Random.value < 0.06f) target = 0.35f;   // pila baja: parpadeo
            if (nightVision) nightVision.weight = Mathf.MoveTowards(nightVision.weight, target, 5f * Time.deltaTime);
            if (irLight) irLight.enabled = nightVision && nightVision.weight > 0.05f;
            if (cam != null && baseFov > 0f)
            {
                float fov = atEyes ? Mathf.Lerp(baseFov, zoomFov, zoom) : baseFov;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 10f * Time.deltaTime);
            }
            if (!atEyes) zoom = 0f;
        }

        // pedido del jugador mientras otra animacion esta en curso (se atiende al terminar)
        private bool queued;
        private Item queuedItem;
        // que sacar despues de guardar el objeto actual (None = solo guardar)
        private Item nextAfterHolster = Item.None;
        private bool holsterAfterLower;

        private void Request(Item item)
        {
            if (busy) { queued = true; queuedItem = item; return; }
            if (current == Item.None) { Draw(item); return; }
            nextAfterHolster = current == item ? Item.None : item;
            StartHolster();
        }

        private void Draw(Item item)
        {
            current = item;
            PlayOneShot(item + "_Sacar");
        }

        private void StartHolster()
        {
            if (current == Item.Camara && atEyes) { holsterAfterLower = true; PlayOneShot("Camara_Bajar"); return; }
            PlayOneShot(current + "_Guardar");
        }

        private void PlayOneShot(string state)
        {
            playing = state; lastNorm = 0f; busy = true;
            Sound?.Invoke(state);
            animator.CrossFadeInFixedTime(state, 0.12f, layer);
        }

        private void Tick()
        {
            if (!busy || playing == null) return;
            AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(layer);
            if (!st.IsName(playing)) return;
            float n = Mathf.Clamp01(st.normalizedTime);
            if (Clips.TryGetValue(playing, out var info))
                foreach (var (f, ev) in info.events)
                {
                    float t = (f - 1f) / (info.frames - 1f);
                    if (lastNorm < t && n >= t) Fire(ev);
                }
            lastNorm = n;
            if (n >= 0.985f) Finish(playing);
        }

        private void Fire(string ev)
        {
            switch (ev)
            {
                case "agarre":
                    if (current == Item.Cuaderno) Sound?.Invoke("cuaderno_pagina");
                    Attach(current, current switch { Item.Linterna => "SOCKET_MANO_Linterna_L", Item.Camara => "SOCKET_MANO_Camara_Arriba", _ => "SOCKET_MANO_Cuaderno" });
                    break;
                case "soltar": Attach(current, null); break;
                case "encender": SetLight(true); break;
                case "apagar": SetLight(false); break;
                case "mano_izq": Attach(Item.Camara, "SOCKET_MANO_Camara_Izq"); break;
                case "mano_lateral": Attach(Item.Camara, "SOCKET_MANO_Camara_Lateral"); break;
                case "mano_arriba": Attach(Item.Camara, "SOCKET_MANO_Camara_Arriba"); break;
                case "ojos": SetNightVision(true); break;
                case "ojos_fin": SetNightVision(false); break;
            }
        }

        private void Finish(string state)
        {
            busy = false;
            switch (state)
            {
                case "Linterna_Sacar": Loop("Linterna_Sostener"); break;
                case "Camara_Sacar":
                    if (raiseAfterDraw) { raiseAfterDraw = false; PlayOneShot("Camara_Subir"); return; }
                    Loop("Camara_Sostener");
                    break;
                case "Cuaderno_Sacar": Loop("Cuaderno_Sostener"); break;
                case "Camara_Subir":
                    atEyes = true;
                    if (lowerAfterRaise) { lowerAfterRaise = false; PlayOneShot("Camara_Bajar"); return; }
                    Loop("Camara_Ojos_Sostener");
                    break;
                case "Camara_Bajar":
                    atEyes = false;
                    if (holsterAfterLower) { holsterAfterLower = false; PlayOneShot("Camara_Guardar"); return; }
                    Loop("Camara_Sostener");
                    break;
                default:   // *_Guardar
                    current = Item.None;
                    animator.CrossFadeInFixedTime("Vacio", 0.15f, layer);
                    if (nextAfterHolster != Item.None) { Item next = nextAfterHolster; nextAfterHolster = Item.None; Draw(next); return; }
                    break;
            }
            if (queued) { queued = false; Request(queuedItem); }
        }

        private void Loop(string state)
        {
            playing = state;
            animator.CrossFadeInFixedTime(state, 0.1f, layer);
        }

        private void SetLight(bool on)
        {
            if (lightOn != on) Sound?.Invoke(on ? "luz_on" : "luz_off");
            lightOn = on;
            if (flashlight) flashlight.enabled = on;
        }

        private void SetNightVision(bool on)
        {
            if ((nvTarget > 0.5f) != on) Sound?.Invoke(on ? "nv_on" : "nv_off");
            nvTarget = on ? 1f : 0f;
            if (on) recordStart = Time.time;
            if (props.TryGetValue(Item.Camara, out Prop p) && player)
                foreach (Renderer r in p.renderers)
                    r.shadowCastingMode = on && player.FirstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        private void CreateLights()
        {
            var go = new GameObject("Luz_Linterna");
            go.transform.SetParent(transform, false);
            flashlight = go.AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.range = 18f; flashlight.spotAngle = 48f; flashlight.innerSpotAngle = 22f;
            flashlight.intensity = 6f; flashlight.color = new Color(1f, 0.95f, 0.85f);
            flashlight.shadows = LightShadows.Soft;
            flashlight.enabled = false;

            // iluminador infrarrojo de la camara: cono desde los ojos (cerca se ve, lejos se pierde en negro)
            var ir = new GameObject("Luz_Infrarroja_NV");
            ir.transform.SetParent(transform, false);
            irLight = ir.AddComponent<Light>();
            irLight.type = LightType.Spot; irLight.range = 18f; irLight.spotAngle = 138f; irLight.innerSpotAngle = 85f;   // cubre también los costados de pantallas anchas
            irLight.intensity = 4.2f; irLight.color = new Color(0.8f, 1f, 0.8f); irLight.shadows = LightShadows.Soft;
            irLight.enabled = false;
        }

        private void CreateNightVision()
        {
            var go = new GameObject("VisionNocturna_Volume");
            go.transform.SetParent(transform, false);
            nightVision = go.AddComponent<Volume>();
            nightVision.isGlobal = true; nightVision.priority = 50f; nightVision.weight = 0f;
            VolumeProfile prof = ScriptableObject.CreateInstance<VolumeProfile>();
            // look de camcorder con vision nocturna (estilo Outlast): verde monocromo, grano fuerte, vineta, lente
            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(1.9f); ca.contrast.Override(28f);
            // monocromo verde: cada canal de salida = luminancia * tinte (verde con un toque azulado, como Outlast)
            var mix = prof.Add<ChannelMixer>(true);
            mix.redOutRedIn.Override(9f); mix.redOutGreenIn.Override(18f); mix.redOutBlueIn.Override(3f);
            mix.greenOutRedIn.Override(30f); mix.greenOutGreenIn.Override(59f); mix.greenOutBlueIn.Override(11f);
            mix.blueOutRedIn.Override(15f); mix.blueOutGreenIn.Override(30f); mix.blueOutBlueIn.Override(5f);
            var vg = prof.Add<Vignette>(true);
            vg.intensity.Override(0.36f); vg.smoothness.Override(0.5f); vg.color.Override(Color.black);
            var fg = prof.Add<FilmGrain>(true);
            fg.type.Override(FilmGrainLookup.Large02); fg.intensity.Override(1f); fg.response.Override(0.55f);
            var bl = prof.Add<Bloom>(true);
            bl.intensity.Override(1.2f); bl.threshold.Override(0.8f); bl.tint.Override(new Color(0.6f, 1f, 0.6f));
            var ld = prof.Add<LensDistortion>(true);
            ld.intensity.Override(-0.14f); ld.scale.Override(0.99f);
            var chr = prof.Add<ChromaticAberration>(true);
            chr.intensity.Override(0.25f);
            nightVision.sharedProfile = prof;
        }
    }
}
