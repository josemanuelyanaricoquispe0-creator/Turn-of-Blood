#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace TurnOfBlood
{
    /// <summary>
    /// Prueba "jugada" (solo editor): usa un teclado virtual para pulsar E de verdad, comprueba el aviso del interactor en TODAS
    /// las puertas, entra y sale de armarios y mira qué hace el monstruo con el jugador escondido. Se activa con Logs/tob_test2.flag.
    /// Informe: Logs/PlayTest2.txt, capturas: Logs/p2_*.png
    /// </summary>
    public sealed class TOBPlayTest2 : MonoBehaviour
    {
        private const string Flag = "Logs/tob_test2.flag";
        private readonly StringBuilder log = new();
        private MateoPlayerController player;
        private Keyboard kb;
        private float t0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!File.Exists(Flag) || FindFirstObjectByType<TOBPlayTest2>()) return;
            var g = new GameObject("TOB_PlayTest2"); DontDestroyOnLoad(g); g.AddComponent<TOBPlayTest2>();
        }

        private void W(string s) { log.AppendLine($"[{Time.realtimeSinceStartup - t0:F1}s] {s}"); File.WriteAllText("Logs/PlayTest2.txt", log.ToString()); }

        private void Snap(string name, bool light = true)
        {
            var cam = player.PlayerCamera; if (!cam) return;
            GameObject tl = null;
            if (light) { tl = new GameObject("luz_test"); tl.transform.SetParent(cam.transform, false); tl.transform.localPosition = new Vector3(0.2f, -0.2f, 0.3f); var l = tl.AddComponent<Light>(); l.type = LightType.Point; l.intensity = 2.2f; l.range = 6f; l.color = new Color(0.9f, 0.95f, 1f); }
            TOBDamageFX.CaptureMode(cam); TOBDamageFX.Visible(false);
            var rt = new RenderTexture(1280, 720, 24); var prev = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes($"Logs/p2_{name}.png", tex.EncodeToPNG());
            cam.targetTexture = prev; RenderTexture.active = null; Destroy(rt); Destroy(tex);
            TOBDamageFX.CaptureModeOff(); TOBDamageFX.Visible(true); if (tl) Destroy(tl);
        }

        private IEnumerator Press(Key k, float hold = 0.12f)
        {
            InputSystem.QueueStateEvent(kb, new KeyboardState(k)); yield return new WaitForSeconds(hold);
            InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return null;
        }

        private string Mus()
        {
            string r = "";
            foreach (var a in player.GetComponents<AudioSource>()) if (a.clip && a.clip.name.StartsWith("Mus_")) r += $"{a.clip.name.Replace("Mus_", "").Replace("_Loop", "")}={a.volume:F2}({(a.isPlaying ? "suena" : "PARADA")}) ";
            return r.Trim();
        }

        private static string Voz(TOBMonsterAI m)
        {
            string r = "";
            foreach (var a in m.GetComponents<AudioSource>()) if (a.clip) r += $"{a.clip.name}={a.volume:F2}({(a.isPlaying ? "suena" : "PARADA")}) ";
            return r.Trim();
        }

        private IEnumerator Shots(string tag, float[] at)
        {
            float t0s = Time.time; int i = 0;
            foreach (var a in at)
            {
                while (Time.time - t0s < a) yield return null;
                yield return null;
                Snap($"anim_{tag}_{i++}", true);
                var it = player.GetComponent<TOBInteraccion>();
                var hand = player.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "mixamorig:RightHand");
                var mid = player.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "mixamorig:RightHandMiddle1");
                float best = 99f;
                if (mid) foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.name == "Pomo" || r.name == "Tirador" || r.name.Contains("Handle")) best = Mathf.Min(best, Vector3.Distance(r.bounds.center, mid.position));
                W($"  {tag} t={a:F1} activo={(it && it.Holding)} mano-pomo más cercano {best:F2} m");
            }
        }

        private IEnumerator Interacciones()
        {
            var it = TOBInteraccion.For(player);
            W($"ANIMACIONES cargadas={it.Ready}");
            var home = player.transform.position; float hy = player.Yaw;
            var post = TOBGuardPost.Instance;
            if (post)
            {
                post.OnSit(player); yield return Shots("sit", new[] { 1.0f, 2.2f, 3.6f });
                post.OnUseComputer(player); yield return Shots("teclea", new[] { 0.8f, 1.8f });
                yield return new WaitForSeconds(2f);
                post.Stand(); yield return Shots("levanta", new[] { 0.9f });
                yield return new WaitForSeconds(2f);
            }
            var door = TOBDoor.All.Where(d => !d.isLocker && !d.IsOpen && Mathf.Abs(d.transform.position.y) < 0.5f && d.name.StartsWith("Puerta_P00")).OrderBy(d => d.name).FirstOrDefault();
            if (door)
            {
                Vector3 knob = door.HandlePoint(door.transform.position + Vector3.right * 0.5f, out Vector3 push); push.y = 0f; push.Normalize();
                player.Teleport(knob - push * 0.9f + Vector3.down * (knob.y - door.transform.position.y - 0.05f), YawTo(push)); yield return new WaitForSeconds(0.4f);
                player.GetComponent<TOBInteractor>().TryUseDoor(door); yield return Shots("abrir", new[] { 0.4f, 0.8f, 1.3f, 1.9f });
                yield return new WaitForSeconds(1.2f);
                W($"  puerta {door.name} abierta={door.IsOpen}, jugador {player.transform.position:F2}, libre={!player.MoveLocked}");
                player.GetComponent<TOBInteractor>().TryUseDoor(door); yield return Shots("cerrar", new[] { 0.6f, 1.4f, 2.4f });
                yield return new WaitForSeconds(1.2f);
                W($"  tras cerrar: abierta={door.IsOpen}, libre={!player.MoveLocked}");
            }
            var sp = FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None).FirstOrDefault(x => x.name.Contains("_Extra") && Mathf.Abs(x.transform.position.y) < 0.5f);
            if (sp)
            {
                Vector3 o = sp.exitPoint.position - sp.inside.position; o.y = 0f; o.Normalize();
                player.Teleport(sp.exitPoint.position, YawTo(-o)); yield return new WaitForSeconds(0.4f);
                sp.Enter(player); yield return Shots("armario_entra", new[] { 0.7f, 1.8f, 2.9f, 3.9f });
                yield return new WaitForSeconds(5f);
                W($"  escondido={TOBHidingSpot.PlayerHidden}");
                Snap("anim_armario_dentro_0");
                sp.Exit(); yield return Shots("armario_sale", new[] { 0.9f, 2.4f, 3.8f });
                yield return new WaitForSeconds(4f);
                W($"  fuera: escondido={TOBHidingSpot.PlayerHidden}, libre={!player.MoveLocked}, jugador {player.transform.position:F2}");
            }
            player.Teleport(home, hy); yield return new WaitForSeconds(0.4f);
        }

        private static float YawTo(Vector3 dir) { dir.y = 0f; return Quaternion.LookRotation(dir.normalized).eulerAngles.y; }

        private IEnumerator Start()
        {
            t0 = Time.realtimeSinceStartup;
            yield return new WaitForSeconds(3f);
            player = FindFirstObjectByType<MateoPlayerController>();
            kb = InputSystem.AddDevice<Keyboard>("TOBTestKb");
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            W($"teclado virtual {(Keyboard.current == kb ? "activo" : "NO activo")}; jugador en {player.transform.position:F1}");
            TOBScareDirector.Enabled = false;
            yield return Ambient();
            yield return Terror();
            W($"MÚSICA al inicio: {Mus()}; director {(player.GetComponent<TOBMusicDirector>() ? "sí" : "NO")}");
            yield return Interacciones();
            if (File.Exists("Logs/tob_solo_anim.flag")) { W("FIN"); File.Delete(Flag); UnityEditor.EditorApplication.isPlaying = false; yield break; }
            yield return Doors();
            yield return Lockers();
            yield return HideVsMonster();
            W("FIN"); File.Delete(Flag); Application.Quit(0);
            UnityEditor.EditorApplication.isPlaying = false;
        }

        private IEnumerator Terror()
        {
            var home = player.transform.position; float hy = player.Yaw;
            var apartados = FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None).Where(m => m.enabled).ToList();
            foreach (var m in apartados) { m.enabled = false; var ag = m.GetComponent<NavMeshAgent>(); if (ag && ag.isOnNavMesh) ag.isStopped = true; }
            var views = new (string n, Vector3 p, Vector3 at)[]
            {
                ("recep_entrada", new Vector3(-25f, 0.05f, -1.0f), new Vector3(-25.5f, 1.1f, -8f)), ("recep_oeste", new Vector3(-26f, 0.05f, -2f), new Vector3(-33f, 0.8f, -5f)),
                ("recep_este", new Vector3(-24f, 0.05f, -2f), new Vector3(-17f, 0.8f, -5f)), ("recep_fondo", new Vector3(-25f, 0.05f, -8f), new Vector3(-25f, 1.4f, -1f)),
                ("garita_norte", new Vector3(-13.4f, 0.05f, 54.6f), new Vector3(-12.2f, 1.2f, 51.8f)), ("garita_oeste", new Vector3(-13.9f, 0.05f, 53.2f), new Vector3(-10.8f, 1.2f, 53.8f)),
                ("garita_este", new Vector3(-12.2f, 0.05f, 52.9f), new Vector3(-15.3f, 1.3f, 54.2f)), ("pasillo_P01", new Vector3(-6f, 3.72f, -10f), new Vector3(-30f, 4.9f, -10f)),
                ("pasillo_B01", new Vector3(-44f, -3.53f, -26f), new Vector3(-20f, -2.5f, -26f)),
            };
            foreach (var v in views)
            {
                player.Teleport(v.p, YawTo(v.at - v.p)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(v.at); Snap("ter_" + v.n);
            }
            var dir = player.GetComponent<TOBScareDirector>();
            if (!dir) { W("SUSTOS: sin director"); yield break; }
            TOBScareDirector.Enabled = true; dir.autoCycle = false;
            player.Teleport(new Vector3(-6f, 0.05f, -10f), 270f); yield return new WaitForSeconds(0.6f);
            foreach (var (n, snaps, wait) in new[] { ("cara", new[] { 1.25f, 1.75f }, 3f), ("parpadeo", new[] { 1.3f }, 3.5f), ("agarron", new[] { 0.7f, 1.55f, 2.15f, 2.75f }, 4.5f),
                         ("puerta", new[] { 0.65f, 1.35f }, 3.5f), ("apagon", new float[0], 14f), ("voz", new float[0], 3f), ("pasos", new float[0], 3f), ("luces", new float[0], 6f), ("golpes", new float[0], 3f) })
            {
                player.Teleport(new Vector3(-6f, 0.05f, -10f), 270f); yield return new WaitForSeconds(0.8f);
                bool ok = dir.Force(n); W($"SUSTO {n}: {(ok ? "ejecutado" : "no se pudo aquí")}");
                if (n == "voz") { yield return null; W($"  SUBTÍTULO es: «{TOBSubtitles.Current}»"); TurnOfBlood.UI.TOBLoc.Language = 1; yield return null; W($"  SUBTÍTULO en: «{TOBSubtitles.Current}»"); TurnOfBlood.UI.TOBLoc.Language = 0; }
                float spent = 0f; int k = 0;
                if (ok) foreach (var at in snaps) { yield return new WaitForSeconds(Mathf.Max(0f, at - spent)); spent = at; Snap($"ter_susto_{n}_{k++}", false); W($"  {n} t={at}: cámara {player.PlayerCamera.transform.position - player.transform.position:F2}, libre={!player.MoveLocked}"); }
                yield return new WaitForSeconds(wait);
                W($"  después de {n}: libre={!player.MoveLocked}, cámara a {player.PlayerCamera.transform.localPosition.y:F2} m, fov {player.PlayerCamera.fieldOfView:F0}, luces apagadas {FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(l => !l.enabled && l.name.StartsWith("TOB_Luz"))}");
            }
            var pd = TOBDoor.All.FirstOrDefault(x => !x.isLocker && !x.IsOpen && x.name.StartsWith("Puerta_P00_ME"));
            if (pd)
            {
                int abiertas = 0; System.Action<TOBDoor> cuenta = _ => abiertas++; TOBInteractor.DoorOpened += cuenta;
                Vector3 knob = pd.HandlePoint(pd.transform.position + Vector3.right * 0.5f, out Vector3 push); push.y = 0f; push.Normalize();
                Vector3 stand = knob - push * 0.9f; stand.y = pd.transform.position.y + 0.05f;
                player.Teleport(stand, YawTo(push)); yield return new WaitForSeconds(0.4f);
                player.GetComponent<TOBInteractor>().TryUseDoor(pd); yield return new WaitForSeconds(3f);
                W($"EVENTO puerta abierta por el jugador: {abiertas} vez, abierta={pd.IsOpen}"); TOBInteractor.DoorOpened -= cuenta;
            }
            // la garita: algo en la cámara y el teléfono
            var post = TOBGuardPost.Instance;
            if (post)
            {
                player.Teleport(new Vector3(-12.9f, 0.05f, 53.7f), 90f); yield return new WaitForSeconds(0.4f);
                post.OnSit(player); yield return new WaitForSeconds(6f);
                post.OnUseComputer(player); yield return new WaitForSeconds(4.5f);
                bool ok = dir.Force("monitor"); W($"SUSTO monitor: {(ok ? "ejecutado" : "no se pudo")}, cámara {(post.ViewingCamera ? post.ViewingCamera.name : "ninguna")}");
                if (ok)
                {
                    yield return new WaitForSeconds(0.5f);
                    var cc = post.ViewingCamera; var rt = new RenderTexture(640, 360, 24); cc.targetTexture = rt; cc.Render(); cc.targetTexture = null;
                    RenderTexture.active = rt; var tex = new Texture2D(640, 360, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes("Logs/p2_ter_susto_monitor.png", tex.EncodeToPNG());
                }
                yield return new WaitForSeconds(2f);
                W($"SUSTO telefono: {(dir.Force("telefono") ? "ejecutado" : "no se pudo")}");
                yield return new WaitForSeconds(24f);
                post.Stand(); yield return new WaitForSeconds(0.5f); post.Stand(); yield return new WaitForSeconds(4f);
                W($"  de pie: libre={!player.MoveLocked}, sentado={TOBGuardPost.Active}");
            }
            player.Teleport(new Vector3(-6f, 0.05f, -10f), 270f); dir.autoCycle = false;
            int sinLuz = FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(l => !l.enabled && l.name.StartsWith("TOB_Luz"));
            W($"tras los sustos: campo de visión {player.PlayerCamera.fieldOfView:F0}, luces de atrezo apagadas {sinLuz}, oscurecido del ambiente {TOBScareDirector.Duck:F2}");
            var d = TOBDoor.All.FirstOrDefault(x => !x.isLocker && !x.IsOpen && x.name.StartsWith("Puerta_P00"));
            if (d)
            {
                Vector3 knob = d.HandlePoint(d.transform.position + Vector3.right * 0.5f, out Vector3 push); push.y = 0f; push.Normalize();
                Vector3 stand = knob - push * 3.8f; stand.y = d.transform.position.y + 0.05f;
                d.Open(stand, 0.4f); player.Teleport(stand, YawTo(-push)); yield return new WaitForSeconds(15f);
                W($"PUERTA SOLA {d.name}: abierta={d.IsOpen} tras 15 s lejos; jugador a {Vector3.Distance(player.transform.position, d.transform.position):F1} m, libre={!player.MoveLocked}, escondido={TOBHidingSpot.PlayerHidden}, sentado={TOBGuardPost.Active}, monstruos={string.Join(",", FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None).Select(m => m.Current.ToString()))}");
            }
            TOBScareDirector.Enabled = false;
            player.Teleport(home, hy); yield return new WaitForSeconds(0.4f);
            foreach (var m in apartados) { m.enabled = true; var ag = m.GetComponent<NavMeshAgent>(); if (ag && ag.isOnNavMesh) ag.isStopped = false; }
        }

        // ------------------------------------------------------------ ambiente: capturas en varias salas y pasillos
        private IEnumerator Ambient()
        {
            var at = GameObject.Find("TOB_Atrezo");
            W($"AMBIENTE: atrezo {(at ? at.GetComponentsInChildren<BoxCollider>().Length : 0)} objetos; armarios {FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None).Length}; puertas {TOBDoor.All.Count(d => !d.isLocker)}; niebla interior {(FindFirstObjectByType<TOBIndoorFog>() ? "sí" : "no")}");
            var shots = new (string n, Vector3 p, float yaw)[]
            {
                ("hab_P01_SW1", new Vector3(-4f, 3.7f, -7.6f), 0f), ("pasillo_P00_CS", new Vector3(-6f, 0.05f, -10f), 270f), ("morgue_B01_TW1", new Vector3(-4f, -3.55f, -23.2f), 0f),
                ("uti_P02_SW1", new Vector3(-4f, 7.3f, -7.6f), 0f), ("archivo_P03_SW3", new Vector3(-19.6f, 10.9f, -7.6f), 0f), ("pasillo_P01_CN", new Vector3(-44f, 3.7f, -26f), 90f),
            };
            var home = player.transform.position; float hy = player.Yaw;
            foreach (var s in shots)
            {
                player.Teleport(s.p, s.yaw); yield return new WaitForSeconds(0.6f);
                Snap("amb_" + s.n);
            }
            int di = 0;
            foreach (var dn in new[] { "TOB_Cartel", "TOB_Salida", "TOB_Pintada", "TOB_Cuadro", "TOB_Escena", "TOB_TuboColgando" })
            {
                var o = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name == dn).OrderBy(x => Mathf.Abs(x.position.y - 1.5f)).FirstOrDefault();
                if (!o) { W($"  sin {dn}"); continue; }
                Vector3 n = dn == "TOB_Escena" ? new Vector3(-1f, 0f, 1f).normalized : dn == "TOB_TuboColgando" ? Vector3.right : -o.forward;
                Vector3 from = o.position + n * (dn == "TOB_Escena" ? 2.6f : 1.8f); from.y = Mathf.Floor((o.position.y + 0.5f) / 3.6f) * 3.6f + 0.08f;
                player.Teleport(from, YawTo(o.position - from)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(o.position + (dn == "TOB_Escena" ? Vector3.up * 0.4f : Vector3.zero));
                Snap($"deco_{di++}_{dn}");
            }
            player.Teleport(home, hy); yield return new WaitForSeconds(0.3f);
            var chairs = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name == "Atrezo_silla_ruedas").OrderBy(x => Mathf.Abs(x.position.y) + Mathf.Abs(x.position.z + 10f)).ToList();
            W($"SILLAS DE RUEDAS reales en la escena: {chairs.Count}");
            for (int i = 0; i < Mathf.Min(3, chairs.Count); i++)
            {
                var ch = chairs[i]; Vector3 from = ch.position + ch.forward * 1.7f; from.y = ch.position.y + 0.05f;
                player.Teleport(from, YawTo(ch.position - from)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(ch.position + Vector3.up * 0.45f);
                W($"  silla {i} en {ch.position:F1}, tamaño {(ch.GetComponentInChildren<Renderer>() ? ch.GetComponentInChildren<Renderer>().bounds.size.ToString("F2") : "-")}");
                Snap("silla_" + i);
            }
            foreach (var kindName in new[] { "Atrezo_camilla_limpia", "Atrezo_camilla_sangre" })
            {
                var list = FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(x => x.name == kindName).OrderBy(x => Mathf.Abs(x.position.y) + Mathf.Abs(x.position.z + 10f)).ToList();
                W($"{kindName}: {list.Count} en la escena");
                if (list.Count == 0) continue;
                var g = list[0]; Vector3 from = g.position + g.right * 2.0f; from.y = g.position.y + 0.05f;
                player.Teleport(from, YawTo(g.position - from)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(g.position + Vector3.up * 0.5f);
                Snap(kindName);
            }
            int idx = 0;
            foreach (var want in new[] { "asientos", "estanteria", "mesa_operaciones", "nevera_morgue", "cama", "frascos", "mostrador", "inodoro", "lavamanos", "archivador", "cuerpo_tapado", "maquina_bebidas",
                "escritorio", "mesa_autopsia", "lavadora", "generador", "cocina", "mesa_cafeteria", "sofa", "banera", "silla_electro", "esqueleto", "maniqui", "muneca", "jaula", "negatoscopio", "bebedero", "botiquin", "tuberias", "cama_revuelta" })
            {
                var g = FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Where(x => x.name == "Atrezo_" + want).OrderBy(x => Mathf.Abs(x.transform.position.y)).FirstOrDefault();
                if (!g) { W($"  sin {want}"); continue; }
                var tr = g.transform; var rr = tr.GetComponentInChildren<Renderer>(); Vector3 c = rr.bounds.center;
                Vector3 from = c + tr.forward * 2.0f; from.y = tr.position.y - (want == "lavamanos" ? 0.36f : 0f) + 0.05f;
                player.Teleport(from, YawTo(c - from)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(c);
                Snap($"obj_{idx++:00}_{want}");
            }
            // vista general de varias salas, desde la puerta hacia dentro
            var salas = new (string n, float x, float y, float door, float back)[]
            {
                ("P00_cons", 11.8f, 0f, 11.5f, 17.9f), ("P01_hab", 4.05f, 3.67f, 8.5f, 0.3f), ("P01_hab2", 11.8f, 3.67f, 8.5f, 0.3f), ("P02_quir", 38.2f, 7.27f, 11.5f, 17.9f),
                ("P02_uti", 4.05f, 7.27f, 8.5f, 0.3f), ("P03_ofi", 4.05f, 10.87f, 8.5f, 0.3f), ("P03_lab", 11.8f, 10.87f, 11.5f, 17.9f), ("B01_morgue", 4.05f, -3.55f, 24.5f, 18.1f),
                ("B01_lav", 30.4f, -3.55f, 8.5f, 0.3f), ("P00_espera", 38.2f, 0f, 27.5f, 35.7f), ("P00_cafe", 4.05f, 0f, 8.5f, 0.3f), ("P03_arch", 19.6f, 10.87f, 8.5f, 0.3f),
            };
            foreach (var r in salas)
            {
                float zd = -r.door, zb = -r.back, inward = Mathf.Sign(zb - zd);
                Vector3 from = new Vector3(-r.x + 2.6f, r.y + 0.08f, zd + inward * 0.8f), look = new Vector3(-r.x - 1.2f, r.y + 0.5f, zb - inward * 1.5f);
                player.Teleport(from, YawTo(look - from)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(look); Snap("sala_" + r.n);
            }
            // garita y un escondite vistos de cerca
            var views = new (string n, Vector3 from, Vector3 at)[]
            {
                ("garita_mesa", new Vector3(-11.9f, 0.05f, 53.1f), new Vector3(-11.8f, 0.95f, 54.7f)),
                ("garita_teclado", new Vector3(-11.8f, 0.05f, 53.95f), new Vector3(-11.8f, 0.77f, 54.55f)),
                ("garita_sala", new Vector3(-14.4f, 0.05f, 54.6f), new Vector3(-11.4f, 0.8f, 52.6f)),
            };
            foreach (var v in views)
            {
                player.Teleport(v.from, YawTo(v.at - v.from)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(v.at); Snap(v.n);
            }
            var lk = FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None).FirstOrDefault(x => x.name.Contains("_Extra") && Mathf.Abs(x.transform.position.y) < 0.5f);
            if (lk)
            {
                Vector3 f = lk.transform.forward, from = lk.transform.position + f * 1.5f + lk.transform.right * 0.6f; from.y = lk.transform.position.y + 0.05f;
                player.Teleport(from, YawTo(lk.transform.position - from)); yield return new WaitForSeconds(0.5f);
                player.PlayerCamera.transform.LookAt(lk.transform.position + Vector3.up * 1.0f); Snap("escondite_cerrado");
                lk.door.ManualPose(-f, 95f); yield return null; Snap("escondite_abierto"); lk.door.ManualPose(-f, 0f); lk.door.ManualEnd();
            }
            int tris = FindObjectsByType<LODGroup>(FindObjectsSortMode.None).Sum(x => x.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh ? (int)(m.sharedMesh.GetIndexCount(0) / 3) : 0));
            W($"triángulos de todos los modelos reales juntos: {tris:N0}");
            player.Teleport(home, hy); yield return new WaitForSeconds(0.3f);
        }

        // ------------------------------------------------------------ puertas: aviso en TODAS + abrir/cerrar de verdad en algunas
        private IEnumerator Doors()
        {
            var doors = TOBDoor.All.Where(d => d && !d.isLocker).OrderBy(d => d.transform.position.y).ToList();
            W($"PUERTAS: {doors.Count}");
            int ok = 0, bad = 0; var home = player.transform.position; float homeYaw = player.Yaw;
            var fails = new StringBuilder();
            foreach (var d in doors)
            {
                Vector3 knob = d.HandlePoint(d.transform.position + Vector3.right * 0.5f, out Vector3 push); push.y = 0f; push.Normalize();
                Vector3 stand = knob - push * 1.1f; stand.y = d.transform.position.y + 0.05f;
                player.Teleport(stand, YawTo(knob - stand));
                yield return new WaitForSeconds(0.25f);
                string pr = TOBInteractor.Prompt; var c = player.PlayerCamera.transform; string hit = "nada";
                if (Physics.Raycast(c.position, c.forward, out RaycastHit h, 2.4f, ~0, QueryTriggerInteraction.Ignore)) hit = $"{h.collider.name} {h.distance:F2}m";
                if (pr.Contains("puerta")) ok++; else { bad++; fails.AppendLine($"   {d.name} en {d.transform.position:F1}: aviso «{pr}», rayo → {hit}"); }
            }
            W($"  aviso de puerta correcto en {ok}/{doors.Count}; fallos {bad}"); log.Append(fails); File.WriteAllText("Logs/PlayTest2.txt", log.ToString());
            // pulsar E de verdad en 3 puertas
            foreach (var d in doors.Where(x => x.transform.position.y > -0.5f).Take(3))
            {
                Vector3 knob = d.HandlePoint(d.transform.position + Vector3.right * 0.5f, out Vector3 push); push.y = 0f; push.Normalize();
                Vector3 stand = knob - push * 1.1f; stand.y = d.transform.position.y + 0.05f;
                player.Teleport(stand, YawTo(knob - stand)); yield return new WaitForSeconds(0.3f);
                bool was = d.IsOpen; yield return Press(Key.E); yield return new WaitForSeconds(2.4f);
                W($"  E en {d.name}: abierta antes={was}, después={d.IsOpen}, jugador libre={!player.MoveLocked}");
                Snap("puerta_" + d.name); { var cq = player.PlayerCamera.transform; string hq = "nada"; if (Physics.Raycast(cq.position, cq.forward, out RaycastHit h3, 2.4f, ~0, QueryTriggerInteraction.Ignore)) hq = $"{h3.collider.name} {h3.distance:F2}m"; W($"  antes de cerrar: aviso «{TOBInteractor.Prompt}», rayo → {hq}, jugador en {player.transform.position:F2}, puerta en {d.transform.position:F2}"); }
                yield return Press(Key.E); yield return new WaitForSeconds(2.4f);
                W($"  E otra vez: abierta={d.IsOpen}");
            }
            // objetos con aspecto de puerta que NO son interactivos (p. ej. escaleras)
            var rs = FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r && !r.GetComponentInParent<TOBDoor>() && (r.name.ToLower().Contains("door") || r.name.ToLower().Contains("puerta")) && !r.name.Contains("_Jamb") && !r.name.Contains("GARITA")).ToList();
            W($"Objetos 'door/puerta' sin TOBDoor: {rs.Count}");
            foreach (var r in rs.Take(40)) W($"   {r.name} en {r.bounds.center:F1} tamaño {r.bounds.size:F1} padre {(r.transform.parent ? r.transform.parent.name : "-")}");
            player.Teleport(home, homeYaw);
        }

        // ------------------------------------------------------------ armarios con E real
        private IEnumerator Lockers()
        {
            var spots = FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None);
            var garita = spots.FirstOrDefault(s => s.name.Contains("Garita"));
            var other = spots.Where(s => !s.name.Contains("Garita")).OrderBy(s => (s.transform.position - new Vector3(-25f, 0f, -16f)).sqrMagnitude).FirstOrDefault();
            foreach (var sp in new[] { garita, other }.Concat(spots.Where(s => s.name.Contains("Descanso")).OrderBy(s => s.transform.position.y)))
            {
                if (!sp) continue;
                Vector3 o = sp.exitPoint.position - sp.inside.position; o.y = 0f; o.Normalize();
                Vector3 back = player.transform.position; float by = player.Yaw;
                player.Teleport(sp.exitPoint.position + o * 0.7f, YawTo(-o)); yield return new WaitForSeconds(0.4f);
                W($"ARMARIO {sp.name}: aviso «{TOBInteractor.Prompt}»");
                yield return Press(Key.E); yield return new WaitForSeconds(7.2f);
                W($"  escondido={TOBHidingSpot.PlayerHidden}, aviso «{TOBInteractor.Prompt}», jugador en {player.transform.position:F2}");
                { var cc2 = player.PlayerCamera.transform; string hh = "nada"; if (Physics.Raycast(cc2.position, cc2.forward, out RaycastHit h2, 8f, ~0, QueryTriggerInteraction.Ignore)) hh = $"{h2.collider.name} (padre {(h2.collider.transform.parent ? h2.collider.transform.parent.name : "-")}) a {h2.distance:F2} m"; W($"  vista desde dentro: cámara {cc2.position:F2} mira {cc2.forward:F2}; delante: {hh}"); }
                Snap("armario_dentro_" + sp.name.Replace("Armario_", ""));
                yield return Press(Key.E); yield return new WaitForSeconds(7.2f);
                W($"  tras E: escondido={TOBHidingSpot.PlayerHidden}, jugador en {player.transform.position:F2}, capa visible={((player.PlayerCamera.cullingMask & (1 << 30)) != 0)}");
                player.Teleport(back, by); yield return new WaitForSeconds(0.2f);
            }
        }

        // ------------------------------------------------------------ monstruo persiguiendo → el jugador se esconde
        private IEnumerator HideVsMonster()
        {
            var m = FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None).FirstOrDefault(x => x.name.StartsWith("Mousntro1")); if (!m) yield break;
            var sp = FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None).Where(s => !s.name.Contains("Garita") && s.transform.position.y > -0.5f && s.transform.position.y < 0.6f)
                .OrderBy(s => (s.transform.position - new Vector3(-25f, 0f, -16f)).sqrMagnitude).FirstOrDefault(); if (!sp) yield break;
            Vector3 o = sp.exitPoint.position - sp.inside.position; o.y = 0f; o.Normalize();
            player.Teleport(sp.exitPoint.position + o * 0.7f, YawTo(-o));
            var ag = m.GetComponent<NavMeshAgent>(); Vector3 mp = sp.exitPoint.position + o * 7f;
            if (NavMesh.SamplePosition(mp, out NavMeshHit nh, 4f, NavMesh.AllAreas)) { ag.Warp(nh.position); m.transform.rotation = Quaternion.LookRotation(-o); }
            m.enabled = true; yield return null;
            m.ForceChase(player.transform.position);
            W($"PERSECUCIÓN: armario {sp.name}, monstruo a {(m.transform.position - player.transform.position).magnitude:F1} m, estado {m.Current}");
            yield return new WaitForSeconds(1.3f);
            W($"  antes de E: aviso «{TOBInteractor.Prompt}», jugador {player.transform.position:F2}, libre={!player.MoveLocked}");
            yield return Press(Key.E);
            for (int i = 0; i < 24; i++)
            {
                yield return new WaitForSeconds(1.5f);
                W($"  t+{(i + 1) * 1.5f:F1}s estado {m.Current}, dist {(m.transform.position - sp.transform.position).magnitude:F1} m al armario, escondido={TOBHidingSpot.PlayerHidden}, ve={m.PlayerVisible}, música {Mus()}, oclusión M1 {(m.GetComponent<TOBAudioOcclusion>() ? m.GetComponent<TOBAudioOcclusion>().Factor.ToString("F2") : "-")}, voces {Voz(m)}");
                if (i == 6) Snap("escondido_monstruo");
            }
            yield return Press(Key.E); yield return new WaitForSeconds(1.5f);
            W($"  salió: escondido={TOBHidingSpot.PlayerHidden}");
        }
    }
}
#endif
