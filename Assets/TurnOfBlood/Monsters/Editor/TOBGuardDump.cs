using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Vuelca posiciones y tamaños de la garita (escritorio, silla, monitores) de la escena. Logs/GuardDump.txt</summary>
    public static class TOBGuardDump
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity", OpenSceneMode.Single);
            var sb = new StringBuilder();
            string[] keys = { "boothdesk", "boothchair", "cctvmonitor", "boothradio", "boothfloor", "boothnorth", "boothwest", "boothdoor", "garita", "boothfilecabinet", "boothroof", "boothpane", "computer" };
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                if (!keys.Any(n.Contains)) continue;
                var b = r.bounds;
                sb.AppendLine($"{r.gameObject.name} | min {b.min:F2} max {b.max:F2} | path {Path(r.transform)}");
            }
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/GuardDump.txt", sb.ToString());
            // vocabulario de objetos del hospital (sin prefijos de piso/sala ni números finales)
            var stems = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string p = Path(r.transform); if (!p.Contains("Hospital_")) continue;
                string n = r.gameObject.name;
                n = System.Text.RegularExpressions.Regex.Replace(n, @"^(H_A_)?SM_(V\d_)?(P0\d|B01)_[A-Z]+\d*_", "");
                n = System.Text.RegularExpressions.Regex.Replace(n, @"(_\d+)+$|\.\d+$", "");
                stems[n] = stems.TryGetValue(n, out int c) ? c + 1 : 1;
            }
            File.WriteAllText("Logs/HospitalStems.txt", string.Join("\n", stems.OrderByDescending(k => k.Value).Select(k => k.Value + "\t" + k.Key)));
        }

        private static string Path(Transform t) { string s = t.name; while (t.parent && s.Length < 160) { t = t.parent; s = t.name + "/" + s; } return s; }
    }
}
