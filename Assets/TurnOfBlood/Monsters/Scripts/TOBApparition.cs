using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Aparición tipo susto (monstruo de interior): al mirar hacia el inicio del recorrido aparece con un parpadeo de luces,
    /// camina despacio por su camino y desaparece si lo miras demasiado, te acercas, o llega al final. Luego espera y se rearma.
    /// No usa NavMesh: sigue puntos fijos. El monstruo (visual) debe estar como hijo; se oculta/activa entero.
    /// </summary>
    public sealed class TOBApparition : MonoBehaviour
    {
        public enum State { Waiting, Visible, Cooling }

        [Header("Recorrido")]
        public Transform[] path;
        public GameObject visual;
        public Animator animator;
        public string idleState = "Idle", walkState = "Walk";
        public float walkSpeed = 0.9f;

        [Header("Disparo y desaparición")]
        public float triggerDistance = 16f, minDistance = 6f, triggerAngle = 55f;
        public float lookVanishSeconds = 2.5f, lookAngle = 22f, nearVanishDistance = 3.2f;
        public float cooldown = 30f;
        public bool oneShot;

        [Header("Luces y audio")]
        public float flickerRadius = 14f;
        public AudioClip appearClip, vanishClip;
        public AudioClip[] footsteps;

        public State Current { get; private set; } = State.Waiting;
        public int Appearances { get; private set; }
        public static event System.Action<TOBApparition> Appeared, Vanished;

        private MateoPlayerController player;
        private AudioSource audioSrc;
        private Renderer[] renderers;
        private int target;
        private float lookTime, coolTimer;
        private string animNow;

        private void Awake()
        {
            if (!visual) visual = transform.childCount > 0 ? transform.GetChild(0).gameObject : gameObject;
            if (!animator) animator = visual.GetComponentInChildren<Animator>();
            renderers = visual.GetComponentsInChildren<Renderer>(true);
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 1f; audioSrc.minDistance = 3f; audioSrc.maxDistance = 35f; audioSrc.rolloffMode = AudioRolloffMode.Linear; audioSrc.playOnAwake = false;
            SetVisible(false);
        }

        private void SetVisible(bool on) { foreach (var r in renderers) if (r) r.enabled = on; }

        private void Update()
        {
            if (!player) { player = FindFirstObjectByType<MateoPlayerController>(); if (!player) return; }
            if (path == null || path.Length == 0) return;
            Vector3 pp = player.transform.position;
            switch (Current)
            {
                case State.Waiting:
                    Vector3 start = path[0].position;
                    float d = Vector3.Distance(pp, start);
                    Transform cam = player.PlayerCamera ? player.PlayerCamera.transform : player.transform;
                    Vector3 dir = start - cam.position; dir.y = 0f;
                    bool looking = dir.sqrMagnitude > 0.01f && Vector3.Angle(new Vector3(cam.forward.x, 0f, cam.forward.z), dir) < triggerAngle;
                    if (d <= triggerDistance && d >= minDistance && looking && ClearLine(cam.position, start + Vector3.up * 1.4f)) StartCoroutine(Appear());
                    break;

                case State.Visible:
                    MoveAlongPath();
                    Vector3 head = transform.position + Vector3.up * 1.5f;
                    Transform pc = player.PlayerCamera ? player.PlayerCamera.transform : player.transform;
                    Vector3 to = head - pc.position;
                    bool seen = Vector3.Angle(pc.forward, to) < lookAngle && ClearLine(pc.position, head);
                    lookTime = seen ? lookTime + Time.deltaTime : Mathf.Max(0f, lookTime - Time.deltaTime * 0.5f);
                    if (lookTime >= lookVanishSeconds || Vector3.Distance(pp, transform.position) < nearVanishDistance) StartCoroutine(Vanish());
                    break;

                case State.Cooling:
                    coolTimer -= Time.deltaTime;
                    if (coolTimer <= 0f) Current = State.Waiting;
                    break;
            }
        }

        private bool ClearLine(Vector3 from, Vector3 to)
        {
            Vector3 dir = to - from;
            if (Physics.Raycast(from, dir.normalized, out RaycastHit hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<MateoPlayerController>() != null || hit.collider.transform.IsChildOf(transform);
            return true;
        }

        private void MoveAlongPath()
        {
            Vector3 goal = path[target].position;
            Vector3 flat = goal - transform.position; flat.y = 0f;
            if (flat.magnitude < 0.15f)
            {
                if (target >= path.Length - 1) { StartCoroutine(Vanish()); return; }
                target++; return;
            }
            transform.position = Vector3.MoveTowards(transform.position, new Vector3(goal.x, transform.position.y, goal.z), walkSpeed * Time.deltaTime);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(flat.normalized, Vector3.up), 200f * Time.deltaTime);
            Anim(walkState);
        }

        private IEnumerator Appear()
        {
            Current = State.Visible; Appearances++;
            target = 1 < path.Length ? 1 : 0; lookTime = 0f;
            transform.position = path[0].position;
            Vector3 f = (path.Length > 1 ? path[1].position : path[0].position + transform.forward) - path[0].position; f.y = 0f;
            if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
            StartCoroutine(FlickerLights(0.7f));
            if (appearClip) audioSrc.PlayOneShot(appearClip);
            for (int i = 0; i < 5; i++) { SetVisible(i % 2 == 1 || i == 4); yield return new WaitForSeconds(Random.Range(0.04f, 0.1f)); }
            SetVisible(true);
            Appeared?.Invoke(this);
        }

        private IEnumerator Vanish()
        {
            if (Current != State.Visible) yield break;
            Current = State.Cooling; coolTimer = cooldown;
            StartCoroutine(FlickerLights(0.6f));
            if (vanishClip) audioSrc.PlayOneShot(vanishClip);
            for (int i = 0; i < 4; i++) { SetVisible(i % 2 == 0); yield return new WaitForSeconds(Random.Range(0.03f, 0.08f)); }
            SetVisible(false);
            Anim(idleState);
            Vanished?.Invoke(this);
            if (oneShot) enabled = false;
        }

        private IEnumerator FlickerLights(float seconds)
        {
            var lights = new List<(Light l, float i)>();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type != LightType.Directional && l.enabled && (l.transform.position - transform.position).sqrMagnitude < flickerRadius * flickerRadius && !l.transform.IsChildOf(player.transform))
                    lights.Add((l, l.intensity));
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                foreach (var (l, i) in lights) if (l) l.intensity = Random.value < 0.5f ? i * Random.Range(0f, 0.25f) : i;
                yield return null;
            }
            foreach (var (l, i) in lights) if (l) l.intensity = i;
        }

        private void Anim(string state)
        {
            if (!animator || string.IsNullOrEmpty(state) || state == animNow) return;
            animNow = state; animator.CrossFadeInFixedTime(state, 0.2f, 0);
        }

        public void Footstep()
        {
            if (footsteps == null || footsteps.Length == 0 || Current != State.Visible) return;
            audioSrc.pitch = Random.Range(0.85f, 1.0f);
            audioSrc.PlayOneShot(footsteps[Random.Range(0, footsteps.Length)], 0.6f);
        }

        private void OnDrawGizmosSelected()
        {
            if (path == null) return;
            Gizmos.color = new Color(0.9f, 0.9f, 1f, 0.8f);
            for (int i = 0; i < path.Length; i++) { if (!path[i]) continue; Gizmos.DrawSphere(path[i].position, 0.15f); if (i > 0 && path[i - 1]) Gizmos.DrawLine(path[i - 1].position, path[i].position); }
            if (path.Length > 0 && path[0]) { Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.4f); Gizmos.DrawWireSphere(path[0].position, triggerDistance); }
        }
    }
}
