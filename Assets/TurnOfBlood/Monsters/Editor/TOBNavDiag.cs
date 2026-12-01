using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Diagnóstico de conectividad del NavMesh entre pisos (por las rutas de escaleras). Logs/NavDiag.txt</summary>
    public static class TOBNavDiag
    {
        [System.Serializable] private class RP { public float x, y, z; }
        [System.Serializable] private class RR { public string name, level; public List<RP> points; }
        [System.Serializable] private class RS { public List<RR> routes; }

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity", OpenSceneMode.Single);
            var sb = new StringBuilder();
            var rs = JsonUtility.FromJson<RS>(File.ReadAllText("Assets/TOB_Blender_V013/Routes.json"));
            NavMesh.SamplePosition(new Vector3(-25f, 0f, -4f), out NavMeshHit lob, 6f, NavMesh.AllAreas);
            sb.AppendLine($"vestíbulo {lob.position:F2}, vértices navmesh {NavMesh.CalculateTriangulation().vertices.Length}");
            foreach (var r in rs.routes.Where(r => r.name.Contains("STAIR")))
            {
                sb.AppendLine($"== {r.name} ({r.level}) {r.points.Count} puntos");
                Vector3? prev = null;
                foreach (var p in r.points)
                {
                    var u = TurnOfBlood.V013.TOBMapRuntimeV013.FromBlender(new Vector3(p.x, p.y, p.z));
                    bool on = NavMesh.SamplePosition(u + Vector3.up * 0.1f, out NavMeshHit h, 1.0f, NavMesh.AllAreas);
                    string reach = "-";
                    if (on) { var path = new NavMeshPath(); NavMesh.CalculatePath(lob.position, h.position, NavMesh.AllAreas, path); reach = path.status.ToString(); }
                    string link = "";
                    if (on && prev.HasValue) { var path = new NavMeshPath(); NavMesh.CalculatePath(prev.Value, h.position, NavMesh.AllAreas, path); link = $" desde anterior: {path.status}"; }
                    sb.AppendLine($"  {u:F2} -> {(on ? h.position.ToString("F2") : "SIN NAVMESH")} desde vestíbulo: {reach}{link}");
                    if (on) prev = h.position;
                }
            }
            // qué colliders se cruzan en el tramo roto entre el pie de la escalera A y el pasillo de la planta baja
            Physics.SyncTransforms();
            foreach (var seg in new[] { (new Vector3(-1.6f, 0.1f, -28.9f), new Vector3(-4.05f, 0.06f, -28.9f)), (new Vector3(-4.05f, 0.06f, -28.9f), new Vector3(-4.05f, 0.1f, -26.2f)) })
            {
                sb.AppendLine($"-- tramo {seg.Item1:F2} → {seg.Item2:F2}");
                var seen = new HashSet<string>();
                for (float t = 0f; t <= 1f; t += 0.1f)
                {
                    var p = Vector3.Lerp(seg.Item1, seg.Item2, t);
                    bool nav = NavMesh.SamplePosition(p, out NavMeshHit nh, 0.4f, NavMesh.AllAreas);
                    string fl = Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit fh, 3f, ~0, QueryTriggerInteraction.Ignore) ? $"{fh.collider.name} y={fh.point.y:F2}" : "sin suelo";
                    string ceil = Physics.Raycast(p + Vector3.up * 0.1f, Vector3.up, out RaycastHit ch, 4f, ~0, QueryTriggerInteraction.Ignore) ? $"{ch.collider.name} y={ch.point.y:F2}" : "libre";
                    sb.AppendLine($"   t={t:F1} nav={(nav ? nh.position.y.ToString("F2") : "NO")} suelo[{fl}] techo[{ceil}]");
                }
                for (float t = 0f; t <= 1f; t += 0.08f)
                {
                    var p = Vector3.Lerp(seg.Item1, seg.Item2, t);
                    foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.7f, 0.28f, ~0, QueryTriggerInteraction.Ignore))
                        if (seen.Add(c.name)) sb.AppendLine($"   t={t:F2} {c.name} bounds {c.bounds.min:F2} {c.bounds.max:F2}");
                }
            }
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/NavDiag.txt", sb.ToString());
        }
    }
}
