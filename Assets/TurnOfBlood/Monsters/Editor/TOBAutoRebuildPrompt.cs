using System.IO;
using UnityEditor;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Avisa (una vez por versión) cuando la escena del juego es más vieja que los scripts y ofrece reconstruirla.
    /// Sin esto, los cambios de armarios, puertas, garita y cámaras no llegan a la escena guardada.
    /// </summary>
    [InitializeOnLoad]
    public static class TOBAutoRebuildPrompt
    {
        public const int Version = 18;   // sube este número cuando cambie algo que exige reconstruir la escena
        private const string Stamp = "ProjectSettings/TOB_EscenaVersion.txt";

        private static double t0; private static bool done;

        static TOBAutoRebuildPrompt()
        {
            if (Application.isBatchMode) return;
            t0 = EditorApplication.timeSinceStartup; done = false;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (done) { EditorApplication.update -= Poll; return; }
            if (EditorApplication.timeSinceStartup - t0 < 4.0) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            done = true; EditorApplication.update -= Poll;
            if (Current() >= Version) return;
            if (EditorUtility.DisplayDialog("Turn of Blood — escena desactualizada",
                "La escena del hospital se construyó con una versión anterior (sonido, puertas, armarios y objetos nuevos no están aplicados).\n\n¿Reconstruirla ahora? Tarda un par de minutos y guarda la escena.",
                "Reconstruir ahora", "Más tarde"))
                TOBBuildAll.Run();
        }

        public static int Current() { try { return File.Exists(Stamp) && int.TryParse(File.ReadAllText(Stamp).Trim(), out int v) ? v : 0; } catch { return 0; } }
        public static void MarkDone() { try { File.WriteAllText(Stamp, Version.ToString()); } catch { } }
    }
}
