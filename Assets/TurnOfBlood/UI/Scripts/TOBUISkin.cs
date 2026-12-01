using UnityEngine;
using UnityEngine.Video;

namespace TurnOfBlood.UI
{
    /// <summary>Recursos visuales compartidos por el menú principal y la pausa (lo genera TOBMenuBuilder en el editor).</summary>
    public sealed class TOBUISkin : ScriptableObject
    {
        public Font regular, bold;
        public Sprite capsule, panel, box, check, arrow, dot, fadeRight, white;
        public Sprite logo;
        public Texture2D loadingImage;
        public VideoClip background;

        private static TOBUISkin cached;
        public static TOBUISkin Load() => cached ? cached : (cached = Resources.Load<TOBUISkin>("TOB_UISkin"));
    }
}
