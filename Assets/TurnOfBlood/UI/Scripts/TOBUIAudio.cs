using UnityEngine;

namespace TurnOfBlood.UI
{
    /// <summary>
    /// Sonidos de la interfaz (Resources/TOBSonidos): moverse entre opciones, aceptar, atrás, cambiar un valor,
    /// diálogo y ambiente del menú. Suenan también con el juego en pausa. El volumen sigue la opción «Volumen».
    /// </summary>
    public static class TOBUIAudio
    {
        private static AudioSource fx, amb;
        private static TOBUIAudioHost host;
        private static AudioClip move, accept, back, change, dialog, ambience;
        private static float suppressUntil, lastChange;

        private static void Ensure()
        {
            if (fx) return;
            var go = new GameObject("TOB_UI_Audio");
            Object.DontDestroyOnLoad(go);
            fx = go.AddComponent<AudioSource>();
            fx.playOnAwake = false; fx.spatialBlend = 0f; fx.ignoreListenerPause = true;
            amb = go.AddComponent<AudioSource>();
            amb.playOnAwake = false; amb.loop = true; amb.spatialBlend = 0f; amb.ignoreListenerPause = true; amb.volume = 0f;
            host = go.AddComponent<TOBUIAudioHost>();
            host.source = amb;
            move = Resources.Load<AudioClip>("TOBSonidos/UI_Mover");
            accept = Resources.Load<AudioClip>("TOBSonidos/UI_Aceptar");
            back = Resources.Load<AudioClip>("TOBSonidos/UI_Atras");
            change = Resources.Load<AudioClip>("TOBSonidos/UI_Cambiar");
            dialog = Resources.Load<AudioClip>("TOBSonidos/UI_Dialogo");
            ambience = Resources.Load<AudioClip>("TOBSonidos/Musica_Menu");
        }

        private static void Play(AudioClip c, float vol)
        {
            Ensure();
            if (c) fx.PlayOneShot(c, vol);
        }

        /// <summary>Evita el «tic» de moverse cuando una pantalla selecciona su primera opción sola.</summary>
        public static void Suppress(float seconds = 0.15f) => suppressUntil = Time.unscaledTime + seconds;

        public static void Move() { if (Time.unscaledTime >= suppressUntil) { Ensure(); Play(move, 0.55f); } }
        public static void Accept() { Ensure(); Play(accept, 0.8f); Suppress(); }
        public static void Back() { Ensure(); Play(back, 0.8f); Suppress(); }
        public static void Dialog() { Ensure(); Play(dialog, 0.75f); Suppress(0.25f); }

        public static void Change()
        {
            if (Time.unscaledTime - lastChange < 0.06f) return;   // la barra arrastrada no satura
            lastChange = Time.unscaledTime;
            Ensure(); Play(change, 0.6f);
        }

        /// <summary>Ambiente en bucle del menú; volume 0 lo apaga con fundido.</summary>
        public static void Ambience(float volume, float fadeSeconds)
        {
            Ensure();
            if (!ambience) return;
            if (volume > 0f && !amb.isPlaying) { amb.clip = ambience; amb.volume = 0f; amb.Play(); }
            host.target = volume;
            host.rate = fadeSeconds > 0f ? Mathf.Max(0.01f, Mathf.Abs(volume - amb.volume) / fadeSeconds) : 100f;
        }
    }

    /// <summary>Hace los fundidos del ambiente (con tiempo real, sirve en pausa).</summary>
    public sealed class TOBUIAudioHost : MonoBehaviour
    {
        public AudioSource source;
        public float target, rate = 1f;

        private void Update()
        {
            if (!source) return;
            source.volume = Mathf.MoveTowards(source.volume, target, rate * Time.unscaledDeltaTime);
            if (target <= 0f && source.volume <= 0f && source.isPlaying) source.Stop();
        }
    }
}
