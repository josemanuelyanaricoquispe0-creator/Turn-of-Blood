#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TurnOfBlood.UI;

namespace TurnOfBlood
{
    /// <summary>
    /// Prueba jugada de la noche (solo editor). Logs/tob_night.flag con el modo dentro: «all» (marcar ronda, voz, despido),
    /// «collapse» (salud mental a 0) o «dawn» (llega el amanecer). Informe: Logs/NightTest.txt. Restaura el guardado del usuario.
    /// </summary>
    public sealed class TOBNightTest : MonoBehaviour
    {
        private const string Flag = "Logs/tob_night.flag";
        private readonly StringBuilder log = new();
        private Keyboard kb; private float t0; private int fails;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!File.Exists(Flag) || FindFirstObjectByType<TOBNightTest>()) return;
            var g = new GameObject("TOB_NightTest"); DontDestroyOnLoad(g); g.AddComponent<TOBNightTest>();
        }

        private void W(string s) { log.AppendLine($"[{Time.realtimeSinceStartup - t0:F1}s] {s}"); File.WriteAllText("Logs/NightTest.txt", log.ToString()); }
        private void Check(string what, bool ok) { if (!ok) fails++; W((ok ? "OK    " : "FALLO ") + what); }

        private IEnumerator Hold(Key k, float seconds)
        {
            InputSystem.QueueStateEvent(kb, new KeyboardState(k)); yield return new WaitForSeconds(seconds);
            InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return null;
        }

        private void Snap(string name)
        {
            var p = FindFirstObjectByType<MateoPlayerController>(); var cam = p ? p.PlayerCamera : null; if (!cam) return;
            var tl = new GameObject("luz_test"); tl.transform.SetParent(cam.transform, false); tl.transform.localPosition = new Vector3(0.2f, -0.2f, 0.3f);
            var l = tl.AddComponent<Light>(); l.type = LightType.Point; l.intensity = 2.2f; l.range = 6f;
            var rt = new RenderTexture(1280, 720, 24); var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes($"Logs/pn_{name}.png", tex.EncodeToPNG());
            cam.targetTexture = prev; RenderTexture.active = null; Destroy(rt); Destroy(tex); Destroy(tl);
        }

        private static void Aim(MateoPlayerController p) { typeof(MateoPlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(p, 42f); }

        // se coloca a Mateo en «from», mirando a «target», con la cabeza inclinada hacia abajo
        private IEnumerator Face(MateoPlayerController p, Vector3 from, Vector3 target, float pitch)
        {
            Vector3 d = target - from; d.y = 0f;
            p.Teleport(from, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            yield return new WaitForSeconds(0.5f);
            typeof(MateoPlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(p, pitch);
            yield return null; yield return null;
        }

        private static int OnLights(Transform root) { int c = 0; foreach (var l in root.GetComponentsInChildren<Light>()) if (l.enabled) c++; return c; }

        private IEnumerator Start()
        {
            t0 = Time.realtimeSinceStartup;
            string mode = File.ReadAllText(Flag).Trim(); if (mode.Length == 0) mode = "all";
            kb = InputSystem.GetDevice<Keyboard>() ?? InputSystem.AddDevice<Keyboard>();
            int savedNight = PlayerPrefs.GetInt("TOB.save.night", 0), savedHas = PlayerPrefs.GetInt("TOB.save.has", 0);
            string savedDate = PlayerPrefs.GetString("TOB.save.date", "");
            W("modo " + mode + $" (guardado previo: noche {savedNight}, has {savedHas})");
            yield return new WaitForSeconds(3f);
            var night = TOBNight.Instance;
            Check("el director de la noche existe y corre", night && TOBNight.Running);
            if (!night) { Finish(savedNight, savedHas, savedDate); yield break; }
            var player = FindFirstObjectByType<MateoPlayerController>();
            Check($"noche {TOBSave.Night}: {night.Rounds.Count} rondas, límite de faltas {night.FaultLimit}", night.Rounds.Count >= 5);
            Check($"salud mental casi 100 al empezar ({TOBSanity.Value:F1})", TOBSanity.Value > 90f);
            if (TOBGuardPost.Active) { yield return Hold(Key.Q, 0.2f); yield return new WaitForSeconds(4f); }
            Check("Mateo se levanta de la silla", !TOBGuardPost.Active);
            Check("las criaturas del hospital están apagadas (solo sorpresas)", FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None).Count(m => !m.name.StartsWith("Mousntro2")) == 0);
            W("rondas: " + string.Join(" | ", night.Rounds.Select(r => $"{r.key}@{r.openAt:F0}-{r.closeAt:F0}")));

            if (mode == "all")
            {
                var r0 = night.Rounds[0];
                night.DebugSetElapsed(r0.openAt + 1f);
                yield return new WaitForSeconds(0.5f);
                Check("la ronda 1 está abierta", r0.IsOpen(night.Elapsed));
                player.Teleport(r0.post.position + new Vector3(1.1f, 0.05f, 0f), 270f);
                yield return new WaitForSeconds(0.6f);
                for (int i = 0; i < 6; i++) { Aim(player); yield return null; }
                Snap("poste");
                { bool h = Physics.Raycast(player.PlayerCamera.transform.position, player.PlayerCamera.transform.forward, out RaycastHit rh, 2.4f, ~0, QueryTriggerInteraction.Ignore); { var cc = r0.post.GetComponent<Collider>(); W($"poste activo={r0.post.gameObject.activeInHierarchy} collider={(cc ? cc.GetType().Name + " enabled=" + cc.enabled + " trigger=" + cc.isTrigger + " centro=" + cc.bounds.center.ToString("F2") : "NINGUNO")} camara={player.PlayerCamera.transform.position:F2} mira={player.PlayerCamera.transform.forward:F2} interactable={r0.it} holdSeconds={r0.it.holdSeconds}"); }
                W($"rayo: {(h ? rh.collider.name + " a " + rh.distance.ToString("F2") : "nada")}; jugador {player.transform.position:F1}; poste {r0.post.position:F1}"); }
                W("aviso en pantalla: «" + TOBInteractor.Prompt + "»");
                Check("el aviso pide mantener E", TOBInteractor.Prompt.Contains("E"));
                // se suelta antes de tiempo: no cuenta
                for (int i = 0; i < 3; i++) Aim(player);
                yield return Hold(Key.E, 1.0f);
                Check("soltar E a medias no marca la ronda", !r0.done);
                for (int i = 0; i < 3; i++) { Aim(player); yield return null; }
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.E));
                float nextLog = 0f; for (float t = 0f; t < 3.2f; t += Time.deltaTime) { Aim(player); TOBInteractor.TestHoldE = true; if (t >= nextLog) { nextLog += 0.5f; W($"  mantiene E: t={t:F1} barra={TOBInteractor.HoldProgress:F2} progreso={r0.it.Progress:F2} E={Keyboard.current.eKey.isPressed} (kb={kb.eKey.isPressed}, mismo={Keyboard.current == kb}) aviso=«{TOBInteractor.Prompt}» hecho={r0.done}"); } yield return null; }
                TOBInteractor.TestHoldE = false; yield return null;
                Check("mantener E marca la ronda", r0.done);

                // sustos y voz de Mateo
                float s0 = TOBSanity.Value;
                TOBNight.OnScare("cara");
                Check("un susto grande baja la salud mental", TOBSanity.Value < s0 - 5f);
                for (int i = 0; i < 8 && TOBMateoVoice.LastClip == ""; i++) yield return new WaitForSeconds(0.25f);
                W("Mateo dijo: " + TOBMateoVoice.LastClip);
                Check("Mateo reacciona con su voz", TOBMateoVoice.LastClip.StartsWith("mateo_"));
                Check("existe el audio de esa frase", Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + TOBMateoVoice.LastClip));

                // faltas hasta el despido
                for (int i = 1; i < night.Rounds.Count && !night.over; i++) { night.DebugSetElapsed(night.Rounds[i].closeAt + 0.2f); yield return new WaitForSeconds(0.3f); }
                Check($"faltas acumuladas = {night.Faults}", night.Faults >= 1);
                for (int i = 0; i < 20 && !night.over; i++) yield return new WaitForSeconds(0.5f);
                Check("al llegar al límite, despido", night.Ending == "fired");
                yield return new WaitForSeconds(7f);
                Check("pantalla de final activa", UI.TOBPlayerDeath.Active);
            }
            else if (mode == "collapse")
            {
                TOBSanity.Set(1f);
                TOBNight.OnScare("cara");
                yield return new WaitForSeconds(1f);
                Check("salud mental a cero → colapso", night.Ending == "collapse");
                yield return new WaitForSeconds(5f);
                Check("pantalla de colapso activa", UI.TOBPlayerDeath.Active && UI.TOBPlayerDeath.MenuShown);
                Snap("colapso");
            }
            else if (mode == "dawn")
            {
                PlayerPrefs.SetInt("TOB.save.night", TOBSave.Night); int before = PlayerPrefs.GetInt("TOB.save.night");
                for (int i = 0; i < night.Rounds.Count; i++) { night.DebugMark(i); yield return null; }
                night.DebugSetElapsed(TOBNight.NightSeconds + 0.5f);
                yield return new WaitForSeconds(2f);
                Check("amanecer", night.Ending == "dawn");
                Check($"se guardó la noche siguiente ({before} → {PlayerPrefs.GetInt("TOB.save.night")})", PlayerPrefs.GetInt("TOB.save.night") == before + 1);
                W("mensaje de la clínica: " + night.LastDawn);
            }
            else if (mode == "hunt")
            {
                night.EventsEnabled = false;
                var ks = FindObjectsByType<TOBKnockable>(FindObjectsSortMode.None);
                Check($"hay objetos que las criaturas pueden tirar ({ks.Length})", ks.Length >= 5);
                var cart = ks.Where(k => k.name.StartsWith("Atrezo_carr")).OrderBy(k => Mathf.Abs(k.transform.position.y - 0.05f)).ThenBy(k => Vector3.Distance(k.transform.position, player.transform.position)).First();
                Vector3 p0 = cart.transform.position;
                var mon = FindObjectsByType<TOBMonsterAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(m => !m.name.StartsWith("Mousntro2") && !m.gameObject.activeSelf);
                mon.gameObject.SetActive(true);
                var ag = mon.GetComponent<UnityEngine.AI.NavMeshAgent>();
                Vector3 near = p0 + Vector3.right * 1.1f; if (UnityEngine.AI.NavMesh.SamplePosition(near, out var nh, 1.5f, UnityEngine.AI.NavMesh.AllAreas)) near = nh.position;
                if (ag) ag.Warp(near); else mon.transform.position = near;
                player.Teleport(near + Vector3.right * 6f, 90f);
                yield return new WaitForSeconds(2.5f);
                float moved = Vector3.Distance(cart.transform.position, p0);
                W($"{cart.name}: se movió {moved:F2} m; golpes totales {TOBKnockable.Knocked}");
                Check("la criatura tira el objeto al pasar", cart.Moved && TOBKnockable.Knocked >= 1);
                Check("el objeto cambió de sitio", moved > 0.25f);
                yield return new WaitForSeconds(4f);
                var rb = cart.GetComponent<Rigidbody>();
                Check("pasados unos segundos el objeto se congela (no gasta física)", rb.isKinematic);
                // cacería real: el director manda a una criatura y se retira sola
                mon.gameObject.SetActive(false);
                night.StartHunt(player.transform.position);
                Check("StartHunt despierta a una criatura", night.ActiveHunters == 1);
            }
            else if (mode == "nights")
            {
                int[] rounds = { 6, 7, 8, 9, 10 }, limits = { 3, 3, 2, 2, 1 }, events = { 3, 5, 8, 9, 13 };
                for (int N = 2; N <= 5; N++)
                {
                    PlayerPrefs.SetInt("TOB.save.night", N);
                    UnityEngine.SceneManagement.SceneManager.LoadScene(TOBSave.GameScene);
                    yield return new WaitForSeconds(5f);
                    var nn = TOBNight.Instance;
                    Check($"noche {N}: el director existe", nn != null);
                    if (!nn) continue;
                    var pl = FindFirstObjectByType<MateoPlayerController>();
                    W($"noche {N}: rondas {nn.Rounds.Count}, límite {nn.FaultLimit}, eventos programados {nn.PendingEvents}, peso {TOBNight.Multiplier}");
                    Check($"noche {N}: {rounds[N - 1]} rondas", nn.Rounds.Count == rounds[N - 1]);
                    Check($"noche {N}: límite de faltas {limits[N - 1]}", nn.FaultLimit == limits[N - 1]);
                    Check($"noche {N}: {events[N - 1]} eventos programados", nn.PendingEvents == events[N - 1]);
                    nn.EventsEnabled = false;
                    if (TOBGuardPost.Active) { yield return Hold(Key.Q, 0.2f); yield return new WaitForSeconds(3f); }
                    // se disparan todos los tipos de evento y el juego sigue vivo
                    nn.Fire("alarma"); yield return new WaitForSeconds(0.5f);
                    Check($"noche {N}: suena la alarma", TOBCarAlarm.Ringing != null);
                    TOBCarAlarm.Ringing?.TurnOff(); TOBKeys.Give("auto"); TOBCarAlarm.Ringing?.TurnOff();
                    nn.Fire("apagon"); yield return new WaitForSeconds(1f);
                    Check($"noche {N}: apagón", !TOBPower.Online);
                    TOBPower.Restore(); yield return new WaitForSeconds(11f);
                    Check($"noche {N}: vuelve la luz", TOBPower.Online);
                    nn.Fire("caceria"); yield return new WaitForSeconds(1f);
                    Check($"noche {N}: cacería activa", nn.ActiveHunters >= 1);
                    float s0 = TOBSanity.Value; TOBNight.OnScare("cara");
                    Check($"noche {N}: el susto pesa {TOBNight.Multiplier}x ({s0:F0} → {TOBSanity.Value:F0})", s0 - TOBSanity.Value >= 8f * TOBNight.Multiplier - 0.5f);
                }
                if (TOBNight.Instance) { TOBNight.Instance.DebugSetElapsed(TOBNight.Instance.Rounds[0].closeAt + 0.2f); yield return new WaitForSeconds(1f); Check($"noche 5: con límite 1, una falta despide ({TOBNight.Instance.Ending})", TOBNight.Instance.Ending == "fired"); }
            }
            else if (mode == "doors")
            {
                night.EventsEnabled = false;
                if (TOBGuardPost.Active) { yield return Hold(Key.Q, 0.2f); yield return new WaitForSeconds(3f); }
                var all = TOBDoor.All.Where(d => d && !d.isLocker).ToList();
                var dbl = all.Where(d => d.name.EndsWith("_0") || d.name.EndsWith("_1")).ToList();
                W($"puertas: {all.Count}; hojas dobles (_0/_1): {dbl.Count}");
                foreach (var d in all.Take(400)) W($"  {d.name} pos={d.transform.position:F1} largo={d.LeafLength:F2} abierta={d.IsOpen}");
                var picks = dbl.Take(3).Concat(all.Where(d => !dbl.Contains(d)).Skip(10).Take(3)).ToList();
                int n = 0;
                foreach (var d in picks)
                {
                    Vector3 pos = d.transform.position; Vector3 dir = d.LeafDirClosed;
                    Vector3 fwd = Vector3.Cross(Vector3.up, dir).normalized;
                    Vector3 from = pos + dir * (d.LeafLength * 0.5f) + fwd * 2.2f;
                    if (UnityEngine.AI.NavMesh.SamplePosition(from, out var nh, 1.2f, UnityEngine.AI.NavMesh.AllAreas)) from = nh.position;
                    yield return Face(player, from, pos + dir * (d.LeafLength * 0.5f) + Vector3.up * 1.2f, 8f);
                    yield return new WaitForSeconds(0.4f);
                    Snap($"puerta_{n++}_{d.name}");
                    W($"foto {d.name}");
                }
            }
            else if (mode == "storm")
            {
                night.EventsEnabled = false;
                var st = TOBStorm.Instance; Check("existe el sistema de tormenta", st != null);
                if (TOBGuardPost.Active) { yield return Hold(Key.Q, 0.2f); yield return new WaitForSeconds(3f); }
                float[] pts = { 0.10f, 0.45f, 0.75f, 0.97f }; float[] r = new float[4];
                for (int i = 0; i < 4; i++) { night.DebugSetElapsed(pts[i] * TOBNight.NightSeconds); st.DebugSnap(); yield return new WaitForSeconds(0.4f); r[i] = TOBStorm.Rain; W($"  a las {pts[i] * 100:F0}% de la noche: lluvia {r[i]:F2}, tormenta {TOBStorm.StormLevel:F2}"); }
                Check("al empezar la noche no llueve", r[0] < 0.02f);
                Check("a media noche llueve (llovizna)", r[1] > 0.1f && r[1] < 0.8f);
                Check("al final cae la tormenta", r[3] > 0.8f && r[3] >= r[2]);
                // lluvia afuera y adentro
                player.Teleport(new Vector3(-25f, 0.05f, 22f), 180f); yield return new WaitForSeconds(2.5f);
                var ps = GameObject.Find("TOB_Lluvia").GetComponent<ParticleSystem>();
                W($"afuera: gotas {ps.particleCount}, sonando={ps.isPlaying}");
                Check("afuera se ven gotas de lluvia", ps.isPlaying && ps.particleCount > 200);
                Snap("lluvia_exterior");
                player.Teleport(new Vector3(-25f, 0.05f, -8f), 180f); yield return new WaitForSeconds(3f);
                W($"adentro: gotas {ps.particleCount}");
                Check("adentro no cae lluvia", ps.particleCount < 30);
                // relámpago con trueno
                int s0 = TOBStorm.Strikes; float t0t = TOBStorm.LastThunderAt;
                st.Strike(true); yield return new WaitForSeconds(0.03f);
                Check("el relámpago ilumina", TOBStorm.Flash > 0.1f);
                Snap("relampago");
                yield return new WaitForSeconds(2.5f);
                Check("suena el trueno", TOBStorm.LastThunderAt > t0t);
                // colgado que aparece con el relámpago
                var colg = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "TOB_Colgado").ToList();
                Check($"hay cuerpos colgados guardados ({colg.Count}) y ninguno visible", colg.Count >= 4 && colg.All(t => !t.gameObject.activeSelf));
                var body = colg.Where(t => Mathf.Abs(t.position.y - 0.45f) < 1f).OrderBy(t => t.position.x).First();
                float cz = Mathf.Abs(body.position.z + 10f) < Mathf.Abs(body.position.z + 26f) ? -10f : -26f;
                Vector3 from = new Vector3(body.position.x + 7f, 0.05f, cz);
                yield return Face(player, from, body.position + Vector3.up * 1.2f, 0f);
                yield return new WaitForSeconds(0.5f);
                st.Strike(true); yield return new WaitForSeconds(0.2f);
                bool shown = body.gameObject.activeSelf; Snap("colgado_relampago");
                W($"colgado visible durante el relámpago: {shown} (apariciones {TOBStorm.Reveals})");
                Check("con el relámpago aparece un colgado", shown || TOBStorm.Reveals >= 1);
                yield return new WaitForSeconds(1.5f);
                Check("después del destello desaparece", colg.All(t => !t.gameObject.activeSelf));
            }
            else if (mode == "fachada")
            {
                night.EventsEnabled = false;
                if (TOBGuardPost.Active) { yield return Hold(Key.Q, 0.2f); yield return new WaitForSeconds(3f); }
                var sun = new GameObject("sol_test").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.4f; sun.color = new Color(0.85f, 0.9f, 1f); sun.transform.rotation = Quaternion.Euler(35f, -20f, 0f); sun.shadows = LightShadows.None;
                (Vector3 from, Vector3 look, string tag)[] views =
                {
                    (new Vector3(-25f, 0.05f, 24f), new Vector3(-25f, 6f, 0f), "frente"),
                    (new Vector3(-8f, 0.05f, 14f), new Vector3(-30f, 5f, 0f), "esquina"),
                    (new Vector3(-25f, 0.05f, 9f), new Vector3(-40f, 7f, 0f), "cerca"),
                };
                foreach (var v in views)
                {
                    yield return Face(player, v.from, new Vector3(v.look.x, v.from.y, v.look.z), -12f);
                    yield return new WaitForSeconds(0.6f);
                    var cam = player.PlayerCamera;
                    if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 80f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var r = hit.collider.GetComponentInChildren<Renderer>() ?? hit.collider.GetComponentInParent<Renderer>();
                        string mats = r ? string.Join(", ", r.sharedMaterials.Select(m => m ? $"{m.name}[{m.shader.name}] base={(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "sin textura")} color={(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")}" : "null")) : "sin renderer";
                        W($"{v.tag}: golpea {hit.collider.transform.parent?.name}/{hit.collider.name} a {hit.distance:F1} m -> {mats}");
                    }
                    Snap("fachada_" + v.tag);
                }
                Destroy(sun.gameObject);
            }
            else if (mode == "libreta")
            {
                night.EventsEnabled = false;
                if (TOBGuardPost.Active) { yield return Hold(Key.Q, 0.2f); yield return new WaitForSeconds(3f); }
                var eq = player.GetComponent<MateoEquipment>();
                yield return new WaitForSeconds(8f);                                     // pasa el aviso automático del inicio
                Check("la lista no se queda tapando la pantalla", !night.BookOpen && !night.ShowHud);
                night.ToggleBook(); yield return new WaitForSeconds(0.4f);                // lo mismo que mantener Tab
                Check("manteniendo Tab se ve la libreta", night.BookOpen);
                night.DebugSetElapsed(night.Rounds[0].openAt + 5f); yield return new WaitForSeconds(0.5f);
                foreach (var q in night.Rounds.Take(3)) W($"  {q.Name}: {night.Where(q)}");
                Check("cada ronda dice dónde queda y a cuántos metros", night.Where(night.Rounds[0]).Contains(" m"));
                Snap("libreta_tab");
                night.ToggleBook(); yield return new WaitForSeconds(0.3f);
                Check("al soltar Tab la libreta desaparece", !night.BookOpen);
                Check("la ronda activa tiene baliza", night.Rounds[0].beam != null && night.Rounds[0].beam.activeSelf);
                var por = night.Rounds.First(r => r.key == "porton");
                night.DebugSetElapsed(por.openAt + 5f); yield return new WaitForSeconds(0.4f);
                yield return Face(player, por.post.position + new Vector3(0f, 0.05f, -9f), por.post.position + Vector3.up * 6f, -14f);
                yield return new WaitForSeconds(0.5f);
                Snap("baliza_lejos");
                night.ToggleBook(); yield return new WaitForSeconds(0.4f); Snap("libreta_directiones"); night.ToggleBook();
            }
            else if (mode == "mundo")
            {
                night.EventsEnabled = false;
                var lim = GameObject.Find("TOB_Limites"); Check("existen los límites del mapa", lim != null);
                if (TOBGuardPost.Active) { yield return Hold(Key.Q, 0.2f); yield return new WaitForSeconds(3f); }
                var cc = player.GetComponent<CharacterController>();
                var starts = new List<(string tag, Vector3 pos)> { ("el portón", night.Rounds.First(r => r.key == "porton").post.position), ("el bosque", new Vector3(-70f, 0.1f, 14f)), ("detrás del hospital", new Vector3(-25f, 0.1f, -60f)) };
                foreach (var (tag, sp) in starts)
                {
                    int bad = 0; float worst = 99f;
                    for (int d = 0; d < 12; d++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, d * 30f, 0f) * Vector3.forward;
                        Vector3 start = sp; if (Physics.Raycast(sp + Vector3.up * 30f, Vector3.down, out RaycastHit gh, 80f, ~0, QueryTriggerInteraction.Ignore)) start = gh.point + Vector3.up * 0.1f;
                        player.Teleport(start, 0f); yield return null; yield return null;
                        float minY = 99f;
                        for (int i = 0; i < 450; i++) { cc.Move(dir * 0.8f + Vector3.down * 0.05f); if ((i & 3) == 0) yield return null; minY = Mathf.Min(minY, player.transform.position.y); if (player.transform.position.y < -8f) break; }
                        worst = Mathf.Min(worst, minY); if (minY < -3f) bad++;
                    }
                    W($"desde {tag}: 12 direcciones caminando 360 m: caídas {bad}, altura mínima {worst:F1}");
                    Check($"desde {tag} no se puede caer al vacío en ninguna dirección", bad == 0);
                }
                // y la red de seguridad: si cae, vuelve al último sitio firme
                var por = night.Rounds.First(r => r.key == "porton");
                player.Teleport(por.post.position + Vector3.up * 0.1f, 0f); yield return new WaitForSeconds(1.2f);
                W($"antes de caer: sitio firme guardado {night.HasSafe} en {night.LastSafe:F1}, grounded={cc.isGrounded}"); player.Teleport(player.transform.position + Vector3.down * 40f, 0f); yield return new WaitForSeconds(1.5f);
                W($"tras caer 40 m: y = {player.transform.position.y:F1}; sitio firme guardado: {night.HasSafe} en {night.LastSafe:F1}");
                Check("si cae al vacío, la red de seguridad lo devuelve", player.transform.position.y > -4f);
            }
            else if (mode == "power")
            {
                night.EventsEnabled = false;
                var gear = TOBPowerGear.Instance; var gen = GameObject.Find("TOB_Generador"); var lever = GameObject.Find("TOB_Palanca");
                Check("generador y palanca existen y están conectados", gear && gen && lever);
                int mine0 = OnLights(player.transform);
                int en0 = 0; foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.type != LightType.Directional && !l.transform.IsChildOf(player.transform)) en0++;
                int total = TOBPower.Instance ? TOBPower.Instance.LightsTotal : 0;
                Snap("energia_antes");
                night.Fire("apagon");
                yield return new WaitForSeconds(1.5f);
                Check("el apagón deja el hospital sin energía", !TOBPower.Online);
                int off = 0; foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (!l.enabled && !l.transform.IsChildOf(player.transform)) off++;
                W($"luces apagadas: {off} (guardadas: {TOBPower.Instance.LightsTotal})");
                Check("hay más de 20 luces apagadas", off > 20);
                Check("las luces de Mateo siguen igual", OnLights(player.transform) == mine0);
                Snap("energia_apagon");
                // generador sin palanca
                Vector3 gp = gen.transform.position, lp = lever.transform.position;
                Vector3 dir = lp - gp; dir.y = 0f; dir.Normalize();
                var gcol = gen.GetComponent<BoxCollider>();
                float half = (Mathf.Abs(dir.z) > Mathf.Abs(dir.x) ? gcol.size.z : gcol.size.x) * 0.5f; Vector3 stand = gp + dir * (half + 0.9f); stand.y = gp.y + 0.05f;
                yield return Face(player, stand, gcol.bounds.center, 36f);
                for (int i = 0; i < 4; i++) yield return null;
                { int leak = 0; foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.type != LightType.Directional && !l.transform.IsChildOf(player.transform)) leak++; W($"luces encendidas en pleno apagón tras moverse: {leak}"); foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.type != LightType.Directional && !l.transform.IsChildOf(player.transform)) W("   encendida: " + (l.transform.parent ? l.transform.parent.name + "/" : "") + l.name + " tipo=" + l.type + " intens=" + l.intensity.ToString("F1") + " flicker=" + (l.GetComponent<TOBLightFlicker>() != null)); Check("el culling del mapa no reenciende luces en el apagón", leak == 0); }
                W("generador sin palanca: «" + TOBInteractor.Prompt + "»");
                Check("pide subir la palanca primero", TOBInteractor.Prompt.Contains("palanca") || TOBInteractor.Prompt.ToLower().Contains("lever"));
                // palanca
                Vector3 lf = lever.transform.forward;
                yield return Face(player, lp + lf * 1.0f, lp, 48f);
                for (int i = 0; i < 4; i++) yield return null;
                W("palanca: «" + TOBInteractor.Prompt + "»");
                Check("la palanca se puede subir con E", TOBInteractor.Prompt.Contains("E"));
                yield return Hold(Key.E, 0.25f);
                if (!TOBPowerGear.LeverUp) { W("  (el teclado virtual no llegó; se usa el mismo manejador de E)"); lever.GetComponent<TOBInteractable>().use?.Invoke(player); }
                yield return new WaitForSeconds(0.9f);
                Check("la palanca queda arriba", TOBPowerGear.LeverUp);
                // arrancar: mantener E 12 s
                yield return Face(player, stand, gcol.bounds.center, 36f);
                for (int i = 0; i < 4; i++) yield return null;
                W("generador con palanca: «" + TOBInteractor.Prompt + "»");
                Check("pide mantener E para arrancar", TOBInteractor.Prompt.Contains("Mantén") || TOBInteractor.Prompt.Contains("Hold"));
                float t0h = Time.time, nl = 0f; int noises = 0;
                System.Action<Vector3, float, string> onN = (pos, r, src) => { if (src == "generador") noises++; }; TOBNoise.Emitted += onN;
                while (Time.time - t0h < 6f) { TOBInteractor.TestHoldE = true; if (Time.time - t0h >= nl) { nl += 2f; W($"  arrancando: barra={TOBInteractor.HoldProgress:F2} progreso={TOBPowerGear.Progress:F2}"); } yield return null; }
                TOBInteractor.TestHoldE = false; yield return null; yield return null;
                Check("soltar a medias apaga el motor y reinicia la barra", TOBPowerGear.Progress == 0f && !TOBPower.Online);
                for (int i = 0; i < 3; i++) yield return null;
                t0h = Time.time; nl = 0f;
                while (Time.time - t0h < 14f && !TOBPower.Online && TOBInteractor.HoldProgress >= 0f) { TOBInteractor.TestHoldE = true; if (Time.time - t0h >= nl) { nl += 3f; W($"  arrancando 2: barra={TOBInteractor.HoldProgress:F2}"); } yield return null; if (Time.time - t0h > 12.6f) break; }
                TOBInteractor.TestHoldE = false; TOBNoise.Emitted -= onN;
                yield return new WaitForSeconds(9f);
                W($"ruidos del generador: {noises}");
                Check("el generador hace ruido (se oye lejos)", noises >= 2);
                Check("al terminar vuelve la energía", TOBPower.Online);
                int en1 = 0; foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.type != LightType.Directional && !l.transform.IsChildOf(player.transform)) en1++;
                W($"luces del hospital encendidas: antes {en0}, ahora {en1}");
                Check("vuelven las luces que estaban encendidas (las lejanas las apaga el culling del mapa)", en1 >= en0 - 1 && en1 > 0);
                Snap("energia_despues");
            }
            else if (mode == "alarm")
            {
                night.EventsEnabled = false;
                var car = FindFirstObjectByType<TOBCarAlarm>(); var keys = GameObject.Find("TOB_Llaves_Auto");
                Check("hay autos con alarma y llaves en la garita", car && keys);
                if (!car || !keys) { Finish(savedNight, savedHas, savedDate); yield break; }
                bool expired = false; TOBCarAlarm.Expired += _ => expired = true;
                int noises = 0; TOBNoise.Emitted += (pos, r, src) => { if (src == "alarma") noises++; };
                car.Trigger(); AlarmsHack(night);
                yield return new WaitForSeconds(0.5f);
                Check("la alarma suena", TOBCarAlarm.Ringing == car);
                Vector3 side = car.transform.position + car.transform.right * 3.0f;
                yield return Face(player, side, car.transform.position, 25f);
                for (int i = 0; i < 4; i++) yield return null;
                W("sin llaves: «" + TOBInteractor.Prompt + "»");
                Check("sin llaves avisa que están en la garita", TOBInteractor.Prompt.Contains("llaves") || TOBInteractor.Prompt.Contains("keys"));
                Snap("alarma_auto");
                // llaves
                Vector3 kp = keys.transform.position;
                var gpost = FindFirstObjectByType<TOBGuardPost>(); Vector3 kfrom = gpost.standPoint.position;
                float dist = Vector2.Distance(new Vector2(kfrom.x, kfrom.z), new Vector2(kp.x, kp.z));
                float kpitch = Mathf.Atan2(1.7f - (kp.y - kfrom.y), Mathf.Max(0.3f, dist)) * Mathf.Rad2Deg;
                W($"llaves a {dist:F2} m del punto donde se levanta Mateo, cabeza inclinada {kpitch:F0}°");
                yield return Face(player, kfrom, kp, kpitch);
                for (int i = 0; i < 4; i++) yield return null;
                W("llaves: «" + TOBInteractor.Prompt + "»");
                yield return Hold(Key.E, 0.25f);
                if (!TOBKeys.Has("auto")) { W("  (el teclado virtual no llegó o el rayo no dio; se usa el mismo manejador de E)"); keys.GetComponent<TOBInteractable>().use?.Invoke(player); }
                Check("coger las llaves", TOBKeys.Has("auto"));
                yield return Face(player, side, car.transform.position, 25f);
                for (int i = 0; i < 4; i++) yield return null;
                W("con llaves: «" + TOBInteractor.Prompt + "»");
                Check("con llaves pide mantener E", TOBInteractor.Prompt.Contains("Mantén") || TOBInteractor.Prompt.Contains("Hold"));
                float th = Time.time; while (Time.time - th < 2.2f) { TOBInteractor.TestHoldE = true; yield return null; }
                TOBInteractor.TestHoldE = false; yield return null;
                Check("mantener E apaga la alarma", TOBCarAlarm.Ringing == null);
                Check("mientras sonó, hizo ruido", noises >= 1);
                // sin apagar: a los 25 s sale la cacería
                car.Trigger();
                yield return new WaitForSeconds(27f);
                Check("pasados 25 s sin apagarla, se dispara Expired", expired);
                yield return new WaitForSeconds(1f);
                Check("una criatura sale a investigar", night.ActiveHunters > 0);
            }
            Finish(savedNight, savedHas, savedDate);
        }

        private static void AlarmsHack(TOBNight n) { }

        private void Finish(int night, int has, string date)
        {
            if (night == 0) { PlayerPrefs.DeleteKey("TOB.save.night"); } else PlayerPrefs.SetInt("TOB.save.night", night);
            PlayerPrefs.SetInt("TOB.save.has", has); if (has == 0) PlayerPrefs.DeleteKey("TOB.save.has");
            if (date.Length == 0) PlayerPrefs.DeleteKey("TOB.save.date"); else PlayerPrefs.SetString("TOB.save.date", date);
            PlayerPrefs.Save();
            W($"FIN: {fails} fallos; guardado restaurado (noche {night}, has {has})");
            File.Delete(Flag);
            UnityEditor.EditorApplication.isPlaying = false;
        }
    }
}
#endif
