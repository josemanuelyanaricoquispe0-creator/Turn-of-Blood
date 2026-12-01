using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Lanza la prueba jugada con teclado virtual (ver TOBPlayTest2). Sin -quit:
    /// Unity.exe -batchmode -projectPath … -executeMethod TurnOfBlood.EditorTools.TOBNightRun.Run</summary>
    [InitializeOnLoad]
    public static class TOBNightRun
    {
        static TOBNightRun()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("TOBNightRunKey", false)) { SessionState.SetBool("TOBNightRunKey", false); EditorApplication.Exit(0); }
            };
        }

        public static void Run()
        {
            Directory.CreateDirectory("Logs");
            if (!File.Exists("Logs/tob_night.flag")) File.WriteAllText("Logs/tob_night.flag", "all");
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity");
            SessionState.SetBool("TOBNightRunKey", true);
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.isPlaying = true;
        }
    }
}
