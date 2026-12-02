using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using TurnOfBlood.UI;

namespace TurnOfBlood
{
    /// <summary>
    /// Director del miedo. Dentro del hospital repite un ciclo: calma con cosas pequeñas (susurros, golpes, pasos que te
    /// siguen) → tensión (se apaga el ambiente, latido y zumbido que sube) → silencio → un susto fuerte → descanso.
    /// En la garita suena el teléfono y aparece algo en las cámaras. Nunca actúa escondido, sentado (salvo lo de la garita),
    /// en menús ni con un monstruo persiguiéndote.
    /// </summary>
    public sealed partial class TOBScareDirector : MonoBehaviour
    {
        public static bool Enabled = true;
        /// <summary>1 = ambiente y música normales; baja durante la tensión para que el silencio pese.</summary>
        public static float Duck { get; private set; } = 1f;
        public bool autoCycle = true;

        private MateoPlayerController player;
        private float scan, boothPhone, boothCamera, duckTarget = 1f, heartTarget;
        private bool busy, wasHidden;
        private readonly Dictionary<TOBDoor, float> closeAt = new();
        private readonly List<Transform> dolls = new(), chairs = new();
        private TOBScareBody face, echo, runner;
        private float nextDoorScare;
        private AudioSource heart, murmur;
        private float murmurTarget;
        private string lastBig = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => AttachAll();
            AttachAll();
        }

        private static void AttachAll()
        {
            foreach (var p in FindObjectsByType<MateoPlayerController>(FindObjectsSortMode.None))
                if (!p.GetComponent<TOBScareDirector>()) p.gameObject.AddComponent<TOBScareDirector>();
        }

        private void Start()
        {
            player = GetComponent<MateoPlayerController>();
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name == "Atrezo_muneca") dolls.Add(t);
                else if (t.name == "Atrezo_silla_ruedas") chairs.Add(t);
            }
            MakeBodies();
            FindPlaces();
            TOBInteractor.DoorOpened += OnDoorOpened;
            nextDoorScare = Time.time + 40f;
            heart = gameObject.AddComponent<AudioSource>(); heart.clip = Clip("Jugador_Latido_Loop"); heart.loop = true; heart.spatialBlend = 0f; heart.volume = 0f; heart.playOnAwake = false;
            murmur = gameObject.AddComponent<AudioSource>(); murmur.clip = Clip("Murmullos_Loop"); murmur.loop = true; murmur.spatialBlend = 0f; murmur.volume = 0f; murmur.playOnAwake = false;
            boothPhone = Random.Range(45f, 80f); boothCamera = Random.Range(25f, 45f);
            Duck = 1f;
            StartCoroutine(Cycle());
        }

        private void OnDestroy() { Duck = 1f; TOBInteractor.DoorOpened -= OnDoorOpened; }

        private void MakeBodies()
        {
            Animator A(string n) => FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None).Where(x => x.name.StartsWith(n)).Select(x => x.GetComponentInChildren<Animator>()).FirstOrDefault(x => x);
            var one = A("Mousntro1"); var two = A("Mousntro2");
            face = TOBScareBody.Make(one ? one : two, "TOB_Cara");
            echo = TOBScareBody.Make(one ? one : two, "TOB_Cara_Eco");
            runner = TOBScareBody.Make(one ? one : two, "TOB_Corredor");      // el segundo monstruo no tiene cara que asuste de cerca
        }

        private static bool InHospital(Vector3 p) => p.x > -50f && p.x < 0f && p.z > -36f && p.z < 0.5f && p.y < 15f;

        private bool Alive() => player && !MateoPlayerController.MenuOpen && !TOBPlayerDeath.Active;
        private static bool Chased() => FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None).Any(m => m.Current is TOBMonsterAI.State.Chase or TOBMonsterAI.State.Attack or TOBMonsterAI.State.Kill);
        private bool Calm() => Alive() && !TOBHidingSpot.PlayerHidden && !player.MoveLocked && !Chased();

        private Transform Cam => player.PlayerCamera ? player.PlayerCamera.transform : player.transform;
        private float AngleTo(Vector3 p) { Vector3 f = Cam.forward, d = p - Cam.position; f.y = 0f; d.y = 0f; return Vector3.Angle(f, d); }
        private float Flat(Vector3 p) { Vector3 d = p - player.transform.position; d.y = 0f; return d.magnitude; }
        private bool SameFloor(Vector3 p) => Mathf.Abs(p.y - player.transform.position.y) < 1.8f;
        private Vector3 Behind(float d) { Vector3 f = Cam.forward; f.y = 0f; return Cam.position - f.normalized * d; }

        private float chaseCheck; private bool chasedNow;

        private void Update()
        {
            if (Time.time >= chaseCheck) { chaseCheck = Time.time + 0.4f; chasedNow = Chased(); }
            Duck = Mathf.MoveTowards(Duck, Enabled && !chasedNow ? duckTarget : 1f, Time.deltaTime * 0.45f);
            float hv = Enabled && Alive() && !chasedNow ? heartTarget : 0f;
            heart.volume = Mathf.MoveTowards(heart.volume, hv, Time.deltaTime * 0.35f);
            if (heart.volume > 0.001f && !heart.isPlaying && heart.clip) heart.Play(); else if (heart.volume <= 0.001f && heart.isPlaying) heart.Stop();
            // murmullos: casi nada en calma, crecen con la tensión; solo dentro del hospital
            float mv = Enabled && Alive() && !chasedNow && player && InHospital(player.transform.position) ? murmurTarget : 0f;
            murmur.volume = Mathf.MoveTowards(murmur.volume, mv, Time.deltaTime * 0.12f);
            if (murmur.volume > 0.001f && !murmur.isPlaying && murmur.clip) murmur.Play(); else if (murmur.volume <= 0.001f && murmur.isPlaying) murmur.Stop();
            if (!Enabled || !player) return;
            Booth();
            // al salir de un escondite, a veces hay algo esperando
            bool hidden = TOBHidingSpot.PlayerHidden;
            if (wasHidden && !hidden && autoCycle && Random.value < 0.35f) StartCoroutine(AfterHiding());
            wasHidden = hidden;
            if (!InHospital(player.transform.position)) { closeAt.Clear(); return; }
            Dolls();
            Places();
            if (Time.time >= scan) { scan = Time.time + 0.5f; SelfClosingDoors(); }
        }

        private IEnumerator AfterHiding()
        {
            yield return new WaitForSeconds(Random.Range(4.5f, 7f));
            if (Calm() && InHospital(player.transform.position) && !busy) Force(Random.value < 0.65f ? "cara" : "parpadeo");
        }

        // ------------------------------------------------------------ ciclo de tensión
        private IEnumerator Cycle()
        {
            yield return new WaitForSeconds(8f);
            while (true)
            {
                while (!(Enabled && autoCycle && Calm() && InHospital(player.transform.position))) { duckTarget = 1f; heartTarget = 0f; yield return new WaitForSeconds(1f); }
                // 1) calma inquieta
                duckTarget = 1f; heartTarget = 0f; murmurTarget = 0.09f;
                float until = Time.time + Random.Range(15f, 26f), nextSmall = Time.time + Random.Range(3f, 7f);
                string[] small = { "voz", "golpes", "pasos", "abrir", "susurro", "silla", "pasos", "voz" };
                while (Time.time < until && autoCycle && Enabled)
                {
                    if (Time.time >= nextSmall && Calm() && InHospital(player.transform.position) && !busy)
                    {
                        foreach (var n in small.OrderBy(_ => Random.value)) if (Force(n)) break;
                        nextSmall = Time.time + Random.Range(6f, 11f);
                    }
                    yield return null;
                }
                if (!(Enabled && autoCycle && Calm() && InHospital(player.transform.position))) continue;
                // 2) tensión: el mundo se calla, late el corazón y algo sube
                duckTarget = 0.12f; heartTarget = 0.75f; murmurTarget = 0.55f;
                yield return new WaitForSeconds(2f);
                var riser = Sound("Subida_Tension", Cam.position, 0.55f, 0f);
                yield return new WaitForSeconds(Random.Range(4.5f, 6.8f));
                if (riser) Destroy(riser.gameObject);
                // 3) silencio, y el golpe
                heartTarget = 0f; murmurTarget = 0f; murmur.volume = 0f;
                yield return new WaitForSeconds(Random.Range(0.8f, 2.2f));
                if (Enabled && autoCycle && Calm() && InHospital(player.transform.position))
                {
                    // primero las criaturas que hace más tiempo (o nunca) salieron; de vez en cuando, los sustos de siempre
                    string[] big = { "cara", "parpadeo", "agarron", "apagon", "portazo" };
                    var creatureOrder = CreatureScareNames.Where(n => Rested(n, 200f)).OrderBy(n => lastUse.TryGetValue(n, out float t) ? t : -Random.value);
                    if (lastBig != "oido" && Random.value < 0.3f && Force("oido")) { lastBig = "oido"; goto rest; }
                    var pickOrder = Random.value < 0.75f ? creatureOrder.Concat(big.OrderBy(_ => Random.value)) : big.OrderBy(_ => Random.value).Concat(creatureOrder);
                    foreach (var n in pickOrder.ToList()) if (n != lastBig && Force(n)) { lastBig = n; break; }
                }
                // 4) descanso
                rest:
                duckTarget = 0.5f;
                yield return new WaitForSeconds(Random.Range(14f, 26f));
            }
        }

        /// <summary>Lanza un susto concreto; devuelve false si ahora no se puede.</summary>
        public bool Force(string name)
        {
            bool ok = ForceCore(name);
            if (ok) TOBNight.OnScare(name);
            return ok;
        }

        private bool ForceCore(string name) => name switch
        {
            "portazo" => Slam(), "abrir" => CreakOpen(), "golpes" => Knocks(), "luces" => Lights(), "susurro" => Whisper(), "voz" => Voice(),
            "silla" => Chair(), "pasos" => Steps(), "cara" => Face(), "apagon" => Blackout(), "parpadeo" => Flicker(), "agarron" => Grab(), "puerta" => DoorScare(),
            "telefono" => Phone(), "monitor" => Intruder(), "detras_puerta" => Behind_Door(), "cierra_en_la_cara" => SlamInFace(), "oido" => Listen(), _ => CreatureScare(name),
        };

        // ------------------------------------------------------------ sustos fuertes
        private float redFlash, noise, white;
        private readonly List<Light> dimmed = new();

        // todo a negro alrededor (linterna incluida) para que solo se vea la criatura
        private void Darken(bool on, float radius = 14f)
        {
            if (on)
            {
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (!l.enabled || l.type == LightType.Directional || l.name == "Luz_Susto") continue;
                    if ((l.transform.position - player.transform.position).sqrMagnitude > radius * radius && !l.transform.IsChildOf(player.transform)) continue;
                    l.enabled = false; dimmed.Add(l);
                }
            }
            else { foreach (var l in dimmed) if (l) l.enabled = true; dimmed.Clear(); }
        }

        // se corta todo el sonido de fondo antes del golpe
        private void Silence() { duckTarget = 0f; Duck = 0f; heartTarget = 0f; heart.volume = 0f; murmurTarget = 0f; murmur.volume = 0f; }

        private bool Face()
        {
            if (!face || busy) return false;
            StartCoroutine(FaceScare(0.9f, true)); return true;
        }

        // hasta dónde puede estar la cara sin meterse en una puerta o pared que haya pegada
        private float Room(Vector3 dir) => Physics.Raycast(Cam.position, dir, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore) ? Mathf.Max(0.28f, hit.distance - 0.2f) : 99f;

        // la cara llena la pantalla: entra desde un costado, sacude la cabeza, destellos rojos
        private IEnumerator FaceScare(float quiet, bool fromSide, TOBScareBody who = null, string state = "Attack", string scream = null,
                                      float dist = 0.45f, float speed = 1.9f, float startAt = 0.22f)
        {
            if (!who) who = face;
            busy = true;
            var cam = player.PlayerCamera; float fov = cam.fieldOfView, near = cam.nearClipPlane;
            if (quiet > 0f) { Silence(); yield return new WaitForSeconds(quiet); }
            if (!Alive()) { busy = false; yield break; }
            Darken(true);
            cam.nearClipPlane = 0.02f;
            who.Show(state, speed, startAt); who.Lamp.intensity = who == face ? 1.7f : 0.75f; who.Lamp.range = 2.4f;   // las criaturas nuevas son claras: menos luz
            float side = fromSide ? (Random.value < 0.5f ? -1f : 1f) : 0f;
            Sound(scream ?? "Grito_Cara_" + Random.Range(0, 2), Cam.position, 1f, 0f);
            // golpe seco de graves justo con el grito, patada de cámara y, si hay tormenta, relámpago y trueno a la vez
            Sound("Susto_Bajo_" + "ABC"[Random.Range(0, 3)], Cam.position, 0.95f, 0f);
            player.KickPitch = -9f; player.KickRoll = side == 0f ? Random.Range(-6f, 6f) : side * 6f;
            if (TOBStorm.Instance && TOBStorm.Rain > 0.45f && Random.value < 0.55f) TOBStorm.Instance.Strike(false);
            white = 0.55f;
            for (float t = 0f; t < 0.12f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.12f);
                white = Mathf.Max(0f, 0.55f - t * 9f);
                Vector3 dir = Quaternion.AngleAxis(side * 52f * (1f - k), Cam.up) * Cam.forward;
                who.Face(Cam.position + dir * Mathf.Min(Mathf.Lerp(dist * 2.2f, dist * 1.08f, k), Room(dir)) - Cam.up * 0.03f, -dir);
                cam.fieldOfView = Mathf.Lerp(fov, 55f, k);
                yield return null;
            }
            white = 0f;
            for (float t = 0f; t < 1.05f && Alive(); t += Time.deltaTime)
            {
                float lunge = Mathf.PingPong(t * 5.5f, 1f);
                Vector3 shake = Cam.right * Random.Range(-0.035f, 0.035f) + Cam.up * Random.Range(-0.035f, 0.035f);
                who.thrash = 15f;
                who.Face(Cam.position + Cam.forward * Mathf.Min(Mathf.Lerp(dist * 1.08f, dist * 0.88f, lunge), Room(Cam.forward)) - Cam.up * 0.03f + shake, -Cam.forward);
                cam.fieldOfView = 55f + Random.Range(-4f, 4f);
                redFlash = Mathf.Repeat(t, 0.22f) < 0.08f ? 0.34f : 0f;
                yield return null;
            }
            redFlash = 0f;
            TOBScreenFade.Set(1f);
            who.Hide(); cam.fieldOfView = fov; cam.nearClipPlane = near; Darken(false);
            yield return new WaitForSeconds(0.6f);
            Sound("Jugador_Jadeo", Cam.position, 0.9f, 0f);
            yield return TOBScreenFade.To(0f, 0.9f);
            busy = false;
        }

        // un cuarto de segundo de cara con la imagen rota, y ya no está
        private bool Flicker()
        {
            if (!face || !echo || busy) return false;
            StartCoroutine(FlickerScare()); return true;
        }

        private IEnumerator FlickerScare()
        {
            busy = true;
            Silence();
            yield return new WaitForSeconds(0.7f);
            Darken(true);
            yield return new WaitForSeconds(0.45f);
            if (!Alive()) { Darken(false); busy = false; yield break; }
            face.Show("Alert", 0.4f); echo.Show("Alert", 0.4f);
            Sound("Glitch_Corto", Cam.position, 1f, 0f);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float jump = Random.Range(-0.09f, 0.09f);
                Vector3 at = Cam.position + Cam.forward * 0.95f - Cam.up * 0.08f + Cam.right * jump;
                face.Face(at, -Cam.forward);
                echo.Face(at + Cam.up * 0.4f - Cam.right * (jump * 2f), -Cam.forward);
                echo.gameObject.SetActive(Random.value < 0.8f);
                noise = 1f;
                yield return null;
            }
            face.Hide(); echo.Hide(); noise = 0f; white = 0.85f;
            yield return new WaitForSeconds(0.08f);
            for (float t = 0f; t < 0.35f; t += Time.deltaTime) { white = Mathf.Lerp(0.85f, 0f, t / 0.35f); yield return null; }
            white = 0f;
            yield return new WaitForSeconds(1.1f);
            Darken(false);
            busy = false;
        }

        // punto libre delante, a la vista, a la distancia pedida
        private bool Ahead(float[] distances, out Vector3 point)
        {
            Vector3 f = Cam.forward; f.y = 0f; f.Normalize();
            foreach (float yaw in new[] { 0f, 12f, -12f, 25f, -25f })
                foreach (float dist in distances)
                {
                    Vector3 p = player.transform.position + Quaternion.Euler(0f, yaw, 0f) * f * dist;
                    if (!NavMesh.SamplePosition(p, out NavMeshHit nh, 0.7f, NavMesh.AllAreas) || !SameFloor(nh.position)) continue;
                    Vector3 chest = nh.position + Vector3.up * 1.15f, from = Cam.position;
                    if (Physics.Raycast(from, (chest - from).normalized, Vector3.Distance(from, chest) - 0.15f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    point = nh.position; return true;
                }
            point = default; return false;
        }

        // aparece a lo lejos, corre, te agarra y la cámara cae al piso
        private bool Grab()
        {
            if (!runner || busy || !Ahead(new[] { 7.5f, 6f, 5f, 4f }, out Vector3 p)) return false;
            StartCoroutine(BlinkScare(p, runner, "Grito_Cara_" + Random.Range(0, 2), 0.45f)); return true;
        }

        // sale por la puerta que acabas de abrir, agachada y rapidísima, hasta tu cara
        private bool DoorScare()
        {
            if (!face || busy) return false;
            lastUse["puerta"] = Time.time;
            StartCoroutine(DoorRoutine()); return true;
        }

        private IEnumerator DoorRoutine()
        {
            busy = true;
            var she = Creature("la_que_sale");
            float sink = she ? 0f : 0.3f;
            if (!she) she = face;
            if (!Ahead(new[] { 3.4f, 2.8f, 2.2f }, out Vector3 start)) { busy = false; yield return FaceScare(0f, true, she, "Alert", "Grito_la_que_sale", 0.48f, 1.5f, 0.3f); yield break; }
            Silence();
            yield return new WaitForSeconds(1.0f);
            she.Show("Run", 1.5f);
            she.Stand(start - Vector3.up * sink, player.transform.position);
            Sound("Susto_Rasguno", start + Vector3.up, 1f);
            Vector3 pos = start;
            for (float t = 0f; t < 0.8f && Flat(pos) > 1.2f && Alive(); t += Time.deltaTime)
            {
                Vector3 goal = player.transform.position; goal.y = start.y;
                pos = Vector3.MoveTowards(pos, goal, 5.5f * Time.deltaTime);
                Vector3 sideways = Vector3.Cross(Vector3.up, goal - pos).normalized * (Mathf.Sin(t * 21f) * 0.22f);
                she.Stand(pos + sideways - Vector3.up * sink, player.transform.position);
                yield return null;
            }
            she.Hide();
            busy = false;
            yield return FaceScare(0f, false, she, "Alert", "Grito_la_que_sale", 0.48f, 1.5f, 0.3f);
        }

        private void OnDoorOpened(TOBDoor d)
        {
            if (!Enabled || !autoCycle || Time.time < nextDoorScare || Random.value > 0.6f) return;
            if (!Alive() || Chased() || busy || !InHospital(player.transform.position)) return;
            nextDoorScare = Time.time + Random.Range(45f, 80f);
            StartCoroutine(AfterDoor(d));
        }

        private int doorTurn;

        private IEnumerator AfterDoor(TOBDoor d)
        {
            yield return new WaitForSeconds(Random.Range(0.05f, 0.3f));
            if (!Calm()) yield break;
            switch (doorTurn++ % 3)
            {
                case 0: Force("detras_puerta"); break;      // había alguien justo detrás
                case 1: DoorScare(); break;                  // sale gateando
                default: Force("cierra_en_la_cara"); if (!busy) Force("detras_puerta"); break;
            }
        }

        private bool Blackout()
        {
            if (!face || busy) return false;
            StartCoroutine(BlackoutScare()); return true;
        }

        private IEnumerator BlackoutScare()
        {
            busy = true;
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None)
                .Where(l => l.enabled && l.type != LightType.Directional && (l.transform.position - player.transform.position).sqrMagnitude < 18f * 18f).ToList();
            for (int i = 0; i < 6; i++) { foreach (var l in lights) if (l) l.enabled = i % 2 == 1; yield return new WaitForSeconds(Random.Range(0.04f, 0.12f)); }
            foreach (var l in lights) if (l) l.enabled = false;
            Sound("Susto_Bajo_A", Cam.position, 0.9f, 0f);
            yield return new WaitForSeconds(1.8f);
            for (int i = 0; i < 9; i++)                                       // pasos que vienen corriendo por detrás
            {
                Sound("M1_Paso_" + (i % 4), Behind(Mathf.Lerp(8f, 0.9f, i / 8f)), Mathf.Lerp(0.5f, 1f, i / 8f));
                yield return new WaitForSeconds(Mathf.Lerp(0.34f, 0.17f, i / 8f));
            }
            yield return new WaitForSeconds(0.9f);
            Sound("Voz_detras", Behind(0.5f), 1f);
            yield return new WaitForSeconds(2.4f);
            foreach (var l in lights) if (l) l.enabled = true;
            busy = false;
            if (Calm()) yield return FaceScare(0.5f, true);
        }

        private void OnGUI()
        {
            DrawSmile();
            if (redFlash <= 0f && noise <= 0f && white <= 0f) return;
            GUI.depth = -150;
            var tex = Texture2D.whiteTexture; float W = Screen.width, H = Screen.height;
            if (redFlash > 0f) { GUI.color = new Color(0.65f, 0f, 0f, redFlash); GUI.DrawTexture(new Rect(0, 0, W, H), tex); }
            if (noise > 0f)
                for (int i = 0; i < 22; i++)
                {
                    float v = Random.value < 0.7f ? 0f : 0.85f;
                    GUI.color = new Color(v, v, v, Random.Range(0.25f, 0.85f));
                    GUI.DrawTexture(new Rect(Random.Range(-W * 0.3f, W * 0.6f), Random.Range(0f, H), Random.Range(W * 0.2f, W), Random.Range(1f, H * 0.035f)), tex);
                }
            if (white > 0f) { GUI.color = new Color(0.93f, 0.92f, 0.86f, white); GUI.DrawTexture(new Rect(0, 0, W, H), tex); }
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------ cosas pequeñas
        private bool Voice()
        {
            string[] v = { "Voz_mateo", "Voz_nomires", "Voz_veo", "Voz_dejaste", "Voz_nosalgas", "Voz_detras", "Voz_nunca", "Voz_cerca", "Voz_frio" };
            Sound(v[Random.Range(0, v.Length)], Behind(0.9f) + Cam.right * Random.Range(-0.7f, 0.7f), 1f); return true;
        }

        private bool Whisper()
        {
            string[] c = { "Susto_Susurro", "Susto_Risa", "Susto_Llanto", "Susto_Lamento" };
            Sound(c[Random.Range(0, c.Length)], Behind(1.1f) + Cam.right * Random.Range(-0.5f, 0.5f), 0.9f); return true;
        }

        // pasos que caminan cuando tú caminas y dan uno de más cuando te paras
        private bool Steps() { StartCoroutine(FollowSteps()); return true; }

        private IEnumerator FollowSteps()
        {
            Vector3 last = player.transform.position; float next = 0f; bool moving = false; int extra = 0;
            for (float t = 0f; t < 14f && extra < 2; t += Time.deltaTime)
            {
                float speed = (player.transform.position - last).magnitude / Mathf.Max(Time.deltaTime, 0.001f);
                last = player.transform.position;
                if (speed > 0.6f) { moving = true; if (Time.time >= next) { next = Time.time + (speed > 3f ? 0.34f : 0.56f); Step(0.5f); } }
                else if (moving)
                {
                    moving = false; extra++;
                    yield return new WaitForSeconds(0.55f); Step(0.85f);
                    yield return new WaitForSeconds(0.7f); Step(1f);
                }
                yield return null;
            }
        }

        private void Step(float volume) => Sound("Paso_" + Random.Range(0, 5), Behind(2.2f) + Vector3.down * 1.4f, volume, 1f, "TOBSonidos/Mateo/", 0.82f);

        private bool Lights()
        {
            var near = FindObjectsByType<Light>(FindObjectsSortMode.None)
                .Where(l => l.type != LightType.Directional && l.enabled && l.intensity > 0.05f && !l.transform.IsChildOf(player.transform) && (l.transform.position - player.transform.position).sqrMagnitude < 110f).ToList();
            if (near.Count == 0 || busy) return false;
            StartCoroutine(LightsOut(near)); return true;
        }

        private IEnumerator LightsOut(List<Light> lights)
        {
            busy = true;
            var was = lights.Select(l => l.intensity).ToArray();
            Sound(Random.value < 0.5f ? "Susto_Bajo_A" : "Susto_Bajo_B", Cam.position, 0.8f, 0f);
            for (float t = 0f; t < 1.1f; t += Time.deltaTime)
            {
                for (int i = 0; i < lights.Count; i++) if (lights[i]) lights[i].intensity = Random.value < 0.5f ? 0f : was[i];
                yield return null;
            }
            foreach (var l in lights) if (l) l.intensity = 0f;
            yield return new WaitForSeconds(Random.Range(2f, 3.5f));
            for (int i = 0; i < lights.Count; i++) if (lights[i]) lights[i].intensity = was[i];
            busy = false;
        }

        // ------------------------------------------------------------ puertas
        private void SelfClosingDoors()
        {
            if (!Calm()) return;
            var monsters = FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None);
            foreach (var d in TOBDoor.All)
            {
                if (!d || d.isLocker) continue;
                if (!d.IsOpen || !SameFloor(d.transform.position) || Flat(d.transform.position) > 13f) { closeAt.Remove(d); continue; }
                if (!closeAt.TryGetValue(d, out float at)) { closeAt[d] = Time.time + Random.Range(4f, 11f); continue; }
                if (Time.time < at || Flat(d.transform.position) < 2.6f) continue;
                if (monsters.Any(m => (m.transform.position - d.transform.position).sqrMagnitude < 9f)) continue;
                Debug.Log($"[Susto] {d.name} se cierra sola");
                if (Random.value < 0.3f) d.Close(0.2f);                 // portazo
                else { d.Close(2.2f); d.SoundOpen(); }                  // se va cerrando, quejándose
                closeAt.Remove(d);
                return;
            }
        }

        private TOBDoor PickDoor(bool open, float min, float max, bool behind)
        {
            return TOBDoor.All.Where(d => d && !d.isLocker && d.IsOpen == open && SameFloor(d.transform.position))
                .Where(d => { float f = Flat(d.transform.position); if (f < min || f > max) return false; float a = AngleTo(d.transform.position); return behind ? a > 95f : a < 45f; })
                .OrderBy(_ => Random.value).FirstOrDefault();
        }

        private bool Slam()
        {
            var d = PickDoor(true, 2.2f, 13f, true) ?? PickDoor(true, 3f, 12f, false);
            if (d) { d.Close(0.15f); return true; }
            d = PickDoor(false, 3f, 12f, true); if (!d) return false;      // sin puertas abiertas: se abre sola y revienta
            StartCoroutine(OpenThenSlam(d)); return true;
        }

        private IEnumerator OpenThenSlam(TOBDoor d)
        {
            d.Open(player.transform.position, 1.6f);
            yield return new WaitForSeconds(2.4f);
            if (d) d.Close(0.12f);
        }

        private bool CreakOpen()
        {
            var d = PickDoor(false, 3f, 11f, false); if (!d) return false;
            d.Open(player.transform.position, 3.2f); return true;
        }

        private bool Knocks()
        {
            var d = PickDoor(false, 2f, 10f, true) ?? PickDoor(false, 3f, 10f, false); if (!d) return false;
            Sound("Golpes_Puerta", d.transform.position + Vector3.up * 1.2f, 1f); return true;
        }

        // ------------------------------------------------------------ objetos
        private bool Chair()
        {
            var c = chairs.Where(x => x && SameFloor(x.position) && Flat(x.position) > 2.5f && Flat(x.position) < 9f).OrderBy(_ => Random.value).FirstOrDefault();
            if (!c) return false;
            foreach (var dir in new[] { c.forward, -c.forward, c.right, -c.right }.OrderBy(_ => Random.value))
            {
                if (Physics.BoxCast(c.position + Vector3.up * 0.55f, new Vector3(0.28f, 0.3f, 0.28f), dir, Quaternion.identity, 1.7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                StartCoroutine(Roll(c, dir)); return true;
            }
            return false;
        }

        private IEnumerator Roll(Transform c, Vector3 dir)
        {
            Vector3 a = c.position, b = a + dir * 1.3f; Quaternion r = c.rotation;
            Sound("Silla_Crujido", a, 1f);
            for (float t = 0f; t < 2.6f && c; t += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, t / 2.6f);
                c.SetPositionAndRotation(Vector3.Lerp(a, b, s), r * Quaternion.Euler(0f, Mathf.Sin(s * 3.14f) * 12f, 0f));
                yield return null;
            }
            Sound("Susto_Rasguno", b, 0.7f);
        }

        // la muñeca te mira cuando no la estás mirando
        private void Dolls()
        {
            foreach (var d in dolls)
            {
                if (!d || !SameFloor(d.position) || Flat(d.position) > 9f || AngleTo(d.position) < 75f) continue;
                Vector3 to = player.transform.position - d.position; to.y = 0f;
                if (to.sqrMagnitude > 0.2f) d.rotation = Quaternion.LookRotation(to.normalized);
            }
        }

        // ------------------------------------------------------------ garita
        private void Booth()
        {
            if (!TOBGuardPost.Active || !Alive() || !autoCycle) return;
            var post = TOBGuardPost.Instance;
            if (post && post.ViewingCamera) { boothCamera -= Time.deltaTime; if (boothCamera <= 0f && Intruder()) boothCamera = Random.Range(70f, 130f); }
            else { boothPhone -= Time.deltaTime; if (boothPhone <= 0f && Phone()) boothPhone = Random.Range(150f, 260f); }
        }

        private bool Phone()
        {
            if (busy) return false;
            StartCoroutine(PhoneScare()); return true;
        }

        private IEnumerator PhoneScare()
        {
            busy = true;
            var door = GameObject.Find("Puerta_Garita_Pivote");
            Vector3 desk = new Vector3(-12.43f, 0.95f, 54.9f), at = door ? door.transform.position + new Vector3(0f, 1.3f, -0.5f) : desk;
            for (int i = 0; i < 4; i++) { Sound("Telefono_Timbre", desk, 0.8f); yield return new WaitForSeconds(2.6f); }
            yield return new WaitForSeconds(2.2f);                            // dejó de sonar...
            Sound("Voz_abre", at, 1f);
            yield return new WaitForSeconds(4.8f);
            Sound("Golpes_Puerta", at, 1f);
            yield return new WaitForSeconds(3.2f);
            Sound("Puerta_Portazo", at, 1f);
            var red = GameObject.Find("Foco_Rojo"); var l = red ? red.GetComponent<Light>() : null;
            if (l) { float was = l.intensity; for (int i = 0; i < 12; i++) { l.intensity = i % 2 == 0 ? 3.5f : 0f; yield return new WaitForSeconds(0.09f); } l.intensity = was; }
            busy = false;
        }

        // algo se asoma delante de la cámara de seguridad que se está mirando
        private bool Intruder()
        {
            var post = TOBGuardPost.Instance;
            if (busy || !face || !post || !post.ViewingCamera) return false;
            var who = Random.value < 0.6f ? Creature("sonriente") : Creature("larguirucho");
            StartCoroutine(IntruderScare(post.ViewingCamera, who ? who : face)); return true;
        }

        private IEnumerator IntruderScare(Camera c, TOBScareBody who)
        {
            busy = true;
            bool smiler = who.name.Contains("sonriente");
            if (smiler)                                                     // primero mira al objetivo sin moverse
            {
                who.Show("Idle", 0.5f);
                for (float t = 0f; t < 2.4f; t += Time.deltaTime) { who.Face(c.transform.position + c.transform.forward * 1.7f, -c.transform.forward); yield return null; }
                yield return Tape(0.15f);
            }
            who.Show("Attack", 1.6f, 0.25f); who.Lamp.intensity = 0.9f;
            who.Face(c.transform.position + c.transform.forward * 1.0f, -c.transform.forward);
            Sound(smiler ? "Grito_sonriente" : "Grito_larguirucho", Cam.position, 0.9f, 0f);
            for (float t = 0f; t < 1.3f; t += Time.deltaTime)
            {
                who.thrash = 10f;
                who.Face(c.transform.position + c.transform.forward * Mathf.Lerp(1.1f, smiler ? 0.7f : 0.55f, t / 1.3f) + Random.insideUnitSphere * 0.015f, -c.transform.forward);
                yield return null;
            }
            who.Hide();
            busy = false;
        }

        private static AudioClip Clip(string name, string folder = "TOBSonidos/Monstruos/") => Resources.Load<AudioClip>(folder + name);

        private AudioSource Sound(string clip, Vector3 pos, float volume, float spatial = 1f, string folder = "TOBSonidos/Monstruos/", float pitch = 1f)
        {
            var c = Clip(clip, folder); if (!c) return null;
            var go = new GameObject("Susto_" + clip); go.transform.position = pos;
            var s = go.AddComponent<AudioSource>(); s.clip = c; s.volume = volume; s.spatialBlend = spatial; s.priority = 10;
            s.minDistance = 3f; s.maxDistance = 26f; s.rolloffMode = AudioRolloffMode.Linear; s.pitch = pitch * Random.Range(0.96f, 1.04f); s.Play();
            Destroy(go, c.length / 0.75f + 0.3f);
            if (clip.StartsWith("Voz_")) { s.pitch = 1f; TOBSubtitles.Show(clip, c.length); }
            return s;
        }
    }
}
