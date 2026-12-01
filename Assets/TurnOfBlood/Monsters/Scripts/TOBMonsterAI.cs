using System;
using TurnOfBlood.UI;
using UnityEngine;
using UnityEngine.AI;

namespace TurnOfBlood
{
    /// <summary>
    /// Monstruo cazador: patrulla, oye y ve a Mateo; al verlo ruge, corre hacia él y ataca. Cada zarpazo que conecta cuenta
    /// un golpe (pantalla roja estilo Outlast); se sobreviven 3 y el 4.º mata con la animación de muerte en primera persona.
    /// Abre puertas, revisa armarios si vio entrar al jugador. Usa NavMesh y, si hay Animator, hace CrossFade a los estados
    /// Idle / Walk / Run / Alert / Attack / Kill (nombres configurables). Sin Animator funciona igual (monstruo provisional).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class TOBMonsterAI : MonoBehaviour
    {
        public enum State { Patrol, Alert, Chase, Attack, Kill, Search }

        public static event Action<TOBMonsterAI> PlayerSpotted;
        public static event Action<TOBMonsterAI> PlayerLost;

        [Header("Movimiento")]
        public float walkSpeed = 1.1f;
        public float runSpeed = 3.4f;
        public float wanderRadius = 25f;
        public Transform[] patrolPoints;
        /// <summary>Elige el siguiente punto al azar (con preferencia por cambiar de piso) en vez de seguir el orden.</summary>
        public bool randomPatrol;

        [Header("Confinamiento")]
        [Tooltip("Si está activo, el monstruo no sale del recinto: no ve ni oye al jugador fuera y los destinos se recortan al recinto.")]
        public bool confineToHospital;
        public Vector3 leashMin = new Vector3(-50f, -6f, -36f), leashMax = new Vector3(0.6f, 15f, 0.8f);
        private float coverCheck; private bool covered;
        private Transform[] sprayBones;

        private bool InLeash(Vector3 p, float margin = 0f) => p.x > leashMin.x - margin && p.x < leashMax.x + margin && p.y > leashMin.y - 1f && p.y < leashMax.y && p.z > leashMin.z - margin && p.z < leashMax.z + margin;
        private Vector3 Confine(Vector3 p)
        {
            if (!confineToHospital || InLeash(p)) return p;
            var c = new Vector3(Mathf.Clamp(p.x, leashMin.x + 0.8f, leashMax.x - 1.2f), p.y, Mathf.Clamp(p.z, leashMin.z + 0.8f, leashMax.z - 1.2f));
            return NavMesh.SamplePosition(c, out NavMeshHit h, 4f, NavMesh.AllAreas) ? h.position : transform.position;
        }

        /// <summary>Jugador agachado debajo de una cama, camilla o mesa baja: solo lo ve si está muy cerca.</summary>
        private bool PlayerCovered()
        {
            if (Time.time < coverCheck) return covered;
            coverCheck = Time.time + 0.2f; covered = false;
            if (!player || !player.IsCrouched) return false;
            Vector3 pp = player.transform.position;
            foreach (var c in Physics.OverlapSphere(pp + Vector3.up * 0.5f, 0.9f, ~0, QueryTriggerInteraction.Ignore))
            {
                string n = c.name; if (!(n.Contains("Bed") || n.Contains("Stretcher") || n.Contains("Desk") || n.Contains("Table") || n.Contains("Bench"))) continue;
                var b = c.bounds; if (b.max.y - pp.y > 1.35f || b.max.y - pp.y < 0.45f) continue;
                if (pp.x > b.min.x - 0.2f && pp.x < b.max.x + 0.2f && pp.z > b.min.z - 0.2f && pp.z < b.max.z + 0.2f) { covered = true; break; }
            }
            return covered;
        }
        public Vector2 idleWait = new(2f, 5f);
        [Tooltip("Velocidad (m/s) a la que fue animado el ciclo de caminar/correr: sirve para que los pies no resbalen.")]
        public float walkClipSpeed = 0.95f, runClipSpeed = 3.8f;

        [Header("Percepción")]
        public Transform eyes;
        public float sightRange = 20f;
        public float sightAngle = 130f;
        public float hearRun = 14f, hearWalk = 5f, hearCrouch = 2f;
        public float loseSightSeconds = 5f, searchSeconds = 8f;

        [Header("Ataque")]
        public float attackRange = 1.8f;
        public float attackHitTime = 0.5f, attackDuration = 1.1f, alertDuration = 1.3f, killDuration = 3.2f;
        public float attackCooldown = 1.1f;
        public Transform killLookAt;
        public TOBKillRig killRig;
        [Tooltip("Muerte en primer plano: se planta delante de Mateo y la cámara se queda en su cara.")]
        public bool closeKill;
        public string screamClip = "";

        [Header("Animator (opcional)")]
        public Animator animator;
        public string idleState = "Idle", walkState = "Walk", runState = "Run", alertState = "Alert", attackState = "Attack", killState = "Kill";

        [Header("Audio")]
        [Tooltip("Prefijo de los sonidos en Resources/TOBSonidos/Monstruos (M1, M2). Vacío = usar solo los clips asignados.")]
        public string soundPrefix = "";
        public AudioClip alertClip, attackClip, killClip;
        public AudioClip[] footsteps;
        public AudioClip breathClip;

        [Header("Puertas")]
        public float doorRange = 2.3f;

        public State Current { get; private set; } = State.Patrol;
        public bool PlayerVisible { get; private set; }

        private NavMeshAgent agent;
        private AudioSource audioSrc, breathSrc, murmurSrc;
        private AudioClip murmurClip; private AudioClip[] growls; private TOBAudioOcclusion occ; private float nextGrowl;
        private MateoPlayerController player;
        private MateoEquipment equipment;
        private CharacterController playerCc;
        private Vector3 startPos, lastKnown;
        private float stateTime, lastSeen, repathTimer, waitTimer, searchTurn, nextAttackAllowed;
        private int patrolIndex = -1;
        private bool waiting, hitDone, searchedLockers;
        private string animNow;

        private static AudioClip L(string n) => Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + n);

        // tripas y chorros del FBX: solo son parte de la animación de muerte; el resto del tiempo flotaban y giraban con él
        private Renderer[] gore;
        private void ShowGore(bool show) { if (gore != null) foreach (var r in gore) if (r) r.forceRenderingOff = !show; }

        private void Awake()
        {
            gore = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.name.EndsWith("_Gore") || r.name.EndsWith("_Blood"));
            ShowGore(false);
            agent = GetComponent<NavMeshAgent>();
            agent.updateRotation = true;
            agent.angularSpeed = 300f; agent.acceleration = 12f; agent.stoppingDistance = 0.3f;
            if (!animator) animator = GetComponentInChildren<Animator>();
            if (!eyes) eyes = transform;
            audioSrc = gameObject.AddComponent<AudioSource>();
            audioSrc.spatialBlend = 1f; audioSrc.minDistance = 3f; audioSrc.maxDistance = 32f; audioSrc.rolloffMode = AudioRolloffMode.Linear; audioSrc.playOnAwake = false;
            if (!string.IsNullOrEmpty(soundPrefix))
            {
                if (!alertClip) alertClip = L(soundPrefix + "_Alerta");
                if (!attackClip) attackClip = L(soundPrefix + "_Ataque");
                if (!killClip) killClip = L(soundPrefix + "_Kill_Rugido");
                if (!breathClip) breathClip = L(soundPrefix + "_Respira_Loop");
                murmurClip = L(soundPrefix + "_Murmullo_Loop");
                growls = new[] { L(soundPrefix + "_Rugido_Corto_0"), L(soundPrefix + "_Rugido_Corto_1") };
                if (footsteps == null || footsteps.Length == 0) footsteps = new[] { L(soundPrefix + "_Paso_0"), L(soundPrefix + "_Paso_1"), L(soundPrefix + "_Paso_2"), L(soundPrefix + "_Paso_3") };
            }
            if (breathClip)
            {
                breathSrc = gameObject.AddComponent<AudioSource>();
                breathSrc.clip = breathClip; breathSrc.loop = true; breathSrc.spatialBlend = 1f; breathSrc.minDistance = 2f; breathSrc.maxDistance = 22f;
                breathSrc.rolloffMode = AudioRolloffMode.Linear; breathSrc.volume = 0.5f; breathSrc.playOnAwake = false;
                breathSrc.time = UnityEngine.Random.value * breathClip.length; breathSrc.Play();
            }
            if (murmurClip)
            {
                murmurSrc = gameObject.AddComponent<AudioSource>();
                murmurSrc.clip = murmurClip; murmurSrc.loop = true; murmurSrc.spatialBlend = 1f; murmurSrc.minDistance = 1.5f; murmurSrc.maxDistance = 9f;
                murmurSrc.rolloffMode = AudioRolloffMode.Linear; murmurSrc.volume = 0f; murmurSrc.playOnAwake = false;
                murmurSrc.time = UnityEngine.Random.value * murmurClip.length; murmurSrc.Play();
            }
            occ = GetComponent<TOBAudioOcclusion>() ?? gameObject.AddComponent<TOBAudioOcclusion>();
            startPos = transform.position;
        }

        private bool EnsurePlayer()
        {
            if (player) return true;
            player = FindFirstObjectByType<MateoPlayerController>();
            if (!player) return false;
            equipment = player.GetComponentInChildren<MateoEquipment>();
            playerCc = player.GetComponent<CharacterController>();
            return true;
        }

        private Vector3 PlayerPoint() => player.transform.position + Vector3.up * (player.IsCrouched ? 0.8f : 1.5f);

        private float Visibility()
        {
            float v = 1f;
            if (player.IsCrouched) v *= 0.6f;
            if (equipment) { if (equipment.LightOn) v *= 1.4f; if (equipment.AtEyes) v *= 1.15f; }
            return v;
        }

        private bool CanSee()
        {
            if (TOBHidingSpot.PlayerHidden || TOBGuardPost.Active) return false;
            if (confineToHospital && !InLeash(player.transform.position, 0.4f)) return false;   // no persigue fuera del hospital
            Vector3 eye = eyes.position;
            Vector3 to = PlayerPoint() - eye;
            float dist = to.magnitude;
            if (dist > sightRange * Visibility()) return false;
            if (dist > 1.8f && PlayerCovered()) return false;   // agachado bajo una cama/mesa: no lo ve salvo muy cerca
            Vector3 flat = new(to.x, 0f, to.z);
            if (flat.sqrMagnitude > 0.01f && Vector3.Angle(transform.forward, flat) > sightAngle * 0.5f) return false;
            if (Physics.Raycast(eye, to / Mathf.Max(dist, 0.001f), out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
                return hit.collider.GetComponentInParent<MateoPlayerController>() != null;
            return true;
        }

        private bool CanHear()
        {
            if (TOBHidingSpot.PlayerHidden || TOBGuardPost.Active) return false;
            if (confineToHospital && !InLeash(player.transform.position, 0.4f)) return false;
            Vector3 v = playerCc ? playerCc.velocity : Vector3.zero; v.y = 0f;
            float s = v.magnitude;
            float r = player.IsCrouched ? (s > 0.3f ? hearCrouch : 0f) : s > 2f ? hearRun : s > 0.3f ? hearWalk : 0f;
            return r > 0f && (player.transform.position - transform.position).sqrMagnitude <= r * r;
        }

        private void Enter(State s)
        {
            Current = s; stateTime = 0f; hitDone = false; waiting = false;
            switch (s)
            {
                case State.Alert:
                    agent.isStopped = true; agent.ResetPath();
                    Anim(alertState, 0.12f); Sound(alertClip);
                    PlayerSpotted?.Invoke(this);
                    break;
                case State.Chase:
                    agent.isStopped = false; agent.speed = runSpeed; repathTimer = 0f; agent.stoppingDistance = 1.0f;
                    break;
                case State.Attack:
                    agent.isStopped = true; agent.ResetPath();
                    Anim(attackState, 0.08f); Sound(attackClip);
                    break;
                case State.Kill:
                    agent.isStopped = true; agent.ResetPath();
                    ShowGore(true);
                    if (killRig)
                    {
                        if (breathSrc) breathSrc.Stop();
                        TOBPlayerDeath.BeginClip(player, this, killRig);
                    }
                    else
                    {
                        if (closeKill && player)
                        {
                            Vector3 f = player.transform.position - transform.position; f.y = 0f;
                            f = f.sqrMagnitude > 0.01f ? f.normalized : transform.forward;
                            if (agent.enabled) agent.enabled = false;
                            transform.SetPositionAndRotation(player.transform.position - f * 0.75f, Quaternion.LookRotation(f));
                            if (animator) animator.speed = 1f;
                        }
                        if (!string.IsNullOrEmpty(screamClip)) Sound(Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + screamClip));
                        Anim(killState, 0.08f); Sound(killClip);
                        TOBPlayerDeath.Begin(player, transform, killLookAt ? killLookAt : eyes, killDuration);
                    }
                    break;
                case State.Search:
                    agent.isStopped = false; agent.speed = walkSpeed * 1.6f; agent.stoppingDistance = 0.3f;
                    agent.SetDestination(lastKnown);
                    searchTurn = 0f; searchedLockers = false;
                    break;
                case State.Patrol:
                    agent.isStopped = false; agent.speed = walkSpeed; agent.stoppingDistance = 0.3f;
                    NextPatrolPoint();
                    break;
            }
        }

        private bool initialized;

        private void Start()
        {
            { var an0 = animator ? animator : GetComponentInChildren<Animator>(); if (an0 && !an0.GetComponent<TOBMonsterAnimRelay>()) an0.gameObject.AddComponent<TOBMonsterAnimRelay>(); }   // los eventos «Footstep» se reciben en el objeto del Animator
            sprayBones = System.Array.FindAll(GetComponentsInChildren<Transform>(true), t => System.Text.RegularExpressions.Regex.IsMatch(t.name, @"Blood\d+_\d+"));
        }

        // las gotas del ataque venían animadas en el hueso y se «recogían» al acabar: ahora la sangre la pone TOBBloodFX
        private void LateUpdate()
        {
            if (sprayBones == null || Current != State.Attack) return;
            foreach (var b in sprayBones) if (b) b.localScale = Vector3.zero;
        }

        private void Update()
        {
            float of = (occ ? occ.Factor : 1f) * (TOBGuardPost.Active ? 0.25f : 1f);
            audioSrc.volume = of;
            if (breathSrc && Current != State.Kill) breathSrc.volume = of * (Current == State.Chase ? 0.9f : Current == State.Attack ? 0.8f : Current == State.Alert ? 0.5f : 0f);
            if (murmurSrc) murmurSrc.volume = 0f;   // el murmullo constante molestaba: apagado
            if (Time.time >= nextGrowl)
            {
                bool ch = Current == State.Chase, se = Current == State.Search;
                if ((ch || se) && growls != null && growls.Length > 0 && growls[0])
                {
                    audioSrc.pitch = UnityEngine.Random.Range(0.92f, 1.05f);
                    audioSrc.PlayOneShot(growls[UnityEngine.Random.Range(0, growls.Length)], ch ? 0.9f : 0.6f);
                    nextGrowl = Time.time + (ch ? UnityEngine.Random.Range(3.5f, 6.5f) : UnityEngine.Random.Range(7f, 12f));
                }
                else nextGrowl = Time.time + 1f;
            }
            if (Current == State.Kill) { if (!killRig && !closeKill && player) { Vector3 tp = player.transform.position - transform.position; tp.y = 0f; Face(tp, 540f); } return; }
            if (!agent.isOnNavMesh) { AnimMove(); return; }   // espera a que exista el NavMesh bajo el monstruo
            if (!initialized) { initialized = true; Enter(State.Patrol); }
            if (!EnsurePlayer()) { AnimMove(); return; }
            if (TOBPlayerDeath.Active && Current != State.Kill) { agent.isStopped = true; Anim(idleState, 0.3f); return; }

            if (Current != State.Kill) OpenDoorsAhead();
            PlayerVisible = CanSee();
            stateTime += Time.deltaTime;
            if (PlayerVisible) { lastSeen = Time.time; lastKnown = Confine(player.transform.position); }
            Vector3 toPlayer = player.transform.position - transform.position; toPlayer.y = 0f;
            float planar = toPlayer.magnitude;

            switch (Current)
            {
                case State.Patrol:
                    if (PlayerVisible) { Enter(State.Alert); break; }
                    if (CanHear()) { lastKnown = Confine(player.transform.position); Enter(State.Search); break; }
                    if (waiting) { waitTimer -= Time.deltaTime; if (waitTimer <= 0f) { waiting = false; NextPatrolPoint(); } }
                    else if (Arrived()) { waiting = true; waitTimer = UnityEngine.Random.Range(idleWait.x, idleWait.y); }
                    AnimMove();
                    break;

                case State.Alert:
                    Face(toPlayer, 360f);
                    if (stateTime >= alertDuration) Enter(State.Chase);
                    break;

                case State.Chase:
                    repathTimer -= Time.deltaTime;
                    if (repathTimer <= 0f) { repathTimer = 0.12f; agent.SetDestination(PlayerVisible ? Confine(player.transform.position) : lastKnown); }
                    if (PlayerVisible && planar <= attackRange && Time.time >= nextAttackAllowed) { Enter(State.Attack); break; }
                    if (!PlayerVisible && Time.time - lastSeen > loseSightSeconds) { PlayerLost?.Invoke(this); Enter(State.Search); break; }
                    if (!PlayerVisible && TOBHidingSpot.PlayerHidden && CheckHidingSpot()) break;
                    AnimMove();
                    break;

                case State.Attack:
                    Face(toPlayer, 540f);
                    if (!hitDone && stateTime >= attackHitTime)
                    {
                        hitDone = true;
                        if (planar <= attackRange * 1.35f && !TOBHidingSpot.PlayerHidden)
                        {
                            if (TOBPlayerHealth.NextHitKills) { Enter(State.Kill); break; }
                            TOBPlayerHealth.TakeHit(transform);
                        }
                    }
                    if (stateTime >= attackDuration) { nextAttackAllowed = Time.time + attackCooldown; Enter(State.Chase); }
                    break;

                case State.Kill:
                    if (!killRig) Face(toPlayer, 540f);
                    break;

                case State.Search:
                    if (PlayerVisible) { Enter(State.Chase); break; }
                    if (TOBHidingSpot.PlayerHidden && CheckHidingSpot()) break;
                    if (Arrived())
                    {
                        agent.isStopped = true;
                        transform.Rotate(0f, 55f * Mathf.Sin(searchTurn += Time.deltaTime * 1.4f) * Time.deltaTime * 3f, 0f);
                        Anim(idleState, 0.25f);
                        if (stateTime > searchSeconds + 3f || (stateTime > searchSeconds && searchTurn > 2f)) Enter(State.Patrol);
                    }
                    else AnimMove();
                    break;
            }
        }

        /// <summary>Si el jugador está escondido cerca: lo abre y lo mata (si lo vio entrar) o lo revisa a veces.</summary>
        private bool CheckHidingSpot()
        {
            var spot = TOBHidingSpot.Current;
            if (!spot) return false;
            float d = (spot.transform.position - transform.position).magnitude;
            if (d > 2.8f) return false;
            // llega al armario, lo olfatea unos segundos y se va (no lo abre): si la puerta se cerró, estás a salvo
            if (sniffUntil < 0f)
            {
                sniffUntil = Time.time + UnityEngine.Random.Range(3.5f, 5.5f);
                agent.isStopped = true; agent.ResetPath(); Anim(idleState, 0.25f);
            }
            Vector3 toSpot = spot.transform.position - transform.position; toSpot.y = 0f;
            Face(toSpot, 200f);
            if (Time.time >= sniffUntil)
            {
                sniffUntil = -1f; searchedLockers = true; PlayerLost?.Invoke(this);
                Enter(State.Patrol);
            }
            return true;
        }
        private float sniffUntil = -1f;

        private float doorTimer;
        private void OpenDoorsAhead()
        {
            doorTimer -= Time.deltaTime; if (doorTimer > 0f) return;
            doorTimer = 0.1f;
            Vector3 probe = transform.position + transform.forward * 0.9f;
            var d = TOBDoor.Nearest(probe, doorRange * 0.75f);
            if (d && !d.IsOpen && !d.isLocker && !openingDoor)
            {
                bool hunting = Current == State.Chase || Current == State.Search;
                if (hunting) { d.Open(transform.position, 0.28f, true); return; }
                // patrulla: se para, alarga la mano a la manilla, la gira y empuja (como una persona)
                if (!doorArm) doorArm = TOBArmReach.ForMonster(gameObject, 0.3f);
                Vector3 knob = d.HandlePoint(transform.position, out Vector3 push);
                if (doorArm == null || !doorArm.Ready) { d.Open(transform.position, 0.8f, false); return; }
                if ((knob - doorArm.Shoulder).magnitude > doorArm.ReachLength * 0.95f) return;     // aún lejos: sigue andando hasta tener la manilla al alcance
                openingDoor = true;
                if (agent && agent.enabled) agent.isStopped = true;
                Vector3 to = knob - transform.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to.normalized);
                Vector3 from = transform.position;
                doorArm.Play(knob, push, () => d.Open(from, 0.9f, false), () =>
                {
                    openingDoor = false;
                    if (agent && agent.enabled && Current != State.Kill && Current != State.Attack) agent.isStopped = false;
                }, 1.5f);
            }
        }
        private TOBArmReach doorArm; private bool openingDoor;
        public bool OpeningDoor => openingDoor;

        private bool Arrived() => !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.25f;

        private void NextPatrolPoint()
        {
            Vector3 dest;
            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                if (randomPatrol && patrolPoints.Length > 3)
                {
                    // salta a un punto al azar, con preferencia por cambiar de piso (sube/baja escaleras, llega al sótano)
                    Vector3 me = transform.position; bool otherFloor = UnityEngine.Random.value < 0.6f; int pick = -1;
                    for (int tries = 0; tries < 12; tries++)
                    {
                        int i = UnityEngine.Random.Range(0, patrolPoints.Length); Vector3 p = patrolPoints[i].position;
                        if (i == patrolIndex || (p - me).sqrMagnitude < 36f) continue;
                        if (otherFloor && Mathf.Abs(p.y - me.y) < 2.5f) continue;
                        pick = i; break;
                    }
                    patrolIndex = pick >= 0 ? pick : (patrolIndex + 1) % patrolPoints.Length;
                }
                else patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                dest = patrolPoints[patrolIndex].position;
            }
            else
            {
                Vector3 rnd = startPos + UnityEngine.Random.insideUnitSphere * wanderRadius; rnd.y = startPos.y;
                dest = NavMesh.SamplePosition(rnd, out NavMeshHit h, wanderRadius, NavMesh.AllAreas) ? h.position : startPos;
            }
            agent.isStopped = false; agent.speed = walkSpeed;
            agent.SetDestination(dest);
        }

        private void Face(Vector3 dir, float degPerSec)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), degPerSec * Time.deltaTime);
        }

        private void AnimMove()
        {
            bool moving = agent.isOnNavMesh && !agent.isStopped && agent.velocity.sqrMagnitude > 0.04f;
            Anim(!moving ? idleState : Current == State.Chase ? runState : walkState, 0.2f);
            if (animator)
            {
                if (!moving) animator.speed = 1f;
                else
                {
                    float v = agent.velocity.magnitude;
                    float clip = Current == State.Chase ? runClipSpeed : walkClipSpeed;
                    animator.speed = Mathf.Clamp(v / Mathf.Max(0.1f, clip), 0.55f, 1.35f);
                }
            }
        }

        private void Anim(string state, float fade)
        {
            if (!animator || string.IsNullOrEmpty(state) || state == animNow) return;
            animNow = state;
            if (state != walkState && state != runState) animator.speed = 1f;
            animator.CrossFadeInFixedTime(state, fade, 0);
        }

        private void Sound(AudioClip c) { if (c) audioSrc.PlayOneShot(c, 1f); }

        /// <summary>Evento de animación para los pasos.</summary>
        public void Footstep()
        {
            if (footsteps == null || footsteps.Length == 0) return;
            audioSrc.pitch = UnityEngine.Random.Range(0.88f, 1.06f);
            audioSrc.PlayOneShot(footsteps[UnityEngine.Random.Range(0, footsteps.Length)], Current == State.Chase ? 1f : 0.35f);
        }

        /// <summary>Lo llama la prueba y futuros sustos: lo pone a perseguir ya.</summary>
        /// <summary>Oyó un ruido: va a mirar de dónde vino (búsqueda). Si ve a Mateo por el camino, persigue.</summary>
        public void Investigate(Vector3 where) { lastKnown = Confine(where); Enter(State.Search); }

        public void ForceChase(Vector3 playerPos) { lastKnown = playerPos; lastSeen = Time.time; Enter(State.Chase); }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
            Vector3 p = (eyes ? eyes.position : transform.position);
            Gizmos.DrawWireSphere(transform.position, attackRange);
            Vector3 l = Quaternion.Euler(0, -sightAngle * 0.5f, 0) * transform.forward, r = Quaternion.Euler(0, sightAngle * 0.5f, 0) * transform.forward;
            Gizmos.DrawLine(p, p + l * sightRange); Gizmos.DrawLine(p, p + r * sightRange);
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, hearRun); Gizmos.DrawWireSphere(transform.position, hearWalk);
        }
    }
}
