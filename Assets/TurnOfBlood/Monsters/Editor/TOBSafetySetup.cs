using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Límites del mapa: paredes invisibles pegadas al borde REAL del suelo jugable para que Mateo no pueda caminar hasta donde el terreno
    /// termina y caer al vacío. Se calcula recorriendo el suelo desde la entrada del hospital (rejilla de 4 m) y poniendo una pared en cada
    /// tramo donde el suelo da al vacío por fuera (los huecos de edificios por dentro no cuentan).
    /// </summary>
    public static class TOBSafetySetup
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const float Step = 4f, MinX = -560f, MinZ = -560f; private const int N = 270;

        [MenuItem("Turn of Blood/Noches/Poner límites del mapa")]
        public static void Run()
        {
            var log = new StringBuilder();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var old = GameObject.Find("TOB_Limites"); if (old) Object.DestroyImmediate(old);
            Physics.SyncTransforms();
            var h = new float[N, N]; var ground = new bool[N, N];
            Vector3 Pos(int i, int j) => new Vector3(MinX + (i + 0.5f) * Step, 0f, MinZ + (j + 0.5f) * Step);
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    var p = Pos(i, j);
                    if (Physics.Raycast(new Vector3(p.x, 60f, p.z), Vector3.down, out RaycastHit hit, 120f, ~0, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f && hit.point.y > -1.2f && hit.point.y < 8f) { ground[i, j] = true; h[i, j] = hit.point.y; }
                }
            // región transitable: se parte de la plaza frente al hospital
            int si = (int)((-25f - MinX) / Step), sj = (int)((20f - MinZ) / Step);
            var reg = new bool[N, N]; var q = new Queue<(int, int)>();
            if (ground[si, sj]) { reg[si, sj] = true; q.Enqueue((si, sj)); }
            int[] di = { 1, -1, 0, 0 }, dj = { 0, 0, 1, -1 };
            while (q.Count > 0)
            {
                var (ci, cj) = q.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int ni = ci + di[k], nj = cj + dj[k];
                    if (ni < 0 || nj < 0 || ni >= N || nj >= N || reg[ni, nj] || !ground[ni, nj] || Mathf.Abs(h[ni, nj] - h[ci, cj]) > 2f) continue;
                    reg[ni, nj] = true; q.Enqueue((ni, nj));
                }
            }
            // "afuera": lo que no es región y se alcanza desde el borde de la rejilla
            var outside = new bool[N, N]; var q2 = new Queue<(int, int)>();
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) if ((i == 0 || j == 0 || i == N - 1 || j == N - 1) && !reg[i, j]) { outside[i, j] = true; q2.Enqueue((i, j)); }
            while (q2.Count > 0)
            {
                var (ci, cj) = q2.Dequeue();
                for (int k = 0; k < 4; k++)
                {
                    int ni = ci + di[k], nj = cj + dj[k];
                    if (ni < 0 || nj < 0 || ni >= N || nj >= N || outside[ni, nj] || reg[ni, nj]) continue;
                    outside[ni, nj] = true; q2.Enqueue((ni, nj));
                }
            }
            int cells = 0, minI = N, maxI = 0, minJ = N, maxJ = 0;
            for (int i = 0; i < N; i++) for (int j = 0; j < N; j++) if (reg[i, j]) { cells++; minI = Mathf.Min(minI, i); maxI = Mathf.Max(maxI, i); minJ = Mathf.Min(minJ, j); maxJ = Mathf.Max(maxJ, j); }
            log.AppendLine($"suelo jugable: {cells} celdas de {Step:F0} m; x {MinX + minI * Step:F0} a {MinX + (maxI + 1) * Step:F0}, z {MinZ + minJ * Step:F0} a {MinZ + (maxJ + 1) * Step:F0}");

            var root = new GameObject("TOB_Limites").transform; int walls = 0;
            const float height = 40f, thick = 2.5f, cy = -2f + height * 0.5f;
            void Seg(string name, Vector3 c, Vector3 size) { var w = new GameObject(name); w.transform.SetParent(root, false); w.transform.position = c; w.AddComponent<BoxCollider>().size = size; walls++; }
            // bordes hacia el oeste/este (columnas) y sur/norte (filas), uniendo tramos seguidos
            for (int dir = 0; dir < 4; dir++)
            {
                bool vertical = dir < 2; int sign = dir % 2 == 0 ? 1 : -1;          // dir 0: vecino a +x, 1: a -x, 2: vecino a +z, 3: a -z
                int outerMax = vertical ? N : N;
                for (int a = 0; a < N; a++)
                {
                    int runStart = -1;
                    for (int b = 0; b <= N; b++)
                    {
                        bool edge = false;
                        if (b < N)
                        {
                            int i = vertical ? a : b, j = vertical ? b : a;
                            int ni = vertical ? i + sign : i, nj = vertical ? j : j + sign;
                            edge = reg[i, j] && ni >= 0 && nj >= 0 && ni < N && nj < N && outside[ni, nj];
                        }
                        if (edge && runStart < 0) runStart = b;
                        if (!edge && runStart >= 0)
                        {
                            int len = b - runStart; float mid = (runStart + len * 0.5f);
                            if (vertical) Seg($"Limite_x{a}_{runStart}", new Vector3(MinX + (a + 0.5f) * Step + sign * (Step * 0.5f + thick * 0.5f - 1.0f), cy, MinZ + mid * Step), new Vector3(thick, height, len * Step + thick));
                            else Seg($"Limite_z{a}_{runStart}", new Vector3(MinX + mid * Step, cy, MinZ + (a + 0.5f) * Step + sign * (Step * 0.5f + thick * 0.5f - 1.0f)), new Vector3(len * Step + thick, height, thick));
                            runStart = -1;
                        }
                    }
                }
            }
            log.AppendLine($"paredes de límite: {walls}");
            // mapa de control (cada 4 celdas = 16 m): # suelo transitable, . vacío/afuera
            var sb = new StringBuilder();
            for (int j = N - 1; j >= 0; j -= 4) { for (int i = 0; i < N; i += 4) sb.Append(reg[i, j] ? '#' : '.'); sb.AppendLine(); }
            log.AppendLine(sb.ToString());
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/SafetySetup.txt", log.ToString());
            Debug.Log("[TOBSafetySetup]\n" + log);
        }
    }
}
