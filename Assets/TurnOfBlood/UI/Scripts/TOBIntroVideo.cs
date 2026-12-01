using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace TurnOfBlood.UI
{
    /// <summary>
    /// Intro cinemática a pantalla completa al empezar una partida nueva. Los videos están en
    /// StreamingAssets/TOB_Intro. Se salta manteniendo Espacio, Intro, Esc o el clic izquierdo.
    /// Si el video falta o falla, la partida empieza igual.
    /// </summary>
    public static class TOBIntroVideo
    {
        private const float HoldToSkip = 1.1f;

        /// <summary>Segundos que se vieron de la última intro (lo usa la prueba automática).</summary>
        public static double LastSeconds { get; private set; }

        private static string VideoPath()
        {
            bool subtitled = TOBLoc.Language == 0 && TOBSettings.Subtitles;
            return Path.Combine(Application.streamingAssetsPath, "TOB_Intro", subtitled ? "Intro_sub_es.mp4" : "Intro_sin_sub.mp4");
        }

        public static IEnumerator Play(TOBUISkin skin)
        {
            LastSeconds = 0;
            string path = VideoPath();
            if (!File.Exists(path)) { Debug.LogWarning("[TOBIntroVideo] Falta " + path); yield break; }

            var canvas = TOBUI.Canvas("Intro_Canvas", 60);
            var back = TOBUI.Rect("Intro_Fondo", canvas.transform).Stretch().gameObject.AddComponent<Image>();
            back.color = Color.black;
            var rt = TOBUI.Rect("Intro_Video", canvas.transform).Stretch();
            var screen = rt.gameObject.AddComponent<RawImage>(); screen.color = Color.black; screen.raycastTarget = false;
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent; fit.aspectRatio = 16f / 9f;
            var hint = TOBUI.LocText(canvas.transform, "Intro_Saltar", "intro.skip", skin.regular, 20, new Color(0.75f, 0.73f, 0.7f), TextAnchor.MiddleRight, 0.12f, true);
            hint.rectTransform.Place(new Vector2(1, 0), new Vector2(-60, 40), new Vector2(700, 34));
            var bar = TOBUI.Rect("Intro_Barra", canvas.transform).Place(new Vector2(1, 0), new Vector2(-60, 28), new Vector2(0, 4));
            bar.gameObject.AddComponent<Image>().color = new Color(0.7f, 0.06f, 0.04f);

            var target = new RenderTexture(1920, 1080, 0) { name = "RT_Intro" };
            var audio = canvas.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.spatialBlend = 0f; audio.ignoreListenerPause = true;
            var player = canvas.gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false; player.isLooping = false;
            player.source = VideoSource.Url; player.url = path;
            player.renderMode = VideoRenderMode.RenderTexture; player.targetTexture = target;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;   // así respeta el volumen del juego
            player.controlledAudioTrackCount = 1; player.EnableAudioTrack(0, true); player.SetTargetAudioSource(0, audio);

            bool failed = false, ended = false;
            player.errorReceived += (_, message) => { Debug.LogWarning("[TOBIntroVideo] " + message); failed = true; };
            player.loopPointReached += _ => ended = true;

            Cursor.visible = false;
            player.Prepare();
            for (float t = 0; !player.isPrepared && !failed && t < 8f; t += Time.unscaledDeltaTime) yield return null;

            if (player.isPrepared && !failed)
            {
                player.Play();
                screen.texture = target;
                float held = 0f, hintTime = 4f, stuck = 0f, age = 0f;
                bool released = false;   // la tecla con la que se eligió «Nueva partida» no cuenta
                double last = -1;
                while (!ended && !failed)
                {
                    float dt = Time.unscaledDeltaTime;
                    age += dt;
                    screen.color = player.time > 0.05 ? Color.white : Color.black;

                    var k = Keyboard.current; var m = Mouse.current;
                    bool skipKey = (k != null && (k.spaceKey.isPressed || k.enterKey.isPressed || k.escapeKey.isPressed)) || (m != null && m.leftButton.isPressed);
                    if (!skipKey) released = true;
                    held = released && skipKey && age > 0.5f ? held + dt : 0f;
                    if (held >= HoldToSkip) break;

                    if ((k != null && k.anyKey.isPressed) || (m != null && m.leftButton.isPressed)) hintTime = 2.5f;
                    hintTime -= dt;
                    var c = hint.color; c.a = Mathf.Clamp01(hintTime); hint.color = c;
                    bar.sizeDelta = new Vector2(260f * Mathf.Clamp01(held / HoldToSkip), 4f);

                    // si el video se queda congelado no se bloquea la partida
                    bool advancing = player.time > last + 0.001;
                    if (advancing) last = player.time;
                    stuck = advancing || !Application.isFocused ? 0f : stuck + dt;
                    if (stuck > 6f) break;
                    LastSeconds = player.time;
                    yield return null;
                }

                // fundido corto a negro, con el sonido bajando
                for (float t = 0; t < 0.4f; t += Time.unscaledDeltaTime)
                {
                    float a = 1f - t / 0.4f;
                    screen.color = new Color(a, a, a, 1f); audio.volume = a;
                    yield return null;
                }
                player.Stop();
            }

            screen.color = Color.black;
            Object.Destroy(canvas.gameObject);
            target.Release();
            Object.Destroy(target);
        }
    }
}
