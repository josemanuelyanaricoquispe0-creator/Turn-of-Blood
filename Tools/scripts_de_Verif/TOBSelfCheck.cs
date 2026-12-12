using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TurnOfBlood
{
    /// <summary>Autoprueba del juego compilado: solo si se abre con «-tobcheck». Entra al hospital, anota qué cargó, guarda una captura y cierra.</summary>
    public sealed class TOBSelfCheck : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-tobcheck") < 0) return;
            var g = new GameObject("TOB_Autoprueba"); DontDestroyOnLoad(g); g.AddComponent<TOBSelfCheck>();
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return new WaitForSecondsRealtime(5f);
            Debug.Log("TOBCHECK menu escena=" + SceneManager.GetActiveScene().name);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "tobcheck_menu.png"));
            yield return new WaitForSecondsRealtime(1f);
            SceneManager.LoadScene("TOB_Hospital_V013_Mateo");
            yield return new WaitForSecondsRealtime(20f);
            var n = TOBNight.Instance;
            Debug.Log($"TOBCHECK juego escena={SceneManager.GetActiveScene().name} noche={(n != null)} rondas={(n ? n.Rounds.Count : 0)} tormenta={(TOBStorm.Instance != null)} generador={(TOBPowerGear.Instance != null)} limites={(GameObject.Find("TOB_Limites") != null)} fps={1f / Mathf.Max(0.001f, Time.smoothDeltaTime):F0}");
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "tobcheck_juego.png"));
            yield return new WaitForSecondsRealtime(3f);
            Application.Quit();
        }
    }
}
