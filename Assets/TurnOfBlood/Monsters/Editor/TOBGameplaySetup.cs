using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Prepara la escena del juego (hospital V013 con Mateo): puertas con bisagra reales, armarios para esconderse, NavMesh,
    /// y coloca a mousntro1 (patrulla el hospital) y mousntro2 (merodea por el bosque).
    /// Turn of Blood → Monstruos → Preparar el juego.  Se ejecuta UNA vez sobre la escena (si hay que repetirlo, primero
    /// Turn of Blood → Mateo → Poner Mateo en Hospital V013 para recrear la escena limpia).
    /// </summary>
    public static class TOBGameplaySetup
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const string NavPath = "Assets/TurnOfBlood/Scenes/TOB_NavMesh_Hospital.asset";
        private const string Routes = "Assets/TOB_Blender_V013/Routes.json";
        private static readonly StringBuilder Log = new();

        [System.Serializable] private class RP { public float x, y, z; }
        [System.Serializable] private class RR { public string name, level; public List<RP> points; }
        [System.Serializable] private class RS { public List<RR> routes; }

        [MenuItem("Turn of Blood/Monstruos/Preparar el juego (monstruos, puertas, escondites)")]
        public static void Run()
        {
            Log.Clear();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (GameObject.Find("TOB_Gameplay")) { Dump("La escena ya está preparada (existe TOB_Gameplay)."); return; }
            var root = new GameObject("TOB_Gameplay");
            Doors(root.transform);
            ExtraDoors(root.transform);
            Lockers(root.transform);
            BakeNav(root.transform);
            Monsters(root.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Dump("Escena guardada");
        }

        private static void Dump(string end)
        {
            Log.AppendLine(end);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/GameplaySetup.txt", Log.ToString());
            Debug.Log("[TOBGameplaySetup]\n" + Log);
        }

        // ------------------------------------------------------------------ utilidades
        private static Bounds GetBounds(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        private static float ExtentAlong(Bounds b, Vector3 dirHoriz) => Mathf.Abs(dirHoriz.x) * b.extents.x + Mathf.Abs(dirHoriz.z) * b.extents.z;

        private static Material Mat(string name, Color c, float smooth, float metal)
        {
            string path = "Assets/TurnOfBlood/Monsters/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m); return m;
        }

        // ------------------------------------------------------------------ puertas
        private static void Doors(Transform parent)
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var leaves = all.Where(t => t.name.StartsWith("SM_D_") && t.name.EndsWith("_OpenSlider")).ToList();
            // las hojas batientes originales (OpenLeaf) venían abiertas de lado en medio del pasillo y parecían paredes; se esconden y sin colisión
            int hidLeaves = 0;
            foreach (var t in all.Where(t => t.name.StartsWith("SM_D_") && t.name.Contains("_OpenLeaf")))
            {
                var mr = t.GetComponent<MeshRenderer>();
                if (mr) { mr.enabled = false; if (!t.GetComponent<TOBHidden>()) t.gameObject.AddComponent<TOBHidden>(); }
                foreach (var c in t.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                hidLeaves++;
            }
            Log.AppendLine($"PUERTAS: hojas batientes originales escondidas {hidLeaves}");
            int ok = 0, skipped = 0, sizeDiff = 0;
            var holder = new GameObject("Puertas").transform; holder.SetParent(parent, false);
            foreach (var leaf in leaves)
            {
                string id = leaf.name.Substring(5, leaf.name.Length - 5 - "_OpenSlider".Length);
                var jambs = all.Where(t => t.name.StartsWith("SM_D_" + id + "_Jamb")).ToArray();
                if (jambs.Length < 2 || !leaf.GetComponent<MeshRenderer>()) { skipped++; continue; }
                Bounds lb = GetBounds(leaf), b1 = GetBounds(jambs[0]), b2 = GetBounds(jambs[1]);
                Vector3 c1 = b1.center, c2 = b2.center; c1.y = c2.y = lb.min.y;
                Vector3 V = c2 - c1; V.y = 0f; float len = V.magnitude; if (len < 0.5f) { skipped++; continue; }
                Vector3 vh = V / len;
                Vector3 in1 = c1 + vh * ExtentAlong(b1, vh), in2 = c2 - vh * ExtentAlong(b2, vh);
                Vector3 center = (in1 + in2) * 0.5f;
                float leafW = ExtentAlong(lb, vh) * 2f, openW = (in2 - in1).magnitude;
                if (Mathf.Abs(leafW - openW) > 0.2f) sizeDiff++;
                leaf.position += new Vector3(center.x - lb.center.x, 0f, center.z - lb.center.z);
                lb = GetBounds(leaf);
                int side = (id.GetHashCode() & 1) == 0 ? -1 : 1;
                Vector3 hinge = lb.center + vh * side * ExtentAlong(lb, vh); hinge.y = lb.min.y;
                var pivot = new GameObject("Puerta_" + id).transform;
                pivot.SetParent(leaf.parent, true); pivot.position = hinge; pivot.rotation = Quaternion.identity;
                leaf.SetParent(pivot, true);
                if (!leaf.GetComponent<Collider>()) leaf.gameObject.AddComponent<BoxCollider>();
                pivot.gameObject.AddComponent<TOBDoor>();
                var nm = pivot.gameObject.AddComponent<NavMeshModifier>(); nm.ignoreFromBuild = true;
                ok++;
            }
            Log.AppendLine($"PUERTAS: hojas {leaves.Count} → convertidas {ok}, saltadas {skipped}, ancho distinto del hueco (>0,2 m) {sizeDiff}");
        }

        // ------------------------------------------------------------------ armarios
        private static void Lockers(Transform parent)
        {
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var originals = all.Where(t => t.name.Contains("_Locker_") && t.GetComponent<MeshRenderer>()).ToList();
            var metal = Mat("M_Armario_Metal", new Color(0.16f, 0.2f, 0.19f), 0.45f, 0.6f);
            var dark = Mat("M_Armario_Rendija", new Color(0.01f, 0.01f, 0.01f), 0.1f, 0f);
            var holder = new GameObject("Armarios").transform; holder.SetParent(parent, false);
            int made = 0, noSpace = 0;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            foreach (var o in originals)
            {
                Bounds b = GetBounds(o);
                var cols = o.GetComponentsInChildren<Collider>(); foreach (var c in cols) c.enabled = false;
                Vector3 mid = b.center;
                Vector3 best = Vector3.zero; float bestFree = 0f;
                foreach (var d in dirs)
                {
                    float ext = ExtentAlong(b, d);
                    float free = Physics.Raycast(mid + d * (ext + 0.02f), d, out RaycastHit h, 3f, ~0, QueryTriggerInteraction.Ignore) ? h.distance : 3f;
                    if (free > bestFree) { bestFree = free; best = d; }
                }
                if (bestFree < 0.9f) { noSpace++; foreach (var c in cols) c.enabled = true; continue; }
                Vector3 perp = new Vector3(-best.z, 0f, best.x);
                float depth = Mathf.Clamp(ExtentAlong(b, best) * 2f, 0.5f, 0.7f), width = Mathf.Clamp(ExtentAlong(b, perp) * 2f, 0.52f, 0.8f), height = Mathf.Clamp(b.size.y, 1.7f, 2.1f);
                Vector3 back = mid - best * ExtentAlong(b, best);
                Vector3 pos = new Vector3(back.x, b.min.y, back.z) + best * (depth * 0.5f);
                o.GetComponent<MeshRenderer>().enabled = false; o.gameObject.AddComponent<TOBHidden>();
                BuildLocker("Armario_" + o.name, holder, pos, Quaternion.LookRotation(best, Vector3.up), width, height, depth, metal, dark);
                made++;
            }
            Log.AppendLine($"ARMARIOS: taquillas originales {originals.Count} → armarios escondite {made}, sin espacio delante {noSpace}");
            ExtraLockers(holder, metal, dark);
        }

        // ------------------------------------------------------------------ celdas del plan maestro V2 (X/Y de Blender → Unity x = −X, z = −Y)
        private static readonly (string id, float x0, float x1, float c)[] Cols = { ("W1", 0.3f, 7.8f, 4.05f), ("W2", 8.0f, 15.6f, 11.8f), ("W3", 15.8f, 23.4f, 19.6f), ("E1", 26.6f, 34.2f, 30.4f), ("E2", 34.4f, 42.0f, 38.2f), ("E3", 42.2f, 49.7f, 45.95f) };
        private static readonly (string id, float y0, float y1, float door, float back)[] Bands = { ("S", 0.3f, 8.4f, 8.5f, 0.3f), ("M", 11.6f, 17.9f, 11.5f, 17.9f), ("T", 18.1f, 24.4f, 24.5f, 18.1f), ("N", 27.6f, 35.7f, 27.5f, 35.7f) };
        private static readonly float[] LevelZ = { -3.6f, 0f, 3.6f, 7.2f, 10.8f };
        private static readonly string[] LevelId = { "B01", "P00", "P01", "P02", "P03" };

        private static bool FloorAt(Vector3 p, float levelY, out float y)
        {
            y = 0f;
            if (!Physics.Raycast(new Vector3(p.x, levelY + 1.6f, p.z), Vector3.down, out RaycastHit h, 2.6f, ~0, QueryTriggerInteraction.Ignore)) return false;
            if (h.normal.y < 0.9f || Mathf.Abs(h.point.y - levelY) > 0.5f) return false;
            y = h.point.y; return true;
        }

        // ------------------------------------------------------------------ puertas nuevas en los huecos que no tenían hoja
        private static void ExtraDoors(Transform parent)
        {
            Physics.SyncTransforms();
            var wood = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name.StartsWith("SM_D_") && r.name.EndsWith("_OpenSlider")).Select(r => r.sharedMaterial).FirstOrDefault(m => m)
                       ?? Mat("M_Puerta_Madera", new Color(0.36f, 0.27f, 0.18f), 0.25f, 0f);
            var knobM = Mat("M_Puerta_Pomo", new Color(0.55f, 0.55f, 0.5f), 0.7f, 0.9f);
            var holder = new GameObject("Puertas_Nuevas").transform; holder.SetParent(parent, false);
            var existing = Object.FindObjectsByType<TOBDoor>(FindObjectsSortMode.None).Where(d => !d.isLocker).Select(d => d.transform.position).ToList();
            int made = 0, walled = 0, had = 0, wide = 0, noFloor = 0;
            var sb = new StringBuilder();
            for (int lv = 0; lv < LevelZ.Length; lv++)
                foreach (var b in Bands)
                    foreach (var c in Cols)
                    {
                        string cell = b.id + c.id;
                        if (cell == "NE1" || (lv == 1 && (cell == "SW3" || cell == "SE1"))) continue;   // ascensor abierto y hall de recepción
                        Vector3 p = new Vector3(-c.c, 0f, -b.door);
                        if (!FloorAt(p, LevelZ[lv], out float fy)) { noFloor++; continue; }
                        p.y = fy;
                        if (existing.Any(e => Mathf.Abs(e.y - fy) < 1.2f && new Vector2(e.x - p.x, e.z - p.z).magnitude < 1.6f)) { had++; continue; }
                        Vector3 mid = p + Vector3.up * 1.2f;
                        // ¿hay pared justo en el punto de la puerta? (rayo que atraviesa el tabique)
                        if (Physics.Raycast(mid + Vector3.forward * 0.6f, Vector3.back, 1.2f, ~0, QueryTriggerInteraction.Ignore)) { walled++; continue; }
                        float dl = Physics.Raycast(mid, Vector3.left, out RaycastHit hl, 1.3f, ~0, QueryTriggerInteraction.Ignore) ? hl.distance : 1.3f;
                        float dr = Physics.Raycast(mid, Vector3.right, out RaycastHit hr, 1.3f, ~0, QueryTriggerInteraction.Ignore) ? hr.distance : 1.3f;
                        float w = dl + dr; if (w > 2.3f || w < 0.7f) { wide++; sb.Append($" {LevelId[lv]}_{cell}({w:F1})"); continue; }
                        float cx = p.x + (dr - dl) * 0.5f;
                        float top = Physics.Raycast(new Vector3(cx, fy + 1.0f, p.z), Vector3.up, out RaycastHit hu, 2.2f, ~0, QueryTriggerInteraction.Ignore) ? hu.point.y : fy + 2.25f;
                        float h = Mathf.Min(top - fy, 2.25f) - 0.03f;
                        int leaves = w > 1.55f ? 2 : 1; float lw = w / leaves - 0.02f;
                        for (int i = 0; i < leaves; i++)
                        {
                            float side = leaves == 1 ? (((cell.GetHashCode() + lv) & 1) == 0 ? -1f : 1f) : (i == 0 ? -1f : 1f);
                            var pivot = new GameObject($"Puerta_{LevelId[lv]}_{cell}" + (leaves > 1 ? "_" + i : "")).transform; pivot.SetParent(holder, false);
                            pivot.position = new Vector3(cx + side * (w * 0.5f - 0.01f), fy, p.z);
                            var leaf = GameObject.CreatePrimitive(PrimitiveType.Cube); leaf.name = "Hoja"; leaf.transform.SetParent(pivot, false);
                            leaf.transform.localPosition = new Vector3(-side * lw * 0.5f, h * 0.5f, 0f); leaf.transform.localScale = new Vector3(lw, h, 0.045f);
                            leaf.GetComponent<Renderer>().sharedMaterial = wood;
                            for (int f = -1; f <= 1; f += 2)
                            {
                                var k = GameObject.CreatePrimitive(PrimitiveType.Sphere); k.name = "Pomo"; Object.DestroyImmediate(k.GetComponent<Collider>());
                                k.transform.SetParent(pivot, false); k.transform.localPosition = new Vector3(-side * (lw - 0.08f), 1.0f, f * 0.05f); k.transform.localScale = Vector3.one * 0.065f;
                                k.GetComponent<Renderer>().sharedMaterial = knobM;
                            }
                            var td = pivot.gameObject.AddComponent<TOBDoor>(); td.openAngle = 100f;
                            pivot.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                        }
                        made++;
                    }
            Log.AppendLine($"PUERTAS NUEVAS: {made} huecos con hoja nueva; ya tenían puerta {had}; pared (sin hueco) {walled}; hueco raro/ancho {wide}:{sb}; sin suelo {noFloor}");
        }

        // ------------------------------------------------------------------ más escondites en salas donde tiene sentido esconderse
        private static readonly string[] HideCells =
        {
            "B01_SW2", "B01_ME2", "B01_TW1", "B01_SE2",
            "P00_MW1", "P00_MW2", "P00_ME2", "P00_SE2", "P00_SW2", "P00_TE3", "P00_NE2",
            "P01_SW1", "P01_SE2", "P01_MW3", "P01_TW1", "P01_ME1", "P01_TE3", "P01_NW3",
            "P02_ME1", "P02_SE2", "P02_SW3",
            "P03_SW3", "P03_TW1", "P03_MW1", "P03_NE2",
        };

        private static void ExtraLockers(Transform holder, Material metal, Material dark)
        {
            Physics.SyncTransforms();
            int made = 0; var miss = new List<string>();
            var rnd = new System.Random(7);
            foreach (var hc in HideCells)
            {
                int lv = System.Array.IndexOf(LevelId, hc.Substring(0, 3)); string cell = hc.Substring(4);
                var b = Bands.First(x => x.id == cell.Substring(0, 1)); var c = Cols.First(x => x.id == cell.Substring(1));
                // candidatos: pegados a la pared del fondo y a las paredes laterales (mitad trasera), mirando al cuarto
                var cands = new List<(Vector3 pos, Vector3 face)>();
                float zBack = -b.back, zDoor = -b.door, inward = Mathf.Sign(zDoor - zBack);
                for (float t = 0.6f; t <= (c.x1 - c.x0) - 0.6f; t += 0.5f) cands.Add((new Vector3(-(c.x0 + t), 0f, zBack + inward * 0.33f), new Vector3(0f, 0f, inward)));
                for (float t = 0.6f; t <= Mathf.Abs(zDoor - zBack) * 0.65f; t += 0.5f)
                {
                    cands.Add((new Vector3(-c.x0 - 0.33f, 0f, zBack + inward * t), Vector3.left));
                    cands.Add((new Vector3(-c.x1 + 0.33f, 0f, zBack + inward * t), Vector3.right));
                }
                bool ok = false;
                foreach (var (pos0, face) in cands.OrderBy(_ => rnd.Next()))
                {
                    if (!FloorAt(pos0, LevelZ[lv], out float fy)) continue;
                    Vector3 pos = new Vector3(pos0.x, fy, pos0.z);
                    var rot = Quaternion.LookRotation(face, Vector3.up);
                    if (Physics.CheckBox(pos + Vector3.up * 1.05f, new Vector3(0.34f, 0.9f, 0.31f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Raycast(pos + Vector3.up * 1.0f, face, 1.1f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(pos + Vector3.up * 1.0f, -face, 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    BuildLocker($"Armario_{hc}_Extra", holder, pos, rot, 0.62f, 1.95f, 0.6f, metal, dark);
                    Physics.SyncTransforms(); made++; ok = true; break;
                }
                if (!ok) miss.Add(hc);
            }
            Log.AppendLine($"ARMARIOS EXTRA: {made}/{HideCells.Length}; sin sitio: {string.Join(", ", miss)}");
        }

        private static GameObject Box(string n, Transform p, Vector3 lp, Vector3 size, Material m, bool collider = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.transform.SetParent(p, false);
            g.transform.localPosition = lp; g.transform.localScale = size; g.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        private static void BuildLocker(string name, Transform parent, Vector3 pos, Quaternion rot, float w, float h, float d, Material metal, Material dark)
        {
            var root = new GameObject(name).transform; root.SetParent(parent, false); root.SetPositionAndRotation(pos, rot);
            const float th = 0.03f;
            Box("Fondo", root, new Vector3(0, h / 2, -d / 2 + th / 2), new Vector3(w, h, th), metal);
            Box("Izq", root, new Vector3(-w / 2 + th / 2, h / 2, 0), new Vector3(th, h, d), metal);
            Box("Der", root, new Vector3(w / 2 - th / 2, h / 2, 0), new Vector3(th, h, d), metal);
            Box("Techo", root, new Vector3(0, h - th / 2, 0), new Vector3(w, th, d), metal);
            Box("Suelo", root, new Vector3(0, th / 2, 0), new Vector3(w, th, d), metal);
            var pivot = new GameObject("Hoja").transform; pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(w / 2 - 0.01f, 0f, d / 2 - 0.015f);
            float lw = w - 0.02f;
            var leaf = Box("Chapa", pivot, new Vector3(-lw / 2, h / 2, 0f), new Vector3(lw, h - 0.03f, 0.03f), metal);
            for (int i = 0; i < 4; i++) Box("Rendija" + i, leaf.transform, new Vector3(0f, 0.34f + i * 0.045f, 0.55f), new Vector3(0.7f, 0.018f, 0.5f), dark, false);
            Box("Tirador", pivot, new Vector3(-(lw - 0.07f), h * 0.52f, 0.035f), new Vector3(0.03f, 0.14f, 0.03f), dark, false);
            var door = pivot.gameObject.AddComponent<TOBDoor>(); door.isLocker = true; door.openAngle = 105f; door.swingTime = 0.5f;
            var inside = new GameObject("Interior").transform; inside.SetParent(root, false); inside.localPosition = new Vector3(0f, 0.03f, -0.03f);
            var exit = new GameObject("Salida").transform; exit.SetParent(root, false); exit.localPosition = new Vector3(0f, 0f, d / 2 + 0.7f);
            var spot = root.gameObject.AddComponent<TOBHidingSpot>(); spot.door = door; spot.inside = inside; spot.exitPoint = exit;
            var nm = root.gameObject.AddComponent<NavMeshModifier>(); nm.ignoreFromBuild = true;
            SkinLocker(root, pivot, w, h, d);
        }

        // la caja de piezas simples queda solo para chocar; lo que se ve es el casillero generado (casco + hoja que gira)
        private static void SkinLocker(Transform root, Transform pivot, float w, float h, float d)
        {
            var shell = Fit("taquilla_casco", new Vector3(w, h, d - 0.03f));
            var leaf = Fit("taquilla_hoja", new Vector3(w - 0.02f, h - 0.03f, 0.06f));
            if (!shell || !leaf) return;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
            shell.SetParent(root, false); shell.localPosition = new Vector3(0f, 0f, -0.015f);
            leaf.SetParent(pivot, false); leaf.localPosition = new Vector3(-(w - 0.02f) / 2f, 0.015f, -0.012f);
        }

        // modelo estirado a un tamaño exacto, centrado y con la base en y = 0
        private static Transform Fit(string name, Vector3 size)
        {
            string dir = $"Assets/TurnOfBlood/Environment/Props/{name}";
            var probe = TOBPropKit.Load(name, 0f); if (!probe) return null;
            Object.DestroyImmediate(probe.GetComponent<LODGroup>());
            var rs = probe.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/M_{name}.mat");
            if (mat) { mat.SetFloat("_Cull", 0f); mat.doubleSidedGI = true; EditorUtility.SetDirty(mat); }   // se ve también por dentro
            var holder = new GameObject("Modelo_" + name).transform;
            var child = probe.GetChild(0); Vector3 off = new Vector3(b.center.x, b.min.y, b.center.z);
            child.position -= off; child.SetParent(holder, true); Object.DestroyImmediate(probe.gameObject);
            holder.localScale = new Vector3(size.x / Mathf.Max(b.size.x, 1e-3f), size.y / Mathf.Max(b.size.y, 1e-3f), size.z / Mathf.Max(b.size.z, 1e-3f));
            return holder;
        }

        // ------------------------------------------------------------------ NavMesh
        private static void BakeNav(Transform parent)
        {
            // el agente por defecto mide 1 m de ancho y las puertas del hospital ~1,03 m: con radio 0,5 las escaleras y las salas quedan desconectadas
            var asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset").FirstOrDefault();
            if (asset)
            {
                var so = new SerializedObject(asset); var arr = so.FindProperty("m_Settings");
                for (int i = 0; i < arr.arraySize; i++)
                {
                    var el = arr.GetArrayElementAtIndex(i);
                    if (el.FindPropertyRelative("agentTypeID").intValue != 0) continue;
                    el.FindPropertyRelative("agentRadius").floatValue = 0.3f; el.FindPropertyRelative("agentHeight").floatValue = 1.9f;
                    el.FindPropertyRelative("agentClimb").floatValue = 0.45f;
                }
                so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
            }
            var st0 = NavMesh.GetSettingsByID(0);
            Log.AppendLine($"NAVMESH agente: radio {st0.agentRadius:F2}, alto {st0.agentHeight:F2}, escalón {st0.agentClimb:F2}, pendiente {st0.agentSlope:F0}");
            var go = new GameObject("TOB_NavMesh"); go.transform.SetParent(parent, false);
            var s = go.AddComponent<NavMeshSurface>();
            s.collectObjects = CollectObjects.Volume;
            s.center = new Vector3(-25f, 10f, 0f); s.size = new Vector3(440f, 70f, 440f);
            s.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            s.overrideVoxelSize = true; s.voxelSize = 0.1f; s.overrideTileSize = true; s.tileSize = 128;
            float t0 = Time.realtimeSinceStartup;
            s.BuildNavMesh();
            if (s.navMeshData)
            {
                AssetDatabase.DeleteAsset(NavPath);
                AssetDatabase.CreateAsset(s.navMeshData, NavPath);
            }
            var tri = NavMesh.CalculateTriangulation();
            Log.AppendLine($"NAVMESH: horneado en {Time.realtimeSinceStartup - t0:F0} s, vértices {tri.vertices.Length}, triángulos {tri.indices.Length / 3}");
        }

        // ------------------------------------------------------------------ monstruos
        private static bool OnNav(Vector3 p, out Vector3 snapped, float r = 2.5f)
        {
            if (NavMesh.SamplePosition(p, out NavMeshHit h, r, NavMesh.AllAreas)) { snapped = h.position; return true; }
            snapped = p; return false;
        }

        private static bool Reachable(Vector3 a, Vector3 b)
        {
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(a, b, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }

        private static void Monsters(Transform parent)
        {
            var mateo = Object.FindFirstObjectByType<MateoPlayerController>();
            Vector3 mpos = mateo ? mateo.transform.position : new Vector3(-25f, 0f, -4f);
            OnNav(mpos, out Vector3 mnav, 6f);
            var holder = new GameObject("Monstruos").transform; holder.SetParent(parent, false);

            // ---- mousntro1: pasillos del hospital (rutas del plano), planta baja y primera
            var rs = JsonUtility.FromJson<RS>(File.ReadAllText(Routes));
            var cand = new List<Vector3>();
            // todos los pisos: sótano (B01), planta baja (P00) y plantas 1-3; el ancla de alcance es el vestíbulo del hospital
            var tagged = new List<(Vector3 pos, string lvl)>();
            foreach (var r in rs.routes)
            {
                var pts = r.points.Select(p => TurnOfBlood.V013.TOBMapRuntimeV013.FromBlender(new Vector3(p.x, p.y, p.z))).ToList();
                for (int i = 0; i < pts.Count; i++)
                {
                    if (OnNav(pts[i] + Vector3.up * 0.1f, out Vector3 s, 1.2f)) { cand.Add(s); tagged.Add((s, r.level)); }
                    if (i + 1 < pts.Count && OnNav((pts[i] + pts[i + 1]) * 0.5f + Vector3.up * 0.1f, out Vector3 m, 1.2f)) { cand.Add(m); tagged.Add((m, r.level)); }
                }
            }
            Vector3 lobby = new Vector3(-25f, 0f, -4f); OnNav(lobby, out lobby, 6f);
            var good = new List<Vector3>(); var perLevel = new Dictionary<string, int>(); var reach = new Dictionary<string, int>();
            var rndSel = new System.Random(11);
            foreach (var t in tagged.OrderBy(_ => rndSel.Next()))
            {
                bool ok = Reachable(lobby, t.pos);
                if (ok) reach[t.lvl] = reach.TryGetValue(t.lvl, out int rc) ? rc + 1 : 1;
                // separados 5 m EN PLANTA (los puntos de pisos distintos no se descartan entre sí)
                if (!ok || good.Any(g => Mathf.Abs(g.y - t.pos.y) < 1.5f && new Vector2(g.x - t.pos.x, g.z - t.pos.z).sqrMagnitude < 25f)) continue;
                int n = perLevel.TryGetValue(t.lvl, out int pl) ? pl : 0; if (n >= 10) continue;
                perLevel[t.lvl] = n + 1; good.Add(t.pos);
            }
            Log.AppendLine($"PATRULLA hospital: candidatos {cand.Count}; alcanzables por piso: {string.Join(", ", reach.Select(k => k.Key + "=" + k.Value))}; elegidos por piso: {string.Join(", ", perLevel.Select(k => k.Key + "=" + k.Value))}");
            Vector3 start = good.Count > 0 ? good.Where(g => Mathf.Abs(g.y - lobby.y) < 2f && (g - lobby).magnitude > 12f).OrderBy(g => g.x * g.x + g.z * g.z).FirstOrDefault() : Vector3.zero;
            if (good.Count == 0) { Log.AppendLine("  ¡sin puntos de patrulla alcanzables!"); }
            else
            {
                if (start == Vector3.zero) start = good[0];
                var order = new List<Vector3> { start }; var left = new List<Vector3>(good); left.Remove(start);
                while (left.Count > 0 && order.Count < 50)
                {
                    var last = order[order.Count - 1];
                    var next = left.OrderBy(g => (g - last).sqrMagnitude).First();
                    order.Add(next); left.Remove(next);
                }
                var pr = new GameObject("Patrulla_Mousntro1").transform; pr.SetParent(holder, false);
                var tf = new List<Transform>();
                for (int i = 0; i < order.Count; i++) { var p = new GameObject("P" + i).transform; p.SetParent(pr, false); p.position = order[i]; tf.Add(p); }
                var m1 = Spawn("Mousntro1", holder, start);
                if (m1) { var ai = m1.GetComponent<TOBMonsterAI>(); ai.patrolPoints = tf.ToArray(); ai.randomPatrol = true; ai.confineToHospital = true; }
                Log.AppendLine($"  mousntro1 en {start:F1}, ruta de {order.Count} puntos en pisos y = {string.Join(", ", order.Select(o => Mathf.Round(o.y)).Distinct())}");
            }

            // ---- los tres perseguidores nuevos: cada uno vigila su piso
            // solo puntos que están en un piso de verdad (cada 3,6 m), no en los descansos de las escaleras
            var floors = good.Where(g => Mathf.Abs(g.y - 0.1f - 3.6f * Mathf.Round((g.y - 0.1f) / 3.6f)) < 0.8f).GroupBy(g => Mathf.RoundToInt((g.y - 0.1f) / 3.6f)).Where(g => g.Count() >= 3).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
            Log.AppendLine($"PERSEGUIDORES: pisos con ruta = {floors.Count} (alturas {string.Join(", ", floors.Select(f => f[0].y.ToString("F1")))})");
            int ground = floors.Count > 0 ? floors.Select((f, i) => (i, d: Mathf.Abs(f[0].y - lobby.y))).OrderBy(x => x.d).First().i : 0;
            var wanted = new[] { ("larguirucho", ground - 1), ("la_que_sale", ground + 1), ("paciente_sin_mandibula", ground + 2) };   // sótano, 1.er y 2.º piso
            foreach (var (id, floor) in wanted)
            {
                if (floors.Count == 0) break;
                var pts = floors[Mathf.Clamp(floor, 0, floors.Count - 1)].OrderByDescending(g => new Vector2(g.x - mpos.x, g.z - mpos.z).sqrMagnitude).ToList();
                var prefab = Resources.Load<GameObject>("TOBCriaturas/" + id);
                if (!prefab) { Log.AppendLine("FALTA el prefab de " + id); continue; }
                var route = new GameObject("Patrulla_" + id).transform; route.SetParent(holder, false);
                var tf = new List<Transform>();
                for (int i = 0; i < pts.Count; i++) { var p = new GameObject("P" + i).transform; p.SetParent(route, false); p.position = pts[i]; tf.Add(p); }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, holder);
                go.transform.position = pts[0];
                var ag = go.GetComponent<NavMeshAgent>(); if (ag) ag.Warp(pts[0]);
                var ai = go.GetComponent<TOBMonsterAI>(); ai.patrolPoints = tf.ToArray(); ai.randomPatrol = true; ai.confineToHospital = true;
                Log.AppendLine($"  {id} en {pts[0]:F1} (piso y={pts[0].y:F1}), {tf.Count} puntos");
            }

            // ---- mousntro2: bosque (anillo alrededor del hospital)
            Vector3 hc = new Vector3(-25f, 0f, -4f);
            Vector3? forest = null; int tried = 0;
            var rnd = new System.Random(7);
            for (int i = 0; i < 400 && forest == null; i++)
            {
                float ang = (float)(rnd.NextDouble() * Mathf.PI * 2), dist = 75f + (float)rnd.NextDouble() * 55f;
                Vector3 p = hc + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * dist; tried++;
                if (!OnNav(new Vector3(p.x, 0.5f, p.z), out Vector3 s, 3f)) continue;
                if (Mathf.Abs(s.y) > 2f) continue;
                if (!Reachable(s, hc + Vector3.forward * 40f) && !Reachable(s, s + new Vector3(20f, 0f, 0f))) continue;
                int trees = Physics.OverlapSphere(s, 4f).Count(c => c.name.ToLowerInvariant().Contains("tree"));
                if (trees > 3) continue;
                forest = s;
            }
            if (forest == null) Log.AppendLine("MOUSNTRO2: no se encontró punto de bosque en el NavMesh");
            else
            {
                var m2 = Spawn("Mousntro2", holder, forest.Value);
                if (m2) { var ai = m2.GetComponent<TOBMonsterAI>(); ai.wanderRadius = 80f; }
                Log.AppendLine($"MOUSNTRO2 en el bosque {forest.Value:F1} ({(forest.Value - hc).magnitude:F0} m del hospital) tras {tried} intentos");
            }
        }

        private static GameObject Spawn(string name, Transform parent, Vector3 pos)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/TurnOfBlood/Monsters/Prefabs/{name}.prefab");
            if (!prefab) { Log.AppendLine("FALTA el prefab " + name); return null; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            g.transform.position = pos; g.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var ag = g.GetComponent<NavMeshAgent>(); if (ag) ag.Warp(pos);
            return g;
        }
    }
}
