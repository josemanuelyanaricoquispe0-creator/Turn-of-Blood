#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// Prueba automática (solo editor) del juego con monstruos. Se activa si existe el archivo Logs/tob_test.flag.
    /// Informe: Logs/GameplayTest.txt, capturas: Logs/gt_*.png
    /// </summary>
    public sealed class TOBGameplayTester : MonoBehaviour
    {
        private const string Flag = "Logs/tob_test.flag";
        private readonly StringBuilder log = new();
        private MateoPlayerController player;
        private float t0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!File.Exists(Flag)) return;
            if (FindFirstObjectByType<TOBGameplayTester>()) return;
            var g = new GameObject("TOB_GameplayTester"); DontDestroyOnLoad(g); g.AddComponent<TOBGameplayTester>();
        }

        private void W(string s) { log.AppendLine($"[{Time.realtimeSinceStartup - t0:F1}s] {s}"); File.WriteAllText("Logs/GameplayTest.txt", log.ToString()); }

        private static void Shot(Camera cam, string name)
        {
            var rt = new RenderTexture(1280, 720, 24); var prev = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            File.WriteAllBytes($"Logs/gt_{name}.png", tex.EncodeToPNG());
            cam.targetTexture = prev; RenderTexture.active = null; Destroy(rt); Destroy(tex);
        }

        /// <summary>Vista del jugador (con y sin los efectos de pantalla).</summary>
        private static bool bright;
        private void Snap(string name, bool overlay = true)
        {
            var cam = player ? player.PlayerCamera : Camera.main; if (!cam) return;
            GameObject tl = null; if (bright) { tl = new GameObject("luz_test"); tl.transform.SetParent(cam.transform, false); tl.transform.localPosition = new Vector3(0.2f, -0.2f, 0.3f); var l = tl.AddComponent<Light>(); l.type = LightType.Point; l.intensity = 6f; l.range = 7f; l.color = new Color(0.9f, 0.95f, 1f); }
            TOBDamageFX.CaptureMode(cam); TOBDamageFX.Visible(overlay);
            Shot(cam, name);
            TOBDamageFX.CaptureModeOff(); TOBDamageFX.Visible(true); if (tl) Destroy(tl);
        }

        /// <summary>Vista lateral del jugador (para revisar la pose sentada).</summary>
        private void SnapPlayerSide(string name, float dist = 2.3f)
        {
            var go = new GameObject("TOB_CamExt"); var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 60f; cam.fieldOfView = 55f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var t = player.transform; Vector3 flat = new Vector3(t.forward.x, 0f, t.forward.z).normalized, right = Vector3.Cross(Vector3.up, flat);
            go.transform.position = t.position - right * Mathf.Min(dist, 1.7f) + Vector3.up * 1.1f - flat * 0.1f;
            go.transform.rotation = Quaternion.LookRotation(t.position + Vector3.up * 0.75f + flat * 0.1f - go.transform.position);
            var lg = new GameObject("luz"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(0f, 0.6f, -0.5f);
            var lt = lg.AddComponent<Light>(); lt.type = LightType.Point; lt.intensity = 7f; lt.range = 9f; lt.color = new Color(0.9f, 0.95f, 1f);
            Shot(cam, name); Destroy(go);
        }

        /// <summary>Vista de tercera persona del jugador (de frente y a un lado) para revisar el brazo al abrir puertas.</summary>
        private void SnapPlayerExt(string name)
        {
            var go = new GameObject("TOB_CamExt"); var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 80f; cam.fieldOfView = 60f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var t = player.transform; Vector3 flat = new Vector3(t.forward.x, 0f, t.forward.z).normalized, right = Vector3.Cross(Vector3.up, flat);
            go.transform.position = t.position - flat * 0.6f + right * 0.3f + Vector3.up * 2.5f;
            go.transform.rotation = Quaternion.LookRotation(t.position + flat * 0.45f + Vector3.up * 1.1f - go.transform.position);
            var lg = new GameObject("luz"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(0f, 0.5f, -0.4f);
            var lt = lg.AddComponent<Light>(); lt.type = LightType.Point; lt.intensity = 8f; lt.range = 9f; lt.color = new Color(0.85f, 0.9f, 1f);
            Shot(cam, name); Destroy(go);
        }

        /// <summary>Vista de tercera persona del monstruo (con una luz de apoyo) para revisar animación, materiales y gore.</summary>
        private void SnapExt(string name, TOBMonsterAI m, float side = 3.4f)
        {
            var go = new GameObject("TOB_CamExt"); var cam = go.AddComponent<Camera>();
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 300f; cam.fieldOfView = 55f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var t = m.transform;
            Vector3 focus = t.position + t.forward * 0.7f + Vector3.up * 1.2f;
            go.transform.position = t.position + t.right * side + t.forward * 0.8f + Vector3.up * 1.7f;
            go.transform.rotation = Quaternion.LookRotation(focus - go.transform.position);
            var lg = new GameObject("luz"); lg.transform.SetParent(go.transform, false); lg.transform.localPosition = new Vector3(-0.8f, 1f, -0.5f);
            var lt = lg.AddComponent<Light>(); lt.type = LightType.Point; lt.intensity = 14f; lt.range = 14f; lt.color = new Color(0.8f, 0.85f, 1f);
            Shot(cam, name);
            Destroy(go);
        }

        private IEnumerator Start()
        {
            t0 = Time.realtimeSinceStartup;
            yield return new WaitForSeconds(3f);
            player = FindFirstObjectByType<MateoPlayerController>();
            var monsters = FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None);
            W($"escena {SceneManager.GetActiveScene().name}; jugador {(player ? player.transform.position.ToString("F1") : "NO")}; monstruos {monsters.Length}; NavMesh vértices {NavMesh.CalculateTriangulation().vertices.Length}");
            foreach (var m in monsters) W($"  {m.name}: en NavMesh={m.GetComponent<NavMeshAgent>().isOnNavMesh}, patrulla={(m.patrolPoints != null ? m.patrolPoints.Length : 0)}, killRig={(m.killRig ? m.killRig.kind.ToString() : "no")}, pos {m.transform.position:F1}");
            W($"puertas {TOBDoor.All.Count(d => !d.isLocker)}, armarios {FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None).Length}");
            foreach (var an in FindObjectsByType<Animator>(FindObjectsSortMode.None))
            {
                bool has = an.GetComponents<MonoBehaviour>().Any(b => b && b.GetType().GetMethod("Footstep") != null);
                W($"animator {an.name} (padre {(an.transform.parent ? an.transform.parent.name : "-")}, raíz {an.transform.root.name}) receptor Footstep: {(has ? "sí" : "NO")}");
            }

            // ---- 0) puesto del guardia en la garita: empieza ahí, se sienta, ve las cámaras, se levanta
            yield return GuardTest();
            Vector3 garitaPos = player.transform.position; float garitaYaw = player.Yaw;   // el jugador se queda en la garita mientras se observa la patrulla

            // ---- 1) patrulla: se mueven solos (acelerada x6 para ver si el monstruo 1 cambia de piso)
            var p0 = monsters.ToDictionary(m => m, m => m.transform.position);
            yield return new WaitForSeconds(4f);
            foreach (var m in monsters) SnapExt(m.name + "_patrulla", m);
            var m1p = monsters.FirstOrDefault(x => x.name.StartsWith("Mousntro1"));
            var floors = new System.Collections.Generic.SortedSet<int>(); float ymin = 99f, ymax = -99f;
            Time.timeScale = 6f;
            for (int i = 0; i < 70 && m1p; i++)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                float y = m1p.transform.position.y; ymin = Mathf.Min(ymin, y); ymax = Mathf.Max(ymax, y); floors.Add(Mathf.RoundToInt(y / 3.6f));
            }
            Time.timeScale = 1f;
            foreach (var m in monsters) W($"patrulla {m.name}: se movió {(m.transform.position - p0[m]).magnitude:F1} m en total, estado {m.Current}");
            if (m1p) W($"  Mousntro1 en 20 s reales (x6): alturas {ymin:F1} a {ymax:F1} m, pisos visitados {string.Join(",", floors)} (−1=sótano, 0=planta baja, 1..3)");

            // ---- 2) puerta (con la mano), la puerta con el monstruo y el armario
            if (m1p) { m1p.enabled = false; var ag = m1p.GetComponent<NavMeshAgent>(); if (ag && ag.isOnNavMesh) { ag.isStopped = true; ag.ResetPath(); } }   // apartado para que no mate al jugador durante la prueba
            player.Teleport(new Vector3(-25f, 0.05f, -4f), 180f);
            yield return new WaitForSeconds(0.6f);
            yield return DoorAndLocker();
            player.Teleport(garitaPos, garitaYaw);
            if (m1p) { m1p.enabled = true; yield return MonsterDoor(m1p); }

            // ---- 3) combate con cada monstruo (recargando la escena entre uno y otro)
            var m1 = monsters.FirstOrDefault(x => x.name.StartsWith("Mousntro1"));
            if (m1) yield return Fight(m1);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            yield return new WaitForSeconds(3.5f);
            player = FindFirstObjectByType<MateoPlayerController>();
            var m2 = FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None).FirstOrDefault(x => x.name.StartsWith("Mousntro2"));
            if (m2) yield return Fight(m2);
            W("FIN");
            File.Delete(Flag);
            Application.Quit(0);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void CamDiag()
        {
            var c = player.PlayerCamera.transform; string hit = "nada";
            if (Physics.Raycast(c.position, c.forward, out RaycastHit h, 5f, ~0, QueryTriggerInteraction.Ignore)) hit = $"{h.collider.name} a {h.distance:F2} m";
            var ov = Physics.OverlapSphere(c.position, 0.12f, ~0, QueryTriggerInteraction.Ignore).Select(x => x.name);
            W($"   cámara {c.position:F2} mira {c.forward:F2}; delante: {hit}; dentro de: {string.Join(",", ov)}; jugador en {player.transform.position:F2}");
        }

        private IEnumerator GuardTest()
        {
            var post = TOBGuardPost.Instance;
            W($"GARITA: puesto del guardia {(post ? "sí" : "NO")}, jugador empieza en {player.transform.position:F2}, cámaras CCTV {(post ? post.cams.Length : 0)}");
            if (!post) yield break;
            Snap("g0_garita_inicio");
            // ¿se puede esconder uno en el armario de la garita con E? (rayo real del interactor)
            {
                var sp = FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None).OrderBy(s => (s.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
                if (sp)
                {
                    Vector3 o = sp.exitPoint.position - sp.inside.position; o.y = 0f; o.Normalize();
                    Vector3 p0 = player.transform.position; float y0 = player.Yaw;
                    player.Teleport(sp.exitPoint.position + o * 0.35f, Quaternion.LookRotation(-o).eulerAngles.y);
                    yield return new WaitForSeconds(0.4f);
                    var c = player.PlayerCamera.transform; string h = "nada";
                    if (Physics.Raycast(c.position, c.forward, out RaycastHit hh, 2.4f, ~0, QueryTriggerInteraction.Ignore)) h = $"{hh.collider.name} ({hh.distance:F2} m, spot={(hh.collider.GetComponentInParent<TOBHidingSpot>() ? "sí" : "NO")})";
                    W($"ARMARIO {sp.name}: aviso en pantalla = «{TOBInteractor.Prompt}», rayo da en {h}, interactor={(player.GetComponent<TOBInteractor>() ? "sí" : "NO")}, menú abierto={MateoPlayerController.MenuOpen}, guardia activo={TOBGuardPost.Active}");
                    player.Teleport(p0, y0); yield return new WaitForSeconds(0.2f);
                }
            }
            post.OnSit(player); yield return new WaitForSeconds(2.6f);
            W($"  sentado={post.IsSeated}, cámara del jugador en {player.PlayerCamera.transform.position:F2}");
            Snap("g1_sentado"); SnapPlayerSide("g1_sentado_lado");
            for (int i = 0; i < post.cams.Length; i++)
            {
                var tex = post.CaptureFeed(i); File.WriteAllBytes($"Logs/gt_cctv_{i:00}.png", tex.EncodeToPNG()); Destroy(tex);
                W($"  CCTV {post.CamLabel(i)} capturada");
            }
            post.OnUseComputer(player); yield return new WaitForSeconds(0.4f);
            W($"  monitor activo={TOBGuardPost.Viewing}");
            yield return new WaitForSeconds(1.0f);
            TOBGuardPost.Instance.Stand();
            yield return new WaitForSeconds(2f);
            W($"  de pie otra vez: activo={TOBGuardPost.Active}, jugador en {player.transform.position:F2}");
        }

        private IEnumerator MonsterDoor(TOBMonsterAI m)
        {
            // el monstruo se coloca delante de una puerta cerrada y tiene que cruzarla
            var agent = m.GetComponent<NavMeshAgent>();
            foreach (var door in TOBDoor.All.Where(d => !d.isLocker && !d.IsOpen && d.transform.position.y > -0.5f && d.transform.position.y < 0.6f && d.transform.position.x < -3f && d.transform.position.z < -3f).OrderBy(d => (d.transform.position - new Vector3(-25f, 0f, -20f)).sqrMagnitude).Take(5))
            {
                Vector3 knob = door.HandlePoint(door.transform.position + Vector3.right * 0.5f, out Vector3 push);
                Vector3 a = door.transform.position - push * 2.4f, b = door.transform.position + push * 3.2f;
                if (!NavMesh.SamplePosition(a, out NavMeshHit ha, 1f, NavMesh.AllAreas) || !NavMesh.SamplePosition(b, out NavMeshHit hb, 1f, NavMesh.AllAreas)) continue;
                agent.Warp(ha.position); m.transform.rotation = Quaternion.LookRotation(push);
                yield return null;
                agent.isStopped = false; agent.speed = 1.0f; agent.SetDestination(hb.position);
                W($"puerta para el monstruo: {door.name} en {door.transform.position:F1}");
                float t = 0f; bool shot = false;
                while (t < 8f)
                {
                    t += Time.deltaTime; yield return null;
                    if (m.OpeningDoor && !shot) { shot = true; yield return new WaitForSeconds(0.55f); SnapExt("m1_puerta_alcanza", m, 2.4f); yield return new WaitForSeconds(0.45f); SnapExt("m1_puerta_abre", m, 2.4f); }
                    if (door.IsOpen && !m.OpeningDoor && shot) break;
                }
                W($"  monstruo abrió la puerta con la mano: {(shot ? "SÍ" : "no")}, puerta abierta={door.IsOpen} a los {t:F1} s, mano a {(m.GetComponent<TOBArmReach>() ? m.GetComponent<TOBArmReach>().LastTouchDistance : -1f):F2} m de la manilla");
                if (shot) yield break;
            }
        }

        private IEnumerator DoorAndLocker()
        {
            var door = TOBDoor.All.Where(d => !d.isLocker).OrderBy(d => (d.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
            if (door)
            {
                W($"puerta más cercana {door.name} a {(door.transform.position - player.transform.position).magnitude:F1} m");
                // el jugador se coloca delante de la manilla y pulsa E (mano que alcanza, gira y empuja)
                Vector3 knob = door.HandlePoint(door.transform.position + new Vector3(0.3f, 0f, 0.3f), out Vector3 push);
                Vector3 stand = knob - push * 1.25f; stand.y = door.transform.position.y + 0.04f;
                player.Teleport(stand, Quaternion.LookRotation(new Vector3(push.x, 0f, push.z)).eulerAngles.y);
                yield return new WaitForSeconds(0.5f);
                var inter = player.GetComponent<TOBInteractor>();
                bright = true; Snap("d0_antes");
                inter.TryUseDoor(door);
                yield return new WaitForSeconds(0.95f); Snap("d1_mano_alcanza"); SnapPlayerExt("d1_ext"); CamDiag();
                yield return new WaitForSeconds(0.25f); Snap("d2_mano_gira"); SnapPlayerExt("d2_ext"); CamDiag();
                yield return new WaitForSeconds(0.28f); Snap("d3_empuja"); SnapPlayerExt("d3_ext");
                yield return new WaitForSeconds(1.4f); Snap("d4_abierta"); W($"  mano del jugador a {player.GetComponent<TOBArmReach>().LastTouchDistance:F2} m de la manilla al tocar");
                bright = false; W($"  puerta abierta con la mano={door.IsOpen}, ángulo {door.transform.localEulerAngles.y:F0}");
                door.Close(); yield return new WaitForSeconds(1.2f);
                W($"  puerta cerrada={!door.IsOpen}");
            }
            var spot = FindObjectsByType<TOBHidingSpot>(FindObjectsSortMode.None).OrderBy(s => (s.transform.position - player.transform.position).sqrMagnitude).FirstOrDefault();
            if (spot)
            {
                W($"armario más cercano a {(spot.transform.position - player.transform.position).magnitude:F1} m");
                Vector3 oldPos = player.transform.position;
                { Vector3 o = spot.exitPoint.position - spot.inside.position; o.y = 0f; o.Normalize(); player.Teleport(spot.exitPoint.position + o * 0.9f, Quaternion.LookRotation(-o).eulerAngles.y); yield return new WaitForSeconds(0.4f); }
                bright = true; spot.Enter(player); yield return new WaitForSeconds(1.0f); Snap("h1_abre_armario"); yield return new WaitForSeconds(1.2f); Snap("h2_entra");
                yield return new WaitForSeconds(2.4f);
                W($"  escondido={TOBHidingSpot.PlayerHidden}, jugador en {player.transform.position:F2} (armario en {spot.transform.position:F2})");
                Snap("armario_dentro");
                spot.Exit(); yield return new WaitForSeconds(1.0f); Snap("h4_sale_abre"); bright = false; yield return new WaitForSeconds(2.6f);
                W($"  salió={!TOBHidingSpot.PlayerHidden}, jugador en {player.transform.position:F2}");
                player.Teleport(oldPos, player.Yaw);
            }
        }

        private IEnumerator Fight(TOBMonsterAI m)
        {
            W($"== COMBATE con {m.name}");
            TOBPlayerHealth.ResetHealth();
            var agent = m.GetComponent<NavMeshAgent>();
            // el jugador va a un sitio despejado (línea recta sobre el NavMesh) a unos metros del monstruo
            Vector3 dir = Vector3.forward; Vector3 spot = m.transform.position; bool found = false;
            for (int attempt = 0; attempt < 2 && !found; attempt++)
            {
                if (attempt == 1 && m.name.StartsWith("Mousntro1") && NavMesh.SamplePosition(new Vector3(-25f, 0f, -16f), out NavMeshHit open, 4f, NavMesh.AllAreas))
                { agent.Warp(open.position); yield return null; }   // el monstruo quedó en un rincón sin línea libre: se le pone en el pasillo central del hospital
                for (int i = 0; i < 24 && !found; i++)
                {
                    var d = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                    if (NavMesh.SamplePosition(m.transform.position + d * 7f, out NavMeshHit h, 1.0f, NavMesh.AllAreas)
                        && !NavMesh.Raycast(m.transform.position, h.position, out _, NavMesh.AllAreas) && (h.position - m.transform.position).magnitude > 5f)
                    { spot = h.position; dir = d; found = true; }
                }
            }
            W($"  jugador colocado a {(spot - m.transform.position).magnitude:F1} m (despejado={found})");
            player.Teleport(spot, Quaternion.LookRotation(-dir).eulerAngles.y);
            yield return new WaitForSeconds(0.5f);
            Snap(m.name + "_0_antes");
            m.ForceChase(player.transform.position);
            yield return new WaitForSeconds(0.6f);
            SnapExt(m.name + "_a_alerta", m);
            float lastDiag = 0f; int lastHits = 0; float tStart = Time.time; bool killSeen = false; float killT = -1f; int shots = 0; bool attackShot = false;
            while (Time.time - tStart < 70f)
            {
                if (Time.time - lastDiag > 4f) { lastDiag = Time.time; W($"   diag estado {m.Current} dist {(m.transform.position - player.transform.position).magnitude:F1} ve={m.PlayerVisible} vel={agent.velocity.magnitude:F2}"); }
                yield return null;
                if (m.Current == TOBMonsterAI.State.Attack && !attackShot) { attackShot = true; yield return new WaitForSeconds(0.55f); SnapExt(m.name + "_b_ataque", m); }
                if (TOBPlayerHealth.Hits != lastHits)
                {
                    lastHits = TOBPlayerHealth.Hits;
                    W($"  GOLPE {lastHits}: estado {m.Current}, distancia {(m.transform.position - player.transform.position).magnitude:F1} m");
                    yield return new WaitForSeconds(0.2f);
                    Snap($"{m.name}_hit{lastHits}");
                }
                if (m.Current == TOBMonsterAI.State.Kill && !killSeen)
                {
                    killSeen = true; killT = Time.time; W($"  MUERTE empieza (golpes previos {TOBPlayerHealth.Hits})");
                }
                if (killSeen)
                {
                    float k = Time.time - killT;
                    float[] marks = { 0.5f, 1.2f, 2.0f, 2.6f, 3.0f, 3.2f, 3.45f, 3.7f, 4.2f, 5.0f };
                    if (shots < marks.Length && k >= marks[shots])
                    {
                        SnapExt($"{m.name}_k{shots:00}_ext", m, 3.0f);
                        if (shots % 2 == 0) { Snap($"{m.name}_k{shots:00}_fp"); Snap($"{m.name}_k{shots:00}_fpsin", false); }
                        W($"  kill {k:F1}s cam {player.PlayerCamera.transform.position:F2}"); shots++;
                    }
                    if (TurnOfBlood.UI.TOBPlayerDeath.MenuShown) { W($"  menú de muerte mostrado a los {k:F1} s"); break; }
                }
            }
            if (!killSeen) W("  ¡NO llegó a matar en 70 s!");
            W($"  golpes finales {TOBPlayerHealth.Hits}");
        }
    }
}
#endif
