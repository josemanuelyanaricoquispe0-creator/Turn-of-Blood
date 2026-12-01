using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// Interacción del jugador (tecla E): abrir/cerrar puertas y entrar/salir de los armarios. Muestra el aviso en pantalla.
    /// Se añade solo a cualquier Mateo de la escena.
    /// </summary>
    public sealed class TOBInteractor : MonoBehaviour
    {
        public static string Prompt { get; private set; } = "";
        /// <summary>0 a 1 mientras se mantiene E sobre algo que pide mantenerla.</summary>
        public static float HoldProgress { get; private set; }
#if UNITY_EDITOR
        /// <summary>Solo pruebas del editor: simula E mantenida.</summary>
        public static bool TestHoldE;
#else
        private const bool TestHoldE = false;
#endif
        private TOBInteractable holdIt; private int holdFrame;
        /// <summary>El jugador acaba de abrir una puerta (termina la animación).</summary>
        public static event System.Action<TOBDoor> DoorOpened;

        private MateoPlayerController player;
        private Camera cam;
        private GUIStyle style, shadow;
        private TOBDoor lookDoor;
        private TOBHidingSpot lookSpot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => AttachAll();
            AttachAll();
        }

        private static void AttachAll()
        {
            foreach (var p in FindObjectsByType<MateoPlayerController>(FindObjectsSortMode.None))
                if (!p.GetComponent<TOBInteractor>()) p.gameObject.AddComponent<TOBInteractor>();
        }

        private void Awake() { player = GetComponent<MateoPlayerController>(); }

        // si se suelta E, se mira a otro lado o se abre un menú, la barra se vacía
        private void LateUpdate() { if (holdIt && holdFrame != Time.frameCount) CancelHold(); }

        private void CancelHold()
        {
            if (holdIt) { float p = holdIt.Progress; holdIt.Progress = 0f; if (p > 0f) holdIt.holdCancelled?.Invoke(player); }
            holdIt = null; HoldProgress = 0f;
        }

        private void Update()
        {
            Prompt = ""; lookDoor = null; lookSpot = null;
            if (!player || MateoPlayerController.MenuOpen || TurnOfBlood.UI.TOBPlayerDeath.Active || TOBGuardPost.Active) return;
            if (!cam) cam = player.PlayerCamera;
            if (!cam) return;
            var k = Keyboard.current; if (k == null) return;

            if (TOBHidingSpot.PlayerHidden && TOBHidingSpot.Current)
            {
                Prompt = "E — Salir del armario";
                if (k.eKey.wasPressedThisFrame) TOBHidingSpot.Current.Exit();
                return;
            }
            if (Physics.Raycast(cam.transform.position, cam.transform.forward, out RaycastHit hit, 2.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                lookSpot = hit.collider.GetComponentInParent<TOBHidingSpot>();
                if (lookSpot) { Prompt = "E — Esconderse"; if (k.eKey.wasPressedThisFrame) lookSpot.Enter(player); return; }
                var it = hit.collider.GetComponentInParent<TOBInteractable>();
                if (it && it.Available)
                {
                    Prompt = it.prompt;
                    if (it.holdSeconds > 0f)
                    {
                        if (k.eKey.isPressed || TestHoldE)
                        {
                            if (holdIt != it) CancelHold();
                            holdIt = it; holdFrame = Time.frameCount;
                            it.Progress = Mathf.Min(1f, it.Progress + Time.deltaTime / it.holdSeconds); HoldProgress = it.Progress;
                            it.holding?.Invoke(player, it.Progress);
                            if (it.Progress >= 1f) { it.Progress = 0f; HoldProgress = 0f; holdIt = null; it.use?.Invoke(player); }
                        }
                    }
                    else if (k.eKey.wasPressedThisFrame) it.use?.Invoke(player);
                    return;
                }
                lookDoor = hit.collider.GetComponentInParent<TOBDoor>();
                if (lookDoor && !lookDoor.isLocker)
                {
                    Prompt = lookDoor.IsOpen ? "E — Cerrar puerta" : "E — Abrir puerta";
                    if (k.eKey.wasPressedThisFrame) UseDoor(lookDoor);
                }
            }
            // puerta abierta justo delante (la hoja se apartó y el rayo pasa de largo): también se puede cerrar con E
            if (string.IsNullOrEmpty(Prompt) && !TOBGuardPost.Active)
            {
                Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
                TOBDoor nd = null; float best = 2.4f;
                foreach (var d in TOBDoor.All)
                {
                    if (!d || !d.IsOpen || d.isLocker) continue;
                    // se prueba la bisagra, el centro del hueco y el centro de la hoja abierta: basta con que uno quede delante
                    float m = 99f;
                    foreach (var pt in new[] { d.transform.position, d.transform.position + d.LeafDirClosed * (d.LeafLength * 0.5f), d.transform.position + d.CurrentLeafDir * (d.LeafLength * 0.6f) })
                    {
                        Vector3 to = pt - player.transform.position; if (Mathf.Abs(to.y) > 1.8f) continue; to.y = 0f;
                        float q = to.magnitude; if (q < m && (q <= 0.5f || Vector3.Dot(to / q, f) >= 0.25f)) m = q;
                    }
                    if (m >= best) continue;
                    best = m; nd = d;
                }
                if (nd && !(arm && arm.Busy))
                {
                    lookDoor = nd; Prompt = "E — Cerrar puerta";
                    if (k.eKey.wasPressedThisFrame) UseDoor(nd);
                }
            }
        }

        private TOBArmReach arm;

        // Abrir: la puerta se aleja de Mateo (empujar). Cerrar NO usa clip: el de Blender cruza el hueco caminando y parecia
        // que Mateo se metia adentro; para cerrar se queda en su sitio y solo alarga la mano a la manilla.
        private bool PlanDoor(TOBDoor d, out Vector3 origin, out Vector3 away, out string clip)
        {
            Vector3 leaf = d.LeafDirClosed; leaf.y = 0f; leaf.Normalize();
            Vector3 hinge = d.transform.position, normal = Vector3.Cross(Vector3.up, leaf);
            origin = hinge + leaf * (0.51f + (d.LeafLength * 0.86f - 0.88f)); origin.y = hinge.y + 0.02f;
            float side = Vector3.Dot(player.transform.position - hinge, normal) >= 0f ? 1f : -1f;
            away = -normal * side; clip = "Door_Push_Open_R";
            if (d.IsOpen) return false;
            Vector3 flat = player.transform.position - origin; flat.y = 0f;
            return flat.magnitude < 2.4f;
        }

        private System.Collections.IEnumerator DoorClip(TOBInteraccion anim, TOBDoor d, Vector3 origin, Vector3 away, string clip)
        {
            anim.Begin(origin, away, d.LeafDirClosed);
            bool opening = clip.Contains("Open"), sounded = false;
            yield return anim.Play(clip, t =>
            {
                float a = TOBInteraccion.DoorAngle(clip, t);
                d.ManualPose(away, a);
                if (!sounded && (opening ? Mathf.Abs(a) > 2f : Mathf.Abs(a) < 2f && t > 0.5f)) { sounded = true; if (opening) d.SoundOpen(); else d.SoundClose(); }
            }, 1.35f);
            d.ManualPose(away, opening ? TOBInteraccion.DoorAngle(clip, TOBInteraccion.Length(clip)) : 0f);
            d.ManualEnd();
            Debug.Log($"[Puerta] {d.name} clip {clip} terminó, abierta={d.IsOpen}");
            anim.End();
            if (opening) DoorOpened?.Invoke(d);
        }

        /// <summary>E sobre una puerta: la mano derecha de Mateo alcanza la manilla, la gira y empuja; la hoja se mueve al tocar.</summary>
        public void TryUseDoor(TOBDoor d) { if (!cam && player) cam = player.PlayerCamera; UseDoor(d); }

        private void UseDoor(TOBDoor d)
        {
            var anim = TOBInteraccion.For(player);
            if (anim.Ready && !d.isLocker)
            {
                if (anim.Busy) return;
                if (PlanDoor(d, out Vector3 origin, out Vector3 away, out string clip)) { StartCoroutine(DoorClip(anim, d, origin, away, clip)); return; }
            }
            if (!arm) arm = TOBArmReach.ForMateo(gameObject);
            Vector3 from = player.transform.position;
            if (arm == null || !arm.Ready || arm.Busy) { if (arm == null || !arm.Ready) d.Toggle(from); return; }
            Vector3 knob = d.HandlePoint(from, out Vector3 push);
            // cerrando: la manilla esta en la hoja abierta, no en el hueco
            if (d.IsOpen) knob = d.transform.position + d.CurrentLeafDir * (d.LeafLength * 0.86f) + Vector3.up * 1.0f;
            if ((knob - cam.transform.position).magnitude > 2.4f) { d.Toggle(from); return; }
            player.MoveLocked = true;
            StartCoroutine(ApproachAndReach(d, knob, push));
        }

        // da el paso que haga falta hacia la puerta (el brazo mide ~0,6 m) y luego alarga la mano a la manilla
        private System.Collections.IEnumerator ApproachAndReach(TOBDoor d, Vector3 knob, Vector3 push)
        {
            var cc = player.GetComponent<CharacterController>();
            if (d.IsOpen)
            {   // cerrando: Mateo gira hacia la manilla sin moverse del sitio
                Vector3 look = knob - player.transform.position; look.y = 0f;
                float y0 = player.Yaw, y1 = Quaternion.LookRotation(look.normalized).eulerAngles.y;
                for (float t = 0f; t < 0.3f; t += Time.deltaTime) { player.SetYaw(Mathf.LerpAngle(y0, y1, Mathf.SmoothStep(0f, 1f, t / 0.3f))); yield return null; }
                player.SetYaw(y1);
            }
            Vector3 dv = knob - arm.Shoulder; float reach = arm.ReachLength * 0.82f;
            float want = Mathf.Max(0.66f, Mathf.Sqrt(Mathf.Max(0.04f, reach * reach - dv.y * dv.y)));   // no pegarse tanto que la cámara atraviese el marco
            Vector3 flat = new Vector3(dv.x, 0f, dv.z); float move = d.IsOpen ? 0f : Mathf.Clamp(flat.magnitude - want, 0f, 1.8f);   // al cerrar no se avanza
            if (move > 0.05f && cc && cc.enabled)
            {
                Vector3 dir = flat.normalized; float done = 0f;
                while (done < move) { float step = Mathf.Min(move - done, 2.0f * Time.deltaTime); cc.Move(dir * step); done += step; yield return null; }
            }
            Vector3 from = player.transform.position;
            arm.Play(knob, push, () => d.Toggle(from), () => player.MoveLocked = false, 1.25f);
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(Prompt)) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height * 0.028f), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                style.normal.textColor = new Color(0.92f, 0.9f, 0.85f, 0.95f);
                shadow = new GUIStyle(style); shadow.normal.textColor = new Color(0f, 0f, 0f, 0.9f);
            }
            var r = new Rect(0, Screen.height * 0.72f, Screen.width, Screen.height * 0.06f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), Prompt, shadow);
            GUI.Label(r, Prompt, style);
            if (HoldProgress > 0.001f)                           // barra de «mantener E»
            {
                float w = Screen.width * 0.16f, h = Mathf.Max(5f, Screen.height * 0.008f);
                var bar = new Rect((Screen.width - w) * 0.5f, r.yMax + 6f, w, h);
                GUI.color = new Color(0f, 0f, 0f, 0.65f); GUI.DrawTexture(new Rect(bar.x - 2, bar.y - 2, bar.width + 4, bar.height + 4), Texture2D.whiteTexture);
                GUI.color = new Color(0.85f, 0.2f, 0.15f, 0.95f); GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * HoldProgress, bar.height), Texture2D.whiteTexture);
                GUI.color = Color.white;
            }
        }
    }
}
