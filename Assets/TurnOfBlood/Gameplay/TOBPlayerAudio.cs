using UnityEngine;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// Sonido del miedo del jugador: latido y respiración agitada que suben cuando un monstruo lo persigue, está cerca o
    /// ya lo hirió. Se añade solo a cualquier Mateo de la escena.
    /// </summary>
    public sealed class TOBPlayerAudio : MonoBehaviour
    {
        private AudioSource heart, fear;
        private float level;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => AttachAll();
            AttachAll();
        }

        private static void AttachAll()
        {
            foreach (var p in FindObjectsByType<MateoPlayerController>(FindObjectsSortMode.None))
                if (!p.GetComponent<TOBPlayerAudio>()) p.gameObject.AddComponent<TOBPlayerAudio>();
        }

        private AudioSource Loop(string clip)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.spatialBlend = 0f; s.loop = true; s.playOnAwake = false; s.volume = 0f;
            s.clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + clip);
            if (s.clip) s.Play();
            return s;
        }

        private void Awake() { heart = Loop("Jugador_Latido_Loop"); fear = Loop("Jugador_Respira_Miedo_Loop"); }

        private void Update()
        {
            float target = Mathf.Clamp01(TOBPlayerHealth.Hits / 3f * 0.85f);
            foreach (var m in FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(m.transform.position, transform.position);
                float near = Mathf.Clamp01(1f - d / 26f);
                float st = m.Current switch { TOBMonsterAI.State.Chase => 1f, TOBMonsterAI.State.Attack => 1f, TOBMonsterAI.State.Alert => 0.9f, TOBMonsterAI.State.Search => 0.55f, _ => 0.3f };
                target = Mathf.Max(target, near * st);
            }
            if (TOBHidingSpot.PlayerHidden) target = Mathf.Max(target * 0.8f, 0.35f);
            if (MateoPlayerController.MenuOpen && !TurnOfBlood.UI.TOBPlayerDeath.Active) target = 0f;
            level = Mathf.MoveTowards(level, target, 0.6f * Time.deltaTime);
            heart.volume = level * 0.85f; heart.pitch = 0.85f + level * 0.65f;
            fear.volume = 0f; fear.pitch = 0.9f + level * 0.35f;
        }
    }
}
