using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Vuelca (solo lectura) la estructura de la escena del hospital para colocar monstruos, puertas y escondites.</summary>
    public static class TOBSceneDump
    {
        public static void Run()
        {
            var sb = new StringBuilder();
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity");
            var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
            sb.AppendLine("ROOTS " + roots.Length);
            foreach (var r in roots)
            {
                var rs = r.GetComponentsInChildren<Renderer>(true);
                Bounds b = new Bounds(r.transform.position, Vector3.zero); bool f = true;
                foreach (var x in rs) { if (f) { b = x.bounds; f = false; } else b.Encapsulate(x.bounds); }
                sb.AppendLine($"ROOT {r.name} children={r.transform.childCount} renderers={rs.Length} bounds c={b.center:F1} s={b.size:F1}");
                if (r.transform.childCount < 40)
                    foreach (Transform c in r.transform) sb.AppendLine($"   - {c.name} children={c.childCount} pos={c.position:F1}");
            }
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var doors = all.Where(t => t.name.ToLower().Contains("door") || t.name.ToLower().Contains("puerta")).ToArray();
            sb.AppendLine("DOORS " + doors.Length);
            foreach (var d in doors.Take(25))
            {
                var mr = d.GetComponent<MeshRenderer>(); var mc = d.GetComponent<Collider>();
                sb.AppendLine($"DOOR {GetPath(d)} pos={d.position:F2} rot={d.eulerAngles:F0} scale={d.lossyScale:F2} mr={(mr ? mr.bounds.size.ToString("F2") : "-")} col={(mc ? mc.GetType().Name : "-")} comps={string.Join(",", d.GetComponents<Component>().Select(c => c.GetType().Name))}");
            }
            sb.AppendLine("HospitalDoor comps: " + Object.FindObjectsByType<TurnOfBlood.HospitalDoor>(FindObjectsSortMode.None).Length);
            var mateo = Object.FindFirstObjectByType<MateoPlayerController>();
            sb.AppendLine("MATEO " + (mateo ? mateo.transform.position.ToString("F1") : "none"));
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Take(6)) sb.AppendLine($"LIGHT {l.name} {l.type} int={l.intensity} {l.transform.position:F1}");
            sb.AppendLine("NAVMESH vertices: " + UnityEngine.AI.NavMesh.CalculateTriangulation().vertices.Length);
            // arboles / exterior
            var trees = all.Where(t => t.name.ToLower().Contains("tree")).ToArray();
            sb.AppendLine("TREES " + trees.Length);
            if (trees.Length > 0)
            {
                Bounds tb = new Bounds(trees[0].position, Vector3.zero);
                foreach (var t in trees) tb.Encapsulate(t.position);
                sb.AppendLine($"TREE bounds c={tb.center:F1} s={tb.size:F1}");
            }
            sb.AppendLine("COLLIDERS " + Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length);
            // suelo exterior
            foreach (var t in all.Where(t => t.name.ToLower().Contains("ground") || t.name.ToLower().Contains("terrain") || t.name.ToLower().Contains("grass")).Take(10)) sb.AppendLine("GROUND " + GetPath(t) + " " + t.position.ToString("F1"));
            System.IO.File.WriteAllText("Logs/SceneDump.txt", sb.ToString());
            Debug.Log("[TOBSceneDump] listo");
        }

        private static string GetPath(Transform t) { string p = t.name; while (t.parent) { t = t.parent; p = t.name + "/" + p; } return p; }
    }
}
