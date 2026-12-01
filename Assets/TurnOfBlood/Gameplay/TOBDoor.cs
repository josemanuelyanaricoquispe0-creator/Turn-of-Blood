using System.Collections.Generic;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Puerta con bisagra de verdad: gira alrededor de su eje, siempre se abre alejándose de quien la empuja (jugador o
    /// monstruo), con inercia, chirrido, golpe al cerrar y portazo cuando un monstruo la revienta. Sirve también para la
    /// hoja de las taquillas (isLocker).
    /// </summary>
    public sealed class TOBDoor : MonoBehaviour
    {
        public static readonly List<TOBDoor> All = new();

        public float openAngle = 100f;
        public bool isLocker;
        [Tooltip("Segundos que tarda en abrirse (se puede forzar más rápido).")]
        public float swingTime = 0.75f;

        private float angle, target, vel, dampTime = 0.25f;
        private bool open;
        private Quaternion closedWorld;
        private Vector3 hingeAxisWorld = Vector3.up;
        private float dirSign = 1f;
        private Vector3 leafDirWorld = Vector3.right, normalWorld = Vector3.forward;
        private bool slam;
        private AudioSource src;
        private static AudioClip[] opens; private static AudioClip closeC, slamC, lockOpen, lockClose, slamHard; private bool closeFast;
        private float lastSwingSound;

        public bool IsOpen => open;
        public float LeafLength => leafLen;
        public Vector3 LeafDirClosed => leafDirWorld;
        public Vector3 CurrentLeafDir => Quaternion.AngleAxis(angle, Vector3.up) * leafDirWorld;
        private bool manual;

        /// <summary>La animación de Mateo mueve la hoja: deg como en Blender (positivo = hacia away).</summary>
        public void ManualPose(Vector3 away, float deg)
        {
            manual = true; float a = deg * Mathf.Deg2Rad;
            Vector3 dir = leafDirWorld * Mathf.Cos(a) + away.normalized * Mathf.Sin(a);
            angle = Vector3.SignedAngle(leafDirWorld, dir, Vector3.up); target = angle; vel = 0f;
            transform.rotation = Quaternion.AngleAxis(angle, hingeAxisWorld) * closedWorld;
        }

        public void ManualEnd() { manual = false; target = angle; open = Mathf.Abs(angle) > 1.5f; if (open) dirSign = Mathf.Sign(angle); }
        public void SoundOpen() { if (isLocker) { if (lockOpen) PlayAt(lockOpen, 0.9f); } else { lastSwingSound = 0f; Squeak(true, false); } }
        public void SoundClose() { var c = isLocker ? lockClose : closeC; if (c) PlayAt(c, 0.95f); }
        public bool Moving => Mathf.Abs(angle - target) > 1.5f;

        private void OnEnable() { All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        private static AudioClip L(string n) => Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + n);

        private void Awake()
        {
            closedWorld = transform.rotation;
            src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 1f; src.minDistance = 2f; src.maxDistance = 22f; src.rolloffMode = AudioRolloffMode.Linear; src.playOnAwake = false; src.dopplerLevel = 0f;
            if (opens == null) { opens = new[] { L("Puerta_Abrir_0"), L("Puerta_Abrir_1"), L("Puerta_Abrir_2") }; slamHard = L("Puerta_Portazo"); closeC = L("Puerta_Cerrar_Suave"); slamC = L("Puerta_Golpe"); lockOpen = L("Taquilla_Abrir"); lockClose = L("Taquilla_Cerrar"); }
            // dirección de la hoja (desde la bisagra hasta su centro) y su normal (eje más fino)
            var rends = GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                Vector3 e = b.center - transform.position; e.y = 0f;
                leafDirWorld = e.sqrMagnitude > 0.0001f ? e.normalized : transform.right;
                if (e.sqrMagnitude > 0.0001f) leafLen = e.magnitude * 2f;
                Vector3 s = b.size;
                normalWorld = s.x < s.z ? Vector3.right : Vector3.forward;
                if (isLocker) normalWorld = Vector3.Cross(Vector3.up, leafDirWorld).normalized;
            }
        }

        private float leafLen = 0.9f;

        /// <summary>Posición de la manilla (en el borde libre de la hoja, a 1 m de altura, del lado de quien abre) y hacia dónde se empuja.</summary>
        public Vector3 HandlePoint(Vector3 from, out Vector3 pushDir)
        {
            Vector3 toOpener = from - transform.position; toOpener.y = 0f;
            float side = Vector3.Dot(toOpener, normalWorld) >= 0f ? 1f : -1f;
            pushDir = -normalWorld * side;
            return transform.position + leafDirWorld * (leafLen * 0.86f) + Vector3.up * 1.0f + normalWorld * side * 0.07f;
        }

        /// <summary>Abre la puerta alejándola de <paramref name="from"/> (posición de quien la empuja).</summary>
        public void Open(Vector3 from, float time = -1f, bool slamIt = false)
        {
            if (open && !Moving) return;
            Vector3 toOpener = from - transform.position; toOpener.y = 0f;
            float side = Vector3.Dot(toOpener, normalWorld) >= 0f ? 1f : -1f;
            float c = Vector3.Dot(Vector3.Cross(Vector3.up, leafDirWorld), normalWorld);
            dirSign = (c >= 0f ? 1f : -1f) * -side;
            target = dirSign * openAngle; open = true; slam = slamIt;
            dampTime = Mathf.Max(0.06f, (time > 0f ? time : swingTime) * 0.33f);
            Squeak(true, time > 0f && time < 0.3f);
        }

        public void Close(float time = -1f)
        {
            if (!open && !Moving) return;
            target = 0f; open = false; slam = false; closeFast = time > 0f && time < 0.45f;
            dampTime = Mathf.Max(0.06f, (time > 0f ? time : swingTime * 0.9f) * 0.33f);
            if (isLocker && lockClose) PlayAt(lockClose, 0.9f);
        }

        public void Toggle(Vector3 from) { if (open) Close(); else Open(from); }

        private void Squeak(bool opening, bool fast)
        {
            if (isLocker) { if (lockOpen) PlayAt(lockOpen, 0.9f); return; }
            if (slam && slamC) { PlayAt(slamC, 1f); return; }
            if (opens != null && opens.Length > 0 && Time.time - lastSwingSound > 0.4f)
            {
                var c = opens[Random.Range(0, opens.Length)];
                if (c) { src.pitch = Random.Range(0.94f, 1.05f); src.PlayOneShot(c, fast ? 0.7f : 0.9f); lastSwingSound = Time.time; }
            }
        }

        private void PlayAt(AudioClip c, float v) { src.pitch = Random.Range(0.92f, 1.06f); src.PlayOneShot(c, v); }

        private void Update()
        {
            if (manual) return;
            if (!Moving && Mathf.Approximately(angle, target)) return;
            float before = angle;
            angle = Mathf.SmoothDamp(angle, target, ref vel, dampTime);
            if (Mathf.Abs(angle - target) < 0.2f)
            {
                bool wasClosing = Mathf.Approximately(target, 0f) && Mathf.Abs(before) > 0.5f;
                angle = target; vel = 0f;
                if (wasClosing && !isLocker && closeC) { if (closeFast && slamHard) { src.pitch = Random.Range(0.94f, 1.04f); src.PlayOneShot(slamHard, 1f); } else PlayAt(closeC, 0.85f); closeFast = false; }
            }
            transform.rotation = Quaternion.AngleAxis(angle, hingeAxisWorld) * closedWorld;
        }

        public static TOBDoor Nearest(Vector3 p, float r)
        {
            TOBDoor best = null; float bd = r * r;
            foreach (var d in All)
            {
                Vector3 dv = d.transform.position - p; if (Mathf.Abs(dv.y) > 1.8f) continue; dv.y = 0f;
                float s = dv.sqrMagnitude; if (s < bd) { bd = s; best = d; }
            }
            return best;
        }
    }
}
