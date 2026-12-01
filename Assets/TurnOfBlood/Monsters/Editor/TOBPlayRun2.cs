using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Lanza la prueba jugada con teclado virtual (ver TOBPlayTest2). Sin -quit:
    /// Unity.exe -batchmode -projectPath … -executeMethod TurnOfBlood.EditorTools.TOBPlayRun2.Run</summary>
    [InitializeOnLoad]
    public static class TOBPlayRun2
    {
        static TOBPlayRun2()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("TOBTestRun2", false)) { SessionState.SetBool("TOBTestRun2", false); EditorApplication.Exit(0); }
            };
        }

        public static void Run()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/tob_test2.flag", "1");
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity");
            SessionState.SetBool("TOBTestRun2", true);
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.isPlaying = true;
        }
    }
}
