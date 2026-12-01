using System.Collections.Generic;
using TurnOfBlood.UI;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Subtítulos de las voces (que suenan en inglés). El idioma se lee en cada fotograma, así que si el jugador lo cambia
    /// a media frase el subtítulo cambia al momento. Se dibuja también en el menú y en pausa.
    /// </summary>
    public sealed class TOBSubtitles : MonoBehaviour
    {
        private static readonly Dictionary<string, (string es, string en)> Lines = new()
        {
            ["Voz_mateo"] = ("Mateo... Mateo...", "Mateo... Mateo..."),
            ["Voz_detras"] = ("Estoy justo detrás de ti.", "I am right behind you."),
            ["Voz_nomires"] = ("No mires atrás.", "Do not look back."),
            ["Voz_veo"] = ("Puedo verte.", "I can see you."),
            ["Voz_abre"] = ("Mateo... abre la puerta.", "Mateo... open the door."),
            ["Voz_dejaste"] = ("¿Por qué me dejaste sola?", "Why did you leave me alone?"),
            ["Voz_nosalgas"] = ("Ya no puedes irte.", "You cannot leave now."),
            ["Voz_nunca"] = ("Nunca se fueron a casa.", "They never went home."),
            ["Voz_cerca"] = ("Acércate.", "Come closer."),
            ["Voz_frio"] = ("Hace tanto frío aquí abajo.", "It is so cold down here."),
            ["Voz_enfermera"] = ("Es hora de tu medicina, Mateo.", "It is time for your medicine, Mateo."),
            ["Voz_cirujano"] = ("Quieto. Esto te va a doler.", "Hold still. This is going to hurt."),
            ["Voz_mojada"] = ("Tengo tanto frío, Mateo.", "I am so cold, Mateo."),
            ["Voz_puerta"] = ("Déjame entrar.", "Let me in."),
            ["Voz_cosidos"] = ("Míranos. ¡Míranos!", "Look at us. Look at us!"),
            ["Voz_sonriente"] = ("¿Por qué no sonríes?", "Why aren't you smiling?"),
            ["Voz_vendado"] = ("No me dejes aquí abajo.", "Don't leave me down here."),
            ["Voz_manos"] = ("Quédate con nosotros.", "Stay with us."),
            ["mateo_shit"] = ("¡Mierda!", "Oh, shit!"),
            ["mateo_holy"] = ("¡Santa mierda!", "Holy shit!"),
            ["mateo_wtf"] = ("¿Qué carajos fue eso?", "What the fuck was that?"),
            ["mateo_son"] = ("¡Hijo de puta!", "Son of a bitch!"),
            ["mateo_fuck3"] = ("¡Puta, puta, puta!", "Fuck, fuck, fuck!"),
            ["mateo_jesus"] = ("¡Dios mío!", "Jesus Christ!"),
            ["mateo_hell"] = ("¿Qué demonios fue eso?", "What the hell was that?"),
            ["mateo_damn"] = ("¡Maldita sea! ¡Maldita sea!", "Damn it! Damn it!"),
            ["mateo_notagain"] = ("Otra vez no. Otra puta vez no.", "Not again. Not fucking again."),
            ["mateo_calm"] = ("Bien. Bien. Respira, Mateo.", "Okay. Okay. Breathe, Mateo."),
        };

        private static TOBSubtitles instance;
        private string key; private float from, until;
        private GUIStyle style;

        /// <summary>El texto que se está mostrando ahora, en el idioma actual (vacío si no hay).</summary>
        public static string Current => instance && instance.key != null && Time.unscaledTime < instance.until ? Text(instance.key) : "";

        private static string Text(string k) => Lines.TryGetValue(k, out var l) ? (TOBLoc.Language == 0 ? l.es : l.en) : "";

        /// <summary>Muestra el subtítulo de una voz durante lo que dure.</summary>
        public static void Show(string clip, float seconds)
        {
            if (!Lines.ContainsKey(clip)) return;
            if (!instance)
            {
                var g = new GameObject("TOB_Subtitulos"); DontDestroyOnLoad(g);
                instance = g.AddComponent<TOBSubtitles>();
            }
            instance.key = clip; instance.from = Time.unscaledTime; instance.until = Time.unscaledTime + Mathf.Clamp(seconds, 2f, 6f);
        }

        private void OnGUI()
        {
            string text = Current; if (text.Length == 0) return;
            float H = Screen.height, W = Screen.width;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            var skin = TOBUISkin.Load(); if (skin && skin.bold) style.font = skin.bold;
            style.fontSize = Mathf.RoundToInt(H * 0.033f);
            float a = Mathf.Clamp01((Time.unscaledTime - from) * 5f) * Mathf.Clamp01((until - Time.unscaledTime) * 3f);
            var size = style.CalcSize(new GUIContent(text));
            float w = Mathf.Min(size.x + H * 0.05f, W * 0.9f), h = H * 0.06f;
            var r = new Rect((W - w) * 0.5f, H * 0.87f, w, h);
            GUI.depth = -200;
            GUI.color = new Color(0f, 0f, 0f, 0.62f * a); GUI.DrawTexture(r, Texture2D.whiteTexture);
            style.normal.textColor = new Color(0.93f, 0.9f, 0.84f, a); GUI.color = Color.white;
            GUI.Label(r, text, style);
        }
    }
}
