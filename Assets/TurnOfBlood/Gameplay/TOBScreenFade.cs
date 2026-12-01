using System.Collections;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>Fundido a negro de pantalla completa (OnGUI). Uso: yield return TOBScreenFade.To(1f, 0.4f).</summary>
    public sealed class TOBScreenFade : MonoBehaviour
    {
        public static float Alpha { get; private set; }
        private static TOBScreenFade host;
        private static Texture2D tex;

        private static void Ensure()
        {
            if (host) return;
            var go = new GameObject("TOB_ScreenFade"); DontDestroyOnLoad(go); host = go.AddComponent<TOBScreenFade>();
            tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.black); tex.Apply();
        }

        public static void Set(float a) { Ensure(); Alpha = Mathf.Clamp01(a); }

        public static IEnumerator To(float target, float time)
        {
            Ensure(); float from = Alpha;
            for (float t = 0f; t < time; t += Time.deltaTime) { Alpha = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, t / time)); yield return null; }
            Alpha = target;
        }

        private void OnGUI()
        {
            if (Alpha <= 0.002f) return;
            GUI.depth = -1000;
            var c = GUI.color; GUI.color = new Color(1f, 1f, 1f, Alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), tex);
            GUI.color = c;
        }
    }
}
