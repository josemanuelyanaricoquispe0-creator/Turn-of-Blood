using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Solo en la copia: lista los rótulos TXT_ de la escena y fotografía cada uno de frente.</summary>
    public static class TOBDumpText
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity");
            var log = new StringBuilder();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name.StartsWith("TXT_") && !r.name.StartsWith("TXT_D_")).OrderBy(r => r.name))
            {
                var b = r.bounds;
                var m = r.sharedMaterial;
                log.AppendLine($"{r.name} | pos {b.center.x:F1},{b.center.y:F1},{b.center.z:F1} | tam {b.size.x:F2},{b.size.y:F2},{b.size.z:F2} | activo {r.gameObject.activeInHierarchy && r.enabled} | mat {(m ? m.name : "-")} | padre {(r.transform.parent ? r.transform.parent.name : "-")}");
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/Textos.txt", log.ToString());
        }
    }
}
