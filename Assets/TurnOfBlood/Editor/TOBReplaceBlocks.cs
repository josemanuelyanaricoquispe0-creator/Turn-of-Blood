using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Cambia los muebles de bloques del hospital original por los modelos reales, en el mismo sitio. Las piezas originales no
    /// se borran: quedan ocultas (TOBHidden) y sin colisión. Va antes de amueblar y de calcular el NavMesh.
    /// </summary>
    public static class TOBReplaceBlocks
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private static readonly Regex Name = new(@"^SM_(?:B01|P0[0-3]|V011)_(?:(?:[NSMT][EW]\d|C0|CS|CN)_)?([A-Za-z]+)");

        // tipo original → modelos que lo sustituyen
        private static readonly Dictionary<string, string[]> Map = new()
        {
            ["Bed"] = new[] { "cama", "cama_revuelta" }, ["LuciaBed"] = new[] { "cama_revuelta" },
            ["Stretcher"] = new[] { "camilla_limpia", "camilla_limpia", "camilla_sangre" }, ["BedsideCart"] = new[] { "mesa_comida" },
            ["BedsideMonitor"] = new[] { "monitor_vital" }, ["Monitor"] = new[] { "monitor_vital" }, ["Bench"] = new[] { "asientos", "asientos_rotos" },
            ["Cabinet"] = new[] { "armario_clinico" }, ["Cart"] = new[] { "carrito" }, ["MedicalCart"] = new[] { "carrito" },
            ["ColdStore"] = new[] { "nevera_morgue" }, ["MorgueBank"] = new[] { "nevera_morgue" }, ["Chair"] = new[] { "silla_caida" },
            ["OfficeChair"] = new[] { "silla_guardia" }, ["VisitorChair"] = new[] { "silla_guardia" }, ["Waiting"] = new[] { "asientos" },
            ["Desk"] = new[] { "escritorio" }, ["LabBench"] = new[] { "mesa_autopsia" }, ["Workbench"] = new[] { "escritorio" },
            ["SinkBench"] = new[] { "frascos", "escritorio" }, ["Shelf"] = new[] { "estanteria" }, ["ArchiveShelf"] = new[] { "estanteria" },
            ["Server"] = new[] { "casillero_guardia" }, ["Ventilator"] = new[] { "respirador", "anestesia" }, ["IVStand"] = new[] { "portasueros" },
            ["LaundryCart"] = new[] { "carro_ropa" }, ["Washer"] = new[] { "lavadora" }, ["Dryer"] = new[] { "lavadora" },
            ["WasteBin"] = new[] { "tacho" }, ["Toilet"] = new[] { "inodoro" }, ["SmallSink"] = new[] { "lavamanos" }, ["Sofa"] = new[] { "sofa" },
            ["Generator"] = new[] { "generador" }, ["AutopsyTable"] = new[] { "mesa_autopsia" }, ["SurgeryTable"] = new[] { "mesa_operaciones" },
            ["SurgeryLight"] = new[] { "lampara_quirurgica" }, ["Analyzer"] = new[] { "panel_control" }, ["Admissions"] = new[] { "mostrador" },
            ["MainReception"] = new[] { "mostrador" }, ["NurseDesk"] = new[] { "mostrador" }, ["CookerBody"] = new[] { "cocina" },
            ["FallenChair"] = new[] { "silla_caida" }, ["AbandonedRecords"] = new[] { "cajas" },
            ["Computer"] = new[] { "computadora" }, ["ReceptionPC"] = new[] { "computadora" },
        };
        // detalles de la pieza vieja que solo se ocultan, y cosas pequeñas que se apoyan sobre el mueble nuevo
        private static readonly string[] HideOnly = { "Hob", "ReceptionAccent", "GeneratorRearPanel", "GeneratorRearScreen", "GeneratorPanelLabel" };
        private static readonly string[] OnTop = { "Computer", "ReceptionPC", "Microscope", "Centrifuge", "Tube", "SampleRack", "ReceptionFolder" };
        private static readonly HashSet<string> Yaw90 = new() { "inodoro", "archivador", "silla_ruedas" };

        private static System.Random rnd;

        [MenuItem("Turn of Blood/Ambientación/Cambiar muebles de bloques")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (GameObject.Find("TOB_Muebles")) return;
            AssetDatabase.Refresh(); rnd = new System.Random(87);
            var root = new GameObject("TOB_Muebles").transform;

            var found = new List<(Renderer r, string kind, Bounds b)>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(r => r.name).ThenBy(r => r.transform.position.x).ThenBy(r => r.transform.position.z))
            {
                var m = Name.Match(r.name); if (!m.Success) continue;
                string k = m.Groups[1].Value;
                if (!Map.ContainsKey(k) && !HideOnly.Contains(k) && !OnTop.Contains(k)) continue;
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                found.Add((r, k, WorldBounds(mf)));
            }
            // primero se apartan todas las piezas viejas (colisión incluida) para medir las paredes sin estorbos
            foreach (var f in found)
                if (!(OnTop.Contains(f.kind) && !Map.ContainsKey(f.kind))) Hide(f.r);
            Physics.SyncTransforms();

            var desks = found.Where(f => f.kind is "Desk" or "NurseDesk" or "MainReception").Select(f => f.b.center).ToList();
            var count = new SortedDictionary<string, int>(); int missing = 0;
            void Count(string n) { count.TryGetValue(n, out int c); count[n] = c + 1; }

            // las sillas de espera sueltas se agrupan en filas
            var waiting = found.Where(f => f.kind == "Waiting").OrderBy(f => Mathf.Round(f.b.min.y)).ThenBy(f => Mathf.Round(f.b.center.z * 2f)).ThenBy(f => f.b.center.x).ToList();
            var rows = new List<Bounds>();
            foreach (var w in waiting)
            {
                if (rows.Count > 0)
                {
                    var last = rows[^1]; var grown = last; grown.Encapsulate(w.b);
                    if (Mathf.Abs(last.min.y - w.b.min.y) < 0.5f && Mathf.Abs(last.center.z - w.b.center.z) < 0.4f && grown.size.x <= 2.35f) { rows[^1] = grown; continue; }
                }
                rows.Add(w.b);
            }

            var jobs = found.Where(f => Map.ContainsKey(f.kind) && !OnTop.Contains(f.kind) && f.kind != "Waiting").Select(f => (f.kind, f.b)).Concat(rows.Select(b => ("Waiting", b))).ToList();
            foreach (var (kind, b) in jobs)
            {
                var names = Map[kind]; string n = names[rnd.Next(names.Length)];
                int copies = kind == "MorgueBank" ? 2 : 1;
                for (int i = 0; i < copies; i++)
                {
                    Bounds part = b;
                    if (copies > 1)
                    {
                        bool alongX = b.size.x >= b.size.z; Vector3 step = alongX ? new Vector3(b.size.x / copies, 0, 0) : new Vector3(0, 0, b.size.z / copies);
                        part = new Bounds(b.center + step * (i - (copies - 1) * 0.5f), alongX ? new Vector3(b.size.x / copies, b.size.y, b.size.z) : new Vector3(b.size.x, b.size.y, b.size.z / copies));
                    }
                    if (Put(root, kind, n, part, desks)) Count(n); else missing++;
                }
            }
            Physics.SyncTransforms();

            // cosas pequeñas: computadoras reales y utensilios, apoyados en el mueble nuevo
            int moved = 0, hidden = 0;
            foreach (var f in found.Where(f => OnTop.Contains(f.kind)))
            {
                Vector3 c = f.b.center;
                bool surface = Physics.Raycast(new Vector3(c.x, f.b.max.y + 0.6f, c.z), Vector3.down, out RaycastHit h, 1.4f, ~0, QueryTriggerInteraction.Ignore) && h.collider.name.StartsWith("Colision_");
                float top = f.b.min.y;
                if (surface)
                {
                    var holder = h.collider.transform.parent;
                    if (!TOBPropKit.TopY(holder, c, out top)) top = h.point.y;
                }
                if (Map.ContainsKey(f.kind))
                {
                    Hide(f.r);
                    if (!surface) continue;
                    var pc = TOBPropKit.Load("computadora", 0f); if (!pc) continue;
                    pc.SetParent(root, false); pc.SetPositionAndRotation(new Vector3(c.x, top, c.z), Quaternion.Euler(0f, rnd.Next(4) * 90f, 0f)); Count("computadora");
                }
                else if (surface) { f.r.transform.position += Vector3.up * (top - f.b.min.y); moved++; }
                else { Hide(f.r); hidden++; }
            }

            // objetos pequeños que deben aparecer sí o sí, encima de mesas y escritorios
            var tables = root.Cast<Transform>().Where(x => x.name is "Atrezo_escritorio" or "Atrezo_mesa_comida").ToList();
            string[] extras = { "bandeja", "desfibrilador", "fotos_expedientes", "telefono" };
            for (int i = 0; i < Mathf.Min(extras.Length * 3, tables.Count); i++)
            {
                var table = tables[(i * 7 + 3) % tables.Count];
                Vector3 at = table.position + table.right * (i % 2 == 0 ? 0.3f : -0.3f);
                if (!TOBPropKit.TopY(table, at, out float ty)) continue;
                var item = TOBPropKit.Load(extras[i % extras.Length], 0f); if (!item) continue;
                item.SetParent(root, false); item.SetPositionAndRotation(new Vector3(at.x, ty, at.z), table.rotation); Count(extras[i % extras.Length]);
            }

            var log = new StringBuilder($"[Muebles] piezas viejas {found.Count}; filas de espera {rows.Count}; sin modelo {missing}; utensilios reapoyados {moved}, ocultos {hidden}; puestos: ");
            log.Append(string.Join(", ", count.Select(kv => $"{kv.Key} {kv.Value}")));
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        private static void Hide(Renderer r)
        {
            r.enabled = false;
            if (!r.GetComponent<TOBHidden>()) r.gameObject.AddComponent<TOBHidden>();
            foreach (var c in r.GetComponents<Collider>()) c.enabled = false;
        }

        // caja en el mundo a partir de la malla (el renderer original está apagado)
        private static Bounds WorldBounds(MeshFilter mf)
        {
            var lb = mf.sharedMesh.bounds; var b = new Bounds(mf.transform.TransformPoint(lb.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(mf.transform.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return b;
        }

        private static float WallDistance(Vector3 from, Vector3 dir) =>
            Physics.Raycast(from, dir, out RaycastHit h, 6f, ~0, QueryTriggerInteraction.Ignore) && h.collider.name.Contains("_Wall") ? h.distance : 6f;

        private static bool Put(Transform root, string kind, string n, Bounds b, List<Vector3> desks)
        {
            var t = TOBPropKit.Load(n, Yaw90.Contains(n) ? 90f : n == "sofa" ? -90f : 0f); if (!t) return false;
            var rs = t.GetComponentsInChildren<Renderer>(); var nat = rs[0].bounds; foreach (var r in rs) nat.Encapsulate(r.bounds);
            Vector3 size = nat.size;

            // de los 4 giros: el que mejor calza con la planta del mueble viejo y deja la espalda contra una pared
            float best = float.MaxValue; int pick = 0;
            Vector3 eye = new Vector3(b.center.x, b.min.y + Mathf.Max(0.5f, b.size.y * 0.5f), b.center.z);
            for (int q = 0; q < 4; q++)
            {
                bool turned = q % 2 == 1;
                float w = turned ? size.z : size.x, d = turned ? size.x : size.z;
                float misfit = Mathf.Abs(Mathf.Log(w / Mathf.Max(b.size.x, 0.05f)) - Mathf.Log(d / Mathf.Max(b.size.z, 0.05f)));
                Vector3 back = Quaternion.Euler(0f, q * 90f, 0f) * Vector3.back;
                float half = (Mathf.Abs(back.x) > 0.5f ? b.size.x : b.size.z) * 0.5f;
                float score = misfit * 10f + Mathf.Max(0f, WallDistance(eye, back) - half) + (float)rnd.NextDouble() * 0.01f;
                if (score < best) { best = score; pick = q; }
            }
            Quaternion rot = Quaternion.Euler(0f, pick * 90f, 0f);
            if (kind is "Chair" or "OfficeChair" or "VisitorChair")
            {
                var near = desks.Where(p => Mathf.Abs(p.y - b.center.y) < 1.2f).OrderBy(p => (p - b.center).sqrMagnitude).FirstOrDefault();
                Vector3 to = near - b.center; to.y = 0f;
                if (near != Vector3.zero && to.magnitude < 1.8f && to.magnitude > 0.05f) rot = Quaternion.LookRotation(to.normalized);
            }

            float rw = pick % 2 == 1 ? size.z : size.x, rd = pick % 2 == 1 ? size.x : size.z;
            float scale = Mathf.Clamp(1.12f * Mathf.Min(b.size.x / rw, b.size.z / rd), 0.78f, kind == "MorgueBank" ? 1.35f : 1f);
            float y = b.min.y;
            if (kind is "SmallSink" or "SurgeryLight") y = b.max.y - size.y * scale;
            if (kind is "BedsideMonitor" or "Monitor") y = Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), Vector3.down, out RaycastHit fh, 2.5f, ~0, QueryTriggerInteraction.Ignore) ? fh.point.y : b.min.y;

            t.SetParent(root, false);
            t.SetPositionAndRotation(new Vector3(b.center.x, y, b.center.z), rot); t.localScale = Vector3.one * scale;
            var all = rs[0].bounds; foreach (var r in rs) all.Encapsulate(r.bounds);
            var col = new GameObject("Colision_" + n).AddComponent<BoxCollider>(); col.transform.SetParent(t, true);
            col.transform.SetPositionAndRotation(all.center, Quaternion.identity); col.transform.localScale = Vector3.one / scale;
            col.size = all.size;
            if (kind == "SurgeryLight") col.enabled = false;
            foreach (var g in t.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(g.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return true;
        }
    }
}
