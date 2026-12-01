using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TurnOfBlood.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Prueba la IA del monstruo cazador y las apariciones con monstruos provisionales.
    /// Línea de comandos (sin -quit): -executeMethod TurnOfBlood.EditorTools.TOBMonsterPlayTest.Run
    /// Informe: Logs/TOBMonsterPlayTest_report.txt, capturas Logs/Menu_Monstruo_*.png
    /// </summary>
    [InitializeOnLoad]
    public static class TOBMonsterPlayTest
    {
        private const string Key = "TOBMonsterPlayTest.Running";
        private static readonly StringBuilder Log = new();
        private static readonly List<Func<bool>> Steps = new();
        private static int step, errors;
        private static double stepStart, startTime = -1;
        private static bool started;
        private static Vector3 mark;
        private static bool spotted;
        private static MateoPlayerController oldPlayer;

        static TOBMonsterPlayTest() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }

        public static void Run()
        {
            TOBMonsterSetup.BuildAll();
            EditorSceneManager.OpenScene(TOBMonsterSetup.HunterScene);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static double Now => EditorApplication.timeSinceStartup;
        private static double InStep => Now - stepStart;
        private static void Note(string s) => Log.AppendLine($"[{Now - startTime,6:F1}] {s}");
        private static void Wait(float s) => Steps.Add(() => InStep >= s);
        private static void Do(Action a) => Steps.Add(() => { a(); return true; });
        private static void Until(Func<bool> c, float timeout, string what) => Steps.Add(() =>
        {
            if (c()) { Note($"OK: {what} ({InStep:F1} s)"); return true; }
            if (InStep > timeout) { Note($"FALLO: {what} (no ocurrió en {timeout} s)"); errors++; return true; }
            return false;
        });
        private static void Check(string what, Func<bool> c, Func<string> detail = null) => Do(() =>
        {
            bool ok = false; string d = "";
            try { ok = c(); d = detail?.Invoke() ?? ""; } catch (Exception e) { d = e.Message; }
            Note($"{(ok ? "OK" : "FALLO")}: {what} {d}");
            if (!ok) errors++;
        });

        private static TOBMonsterAI AI => UnityEngine.Object.FindFirstObjectByType<TOBMonsterAI>();
        private static MateoPlayerController Mateo => UnityEngine.Object.FindFirstObjectByType<MateoPlayerController>();
        private static float DistToMateo() => Vector3.Distance(AI.transform.position, Mateo.transform.position);

        private static void Script()
        {
            // --- cazador
            Until(() => AI && AI.GetComponent<NavMeshAgent>().isOnNavMesh, 15f, "NavMesh construido y monstruo sobre él");
            Check("el NavMesh tiene triángulos", () => NavMesh.CalculateTriangulation().vertices.Length >= 4, () => NavMesh.CalculateTriangulation().vertices.Length + " vértices");
            Do(() => mark = AI.transform.position);
            Wait(6f);
            Check("patrulla (se mueve) y no ve a Mateo a través del muro", () => Vector3.Distance(mark, AI.transform.position) > 1f && !AI.PlayerVisible && AI.Current == TOBMonsterAI.State.Patrol,
                () => $"movió {Vector3.Distance(mark, AI.transform.position):F1} m, estado={AI.Current}, ve={AI.PlayerVisible}");
            Do(() => { spotted = false; TOBMonsterAI.PlayerSpotted += _ => spotted = true; });
            // el monstruo se coloca a 15 m, mirando a Mateo
            Do(() =>
            {
                var a = AI.GetComponent<NavMeshAgent>();
                Vector3 p = new Vector3(15f, 0f, -12f);
                a.Warp(p);
                AI.transform.rotation = Quaternion.LookRotation(Mateo.transform.position - p, Vector3.up);
            });
            Until(() => AI.Current == TOBMonsterAI.State.Alert, 3f, "lo ve y entra en Alerta");
            Check("avisó del contacto visual (evento PlayerSpotted)", () => spotted);
            Do(() => { Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0; });
            Do(() => TOBMonsterPlayTest_Shot("Monstruo_alerta"));
            Until(() => AI.Current == TOBMonsterAI.State.Chase, 4f, "tras rugir, corre hacia Mateo (Persecución)");
            Do(() => mark = new Vector3(DistToMateo(), 0f, 0f));
            Wait(1.5f);
            Check("se acerca corriendo", () => DistToMateo() < mark.x - 2f, () => $"distancia {mark.x:F1} → {DistToMateo():F1} m");
            Do(() => TOBMonsterPlayTest_Shot("Monstruo_persecucion"));
            Until(() => AI.Current == TOBMonsterAI.State.Attack || AI.Current == TOBMonsterAI.State.Kill, 12f, "llega y ataca");
            Until(() => TOBPlayerDeath.Active, 4f, "el ataque alcanza y empieza la muerte");
            Wait(1.8f);
            Do(() => TOBMonsterPlayTest_Shot("Monstruo_muerte_camara"));
            Check("el control de Mateo queda cortado durante la muerte", () => MateoPlayerController.MenuOpen && Mateo.CameraOverride);
            Until(() => TOBPlayerDeath.MenuShown, 8f, "aparece la pantalla «HAS MUERTO» con botones");
            Wait(0.5f);
            Do(() => TOBMonsterPlayTest_Shot("Monstruo_pantalla_muerte"));
            Check("botón Reintentar seleccionado", () => UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name == "Opcion_death.retry",
                () => UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject?.name);
            Do(() => { oldPlayer = Mateo; GameObject.Find("Opcion_death.retry").GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); });
            Until(() => oldPlayer == null && Mateo != null && AI != null && Time.timeSinceLevelLoad > 0.5f, 10f, "Reintentar recarga la escena");
            Check("tras reintentar Mateo vuelve a tener control", () => !MateoPlayerController.MenuOpen && !Mateo.CameraOverride);
            Wait(0.5f);

            // --- aparición
            Do(() => EditorSceneManager.LoadSceneInPlayMode(TOBMonsterSetup.ApparitionScene, new LoadSceneParameters(LoadSceneMode.Single)));
            Until(() => SceneManager.GetActiveScene().name == "Test_Monstruo_Aparicion" && UnityEngine.Object.FindFirstObjectByType<TOBApparition>() != null, 10f, "escena de apariciones cargada");
            Until(() => UnityEngine.Object.FindFirstObjectByType<TOBApparition>().Current == TOBApparition.State.Visible, 8f, "el monstruo aparece al mirar hacia su inicio");
            Check("parpadean las luces y se ve solo cuando toca", () => UnityEngine.Object.FindFirstObjectByType<TOBApparition>().Appearances == 1);
            Wait(1.2f);
            Do(() => TOBMonsterPlayTest_Shot("Monstruo_aparicion"));
            Until(() => UnityEngine.Object.FindFirstObjectByType<TOBApparition>().Current == TOBApparition.State.Cooling, 15f, "camina su recorrido y desaparece al final");
            Wait(0.8f);
            Check("ya no se ve (desapareció)", () => !UnityEngine.Object.FindFirstObjectByType<TOBApparition>().visual.GetComponent<Renderer>().enabled);
            Until(() => UnityEngine.Object.FindFirstObjectByType<TOBApparition>().Current == TOBApparition.State.Waiting, 6f, "se rearma tras la espera");
        }

        private static void TOBMonsterPlayTest_Shot(string name) { try { TOBMenuPlayTest.Capture(name); } catch (Exception e) { Note("captura falló: " + e.Message); } }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (!started)
            {
                started = true; startTime = Now; stepStart = Now;
                Application.logMessageReceived += (c, s, t) => { if (t is LogType.Error or LogType.Exception) { errors++; Note("ERROR consola: " + c); } };
                TOBSave.Delete();
                Script();
                Note($"Inicio: {Steps.Count} pasos");
            }
            while (step < Steps.Count)
            {
                bool done;
                try { done = Steps[step](); }
                catch (Exception e) { Note($"EXCEPCIÓN en paso {step}: {e.Message}"); errors++; done = true; }
                if (!done) break;
                step++; stepStart = Now;
            }
            if (step >= Steps.Count || Now - startTime > 240)
            {
                Note($"(tiempo de juego {Time.time:F1} s)");
                Note(step >= Steps.Count ? $"Errores: {errors}" : $"TIEMPO AGOTADO en el paso {step}. Errores: {errors}");
                File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "TOBMonsterPlayTest_report.txt"), Log.ToString());
                SessionState.SetBool(Key, false);
                EditorApplication.update -= Tick;
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }
    }
}
