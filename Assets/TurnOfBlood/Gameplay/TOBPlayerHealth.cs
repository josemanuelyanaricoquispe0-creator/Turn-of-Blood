using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// «Salud» estilo Outlast: no hay barra. Cada zarpazo que conecta cuenta un golpe: la pantalla se pone roja y la
    /// cámara tiembla. Se sobreviven 3 golpes; el 4.º mata. Sin golpes durante un rato, el daño se recupera poco a poco
    /// (más rápido escondido).
    /// </summary>
    public sealed class TOBPlayerHealth : MonoBehaviour
    {
        public const int SurvivableHits = 3;
        public static int Hits { get; private set; }
        public static bool LastHitWasLethal { get; private set; }
        public static event Action<int> HitTaken;

        private static TOBPlayerHealth inst;
        private float lastHit;
        private AudioSource src;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => Ensure(true);
            Ensure(true);
        }

        private static void Ensure(bool reset)
        {
            if (!FindFirstObjectByType<MateoPlayerController>()) return;
            if (reset) { Hits = 0; TOBDamageFX.ClearAll(); }
            if (inst) return;
            var g = new GameObject("TOB_Salud");
            inst = g.AddComponent<TOBPlayerHealth>();
        }

        private void Awake()
        {
            src = gameObject.AddComponent<AudioSource>();
            src.spatialBlend = 0f; src.playOnAwake = false;
        }

        private void OnDestroy() { if (inst == this) inst = null; }

        public static void ResetHealth() { Hits = 0; TOBDamageFX.ClearAll(); }

        /// <summary>true si el golpe que viene es el que mata.</summary>
        public static bool NextHitKills => Hits >= SurvivableHits;

        /// <summary>Un golpe que conecta pero no mata: pantalla roja, cámara, sonido y empujón.</summary>
        public static void TakeHit(Transform from)
        {
            Ensure(false);
            if (!inst) return;
            Hits++; inst.lastHit = Time.time;
            TOBDamageFX.Hit(Hits);
            var p = FindFirstObjectByType<MateoPlayerController>();
            if (p)
            {
                p.KickPitch = UnityEngine.Random.Range(5f, 9f);
                p.KickYaw = UnityEngine.Random.Range(-8f, 8f);
                p.KickRoll = UnityEngine.Random.Range(-10f, 10f);
                if (from) inst.StartCoroutine(inst.Knock(p, from));
            }
            inst.Play("Zarpazo_Impacto", 1f); inst.Play("Mateo_Golpe", 1f);
            if (p && from) TOBBloodFX.Splash(p.transform.position + Vector3.up * 1.35f, (p.transform.position - from.position + Vector3.up * 0.15f), 1.1f);
            HitTaken?.Invoke(Hits);
        }

        private IEnumerator Knock(MateoPlayerController p, Transform from)
        {
            var cc = p.GetComponent<CharacterController>();
            if (!cc || !cc.enabled) yield break;
            Vector3 dir = p.transform.position - from.position; dir.y = 0f; dir.Normalize();
            for (float t = 0f; t < 0.28f; t += Time.deltaTime)
            {
                if (!cc || !cc.enabled) yield break;
                cc.Move(dir * (5.5f * (1f - t / 0.28f)) * Time.deltaTime);
                yield return null;
            }
        }

        private void Play(string clip, float vol)
        {
            var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + clip);
            if (c) src.PlayOneShot(c, vol);
        }

        private void Update()
        {
            if (Hits <= 0) return;
            float wait = TOBHidingSpot.PlayerHidden ? 18f : 55f;
            if (Time.time - lastHit > wait && !TurnOfBlood.UI.TOBPlayerDeath.Active) { Hits--; lastHit = Time.time; }
        }
    }
}
