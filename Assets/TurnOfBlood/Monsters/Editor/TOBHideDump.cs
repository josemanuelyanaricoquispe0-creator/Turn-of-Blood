using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Diagnóstico: lista las piezas SM_V3_TOB_HIDE_* de la escena (escondites del hospital). Unity.exe -batchmode -nographics -executeMethod …TOBHideDump.Run -quit</summary>
    public static class TOBHideDump
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity");
            var sb = new StringBuilder();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name.Contains("_HIDE_")).OrderBy(r => r.name))
            {
                var col = r.GetComponent<Collider>();
                sb.AppendLine($"{r.name} centro {r.bounds.center:F2} tamaño {r.bounds.size:F2} collider={(col ? col.GetType().Name + (col.enabled ? "" : "(off)") : "no")} tiene TOBDoor arriba={(r.GetComponentInParent<TOBDoor>() ? "sí" : "no")} hiding arriba={(r.GetComponentInParent<TOBHidingSpot>() ? "sí" : "no")}");
            }
            System.IO.File.WriteAllText("Logs/HideDump.txt", sb.ToString());
        }
    }
}
