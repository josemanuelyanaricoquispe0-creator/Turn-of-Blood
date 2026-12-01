using System.Collections;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Armario / taquilla donde esconderse (estilo Outlast). El jugador entra con E, la puerta se cierra y solo ve por las
    /// rendijas; no puede moverse y respira bajito. Si un monstruo lo vio entrar, abre el armario y lo mata; si no, a veces
    /// revisa los armarios cercanos al buscar.
    /// </summary>
    public sealed class TOBHidingSpot : MonoBehaviour
    {
        public static bool PlayerHidden { get; private set; }
        public static TOBHidingSpot Current { get; private set; }

        public TOBDoor door;
        public Transform inside, exitPoint;
        public bool SeenEntering { get; private set; }

        private float busyUntil;
        private const int SeeThroughLayer = 30;
        private Renderer[] bodyRends; private int[] bodyLayers; private Camera hideCam;

        /// <summary>Mientras el jugador está dentro, la cámara no dibuja el armario: ve el cuarto a través de las rendijas (overlay).</summary>
        private void SeeThrough(bool on, MateoPlayerController p)
        {
            if (on)
            {
                hideCam = p ? p.PlayerCamera : Camera.main; if (!hideCam) return;
                var own = GetComponentsInChildren<Renderer>(true); var mine = p ? p.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                bodyRends = new Renderer[own.Length + mine.Length]; own.CopyTo(bodyRends, 0); mine.CopyTo(bodyRends, own.Length);
                bodyLayers = new int[bodyRends.Length];
                for (int i = 0; i < bodyRends.Length; i++) { bodyLayers[i] = bodyRends[i].gameObject.layer; bodyRends[i].gameObject.layer = SeeThroughLayer; }
                hideCam.cullingMask &= ~(1 << SeeThroughLayer);
            }
            else
            {
                if (bodyRends != null) for (int i = 0; i < bodyRends.Length; i++) if (bodyRends[i]) bodyRends[i].gameObject.layer = bodyLayers[i];
                bodyRends = null;
                if (hideCam) hideCam.cullingMask |= 1 << SeeThroughLayer;
            }
        }
        private MateoPlayerController hider;
        private AudioSource breath;

        private static AudioClip L(string n) => Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + n);
        private AudioSource sfx;
        private void Sfx(string clip, float vol)
        {
            if (!sfx) { sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f; sfx.playOnAwake = false; }
            var c = L(clip); if (c) sfx.PlayOneShot(c, vol);
        }

        public void Enter(MateoPlayerController p)
        {
            if (Time.time < busyUntil || PlayerHidden || TurnOfBlood.UI.TOBPlayerDeath.Active) return;
            StartCoroutine(EnterRoutine(p));
        }

        public void Exit()
        {
            if (Time.time < busyUntil || !PlayerHidden || Current != this) return;
            StartCoroutine(ExitRoutine(false));
        }

        /// <summary>Un monstruo abre el armario y saca al jugador a la fuerza.</summary>
        public void MonsterRip()
        {
            if (!PlayerHidden || Current != this) return;
            StopAllCoroutines();
            StartCoroutine(ExitRoutine(true));
        }

        // mueve al jugador entre dos puntos (y giros) sin cortes; el CharacterController está apagado durante la escena
        private static IEnumerator Glide(MateoPlayerController p, Vector3 from, Vector3 to, float yawFrom, float yawTo, float time)
        {
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float s = Mathf.SmoothStep(0f, 1f, t / time);
                p.transform.position = Vector3.Lerp(from, to, s); p.SetYaw(Mathf.LerpAngle(yawFrom, yawTo, s));
                yield return null;
            }
            p.transform.position = to; p.SetYaw(yawTo);
        }

        // Entrada estilo Outlast: la cámara avanza hacia la puerta, pantalla en negro, y se aparece dentro con las rendijas
        // que van apareciendo en un fundido. Sin mano ni puerta animada.
        // punto de interacción del armario: centro de la hoja en el suelo; "away" = hacia dentro
        private void Frame(out Vector3 origin, out Vector3 into)
        {
            Vector3 leaf = door.LeafDirClosed; leaf.y = 0f; leaf.Normalize();
            origin = door.transform.position + leaf * (door.LeafLength * 0.5f); origin.y = exitPoint.position.y + 0.02f;
            into = inside.position - exitPoint.position; into.y = 0f; into.Normalize();
        }

        private IEnumerator Anim(TOBInteraccion a, string clip, Vector3 into, float speed = 1.15f)
        {
            bool wasShut = Mathf.Abs(TOBInteraccion.DoorAngle(clip, 0f)) < 2f, sounded = false;
            yield return a.Play(clip, t =>
            {
                float ang = TOBInteraccion.DoorAngle(clip, t);
                if (clip != "Locker_Enter" && clip != "Locker_Idle_Hidden_Loop") door.ManualPose(into, ang);
                if (!sounded && (wasShut ? Mathf.Abs(ang) > 3f : Mathf.Abs(ang) < 3f)) { sounded = true; if (wasShut) door.SoundOpen(); else door.SoundClose(); }
            }, speed);
        }

        private IEnumerator EnterRoutine(MateoPlayerController p)
        {
            busyUntil = Time.time + 12f;
            SeenEntering = false;
            foreach (var m in FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None))
                if (m.PlayerVisible && (m.transform.position - transform.position).sqrMagnitude < 18f * 18f) SeenEntering = true;
            var cc = p.GetComponent<CharacterController>();
            Vector3 outDir = exitPoint.position - inside.position; outDir.y = 0f; outDir.Normalize();
            float faceDoor = Quaternion.LookRotation(-outDir).eulerAngles.y, faceOut = Quaternion.LookRotation(outDir).eulerAngles.y;
            p.MoveLocked = true;
            if (cc) cc.enabled = false;
            Vector3 stand = new Vector3(exitPoint.position.x, p.transform.position.y, exitPoint.position.z);
            yield return Glide(p, p.transform.position, stand, p.Yaw, faceDoor, 0.3f);
            var anim = TOBInteraccion.For(p);
            bool animated = anim.Ready;
            if (animated)
            {
                Frame(out Vector3 origin, out Vector3 into);
                anim.Begin(origin, into, door.LeafDirClosed);
                yield return Anim(anim, "Locker_Open_R", into, 1.9f);
                anim.LookAhead = true;
                yield return Anim(anim, "Locker_Enter", into, 2.1f);
                anim.LookAhead = false;
                yield return Anim(anim, "Locker_Close_Inside", into, 2.0f);
                yield return TOBScreenFade.To(1f, 0.25f);
                door.ManualPose(into, 0f); door.ManualEnd();
                anim.End(inside.position, faceOut);
            }
            else
            {
                StartCoroutine(TOBScreenFade.To(1f, 0.55f));
                yield return Glide(p, stand, stand - outDir * 0.42f, faceDoor, faceDoor, 0.8f);
                door.Close(0.01f); Sfx("Taquilla_Cerrar", 1f);
            }
            p.Teleport(inside.position, faceOut);
            if (cc) cc.enabled = false;
            p.MoveLocked = true; p.LookClamp = true; p.LookCenterYaw = faceOut; p.LookRange = 48f;
            hider = p; Current = this; PlayerHidden = true;
            TOBDamageFX.Slits(true); SeeThrough(true, p);
            if (!breath) { breath = gameObject.AddComponent<AudioSource>(); breath.spatialBlend = 0f; breath.loop = true; breath.clip = L("Jugador_Respira_Escondido_Loop"); }
            breath.volume = 0.35f; if (breath.clip) breath.Play();
            yield return new WaitForSeconds(animated ? 0.15f : 0.6f);
            yield return TOBScreenFade.To(0f, animated ? 0.7f : 1.8f);          // se ven las rendijas poco a poco
            busyUntil = Time.time + 0.4f;
        }

        private IEnumerator ExitRoutine(bool forced)
        {
            busyUntil = Time.time + (forced ? 1.4f : 12f);
            var p = hider ? hider : FindFirstObjectByType<MateoPlayerController>();
            Vector3 outDir = exitPoint.position - inside.position; outDir.y = 0f; outDir.Normalize();
            float faceOut = Quaternion.LookRotation(outDir).eulerAngles.y;
            if (forced)
            {
                TOBScreenFade.Set(0f);
                door.Open(inside.position, 0.15f, true);
                yield return new WaitForSeconds(0.15f);
                TOBDamageFX.Slits(false); SeeThrough(false, p);
                if (p) { p.Teleport(exitPoint.position, faceOut); p.MoveLocked = false; p.LookClamp = false; }
                if (breath) breath.Stop();
                PlayerHidden = false; Current = null;
                yield break;
            }
            var anim = p ? TOBInteraccion.For(p) : null;
            if (anim != null && anim.Ready)
            {
                p.LookClamp = false;
                yield return TOBScreenFade.To(1f, 0.25f);
                TOBDamageFX.Slits(false); SeeThrough(false, p);
                if (breath) breath.Stop();
                PlayerHidden = false; Current = null;
                Frame(out Vector3 origin, out Vector3 into);
                anim.Begin(origin, into, door.LeafDirClosed);
                StartCoroutine(TOBScreenFade.To(0f, 0.35f));
                yield return Anim(anim, "Locker_Exit", into, 1.8f);
                yield return Anim(anim, "Locker_Close_Outside_R", into, 2.3f);
                door.ManualPose(into, 0f); door.ManualEnd();
                anim.End();
                yield break;
            }
            // salida: breve oscurecimiento, se sale del armario con la puerta abierta
            if (p) p.LookClamp = false;
            yield return TOBScreenFade.To(1f, 0.3f);
            door.Open(inside.position, 0.3f);
            TOBDamageFX.Slits(false); SeeThrough(false, p);
            if (p) { p.Teleport(exitPoint.position, faceOut); p.MoveLocked = false; p.LookClamp = false; }
            if (breath) breath.Stop();
            PlayerHidden = false; Current = null;
            yield return TOBScreenFade.To(0f, 0.4f);
            // al salir, cierra la puerta del armario con calma
            yield return new WaitForSeconds(0.7f);
            door.Close(0.75f);
        }

        private void OnDestroy() { if (bodyRends != null) SeeThrough(false, null); if (Current == this) { PlayerHidden = false; Current = null; } }
    }
}
