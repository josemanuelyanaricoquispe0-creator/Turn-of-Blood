using UnityEngine;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// Ambiente sonoro del juego: zumbido grave dentro del hospital, bosque oscuro fuera, y sustos sonoros lejanos
    /// (arañazos, golpes de metal, susurros, llantos, caja de música...) en posiciones al azar alrededor del jugador.
    /// Se añade solo a Mateo. Los sonidos son de los paquetes de Sonniss GDC 2026 (ver RECURSOS_3D/Sonidos_Sonniss_GDC2026).
    /// </summary>
    public sealed class TOBAmbientAudio : MonoBehaviour
    {
        private static readonly string[] Scares =
        {
            "Susto_Rasguno", "Susto_Rasguno_Unas", "Susto_Metal_Golpe", "Susto_Metal_Arrastre", "Susto_Tuberia", "Susto_Susurro", "Susto_Llanto",
            "Susto_Risa", "Susto_Caja_Musica_A", "Susto_Caja_Musica_Cuerda", "Susto_Gorgoteo", "Susto_Lamento", "Susto_Silbido", "Susto_Caja_Ruido_A",
            "Susto_Caja_Ruido_B", "Susto_Chillido_Aire", "Susto_Insecto", "Papeles_Revolver", "Telefono_Dial", "Susto_Bestia_Grito"
        };
        private static readonly string[] Big = { "Susto_Bajo_A", "Susto_Bajo_B", "Susto_Bajo_C", "Susto_Oleada", "Susto_Metal_Chirrido" };

        private AudioSource hosp, forest;
        private float next, hospVol, forestVol;
        private MateoPlayerController player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => AttachAll();
            AttachAll();
        }

        private static void AttachAll()
        {
            foreach (var p in FindObjectsByType<MateoPlayerController>(FindObjectsSortMode.None))
            {
                if (!p.GetComponent<TOBAmbientAudio>()) p.gameObject.AddComponent<TOBAmbientAudio>();
                if (!p.GetComponent<TOBMusicDirector>()) p.gameObject.AddComponent<TOBMusicDirector>();
                foreach (var an in p.GetComponentsInChildren<Animator>(true)) if (!an.GetComponent<TOBFootstepRelay>()) an.gameObject.AddComponent<TOBFootstepRelay>();
            }
        }

        private static AudioSource Loop(GameObject go, string clip)
        {
            var s = go.AddComponent<AudioSource>(); s.clip = Resources.Load<AudioClip>("TOBSonidos/Hospital/" + clip);
            s.loop = true; s.spatialBlend = 0f; s.volume = 0f; s.playOnAwake = false; if (s.clip) s.Play(); return s;
        }

        private void Start()
        {
            player = GetComponent<MateoPlayerController>();
            hosp = Loop(gameObject, "Amb_Hospital_Loop"); forest = Loop(gameObject, "Amb_Bosque_Loop");
            next = Time.time + Random.Range(25f, 45f);
        }

        private static bool InHospital(Vector3 p) => p.x > -50f && p.x < 0f && p.z > -36f && p.z < 0.5f && p.y < 15f;

        private void Update()
        {
            if (!player) return;
            Vector3 p = player.transform.position;
            bool inside = InHospital(p);
            bool dying = TurnOfBlood.UI.TOBPlayerDeath.Active;
            float th = inside ? 0.2f : 0.04f, tf = inside ? 0f : 0.28f;
            if (dying) { th = 0f; tf = 0f; }
            hospVol = Mathf.MoveTowards(hospVol, th, Time.deltaTime * 0.25f); forestVol = Mathf.MoveTowards(forestVol, tf, Time.deltaTime * 0.25f);
            if (hosp) hosp.volume = hospVol * TOBScareDirector.Duck; if (forest) forest.volume = forestVol;
            if (dying || MateoPlayerController.MenuOpen) return;

            if (Time.time >= next)
            {
                bool big = Random.value < 0.3f;
                var name = big ? Big[Random.Range(0, Big.Length)] : Scares[Random.Range(0, Scares.Length)];
                var clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + name);
                if (clip)
                {
                    Vector2 d = Random.insideUnitCircle.normalized * Random.Range(big ? 2f : 7f, big ? 4f : 16f);
                    Vector3 pos = p + new Vector3(d.x, Random.Range(0.5f, 2.2f), d.y);
                    var go = new GameObject("Susto_" + name); go.transform.position = pos;
                    var s = go.AddComponent<AudioSource>(); s.clip = clip; s.spatialBlend = big ? 0.4f : 1f; s.minDistance = 3f; s.maxDistance = 28f; s.rolloffMode = AudioRolloffMode.Linear;
                    s.volume = big ? Random.Range(0.7f, 1.0f) : Random.Range(0.2f, 0.55f); s.pitch = Random.Range(0.92f, 1.06f); s.Play();
                    Destroy(go, clip.length + 0.5f);
                }
                next = Time.time + Random.Range(35f, 85f);
            }
        }
    }
}
