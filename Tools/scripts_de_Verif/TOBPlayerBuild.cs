using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Compila el juego para Windows de 64 bits (solo menú y hospital) en D:\TurnOfBlood_Build.</summary>
    public static class TOBPlayerBuild
    {
        public static void Run()
        {
            const string outDir = @"D:\TurnOfBlood_Build\TurnOfBlood";
            Directory.CreateDirectory(outDir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/TurnOfBlood/Scenes/TOB_Menu_Principal.unity", "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity" },
                locationPathName = Path.Combine(outDir, "TurnOfBlood.exe"),
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            var errors = report.steps.SelectMany(st => st.messages).Where(m => m.type == LogType.Error || m.type == LogType.Exception).Select(m => m.content).Distinct().Take(20);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/PlayerBuild.txt", $"resultado={s.result} errores={s.totalErrors} avisos={s.totalWarnings} tamaño={s.totalSize / (1024 * 1024)} MB\n" + string.Join("\n", errors));
            EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
