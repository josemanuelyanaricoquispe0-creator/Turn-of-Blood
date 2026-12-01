using System;
using System.Collections;
using UnityEngine;
using Random = UnityEngine.Random;
using UnityEngine.InputSystem;

namespace TurnOfBlood
{
    /// <summary>
    /// Puesto del guardia en la garita: sentarse en la silla (cámara baja al asiento) y usar la computadora para ver las
    /// cámaras de seguridad del hospital y de fuera (imagen en vivo con ruido, líneas de barrido, reloj y REC).
    /// A/D o flechas cambian de cámara, E/Esc sale del monitor, Q se levanta.
    /// </summary>
    public sealed class TOBGuardPost : MonoBehaviour
    {
        [Serializable] public class Cam { public string label; public Camera camera; public Light fill; }

        public static bool Active { get; private set; }          // sentado o viendo el monitor
        public static bool Viewing { get; private set; }
        public static TOBGuardPost Instance { get; private set; }

        public Transform seatEye;       // ojos sentado (mirando al monitor)
        public Transform standPoint;    // dónde queda de pie al levantarse
        public Transform monitorPoint;
        public Cam[] cams = new Cam[0];

        private MateoPlayerController player;
        private Camera pcam;
        private CharacterController cc;
        private Renderer[] body; private bool[] bodyWas;
        private RenderTexture rt;
        private int current;
        private float nextRender, hudPulse;
        private bool seated, busy;
        private float lookYaw, lookPitch, baseYaw;
        private Texture2D noise, scan, white;
        private GUIStyle big, mid, small;
        private AudioSource sfx;
        private float switchFlash;
        private static AudioClip LoadClip(string n) => Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + n);

        private void Awake()
        {
            Instance = this;
            noise = new Texture2D(96, 96, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[96 * 96]; var rnd = new System.Random(3);
            for (int i = 0; i < px.Length; i++) { byte v = (byte)rnd.Next(255); px[i] = new Color32(v, v, v, (byte)(v > 150 ? 55 : 14)); }
            noise.SetPixels32(px); noise.Apply();
            scan = new Texture2D(1, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            scan.SetPixels32(new[] { new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 70), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0) }); scan.Apply();
            white = Texture2D.whiteTexture;
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f; sfx.playOnAwake = false;
            foreach (var c in cams) if (c.camera) { c.camera.enabled = false; if (c.fill) c.fill.enabled = false; }
        }

        private void OnDestroy() { if (Instance == this) { Instance = null; Active = false; Viewing = false; } if (rt) rt.Release(); }

        // ---- llamadas de los objetos interactivos
        public void OnSit(MateoPlayerController p) { if (!busy && !seated) StartCoroutine(SitRoutine(p)); }
        public void OnUseComputer(MateoPlayerController p) { if (seated && !busy) EnterMonitor(); }
        public bool CanSit => !seated && !busy;
        public bool CanUseComputer => seated && !busy && !Viewing;
        public bool IsSeated => seated;

        private void Grab(MateoPlayerController p)
        {
            player = p; pcam = p.PlayerCamera; cc = p.GetComponent<CharacterController>();
        }

        public Transform chairAnchor, keyboardPoint;
        private TOBSitPose pose;
        private TOBInteraccion anim;
        private bool typing;
        public bool Typing => typing;
        /// <summary>La cámara de seguridad que se está mirando ahora (null si no se mira el monitor).</summary>
        public Camera ViewingCamera => Viewing && current < cams.Length ? cams[current].camera : null;

        private IEnumerator SitRoutine(MateoPlayerController p)
        {
            busy = true; Active = true; Grab(p);
            p.CameraOverride = true; p.MoveLocked = true;
            if (cc) cc.enabled = false;
            anim = TOBInteraccion.For(p);
            if (anim.Ready)
            {
                Vector3 floor = chairAnchor ? chairAnchor.position : new Vector3(seatEye.position.x, standPoint.position.y, seatEye.position.z + 0.25f);
                Vector3 fwd = (monitorPoint ? monitorPoint.position : floor + Vector3.forward) - floor; fwd.y = 0f; fwd.Normalize();
                Vector3 origin = (keyboardPoint ? keyboardPoint.position : floor + fwd * 0.5f) - fwd * 0.51f; origin.y = standPoint.position.y;
                anim.Begin(origin, fwd, Vector3.zero);
                var sq = LoadClip("Silla_Crujido"); bool crk = false;
                yield return anim.Play("Sit_Down", t => { if (!crk && t > 1.4f) { crk = true; if (sq) sfx.PlayOneShot(sq, 0.7f); } });
                lookYaw = 0f; lookPitch = 0f; anim.Look(SeatLook(0.3f));
                seated = true; busy = false;
                yield break;
            }
            pose = TOBSitPose.For(p.gameObject);
            Vector3 chairFloor = chairAnchor ? chairAnchor.position : new Vector3(seatEye.position.x, standPoint.position.y, seatEye.position.z + 0.25f);
            Vector3 toMon = (monitorPoint ? monitorPoint.position : chairFloor + Vector3.forward) - chairFloor; toMon.y = 0f;
            float seatYaw = Quaternion.LookRotation(toMon.normalized).eulerAngles.y;
            if (pose != null) pose.Setup(chairFloor, toMon, keyboardPoint ? keyboardPoint.position : monitorPoint.position + Vector3.down * 0.25f);
            Vector3 root0 = p.transform.position; float yaw0 = p.Yaw;
            Vector3 p0 = pcam.transform.position; Quaternion r0 = pcam.transform.rotation;
            Vector3 p1 = seatEye.position; Quaternion r1 = seatEye.rotation;
            var creak = LoadClip("Silla_Crujido"); if (creak) sfx.PlayOneShot(creak, 0.7f);
            const float T = 2.0f;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, t / T);
                float walk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (T * 0.55f)));                  // 1) camina hasta la silla y se gira
                float sit = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - T * 0.4f) / (T * 0.6f)));        // 2) se sienta (cadera baja, piernas se doblan)
                p.transform.position = new Vector3(Mathf.Lerp(root0.x, chairFloor.x, walk), root0.y, Mathf.Lerp(root0.z, chairFloor.z, walk));
                p.SetYaw(Mathf.LerpAngle(yaw0, seatYaw, walk));
                if (pose != null) pose.weight = sit;
                Vector3 pos = new Vector3(Mathf.Lerp(p0.x, p1.x, walk), Mathf.Lerp(p0.y, p1.y, sit), Mathf.Lerp(p0.z, p1.z, walk));
                pos += Vector3.up * (0.03f * Mathf.Sin(sit * Mathf.PI)) + Vector3.back * 0f;             // pequeño rebote al caer en la silla
                Quaternion rot = Quaternion.Slerp(r0, r1, s) * Quaternion.Euler(Mathf.Sin(sit * Mathf.PI) * 4f, 0f, 0f);
                pcam.transform.SetPositionAndRotation(pos, rot);
                yield return null;
            }
            if (pose != null) pose.weight = 1f;
            Vector3 e = seatEye.rotation.eulerAngles; baseYaw = e.y; lookYaw = 0f; lookPitch = Mathf.DeltaAngle(0f, e.x);
            seated = true; busy = false;
        }

        // punto al que se mira sentado: entre el monitor (0) y el teclado (1)
        private Vector3? SeatLook(float toKeys)
        {
            if (!monitorPoint) return null;
            return keyboardPoint ? Vector3.Lerp(monitorPoint.position, keyboardPoint.position, toKeys) : monitorPoint.position;
        }

        // teclea para encender las cámaras
        private IEnumerator TypeThenView()
        {
            busy = true; typing = true;
            var key = LoadClip("CCTV_Click"); float next = 0.25f;
            anim.Look(SeatLook(0.85f));   // se mira las manos en el teclado
            yield return anim.Play("Sit_Type_Loop", t => { if (t > next && t < 1.9f) { next = t + Random.Range(0.12f, 0.28f); if (key) sfx.PlayOneShot(key, 0.25f); } }, 1.2f);
            typing = false; busy = false;
            EnterMonitorNow();
        }

        private IEnumerator StandRoutine()
        {
            busy = true; Viewing = false;
            if (anim != null && anim.Holding)
            {
                anim.Look(null);
                var sq = LoadClip("Silla_Crujido"); if (sq) sfx.PlayOneShot(sq, 0.6f);
                yield return anim.Play("Sit_Stand_Up");
                anim.End();
                seated = false; busy = false; Active = false;
                yield break;
            }
            Vector3 p0 = pcam.transform.position; Quaternion r0 = pcam.transform.rotation;
            Vector3 p1 = standPoint.position + Vector3.up * 1.6f; Quaternion r1 = Quaternion.Euler(0f, standPoint.eulerAngles.y, 0f);
            Vector3 root0 = player.transform.position; float yaw0 = player.Yaw;
            var creak = LoadClip("Silla_Crujido"); if (creak) sfx.PlayOneShot(creak, 0.6f);
            const float T = 1.4f;
            for (float t = 0f; t < T; t += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, t / T);
                float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (T * 0.55f)));
                if (pose != null) pose.weight = 1f - up;
                player.transform.position = Vector3.Lerp(root0, new Vector3(standPoint.position.x, root0.y, standPoint.position.z), s);
                player.SetYaw(Mathf.LerpAngle(yaw0, standPoint.eulerAngles.y, s));
                Vector3 pos = new Vector3(Mathf.Lerp(p0.x, p1.x, s), Mathf.Lerp(p0.y, p1.y, up), Mathf.Lerp(p0.z, p1.z, s));
                pcam.transform.SetPositionAndRotation(pos, Quaternion.Slerp(r0, r1, s));
                yield return null;
            }
            if (pose != null) pose.Release();
            player.Teleport(standPoint.position, standPoint.eulerAngles.y);
            if (cc) cc.enabled = true;
            player.CameraOverride = false; player.MoveLocked = false;
            seated = false; busy = false; Active = false;
        }

        private void EnterMonitor()
        {
            if (cams.Length == 0) return;
            if (anim != null && anim.Holding && !typing) { StartCoroutine(TypeThenView()); return; }
            EnterMonitorNow();
        }

        private void EnterMonitorNow()
        {
            if (cams.Length == 0) return;
            if (!rt) rt = new RenderTexture(512, 288, 16) { name = "CCTV_RT", filterMode = FilterMode.Bilinear };
            Viewing = true; switchFlash = 0.35f; nextRender = 0f;
            var c = LoadClip("CCTV_Estatica"); if (c) sfx.PlayOneShot(c, 0.5f);
        }

        private void ExitMonitor() { Viewing = false; }

        private void Update()
        {
            if (!Active) return;
            var k = Keyboard.current; if (k == null) return;
            if (TurnOfBlood.UI.TOBPlayerDeath.Active) { Viewing = false; return; }
            if (!seated || busy) return;
            if (Viewing)
            {
                if (k.eKey.wasPressedThisFrame || k.escapeKey.wasPressedThisFrame || k.qKey.wasPressedThisFrame) { ExitMonitor(); return; }
                int d = 0;
                if (k.dKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame) d = 1;
                if (k.aKey.wasPressedThisFrame || k.leftArrowKey.wasPressedThisFrame) d = -1;
                for (int i = 0; i < Mathf.Min(9, cams.Length); i++)
                    if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame) { current = i; switchFlash = 0.3f; }
                if (d != 0) { current = (current + d + cams.Length) % cams.Length; switchFlash = 0.3f; var c = LoadClip("CCTV_Click"); if (c) sfx.PlayOneShot(c, 0.5f); }
                if (switchFlash > 0f) switchFlash -= Time.deltaTime;
                if (Time.unscaledTime >= nextRender) { nextRender = Time.unscaledTime + 0.066f; RenderFeed(); }
                return;
            }
            // sentado: mira libremente a su alrededor (limitado)
            var m = Mouse.current;
            if (m != null)
            {
                Vector2 dl = m.delta.ReadValue() * 0.09f;
                lookYaw = Mathf.Clamp(lookYaw + dl.x, -55f, 55f); lookPitch = Mathf.Clamp(lookPitch - dl.y, -30f, 35f);
            }
            if (anim != null && anim.Holding) anim.Look(SeatLook(0.3f), lookYaw, lookPitch);
            else
            {
                pcam.transform.rotation = Quaternion.Euler(lookPitch, baseYaw + lookYaw, 0f);
                pcam.transform.position = seatEye.position + Vector3.up * (0.012f * Mathf.Sin(Time.time * 1.2f));
            }
            if (k.qKey.wasPressedThisFrame) { StartCoroutine(StandRoutine()); return; }
            if (k.eKey.wasPressedThisFrame && LookingAtMonitor()) EnterMonitor();
        }

        private bool LookingAtMonitor()
        {
            if (!monitorPoint || !pcam) return false;
            Vector3 to = (monitorPoint.position - pcam.transform.position).normalized;
            return Vector3.Angle(pcam.transform.forward, to) < 28f;
        }

        private void RenderFeed()
        {
            var c = cams[current]; if (!c.camera) return;
            c.camera.targetTexture = rt;
            if (c.fill) c.fill.enabled = true;
            c.camera.Render();
            if (c.fill) c.fill.enabled = false;
            c.camera.targetTexture = null;
        }

        public string CamLabel(int i) => $"CAM {i + 1:00} — {cams[i].label}";

        // ---- usado por la prueba automática y por otros sistemas
        public void Stand() { if (seated && !busy) StartCoroutine(StandRoutine()); }

        /// <summary>Renderiza la cámara <paramref name="i"/> con el mismo camino que el monitor y devuelve la imagen.</summary>
        public Texture2D CaptureFeed(int i)
        {
            if (!rt) rt = new RenderTexture(512, 288, 16) { name = "CCTV_RT", filterMode = FilterMode.Bilinear };
            current = i; RenderFeed();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
            RenderTexture.active = prev; return t;
        }

        private void OnGUI()
        {
            if (!Active || !seated || busy) return;
            float H = Screen.height, W = Screen.width;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(H * 0.034f), fontStyle = FontStyle.Bold };
                mid = new GUIStyle(big) { fontSize = Mathf.RoundToInt(H * 0.026f) };
                small = new GUIStyle(big) { fontSize = Mathf.RoundToInt(H * 0.022f), fontStyle = FontStyle.Normal };
            }
            if (!Viewing)
            {
                string t = (LookingAtMonitor() ? "E — Ver las cámaras de seguridad" : "Mira la computadora para ver las cámaras") + "      Q — Levantarse";
                DrawText(new Rect(0, H * 0.84f, W, H * 0.06f), t, mid, new Color(0.92f, 0.9f, 0.85f, 0.95f), TextAnchor.MiddleCenter);
                return;
            }
            GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, W, H), white); GUI.color = Color.white;
            float fw = Mathf.Min(W * 0.96f, H * 0.96f * 16f / 9f), fh = fw * 9f / 16f;
            var r = new Rect((W - fw) * 0.5f, (H - fh) * 0.5f, fw, fh);
            bool glitch = switchFlash > 0f;
            GUI.color = glitch ? new Color(0.5f, 0.7f, 0.5f) : new Color(0.62f, 0.95f, 0.7f);
            GUI.DrawTexture(r, rt, ScaleMode.StretchToFill, false);
            GUI.color = Color.white;
            // ruido y líneas de barrido
            GUI.color = new Color(1f, 1f, 1f, glitch ? 1f : 0.55f);
            GUI.DrawTextureWithTexCoords(r, noise, new Rect(UnityEngine.Random.value, UnityEngine.Random.value, fw / 96f * 0.5f, fh / 96f * 0.5f));
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(r, scan, new Rect(0, Time.time * 0.2f, 1f, fh / 4f));
            // marco del visor
            Bracket(r, H * 0.035f);
            DrawText(new Rect(r.x + 18, r.y + 10, r.width, 40), CamLabel(current), big, new Color(0.75f, 1f, 0.8f, 0.95f), TextAnchor.UpperLeft);
            hudPulse += Time.unscaledDeltaTime;
            if (Mathf.Repeat(hudPulse, 1.2f) < 0.8f) DrawText(new Rect(r.x, r.y + 10, r.width - 20, 40), "● REC", big, new Color(0.95f, 0.15f, 0.12f), TextAnchor.UpperRight);
            int secs = 2 * 3600 + 14 * 60 + (int)Time.timeSinceLevelLoad;
            string clock = $"{secs / 3600 % 24:00}:{secs / 60 % 60:00}:{secs % 60:00}";
            DrawText(new Rect(r.x + 18, r.yMax - 80, r.width, 40), clock, mid, new Color(0.9f, 0.2f, 0.18f), TextAnchor.LowerLeft);
            string res = TOBAnomalyDirector.HudText();
            if (!string.IsNullOrEmpty(res)) DrawText(new Rect(r.x, r.yMax - 80, r.width - 20, 40), res, mid, new Color(0.85f, 0.95f, 0.7f), TextAnchor.LowerRight);
            DrawText(new Rect(r.x, r.yMax + 4, r.width, 30), "◄ A / D ►  cambiar cámara     1-9 cámara directa     E / Q  salir del monitor", small, new Color(0.7f, 0.75f, 0.7f), TextAnchor.UpperCenter);
            string alert = TOBAnomalyDirector.AlertText;
            if (!string.IsNullOrEmpty(alert)) DrawText(new Rect(r.x, r.y + fh * 0.12f, r.width, 50), alert, big, new Color(1f, 0.35f, 0.25f, 0.5f + 0.5f * Mathf.Sin(Time.time * 7f)), TextAnchor.UpperCenter);
        }

        private void Bracket(Rect r, float len)
        {
            GUI.color = new Color(0.8f, 1f, 0.85f, 0.7f); float th = 3f, m = 14f;
            void L(float x, float y, float w, float h) => GUI.DrawTexture(new Rect(x, y, w, h), white);
            L(r.x + m, r.y + m, len, th); L(r.x + m, r.y + m, th, len);
            L(r.xMax - m - len, r.y + m, len, th); L(r.xMax - m - th, r.y + m, th, len);
            L(r.x + m, r.yMax - m - th, len, th); L(r.x + m, r.yMax - m - len, th, len);
            L(r.xMax - m - len, r.yMax - m - th, len, th); L(r.xMax - m - th, r.yMax - m - len, th, len);
            float cx = r.center.x, cy = r.center.y; L(cx - 10, cy, 20, 2); L(cx, cy - 10, 2, 20);
            GUI.color = Color.white;
        }

        private static void DrawText(Rect r, string s, GUIStyle st, Color c, TextAnchor a)
        {
            st.alignment = a;
            var prev = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, c.a); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
            st.normal.textColor = c; GUI.Label(r, s, st); st.normal.textColor = prev;
        }
    }
}
