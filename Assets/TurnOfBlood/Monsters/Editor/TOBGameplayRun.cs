using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Lanza la prueba automática del juego con monstruos (ver TOBGameplayTester). Línea de comandos (sin -quit):
    /// Unity.exe -batchmode -projectPath … -executeMethod TurnOfBlood.EditorTools.TOBGameplayRun.Run</summary>
    [InitializeOnLoad]
    public static class TOBGameplayRun
    {
        static TOBGameplayRun()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool("TOBTestRun", false)) { SessionState.SetBool("TOBTestRun", false); EditorApplication.Exit(0); }
            };
        }

        public static void Run()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/tob_test.flag", "1");
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity");
            SessionState.SetBool("TOBTestRun", true);
            EditorSceneManager.playModeStartScene = null;
            EditorApplication.isPlaying = true;
        }
    }
}
