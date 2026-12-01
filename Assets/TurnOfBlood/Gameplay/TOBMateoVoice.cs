using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// La voz de Mateo: tras un susto suelta una palabrota en inglés («Oh, shit!», «What the fuck was that?»). Nunca repite
    /// la misma dos veces seguidas y deja un hueco entre una y otra para no cansar. Los subtítulos salen en español o inglés.
    /// </summary>
    public static class TOBMateoVoice
    {
        public static readonly string[] Shocked = { "mateo_shit", "mateo_holy", "mateo_son", "mateo_fuck3", "mateo_jesus", "mateo_damn" };
        public static readonly string[] Asking = { "mateo_wtf", "mateo_hell" };
        public static readonly string[] Quiet = { "mateo_notagain", "mateo_calm" };

        public static string LastClip { get; private set; } = "";
        private static float nextAllowed, pendingAt; private static string pending;
        private static AudioSource src;
        private static float cooldown = 14f;

        /// <summary>Cola una reacción. «chance» es la probabilidad de que hable; «delay» los segundos de espera (la pregunta llega más tarde).</summary>
        public static void Say(float chance, float delay = 0.8f, bool quiet = false)
        {
            if (Time.time < nextAllowed || Random.value > chance) return;
            var player = Object.FindFirstObjectByType<MateoPlayerController>();
            if (!player) return;
            if (!player.TryGetComponent<TOBMateoVoiceRunner>(out var run)) run = player.gameObject.AddComponent<TOBMateoVoiceRunner>();
            // tras un susto grande: primero el grito, y a veces la pregunta después («¿qué carajos fue eso?»)
            string[] pool = quiet ? Quiet : (Random.value < 0.35f ? Asking : Shocked);
            string clip; int guard = 0;
            do { clip = pool[Random.Range(0, pool.Length)]; } while (clip == LastClip && ++guard < 8);
            pending = clip; pendingAt = Time.time + delay;
            nextAllowed = Time.time + cooldown;
            run.enabled = true;
        }

        internal static void Tick(AudioSource a)
        {
            if (pending == null || Time.time < pendingAt) return;
            var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + pending);
            string k = pending; pending = null;
            if (!c) return;
            LastClip = k;
            a.PlayOneShot(c, 1f);
            TOBSubtitles.Show(k, c.length + 0.8f);
        }
    }

    /// <summary>Reproduce la cola de TOBMateoVoice con el altavoz de Mateo (no se oye más lejos ni más cerca: es su propia voz).</summary>
    public sealed class TOBMateoVoiceRunner : MonoBehaviour
    {
        private AudioSource a;
        private void Awake() { a = gameObject.AddComponent<AudioSource>(); a.spatialBlend = 0f; a.playOnAwake = false; a.volume = 0.95f; }
        private void Update() { if (!MateoPlayerController.MenuOpen) TOBMateoVoice.Tick(a); }
    }
}
