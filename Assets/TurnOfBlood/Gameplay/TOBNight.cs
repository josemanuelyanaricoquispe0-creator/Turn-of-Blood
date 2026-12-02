using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.AI;
using TurnOfBlood.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// Director de la noche (22:00 a 06:00): el reloj, la lista de rondas con su hora límite, las marcas (mantener E en cada poste),
    /// las faltas y el despido, la libreta (Tab), la salud mental con sus efectos y el colapso, y el amanecer que pasa a la noche siguiente.
    /// Las criaturas no patrullan: las sorpresas y las cacerías las lanzan los otros directores.
    /// </summary>
    public sealed class TOBNight : MonoBehaviour
    {
        /// <summary>Segundos reales que dura la noche (22:00 a 06:00).</summary>
        public const float NightSeconds = 780f;

        // por noche: segundos que se tiene para marcar cada punto, faltas que despiden, y cuánto pesan los sustos
        private static readonly float[] Window = { 150f, 130f, 115f, 100f, 85f };
        private static readonly int[] Limit = { 3, 3, 2, 2, 1 };
        private static readonly float[] Weight = { 1f, 1.3f, 1.6f, 2f, 2.5f };

        private struct Def { public string key, es, en, wes, wen; public Def(string k, string e, string n, string we, string wn) { key = k; es = e; en = n; wes = we; wen = wn; } }

        private static readonly Def[] Defs =
        {
            new("porton", "Portón principal", "Main gate", "junto a la garita y la carretera", "next to the booth and the road"),
            new("plaza", "Plaza frente al hospital", "Front plaza", "frente a la entrada del hospital", "in front of the hospital entrance"),
            new("ambulancias", "Zona de ambulancias", "Ambulance bay", "al costado, junto a la ambulancia", "at the side, by the ambulance"),
            new("bosque1", "Sendero del bosque", "Forest trail", "sendero del bosque, al lado del hospital", "forest trail beside the hospital"),
            new("bosque2", "Bosque profundo", "Deep forest", "bosque adentro, detrás del hospital", "deep forest behind the hospital"),
            new("recepcion", "Recepción", "Reception", "planta baja, justo al entrar", "ground floor, right inside the entrance"),
            new("pb_este", "Pasillo este, planta baja", "East hallway, ground floor", "planta baja, pasillo del lado este", "ground floor, east hallway"),
            new("p1_descanso", "Sala de descanso, piso 1", "Rest room, floor 1", "primer piso, pasillo central", "first floor, central hallway"),
            new("p1_este", "Pasillo este, piso 1", "East hallway, floor 1", "primer piso, lado este", "first floor, east side"),
            new("p2_descanso", "Sala de descanso, piso 2", "Rest room, floor 2", "segundo piso, pasillo central", "second floor, central hallway"),
            new("p3_descanso", "Último piso", "Top floor", "tercer piso, el más alto", "third floor, the top one"),
            new("sotano", "Sótano, pasillo", "Basement hallway", "sótano, pasillo central", "basement, central hallway"),
        };

        private static readonly string[][] Plans =
        {
            new[] { "porton", "plaza", "recepcion", "p1_descanso", "p3_descanso", "sotano" },
            new[] { "porton", "bosque1", "plaza", "recepcion", "p1_descanso", "p3_descanso", "sotano" },
            new[] { "porton", "ambulancias", "bosque1", "recepcion", "p1_este", "p2_descanso", "p3_descanso", "sotano" },
            new[] { "porton", "plaza", "ambulancias", "bosque1", "recepcion", "pb_este", "p2_descanso", "p3_descanso", "sotano" },
            new[] { "porton", "plaza", "ambulancias", "bosque1", "bosque2", "recepcion", "pb_este", "p1_este", "p3_descanso", "sotano" },
        };

        private static readonly string[][] Clinic =
        {
            new[] { "Clínica: Lucía sigue dormida. Sin cambios.", "Clinic: Lucía is still asleep. No change." },
            new[] { "Clínica: Lucía movió la mano esta madrugada.", "Clinic: Lucía moved her hand this morning." },
            new[] { "Clínica: Tuvo fiebre. Los médicos dicen que aguantará.", "Clinic: She had a fever. The doctors say she will hold on." },
            new[] { "Clínica: Preguntó por ti. Dijo que soñó con una puerta.", "Clinic: She asked for you. She said she dreamed of a door." },
            new[] { "Clínica: Lucía despertó. Pregunta si ya vas a casa.", "Clinic: Lucía woke up. She asks if you are coming home." },
        };

        public sealed class Round
        {
            public string key, es, en, wes, wen; public float openAt, closeAt; public bool done, failed, opened, warned;
            public Transform post; public Renderer led; public TOBInteractable it; public GameObject beam;
            public string Name => TOBLoc.Language == 0 ? es : en;
            public bool IsOpen(float t) => t >= openAt && !done && !failed;
        }

        public static TOBNight Instance { get; private set; }
        /// <summary>true mientras la noche está en marcha (no terminó por despido, colapso, muerte o amanecer).</summary>
        public static bool Running => Instance && !Instance.over;
        public static float Multiplier => Instance ? Weight[Index] : 1f;
        public static int Index => Mathf.Clamp(TOBSave.Night, 1, 5) - 1;

        public float Elapsed;
        public int Faults;
        public bool over;
        public readonly List<Round> Rounds = new();
        public string LastDawn { get; private set; } = "";
        public string Ending { get; private set; } = "";    // «fired», «collapse» o «dawn» (para las pruebas)
        public int FaultLimit => Limit[Index];
        public static string Clock
        {
            get
            {
                if (!Instance) return "22:00";
                float h = (22f + Instance.Elapsed / NightSeconds * 8f) % 24f;
                return $"{(int)h:00}:{(int)((h - (int)h) * 60f):00}";
            }
        }

        private MateoPlayerController player;
        private AudioSource sfx, heart, ring;
        private AudioClip click;
        private bool book, forceBook; private float autoBookUntil;
        /// <summary>true mientras la libreta con las tareas está abierta (Tab o cuaderno en la mano).</summary>
        public bool BookOpen => book;
        /// <summary>Lo que dibuja TOBNightHud: la lista corta y la libreta grande.</summary>
        public bool ShowHud, ShowBook;
        public Camera PlayerCam => player ? player.PlayerCamera : null;
        public void ToggleBook() { forceBook = !forceBook; }
        private string toast = ""; private float toastUntil;
        private float dawnAlpha; private string dawnTitle = "", dawnLine = "";
        private Texture2D vignette;
        private GUIStyle big, mid, small;
        private TOBUISkin skin;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => Attach(s);
            Attach(SceneManager.GetActiveScene());
        }

        private static void Attach(Scene s)
        {
            if (s.name != TOBSave.GameScene) return;
            foreach (var p in FindObjectsByType<MateoPlayerController>(FindObjectsSortMode.None))
                if (!p.GetComponent<TOBNight>()) p.gameObject.AddComponent<TOBNight>();
        }

        private IEnumerator Start()
        {
            Instance = this;
            player = GetComponent<MateoPlayerController>();
            TOBSanity.Reset();
            if (!GetComponent<TOBNightHud>()) gameObject.AddComponent<TOBNightHud>();
            click = Resources.Load<AudioClip>("TOBSonidos/Monstruos/CCTV_Click");
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f; sfx.playOnAwake = false;
            heart = gameObject.AddComponent<AudioSource>(); heart.clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/Jugador_Latido_Loop"); heart.loop = true; heart.volume = 0f; heart.spatialBlend = 0f; heart.playOnAwake = false;
            ring = gameObject.AddComponent<AudioSource>(); ring.clip = MakeRing(); ring.loop = true; ring.volume = 0f; ring.spatialBlend = 0f; ring.playOnAwake = false;
            vignette = MakeVignette();
            TOBMonsterAI.PlayerSpotted += OnSpotted;
            yield return null;
            DeactivateRoamers();
            BuildRounds();
            WireEvents();
            Say($"Noche {TOBSave.Night}: {Rounds.Count} rondas de vigilancia. Revisa que no haya nadie. Mantén TAB para ver la lista y dónde queda cada una.", $"Night {TOBSave.Night}: {Rounds.Count} security rounds. Check that nobody is there. Hold TAB to see the list and where each one is.", 10f);
            autoBookUntil = Time.time + 8f;
        }

        private void OnDestroy()
        {
            TOBNoise.Emitted -= OnNoise; TOBCarAlarm.Expired -= OnAlarmExpired; TOBPower.Changed -= OnPowerChanged;
            TOBMonsterAI.PlayerSpotted -= OnSpotted;
            if (Instance == this) Instance = null;
        }

        private void OnSpotted(TOBMonsterAI m) { TOBSanity.Hit(5f, "visto"); TOBMateoVoice.Say(0.45f); }

        public static void Toast(string es, string en) { if (Instance) Instance.Say(es, en, 5.5f); }

        // ------------------------------------------------------------------ eventos de la noche
        private static readonly int[] AlarmsPerNight = { 0, 1, 2, 2, 3 }, BlackoutsPerNight = { 1, 1, 2, 2, 3 }, HuntsPerNight = { 2, 3, 4, 5, 7 }, MaxHunters = { 1, 1, 2, 2, 3 };
        private struct Ev { public float at; public string kind; }
        private readonly List<Ev> events = new();
        private readonly List<(TOBMonsterAI ai, float until)> hunters = new();
        private float blackoutAt = -1f; private bool blackoutHuntDone;
        public int AlarmsFired, BlackoutsFired, HuntsFired;
        public bool EventsEnabled = true;
        public int PendingEvents => events.Count;
        public int ActiveHunters => hunters.Count;

        private void WireEvents()
        {
            TOBKeys.Clear();
            TOBPower.Ensure(transform);
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name.StartsWith("TOB_Auto_") && !t.GetComponent<TOBCarAlarm>()) t.gameObject.AddComponent<TOBCarAlarm>();
                if (t.name == "TOB_Llaves_Auto" && !t.GetComponent<TOBKeyHook>()) t.gameObject.AddComponent<TOBKeyHook>();
            }
            TOBPowerGear.Wire(transform);
            if (!GetComponent<TOBStorm>()) gameObject.AddComponent<TOBStorm>();
            TOBNoise.Emitted += OnNoise; TOBCarAlarm.Expired += OnAlarmExpired; TOBPower.Changed += OnPowerChanged;
            // línea de tiempo: tipos mezclados, separados al menos 50 s
            var kinds = new List<string>();
            kinds.AddRange(Enumerable.Repeat("alarma", AlarmsPerNight[Index]));
            kinds.AddRange(Enumerable.Repeat("apagon", BlackoutsPerNight[Index]));
            kinds.AddRange(Enumerable.Repeat("caceria", HuntsPerNight[Index]));
            if (FindObjectsByType<TOBCarAlarm>(FindObjectsSortMode.None).Length == 0) kinds.RemoveAll(k => k == "alarma");
            if (!TOBPowerGear.Instance) kinds.RemoveAll(k => k == "apagon");
            var times = new List<float>();
            var rng = new System.Random(1000 + TOBSave.Night * 37);
            // un hueco por evento, con la hora al azar dentro de su hueco: nunca se amontonan y caben todos (noche 5: 11 eventos)
            float slot = (NightSeconds - 140f) / Mathf.Max(1, kinds.Count);
            for (int k = 0; k < kinds.Count; k++) times.Add(70f + (k + 0.15f + 0.7f * (float)rng.NextDouble()) * slot);
            times.Sort();
            var order = kinds.OrderBy(_ => rng.Next()).ToList();
            for (int i = 0; i < times.Count && i < order.Count; i++) events.Add(new Ev { at = times[i], kind = order[i] });
        }

        private bool EventBusy => TOBCarAlarm.Ringing || !TOBPower.Online || hunters.Count > 0;

        private void RunEvents()
        {
            if (!EventsEnabled) return;
            for (int i = hunters.Count - 1; i >= 0; i--)
            {
                var h = hunters[i];
                if (!h.ai) { hunters.RemoveAt(i); continue; }
                bool engaged = h.ai.Current == TOBMonsterAI.State.Chase || h.ai.Current == TOBMonsterAI.State.Attack || h.ai.Current == TOBMonsterAI.State.Kill;
                if (Time.time >= h.until && !engaged) { h.ai.gameObject.SetActive(false); hunters.RemoveAt(i); }
            }
            if (!TOBPower.Online && Index >= 3 && !blackoutHuntDone && blackoutAt > 0f && Time.time - blackoutAt > 25f) { blackoutHuntDone = true; StartHunt(player.transform.position); }
            if (events.Count == 0 || Elapsed < events[0].at || TOBHidingSpot.PlayerHidden || TOBGuardPost.Viewing) return;
            bool busy = events[0].kind == "caceria" ? hunters.Count >= MaxHunters[Index] : (TOBCarAlarm.Ringing || !TOBPower.Online);
            if (busy) { events[0] = new Ev { at = Elapsed + 12f, kind = events[0].kind }; return; }
            var e = events[0]; events.RemoveAt(0);
            Fire(e.kind);
        }

        /// <summary>Lanza un evento de la noche: «alarma», «apagon» o «caceria». También sirve para las pruebas.</summary>
        public void Fire(string kind)
        {
            switch (kind)
            {
                case "alarma":
                    {
                        var cars = FindObjectsByType<TOBCarAlarm>(FindObjectsSortMode.None);
                        if (cars.Length == 0) return;
                        cars[UnityEngine.Random.Range(0, cars.Length)].Trigger(); AlarmsFired++;
                        bool k = TOBKeys.Has("auto");
                        Say(k ? "¡Alarma de auto! Sal y apágala antes de que algo la oiga." : "¡Alarma de auto! Toma las llaves de la garita y apágala.", k ? "Car alarm! Go turn it off before something hears it." : "Car alarm! Get the keys from the booth and turn it off.", 7f);
                        TOBSanity.Hit(3f, "alarma");
                        break;
                    }
                case "apagon":
                    TOBPower.TriggerBlackout(); BlackoutsFired++; blackoutAt = Time.time; blackoutHuntDone = false;
                    Say("Se fue la luz. Baja al sótano: sube la palanca y arranca el generador.", "The power is out. Go to the basement: pull the lever and start the generator.", 7f);
                    TOBSanity.Hit(4f, "apagon"); TOBMateoVoice.Say(0.8f, 0.9f);
                    break;
                default:
                    StartHunt(player.transform.position); HuntsFired++;
                    break;
            }
        }

        private void OnPowerChanged(bool on) { if (on) blackoutAt = -1f; }

        private void OnAlarmExpired(TOBCarAlarm car)
        {
            Say("La alarma sigue sonando. Algo viene hacia el auto.", "The alarm is still ringing. Something is coming for the car.", 6f);
            StartHunt(car.transform.position);
        }

        private void OnNoise(Vector3 pos, float radius, string source)
        {
            if (over || source != "generador" || hunters.Count > 0) return;
            if (UnityEngine.Random.value < 0.22f * Multiplier) StartHunt(pos);
        }

        /// <summary>Una criatura del piso más cercano al ruido despierta, va a mirar de dónde vino y, si ve a Mateo, lo persigue. Se retira a los ~60 s.</summary>
        public void StartHunt(Vector3 target)
        {
            if (over || !player) return;
            var pool = FindObjectsByType<TOBMonsterAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(m => !m.name.StartsWith("Mousntro2") && !m.gameObject.activeSelf).ToList();
            if (pool.Count == 0) return;
            var far = pool.Where(m => (m.transform.position - player.transform.position).sqrMagnitude > 18f * 18f).ToList();
            var pick = (far.Count > 0 ? far : pool).OrderBy(m => Mathf.Abs(m.transform.position.y - target.y)).First();
            pick.gameObject.SetActive(true);
            var ag = pick.GetComponent<NavMeshAgent>(); if (ag) ag.Warp(pick.transform.position);
            pick.Investigate(target);
            hunters.Add((pick, Time.time + 60f));
            TOBSanity.Hit(2f, "caceria");
        }

        private static readonly HashSet<string> SmallScares = new() { "voz", "golpes", "pasos", "abrir", "susurro", "silla", "luces", "telefono" };

        /// <summary>Lo llama el director de sustos cada vez que lanza uno: los pequeños pesan poco; los grandes pesan y Mateo reacciona.</summary>
        public static void OnScare(string name)
        {
            if (!Running) return;
            bool small = SmallScares.Contains(name);
            TOBSanity.Hit(small ? 1.5f : 8f, name);
            if (!small) TOBMateoVoice.Say(0.9f, 0.9f);
            else TOBMateoVoice.Say(0.12f, 1.2f, true);
        }

        // las criaturas ya no pasean por el hospital: solo aparecen en sustos y cacerías
        private void DeactivateRoamers()
        {
            foreach (var m in FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None))
                if (!m.name.StartsWith("Mousntro2")) m.gameObject.SetActive(false);    // el del bosque sigue rondando afuera
        }

        private void BuildRounds()
        {
            var root = GameObject.Find("TOB_Rondas");
            string[] plan = Plans[Index];
            float spacing = (NightSeconds - 120f) / plan.Length, win = Window[Index];
            for (int i = 0; i < plan.Length; i++)
            {
                var d = Defs.First(x => x.key == plan[i]);
                var post = root ? root.transform.Find("TOB_Ronda_" + d.key) : null;
                if (!post) { Debug.LogWarning("[TOBNight] Falta el poste de ronda " + d.key); continue; }
                var r = new Round { key = d.key, es = d.es, en = d.en, wes = d.wes, wen = d.wen, openAt = 25f + i * spacing, post = post };
                r.closeAt = Mathf.Min(NightSeconds - 5f, r.openAt + win);
                r.led = post.Find("Luz") ? post.Find("Luz").GetComponent<Renderer>() : null;
                // baliza: una columna de luz roja sobre el poste de la ronda que toca (se ve de lejos de noche)
                r.beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder); r.beam.name = "Baliza"; Destroy(r.beam.GetComponent<Collider>());
                r.beam.transform.SetParent(post, false); r.beam.transform.localPosition = new Vector3(0f, 4.2f, 0f); r.beam.transform.localScale = new Vector3(0.26f, 4.2f, 0.26f);
                var br = r.beam.GetComponent<Renderer>(); br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; br.receiveShadows = false;
                br.sharedMaterial = Resources.Load<Material>("TOB_Baliza") ?? new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.1f, 0.05f, 0.3f) };
                r.beam.SetActive(false);
                r.it = post.GetComponent<TOBInteractable>() ?? post.gameObject.AddComponent<TOBInteractable>();
                var round = r;
                r.it.available = () => true;
                r.it.use = p => Mark(round);
                r.it.holding = (p, k) => Tick();
                Rounds.Add(r);
            }
            foreach (var p in root ? root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("TOB_Ronda_")) : new Transform[0])
                p.gameObject.SetActive(Rounds.Any(r => r.post == p));
        }

        public bool HasSafe => hasSafe; public Vector3 LastSafe => lastSafe; public float SafeY => player ? player.transform.position.y : 0f;
        private float lastTick; private CharacterController cc; private Vector3 lastSafe; private bool hasSafe; private float nextSafe;
        private void Tick()
        {
            if (Time.time < lastTick + 0.35f) return;
            lastTick = Time.time;
            if (click) sfx.PlayOneShot(click, 0.25f);
        }

        private void Mark(Round r)
        {
            if (over || r.done || r.failed || Elapsed < r.openAt) return;
            r.done = true;
            int n = Rounds.Count(x => x.done);
            TOBSanity.Heal(4f);
            if (click) sfx.PlayOneShot(click, 0.9f);
            Say($"Ronda {n}/{Rounds.Count}: {r.es} revisada. Sin novedad.", $"Round {n}/{Rounds.Count}: {r.en} checked. All clear.");
        }

        private void Say(string es, string en, float seconds = 4.5f)
        {
            toast = TOBLoc.Language == 0 ? es : en; toastUntil = Time.time + seconds;
            if (click) sfx.PlayOneShot(click, 0.6f);
        }

        // ------------------------------------------------------------------ cada fotograma
        private void Update()
        {
            var k = Keyboard.current;
            bool allowed = !MateoPlayerController.MenuOpen && !TOBPlayerDeath.Active && !over;
            // la lista de tareas se ve MANTENIENDO Tab (y unos segundos al empezar la noche); el resto del tiempo no tapa la pantalla
            book = allowed && ((k != null && k.tabKey.isPressed) || forceBook || Time.time < autoBookUntil);
            if (MateoPlayerController.MenuOpen) book = false;
            ShowBook = book && !over;
            ShowHud = false;                       // la lista corta fija se quitó: solo la libreta con Tab
            UpdateRings();
            if (over || MateoPlayerController.MenuOpen || TOBPlayerDeath.Active || !player) { Pulse(false); return; }

            if (!cc) cc = player.GetComponent<CharacterController>();
            if (cc && Time.time >= nextSafe && cc.isGrounded && player.transform.position.y > -4.3f) { lastSafe = player.transform.position; hasSafe = true; nextSafe = Time.time + 0.5f; }
            if (hasSafe && player.transform.position.y < -12f) { Debug.LogWarning("[TOBNight] Mateo cayó al vacío: vuelve al último sitio firme " + lastSafe); player.Teleport(lastSafe, player.transform.eulerAngles.y); }

            Elapsed += Time.deltaTime;
            if (Elapsed < 4f && toast.Length == 0) { }
            foreach (var r in Rounds)
            {
                if (!r.opened && Elapsed >= r.openAt) { r.opened = true; Say($"Mateo, ronda nueva: ve a {r.es} y revisa que no haya nadie. (Mantén TAB: dónde queda)", $"Mateo, new round: go to {r.en} and check that nobody is there. (Hold TAB: where it is)", 6f); }
                if (r.IsOpen(Elapsed) && !r.warned && Elapsed >= r.closeAt - 25f) { r.warned = true; Say($"{r.es}: te quedan 25 segundos. El jefe está mirando las cámaras.", $"{r.en}: 25 seconds left. The boss is watching the cameras."); }
                if (!r.done && !r.failed && Elapsed >= r.closeAt) Fail(r);
                if (r.it)
                {
                    bool pending = r.IsOpen(Elapsed);
                    r.it.holdSeconds = pending ? 2.2f : 0f;
                    r.it.prompt = pending ? $"Mantén E — Revisar: {r.Name}" : r.done ? $"Revisado: {r.Name}" : r.failed ? $"Ronda perdida: {r.Name}" : $"Aún no toca: {r.Name}";
                    if (TOBLoc.Language != 0) r.it.prompt = pending ? $"Hold E — Check: {r.Name}" : r.done ? $"Checked: {r.Name}" : r.failed ? $"Missed: {r.Name}" : $"Not yet: {r.Name}";
                }
                if (r.led) SetLed(r);
                if (r.beam) r.beam.SetActive(r.IsOpen(Elapsed));
            }
            if (over) return;
            RunEvents();

            // salud mental: baja sola al andar por el hospital, sube en la garita
            bool safe = TOBGuardPost.Active;
            if (safe) TOBSanity.Heal(0.5f * Time.deltaTime);
            else if (!TOBHidingSpot.PlayerHidden) TOBSanity.Hit((TOBPower.Online ? 0.03f : 0.3f) * Time.deltaTime, TOBPower.Online ? "soledad" : "oscuridad");

            if (TOBSanity.Collapsed) { Finish("collapse"); return; }
            if (Elapsed >= NightSeconds) Finish("dawn");
        }

        private void Fail(Round r)
        {
            r.failed = true; Faults++;
            Say($"{r.es}: sin marcar. Eso es una falta ({Faults}/{FaultLimit}).", $"{r.en}: not checked. That is a strike ({Faults}/{FaultLimit}).", 6f);
            if (Faults >= FaultLimit) Finish("fired");
        }

        private void SetLed(Round r)
        {
            Color c = r.done ? new Color(0.1f, 0.9f, 0.25f) : r.failed ? new Color(0.35f, 0.02f, 0.02f) : r.IsOpen(Elapsed) ? Color.Lerp(new Color(0.15f, 0f, 0f), new Color(1f, 0.1f, 0.05f), Mathf.PingPong(Time.time * 2f, 1f)) : new Color(0.07f, 0.07f, 0.07f);
            r.led.material.SetColor("_EmissionColor", c * 2.2f); r.led.material.SetColor("_BaseColor", c);
        }

        // ------------------------------------------------------------------ final de la noche
        private void Finish(string how)
        {
            if (over) return;
            over = true; Ending = how; book = false;
            Pulse(false);
            if (how == "dawn") StartCoroutine(DawnRoutine());
            else StartCoroutine(FailRoutine(how));
        }

        private IEnumerator FailRoutine(string how)
        {
            if (how == "fired") { Say("Mateo, estás despedido. No vuelvas por tu pago.", "Mateo, you are fired. Do not come back for your pay.", 4f); yield return new WaitForSeconds(3.2f); }
            TOBPlayerDeath.BeginEnding(player, how == "fired" ? "death.fired" : "death.collapse", how == "collapse");
        }

        private IEnumerator DawnRoutine()
        {
            player.MoveLocked = true;
            TOBSave.CompleteNight();                      // autoguardado: la siguiente noche
            int nightDone = Mathf.Min(5, TOBSave.Night - (TOBSave.Finished ? 0 : 1));
            LastDawn = Clinic[Mathf.Clamp(nightDone - 1, 0, 4)][TOBLoc.Language == 0 ? 0 : 1];
            dawnTitle = "06:00"; dawnLine = LastDawn;
            for (float t = 0f; t < 2.5f; t += Time.unscaledDeltaTime) { dawnAlpha = t / 2.5f; yield return null; }
            dawnAlpha = 1f;
            yield return new WaitForSecondsRealtime(7f);
            if (TOBSave.Finished)
            {
                dawnTitle = TOBLoc.Language == 0 ? "SOBREVIVISTE" : "YOU SURVIVED"; dawnLine = TOBLoc.Language == 0 ? "Las cinco noches terminaron. Al amanecer llegaron las máquinas." : "The five nights are over. At dawn the machines arrived.";
                yield return new WaitForSecondsRealtime(7f);
                if (Application.CanStreamedLevelBeLoaded(TOBSave.MenuScene)) SceneManager.LoadScene(TOBSave.MenuScene);
                yield break;
            }
            TOBSave.LoadPending = true;
            SceneManager.LoadScene(TOBSave.GameScene);
        }

        // ------------------------------------------------------------------ efectos de la salud mental
        private float pulseTime;
        private void Pulse(bool on) { if (!on && heart && heart.isPlaying && over) heart.Stop(); }

        private void UpdateRings()
        {
            if (!heart) return;
            float v = TOBSanity.Value;
            float hv = over ? 0f : Mathf.Clamp01((45f - v) / 45f) * 0.8f;
            heart.volume = Mathf.MoveTowards(heart.volume, hv, Time.unscaledDeltaTime * 0.4f);
            heart.pitch = Mathf.Lerp(1f, 1.45f, Mathf.Clamp01((30f - v) / 30f));
            if (heart.volume > 0.01f && !heart.isPlaying && heart.clip) heart.Play(); else if (heart.volume <= 0.01f && heart.isPlaying) heart.Stop();
            float rv = over ? 0f : Mathf.Clamp01((18f - v) / 18f) * 0.22f;
            ring.volume = Mathf.MoveTowards(ring.volume, rv, Time.unscaledDeltaTime * 0.3f);
            if (ring.volume > 0.005f && !ring.isPlaying) ring.Play(); else if (ring.volume <= 0.005f && ring.isPlaying) ring.Stop();
        }

        private static AudioClip MakeRing()
        {
            const int sr = 22050; var d = new float[sr * 2];
            for (int i = 0; i < d.Length; i++) d[i] = Mathf.Sin(2f * Mathf.PI * 5200f * i / sr) * 0.5f + Mathf.Sin(2f * Mathf.PI * 7300f * i / sr) * 0.25f;
            var c = AudioClip.Create("Zumbido", d.Length, 1, sr, false); c.SetData(d, 0); return c;
        }

        private static Texture2D MakeVignette()
        {
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 64; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 32f;
                    t.SetPixel(x, y, new Color(0f, 0f, 0f, Mathf.Clamp01((d - 0.35f) / 0.65f)));
                }
            t.Apply(); return t;
        }

        // ------------------------------------------------------------------ pantalla
        private void Styles()
        {
            if (big != null) return;
            skin = TOBUISkin.Load();
            Font f = skin && skin.bold ? skin.bold : null;
            float H = Screen.height;
            big = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(H * 0.075f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, wordWrap = true };
            mid = new GUIStyle(big) { fontSize = Mathf.RoundToInt(H * 0.03f) };
            small = new GUIStyle(big) { fontSize = Mathf.RoundToInt(H * 0.022f), alignment = TextAnchor.MiddleLeft, wordWrap = false };
            if (f) { big.font = f; mid.font = f; small.font = f; }
        }

        private void Shadowed(Rect r, string s, GUIStyle st, Color c)
        {
            var prev = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, c.a); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c; GUI.Label(r, s, st); st.normal.textColor = prev;
        }

        private void OnGUI()
        {
            if (!player) return;
            Styles();
            float W = Screen.width, H = Screen.height;
            GUI.depth = -120;
            // viñeta de la salud mental
            float v = TOBSanity.Value;
            if (v < 45f && !over)
            {
                float a = Mathf.Clamp01((45f - v) / 45f) * 0.85f;
                GUI.color = new Color(1f, 1f, 1f, a); GUI.DrawTexture(new Rect(0, 0, W, H), vignette, ScaleMode.StretchToFill, true);
                float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * Mathf.Lerp(6f, 10f, (45f - v) / 45f))), 8f);
                GUI.color = new Color(0.6f, 0f, 0f, beat * a * 0.35f); GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
            if (!TOBGuardPost.Viewing && !over && !TOBPlayerDeath.Active)
            {
                Shadowed(new Rect(W - 330, H * 0.03f, 300, 40), Clock, mid, new Color(0.9f, 0.9f, 0.85f, 0.75f));
                small.alignment = TextAnchor.MiddleRight;
                Shadowed(new Rect(W - 430, H * 0.03f + 36, 400, 28), (TOBLoc.Language == 0 ? $"NOCHE {TOBSave.Night}   ·   FALTAS {Faults}/{FaultLimit}" : $"NIGHT {TOBSave.Night}   ·   STRIKES {Faults}/{FaultLimit}"), small, new Color(0.75f, 0.72f, 0.68f, 0.65f));
                small.alignment = TextAnchor.MiddleLeft;
            }
            if (Time.time < toastUntil && !over)
            {
                float a = Mathf.Clamp01((toastUntil - Time.time) * 2f);
                var r = new Rect(W * 0.2f, H * 0.12f, W * 0.6f, 60);
                GUI.color = new Color(0f, 0f, 0f, 0.55f * a); GUI.DrawTexture(new Rect(r.x, r.y, r.width, r.height), Texture2D.whiteTexture); GUI.color = Color.white;
                Shadowed(r, toast, mid, new Color(0.92f, 0.9f, 0.84f, a));
            }
            if (dawnAlpha > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, dawnAlpha); GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture); GUI.color = Color.white;
                Shadowed(new Rect(0, H * 0.36f, W, H * 0.15f), dawnTitle, big, new Color(0.95f, 0.93f, 0.88f, dawnAlpha));
                Shadowed(new Rect(W * 0.15f, H * 0.52f, W * 0.7f, H * 0.12f), dawnLine, mid, new Color(0.75f, 0.74f, 0.7f, dawnAlpha));
            }
        }


        // lista corta de tareas siempre a la vista (la libreta, con Tab o con el cuaderno en la mano, la muestra en grande)
        private void DrawHud(float W, float H)
        {
            if (Rounds.Count == 0) return;
            bool es = TOBLoc.Language == 0;
            float fs = H * 0.021f; float lh = fs * 1.55f;
            var st = new GUIStyle(small) { fontSize = Mathf.RoundToInt(fs), alignment = TextAnchor.MiddleLeft, wordWrap = false };
            float w = Mathf.Min(W * 0.34f, 470f), x = W * 0.015f, y = H * 0.035f;
            float h = lh * (Rounds.Count + 2) + 10f;
            GUI.color = new Color(0f, 0f, 0f, 0.42f); GUI.DrawTexture(new Rect(x - 8f, y - 6f, w + 16f, h), Texture2D.whiteTexture); GUI.color = Color.white;
            st.normal.textColor = new Color(0.9f, 0.86f, 0.7f, 0.95f);
            GUI.Label(new Rect(x, y, w, lh), es ? $"NOCHE {TOBSave.Night} — RONDAS DE VIGILANCIA" : $"NIGHT {TOBSave.Night} — SECURITY ROUNDS", st);
            y += lh;
            foreach (var q in Rounds)
            {
                bool open = q.IsOpen(Elapsed); float left = q.closeAt - Elapsed;
                string mark = q.done ? "[X]" : q.failed ? "[!]" : open ? "[>]" : "[ ]";
                string when = q.done ? "" : q.failed ? (es ? "perdida" : "missed") : open ? $"{Mathf.CeilToInt(left)} s" : $"{OpenClock(q)}";
                Color c = q.done ? new Color(0.5f, 0.75f, 0.5f, 0.7f) : q.failed ? new Color(0.8f, 0.25f, 0.2f, 0.8f) : open ? (left < 25f ? new Color(1f, 0.35f, 0.3f, 1f) : new Color(1f, 0.9f, 0.45f, 1f)) : new Color(0.75f, 0.75f, 0.72f, 0.6f);
                st.normal.textColor = c; st.alignment = TextAnchor.MiddleLeft;
                GUI.Label(new Rect(x, y, w, lh), $"{mark} {q.Name}", st);
                st.alignment = TextAnchor.MiddleRight; GUI.Label(new Rect(x, y, w, lh), when, st);
                y += lh;
            }
            st.normal.textColor = new Color(0.75f, 0.75f, 0.72f, 0.55f); st.alignment = TextAnchor.MiddleLeft; st.fontSize = Mathf.RoundToInt(fs * 0.85f);
            GUI.Label(new Rect(x, y, w, lh), es ? "Revisa que no haya nadie  ·  mantén E  ·  Tab o 3: libreta" : "Check nobody is there  ·  hold E  ·  Tab or 3: notebook", st);
        }

        private void DrawBook(float W, float H)
        {
            var r = new Rect(W * 0.06f, H * 0.18f, Mathf.Min(W * 0.46f, 760f), 90f + Rounds.Count * 44f);
            GUI.color = new Color(0.1f, 0.08f, 0.05f, 0.9f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = new Color(0.78f, 0.72f, 0.58f, 0.95f); GUI.DrawTexture(new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var ink = new Color(0.12f, 0.1f, 0.08f);
            bool es = TOBLoc.Language == 0;
            small.normal.textColor = ink;
            GUI.Label(new Rect(r.x + 26, r.y + 14, r.width - 40, 30), es ? $"LIBRETA — NOCHE {TOBSave.Night}   {Clock}" : $"NOTEBOOK — NIGHT {TOBSave.Night}   {Clock}", small);
            GUI.Label(new Rect(r.x + 26, r.y + 44, r.width - 40, 26), es ? $"Faltas: {Faults} de {FaultLimit} (con {FaultLimit} te despiden)" : $"Strikes: {Faults} of {FaultLimit} (at {FaultLimit} you are fired)", small);
            for (int i = 0; i < Rounds.Count; i++)
            {
                var q = Rounds[i];
                string mark = q.done ? "[X]" : q.failed ? "[!]" : "[ ]";
                string when = q.done ? (es ? "marcada" : "checked") : q.failed ? (es ? "PERDIDA" : "MISSED") : q.IsOpen(Elapsed) ? (es ? $"quedan {Mathf.CeilToInt(q.closeAt - Elapsed)} s" : $"{Mathf.CeilToInt(q.closeAt - Elapsed)} s left") : (es ? $"desde {OpenClock(q)}" : $"from {OpenClock(q)}");
                small.normal.textColor = q.failed ? new Color(0.55f, 0.05f, 0.05f) : ink;
                GUI.Label(new Rect(r.x + 26, r.y + 84 + i * 44, r.width - 40, 36), $"{mark}  {q.Name}   —   {when}", small);
            }
            small.normal.textColor = Color.white;
        }

        /// <summary>Dónde queda una ronda respecto a Mateo ahora: lugar, distancia, hacia dónde (según hacia dónde mira) y si hay que subir o bajar.</summary>
        public string Where(Round q)
        {
            bool es = TOBLoc.Language == 0;
            if (!player || !q.post) return "";
            Vector3 d = q.post.position - player.transform.position; float dy = d.y; d.y = 0f;
            var cam = player.PlayerCamera; Vector3 f = cam ? cam.transform.forward : player.transform.forward; f.y = 0f;
            float a = d.sqrMagnitude < 0.01f || f.sqrMagnitude < 0.01f ? 0f : Vector3.SignedAngle(f.normalized, d.normalized, Vector3.up);
            float m = d.magnitude; float abs = Mathf.Abs(a); bool right = a > 0f;
            string dir = abs < 25f ? (es ? "al frente" : "straight ahead") : abs < 70f ? (right ? (es ? "al frente, a la derecha" : "ahead, to the right") : (es ? "al frente, a la izquierda" : "ahead, to the left"))
                       : abs < 110f ? (right ? (es ? "a tu derecha" : "to your right") : (es ? "a tu izquierda" : "to your left"))
                       : abs < 160f ? (right ? (es ? "atrás, a la derecha" : "behind, to the right") : (es ? "atrás, a la izquierda" : "behind, to the left")) : (es ? "a tu espalda" : "behind you");
            string lvl = dy > 2.2f ? (es ? $" · SUBE {Mathf.RoundToInt(dy / 3.6f)} piso(s)" : $" · GO UP {Mathf.RoundToInt(dy / 3.6f)} floor(s)") : dy < -2.2f ? (es ? $" · BAJA {Mathf.RoundToInt(-dy / 3.6f)} piso(s)" : $" · GO DOWN {Mathf.RoundToInt(-dy / 3.6f)} floor(s)") : "";
            return $"{m:F0} m · {dir}{lvl}";
        }

        public string Place(Round q) => TOBLoc.Language == 0 ? q.wes : q.wen;

        public static string OpenClock(Round q)
        {
            float h = (22f + q.openAt / NightSeconds * 8f) % 24f;
            return $"{(int)h:00}:{(int)((h - (int)h) * 60f):00}";
        }

        // ------------------------------------------------------------------ para pruebas
        public void DebugSkip(float seconds) { Elapsed += seconds; }
        public void DebugSetElapsed(float seconds) { Elapsed = seconds; }
        public void DebugMark(int i) { if (i >= 0 && i < Rounds.Count) { Elapsed = Mathf.Max(Elapsed, Rounds[i].openAt + 0.1f); Mark(Rounds[i]); } }
    }
}
