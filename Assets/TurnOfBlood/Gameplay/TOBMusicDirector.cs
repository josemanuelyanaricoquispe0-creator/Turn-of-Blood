using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Música del juego que sigue al peligro. Tres capas en bucle (calma grave, tensión, persecución) y dos golpes (aviso y muerte).
    ///   · calma: muy baja, con silencios largos al azar; casi nada fuera del hospital.
    ///   · tensión: sube cuando un monstruo te busca o está cerca.
    ///   · persecución: fuerte y rápida mientras te persigue; entra de golpe.
    ///   · escondido: la música se apaga casi del todo (queda el latido y la respiración); si el monstruo sigue cerca solo queda un pulso grave.
    /// Piezas propias sintetizadas (RECURSOS_3D/Sonidos_Sonniss_GDC2026/musica_miedo.py).
    /// </summary>
    public sealed class TOBMusicDirector : MonoBehaviour
    {
        private AudioSource calm, tens, chase, sting;
        private float vCalm, vTens, vChase, nextSilence, silenceUntil, lastSting;
        private bool wasDead;
        private TOBMonsterAI[] monsters = new TOBMonsterAI[0];
        private float nextScan;
        private MateoPlayerController player;

        private static AudioClip L(string n) => Resources.Load<AudioClip>("TOBSonidos/Musica/" + n);

        private static AudioSource Loop(GameObject go, string clip)
        {
            var s = go.AddComponent<AudioSource>(); s.clip = L(clip); s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.playOnAwake = false; s.priority = 20;
            if (s.clip) s.Play(); return s;
        }

        private void Start()
        {
            player = GetComponent<MateoPlayerController>();
            calm = Loop(gameObject, "Mus_Calma_Loop"); tens = Loop(gameObject, "Mus_Tension_Loop"); chase = Loop(gameObject, "Mus_Persecucion_Loop");
            sting = gameObject.AddComponent<AudioSource>(); sting.spatialBlend = 0f; sting.playOnAwake = false; sting.priority = 10;
            nextSilence = Time.time + Random.Range(20f, 40f);
            TOBMonsterAI.PlayerSpotted += OnSpotted;
        }

        private void OnDestroy() { TOBMonsterAI.PlayerSpotted -= OnSpotted; }

        private void OnSpotted(TOBMonsterAI m)
        {
            if (Time.time - lastSting < 6f || TOBHidingSpot.PlayerHidden) return;
            lastSting = Time.time; var c = L("Mus_Golpe_Aviso"); if (c && sting) sting.PlayOneShot(c, 0.9f);
        }

        private static bool Inside(Vector3 p) => p.x > -50f && p.x < 0.6f && p.z > -36f && p.z < 0.8f && p.y < 15f;

        private void Update()
        {
            if (!player) return;
            bool dead = TurnOfBlood.UI.TOBPlayerDeath.Active;
            if (dead && !wasDead) { var c = L("Mus_Golpe_Muerte"); if (c && sting) sting.PlayOneShot(c, 1f); }
            wasDead = dead;

            if (Time.time >= nextScan) { nextScan = Time.time + 1f; monsters = FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None); }
            Vector3 pp = player.transform.position;
            float chaseT = 0f, tensT = 0f;
            foreach (var m in monsters)
            {
                if (!m || !m.isActiveAndEnabled) continue;
                Vector3 d = m.transform.position - pp; float dist = new Vector2(d.x, d.z).magnitude + Mathf.Abs(d.y) * 2f;
                switch (m.Current)
                {
                    case TOBMonsterAI.State.Chase: case TOBMonsterAI.State.Attack: case TOBMonsterAI.State.Kill: if (dist < 60f) chaseT = Mathf.Max(chaseT, 1f); break;
                    case TOBMonsterAI.State.Alert: tensT = Mathf.Max(tensT, 1f); break;
                    case TOBMonsterAI.State.Search: tensT = Mathf.Max(tensT, Mathf.Clamp01(1.15f - dist / 26f)); break;
                    default: tensT = Mathf.Max(tensT, Mathf.Clamp01(1f - dist / 15f) * 0.6f); break;
                }
            }

            bool inside = Inside(pp);
            if (Time.time >= nextSilence) { silenceUntil = Time.time + Random.Range(9f, 16f); nextSilence = silenceUntil + Random.Range(25f, 55f); }
            bool silent = Time.time < silenceUntil;
            float calmT = silent ? 0f : (inside ? 0.30f : 0.08f);

            bool hidden = TOBHidingSpot.PlayerHidden;
            if (hidden) { calmT = 0f; tensT = tensT * 0.5f; chaseT = chaseT > 0f ? 0.28f : 0f; }
            if (TOBGuardPost.Active) { calmT = Mathf.Min(calmT, 0.1f); tensT *= 0.5f; chaseT *= 0.3f; }
            if (dead) { calmT = tensT = chaseT = 0f; }
            if (chaseT > 0.5f) { calmT = 0f; tensT *= 0.35f; }   // en persecución solo manda un ritmo

            float dt = Time.deltaTime;
            vChase = Mathf.MoveTowards(vChase, chaseT, dt * (chaseT > vChase ? 1.4f : 0.3f));
            vTens = Mathf.MoveTowards(vTens, tensT, dt * (tensT > vTens ? 0.45f : 0.25f));
            vCalm = Mathf.MoveTowards(vCalm, calmT, dt * 0.18f);
            if (calm) calm.volume = vCalm * TOBScareDirector.Duck; if (tens) tens.volume = vTens * 0.62f * TOBScareDirector.Duck; if (chase) chase.volume = vChase * 1.0f;
        }
    }
}
