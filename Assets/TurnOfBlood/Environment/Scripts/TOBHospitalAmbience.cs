using UnityEngine;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>
    /// Ambiente del hospital abandonado: zumbido eléctrico y ventilación en bucle, y cada cierto tiempo
    /// un ruido lejano en 3D alrededor de Mateo (metal, crujidos, una puerta, pasos que no son suyos).
    /// Sonidos en Resources/TOBSonidos/Hospital. Se crea solo en escenas con Mateo (no en el menú).
    /// </summary>
    public sealed class TOBHospitalAmbience : MonoBehaviour
    {
        public float ambienceVolume = 0.45f;
        public Vector2 eventInterval = new(14f, 38f);
        public float eventVolume = 0.8f;

        private AudioSource loop;
        private AudioSource[] pool;
        private AudioClip[] events;
        private Transform listener;
        private float nextEvent;
        private int lastEvent = -1, poolIndex;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate(s);
            TryCreate(SceneManager.GetActiveScene());
        }

        private static void TryCreate(Scene s)
        {
            if (s.name == "TOB_Menu_Principal" || FindFirstObjectByType<TOBHospitalAmbience>()) return;
            if (!FindFirstObjectByType<MateoPlayerController>()) return;
            if (!Resources.Load<AudioClip>("TOBSonidos/Hospital/Ambiente_Hospital")) return;
            new GameObject("TOB_Ambiente_Hospital").AddComponent<TOBHospitalAmbience>();
        }

        private void Start()
        {
            loop = gameObject.AddComponent<AudioSource>();
            loop.clip = Resources.Load<AudioClip>("TOBSonidos/Hospital/Ambiente_Hospital");
            loop.loop = true; loop.spatialBlend = 0f; loop.volume = 0f; loop.playOnAwake = false;
            loop.Play();
            string[] names = { "Lejano_Metal_0", "Lejano_Metal_1", "Lejano_Metal_2", "Crujido_0", "Crujido_1", "Crujido_2", "Puerta_Lejana", "Paso_Lejano_0", "Paso_Lejano_1" };
            events = new AudioClip[names.Length];
            for (int i = 0; i < names.Length; i++) events[i] = Resources.Load<AudioClip>("TOBSonidos/Hospital/" + names[i]);
            pool = new AudioSource[3];
            for (int i = 0; i < pool.Length; i++)
            {
                var go = new GameObject("Ruido_Lejano_" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear; s.minDistance = 3f; s.maxDistance = 45f;
                s.dopplerLevel = 0f; s.playOnAwake = false; s.spread = 60f;
                pool[i] = s;
            }
            nextEvent = Time.time + Random.Range(6f, 12f);
        }

        private void Update()
        {
            if (!listener)
            {
                var l = FindFirstObjectByType<AudioListener>();
                if (l) listener = l.transform;
            }
            loop.volume = Mathf.MoveTowards(loop.volume, ambienceVolume, Time.deltaTime * 0.15f);
            if (Time.time < nextEvent || !listener || events.Length == 0) return;
            nextEvent = Time.time + Random.Range(eventInterval.x, eventInterval.y);
            int i;
            do { i = Random.Range(0, events.Length); } while (i == lastEvent && events.Length > 1);
            lastEvent = i;
            if (!events[i]) return;
            // a 10-25 m, en una dirección al azar (más a menudo detrás o a los lados)
            float ang = Random.Range(60f, 300f) + listener.eulerAngles.y;
            Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
            var src = pool[poolIndex++ % pool.Length];
            src.transform.position = listener.position + dir * Random.Range(10f, 25f) + Vector3.up * Random.Range(-1f, 2.5f);
            src.pitch = Random.Range(0.85f, 1.05f);
            src.volume = eventVolume * Random.Range(0.6f, 1f);
            src.clip = events[i];
            src.Play();
        }
    }
}
