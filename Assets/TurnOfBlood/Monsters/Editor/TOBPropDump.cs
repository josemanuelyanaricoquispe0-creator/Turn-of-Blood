using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Diagnóstico: tipos de objetos (nombre sin números) con recuento, para elegir atrezo reutilizable.</summary>
    public static class TOBPropDump
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity");
            var sb = new StringBuilder();
            var rs = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var groups = rs.GroupBy(r => Regex.Replace(Regex.Replace(r.name, @"^(SM_|H_[A-Z]_SM_[A-Z]_)", ""), @"(_?P0\d|_?B01)?(_[A-Z]{1,2}\d)?(_\d+)*(\.\d+)?$", ""))
                .OrderByDescending(g => g.Count());
            foreach (var g in groups.Take(160)) { var b = g.First().bounds; sb.AppendLine($"{g.Count(),4}  {g.Key}  ej:{g.First().name} tam {b.size:F1}"); }
            var mats = rs.Where(r => r.name.StartsWith("SM_D_") && r.name.EndsWith("_OpenSlider")).Select(r => r.sharedMaterial ? r.sharedMaterial.name : "-").Distinct();
            sb.AppendLine("material hojas de puerta: " + string.Join(", ", mats));
            System.IO.File.WriteAllText("Logs/PropDump.txt", sb.ToString());
        }
    }
}
