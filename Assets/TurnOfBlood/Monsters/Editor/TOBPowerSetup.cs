using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Coloca en la escena lo que usan los apagones y la alarma: el generador (el que ya hay en el sótano), la palanca a su lado,
    /// las llaves en la garita y dos autos aparcados delante del hospital (TOB_Auto_*). Todo cuelga de «TOB_Energia».
    /// </summary>
    public static class TOBPowerSetup
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";

        [MenuItem("Turn of Blood/Noches/Colocar generador, palanca, llaves y autos")]
        public static void Run()
        {
            var log = new StringBuilder();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var old = GameObject.Find("TOB_Energia"); if (old) Object.DestroyImmediate(old);
            var root = new GameObject("TOB_Energia").transform;
            Directory.CreateDirectory("Assets/TurnOfBlood/Generated");

            // ---- generador: el modelo ya colocado en el sótano
            Transform gen = null;
            gen = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.name == "generador" && t.parent && t.parent.name == "Atrezo_generador").OrderBy(t => t.position.z).ThenBy(t => t.position.x).FirstOrDefault();
            Vector3 genPos = new Vector3(-9.1f, -3.6f, -7.4f); Bounds gb = new Bounds(genPos + Vector3.up * 0.5f, new Vector3(2f, 1f, 0.75f));
            if (gen)
            {
                var rs = gen.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0) { gb = rs[0].bounds; foreach (var r in rs) gb.Encapsulate(r.bounds); }
                genPos = new Vector3(gb.center.x, gb.min.y, gb.center.z);
            }
            else log.AppendLine("AVISO: no encontré el modelo del generador; uso la posición de referencia");
            var g = new GameObject("TOB_Generador"); g.transform.SetParent(root, false); g.transform.position = genPos;
            var gc = g.AddComponent<BoxCollider>(); gc.center = new Vector3(0f, gb.size.y * 0.5f, 0f); gc.size = new Vector3(gb.size.x + 0.5f, gb.size.y + 0.2f, gb.size.z + 0.5f);   // algo más grande que el modelo: el rayo da primero en este collider
            g.AddComponent<TOBInteractable>();
            log.AppendLine($"generador en {genPos:F2}, tamaño {gb.size:F2}");

            // ---- palanca: cerca del generador, en un punto libre del suelo
            Vector3? lp = null;
            foreach (float dist in new[] { 1.5f, 2.0f, 2.5f })
                foreach (var dir in new[] { Vector3.back, Vector3.forward, Vector3.left, Vector3.right })
                {
                    Vector3 c = genPos + dir * (dist + (Mathf.Abs(dir.x) > 0.5f ? gb.extents.x : gb.extents.z));
                    if (!NavMesh.SamplePosition(c, out NavMeshHit h, 0.6f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(h.position.y - genPos.y) > 0.5f) continue;
                    if (Physics.CheckSphere(h.position + Vector3.up * 0.9f, 0.35f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    lp = h.position; break;
                }
            if (lp == null) { lp = genPos + Vector3.back * (gb.extents.z + 1.4f); log.AppendLine("AVISO: no hallé suelo libre junto al generador; palanca en posición directa"); }
            var lever = BuildLever(root, lp.Value, genPos);
            log.AppendLine($"palanca en {lp.Value:F2}");

            // ---- llaves en la garita
            var post = Object.FindFirstObjectByType<TOBGuardPost>();
            if (post && post.keyboardPoint && post.monitorPoint)
            {
                Vector3 fwd = post.monitorPoint.position - post.keyboardPoint.position; fwd.y = 0f; fwd.Normalize();
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                Vector3 kp = post.keyboardPoint.position + right * 0.5f + Vector3.up * 0.02f;
                BuildKeys(root, kp);
                log.AppendLine($"llaves en {kp:F2}");
            }
            else log.AppendLine("AVISO: no hay garita con teclado; sin llaves");

            // ---- autos
            PlaceCar(root, "TOB_Auto_1", "auto_sedan", new Vector3(-12.25f, 0f, 7.6f), 0f, new Color(0.30f, 0.07f, 0.06f), log);
            PlaceCar(root, "TOB_Auto_2", "auto_hatch", new Vector3(-40.75f, 0f, 7.6f), 180f, new Color(0.11f, 0.17f, 0.2f), log);
            
            PlaceCar(root, "TOB_Auto_3", "auto_hatch", new Vector3(15.25f, 0f, 44.4f), 0f, new Color(0.11f, 0.17f, 0.2f), log);
            PlaceDecor(root, log);
            MakeKnockables(log);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            File.WriteAllText("Logs/PowerSetup.txt", log.ToString());
            Debug.Log("[TOBPowerSetup]\n" + log);
        }




        private struct Spot { public Vector3 pos; public float yaw; public Spot(float x, float z, float yaw) { pos = new Vector3(x, 0f, z); this.yaw = yaw; } }

        /// <summary>Decoración exterior de Tripo: la primera posición libre de cada lista (se comprueba suelo y que no choque con nada).</summary>
        private static void PlaceDecor(Transform root, StringBuilder log)
        {
            var deco = new GameObject("TOB_Decoracion_Exterior").transform; deco.SetParent(root, false);
            var items = new (string model, Spot[] spots, bool collide)[]
            {
                ("ambulancia", new[] { new Spot(-46f, 17f, 90f), new Spot(-47f, 20f, 70f), new Spot(-4f, 17f, 95f), new Spot(-52f, 15f, 85f) }, true),
                ("contenedor", new[] { new Spot(-53f, 2f, 90f), new Spot(2f, 2f, 270f), new Spot(-53f, -6f, 90f), new Spot(-25f, -42f, 0f) }, true),
                ("banca", new[] { new Spot(-33f, 18f, 0f), new Spot(-17f, 18f, 0f), new Spot(-33f, 22f, 0f), new Spot(-17f, 22f, 0f) }, true),
                ("banca", new[] { new Spot(-17f, 18f, 8f), new Spot(-17f, 22f, 0f), new Spot(-29f, 24f, 0f) }, true),
                ("barrera", new[] { new Spot(-9f, 47f, 20f), new Spot(-19f, 47f, -15f), new Spot(-14f, 43f, 0f) }, true),
                ("barrera", new[] { new Spot(-19f, 47f, -15f), new Spot(-9f, 44f, 10f), new Spot(-5f, 47f, 0f) }, true),
            };
            int placed = 0;
            foreach (var it in items)
            {
                bool ok = false;
                foreach (var sp in it.spots)
                {
                    if (!NavMesh.SamplePosition(new Vector3(sp.pos.x, 0.3f, sp.pos.z), out NavMeshHit h, 2.5f, NavMesh.AllAreas)) continue;
                    var t = TOBPropKit.Load(it.model, 0f); if (t == null) break;
                    t.SetParent(deco, false);
                    float gy = Physics.Raycast(h.position + Vector3.up * 4f, Vector3.down, out RaycastHit gh, 8f, ~0, QueryTriggerInteraction.Ignore) ? gh.point.y : h.position.y;
                    t.SetPositionAndRotation(new Vector3(h.position.x, gy, h.position.z), Quaternion.Euler(0f, sp.yaw, 0f));
                    var rs = t.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    t.position += new Vector3(0f, gy - b.min.y, 0f);
                    b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    Vector3 half = new Vector3(b.extents.x * 0.9f, b.extents.y * 0.8f, b.extents.z * 0.9f);
                    if (Physics.CheckBox(b.center + Vector3.up * 0.15f, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) { Object.DestroyImmediate(t.gameObject); continue; }
                    var c = t.gameObject.AddComponent<BoxCollider>(); c.center = t.InverseTransformPoint(b.center);
                    Vector3 ls = Quaternion.Inverse(t.rotation) * b.size; c.size = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
                    Physics.SyncTransforms();
                    log.AppendLine($"decoración {it.model} en {t.position:F1} (tamaño {b.size:F2})");
                    ok = true; placed++; break;
                }
                if (!ok) log.AppendLine($"AVISO: no hallé sitio libre para {it.model}");
            }
            log.AppendLine($"decoración exterior colocada: {placed} de {items.Length}");
        }

        private static readonly string[] KnockNames = { "Atrezo_carrito", "Atrezo_carro_ropa", "Atrezo_tacho", "Atrezo_silla_caida", "Atrezo_cajas", "Atrezo_maceta", "Atrezo_extintor" };

        /// <summary>Carritos, tachos, cajas y sillas caídas pasan a ser objetos que las criaturas pueden tirar (TOBKnockable).</summary>
        private static void MakeKnockables(StringBuilder log)
        {
            int n = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!KnockNames.Contains(t.name) || t.GetComponent<TOBKnockable>()) continue;
                var col = t.GetComponent<BoxCollider>(); if (!col) continue;
                foreach (var g in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(g.gameObject, 0);
                var rb = t.gameObject.AddComponent<Rigidbody>(); rb.mass = 12f; rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                t.gameObject.AddComponent<TOBKnockable>();
                n++;
            }
            log.AppendLine($"objetos que las criaturas pueden tirar: {n}");
        }

        /// <summary>Un auto real de Tripo (Environment/Props/&lt;modelo&gt;), orientado a lo largo de Z, con base en el suelo. Si falta el modelo, el auto de bloques.</summary>
        private static void PlaceCar(Transform root, string name, string model, Vector3 pos, float yaw, Color fallback, StringBuilder log)
        {
            var t = TOBPropKit.Load(model, 0f);
            if (t == null) { log.AppendLine($"AVISO: falta el modelo {model}; {name} de bloques"); BuildCar(root, name, pos, yaw, fallback); return; }
            t.name = name; t.SetParent(root, false);
            t.SetPositionAndRotation(pos, Quaternion.identity);
            var rs = t.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            if (b.size.x > b.size.z) t.rotation = Quaternion.Euler(0f, 90f, 0f);              // el largo del auto a lo largo de Z
            t.rotation = Quaternion.Euler(0f, yaw, 0f) * t.rotation;
            rs = t.GetComponentsInChildren<Renderer>(); b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            t.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
            rs = t.GetComponentsInChildren<Renderer>(); b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var c = t.gameObject.AddComponent<BoxCollider>();
            Vector3 lc = t.InverseTransformPoint(b.center); c.center = lc;
            Vector3 ls = Quaternion.Inverse(t.rotation) * b.size; c.size = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z));
            foreach (float sign in new[] { 1f, -1f })                                              // luces de la alarma, delante y detrás
            {
                var l = new GameObject("Luz_Alarma").AddComponent<Light>(); l.transform.SetParent(t, true);
                l.transform.position = new Vector3(b.center.x, b.min.y + b.size.y * 0.55f, b.center.z) + t.rotation * Vector3.forward * (sign * (b.size.z * 0.5f + 0.2f));
                l.type = LightType.Point; l.range = 7f; l.intensity = 3f; l.color = new Color(1f, 0.55f, 0.15f); l.shadows = LightShadows.None; l.enabled = false;
            }
            t.gameObject.AddComponent<TOBInteractable>();
            log.AppendLine($"{name}: modelo {model}, tamaño {b.size:F2} m, centro {b.center:F2}");
        }

        private static Material Mat(string name, Color c, bool emission = false)
        {
            string path = $"Assets/TurnOfBlood/Generated/TOB_{name}.mat";
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
            m.SetFloat("_Smoothness", 0.25f);
            if (emission) m.EnableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType t, Vector3 lp, Vector3 ls, Material mat, Vector3? euler = null)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name; g.transform.SetParent(parent, false);
            g.transform.localPosition = lp; g.transform.localScale = ls; if (euler.HasValue) g.transform.localRotation = Quaternion.Euler(euler.Value);
            if (mat) g.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        private static GameObject BuildLever(Transform root, Vector3 pos, Vector3 lookAt)
        {
            var steel = Mat("PalancaAcero", new Color(0.13f, 0.14f, 0.15f));
            var red = Mat("PalancaMango", new Color(0.55f, 0.05f, 0.04f));
            var go = new GameObject("TOB_Palanca"); go.transform.SetParent(root, false); go.transform.position = pos;
            Vector3 to = lookAt - pos; to.y = 0f; if (to.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(-to.normalized);   // la caja mira hacia afuera del generador
            Part(go.transform, "Pie", PrimitiveType.Cube, new Vector3(0f, 0.04f, 0f), new Vector3(0.5f, 0.08f, 0.4f), steel);
            Part(go.transform, "Caja", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), new Vector3(0.28f, 0.9f, 0.16f), steel);
            Part(go.transform, "Ranura", PrimitiveType.Cube, new Vector3(0f, 0.7f, 0.085f), new Vector3(0.04f, 0.34f, 0.01f), Mat("PalancaRanura", Color.black));
            var pivot = new GameObject("Mango").transform; pivot.SetParent(go.transform, false); pivot.localPosition = new Vector3(0f, 0.7f, 0.1f);
            Part(pivot, "Barra", PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.035f, 0.2f, 0.035f), steel);
            Part(pivot, "Puño", PrimitiveType.Sphere, new Vector3(0f, 0.42f, 0f), Vector3.one * 0.09f, red);
            pivot.localRotation = Quaternion.Euler(40f, 0f, 0f);
            var c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 0.6f, 0.05f); c.size = new Vector3(0.6f, 1.2f, 0.6f);
            go.AddComponent<TOBInteractable>();
            return go;
        }

        private static void BuildKeys(Transform root, Vector3 pos)
        {
            var metal = Mat("LlavesMetal", new Color(0.62f, 0.58f, 0.45f));
            var tag = Mat("LlavesEtiqueta", new Color(0.55f, 0.05f, 0.04f));
            var go = new GameObject("TOB_Llaves_Auto"); go.transform.SetParent(root, false); go.transform.position = pos;
            Part(go.transform, "Aro", PrimitiveType.Cylinder, new Vector3(0f, 0.004f, 0f), new Vector3(0.05f, 0.002f, 0.05f), metal);
            Part(go.transform, "Llave1", PrimitiveType.Cube, new Vector3(0.05f, 0.005f, 0.02f), new Vector3(0.07f, 0.004f, 0.018f), metal, new Vector3(0f, 25f, 0f));
            Part(go.transform, "Llave2", PrimitiveType.Cube, new Vector3(0.04f, 0.005f, -0.035f), new Vector3(0.06f, 0.004f, 0.016f), metal, new Vector3(0f, -30f, 0f));
            Part(go.transform, "Etiqueta", PrimitiveType.Cube, new Vector3(-0.05f, 0.006f, 0f), new Vector3(0.05f, 0.006f, 0.035f), tag);
            var c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0.01f, 0.06f, 0f); c.size = new Vector3(0.36f, 0.2f, 0.3f);
            go.AddComponent<TOBInteractable>();
        }

        private static void BuildCar(Transform root, string name, Vector3 pos, float yaw, Color paint)
        {
            var body = Mat(name + "_Pintura", paint); var glass = Mat(name + "_Vidrio", new Color(0.03f, 0.04f, 0.045f));
            var tire = Mat(name + "_Llanta", new Color(0.02f, 0.02f, 0.02f)); var lamp = Mat(name + "_Faro", new Color(0.7f, 0.65f, 0.5f), true);
            var go = new GameObject(name); go.transform.SetParent(root, false); go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Part(go.transform, "Carroceria", PrimitiveType.Cube, new Vector3(0f, 0.62f, 0f), new Vector3(1.78f, 0.62f, 4.3f), body);
            Part(go.transform, "Cabina", PrimitiveType.Cube, new Vector3(0f, 1.17f, -0.25f), new Vector3(1.52f, 0.55f, 2.2f), body);
            Part(go.transform, "Parabrisas", PrimitiveType.Cube, new Vector3(0f, 1.2f, 0.78f), new Vector3(1.46f, 0.46f, 0.06f), glass, new Vector3(-28f, 0f, 0f));
            Part(go.transform, "Luneta", PrimitiveType.Cube, new Vector3(0f, 1.2f, -1.28f), new Vector3(1.46f, 0.46f, 0.06f), glass, new Vector3(28f, 0f, 0f));
            Part(go.transform, "VidrioIzq", PrimitiveType.Cube, new Vector3(-0.77f, 1.19f, -0.25f), new Vector3(0.03f, 0.4f, 1.9f), glass);
            Part(go.transform, "VidrioDer", PrimitiveType.Cube, new Vector3(0.77f, 1.19f, -0.25f), new Vector3(0.03f, 0.4f, 1.9f), glass);
            foreach (float x in new[] { -0.78f, 0.78f })
                foreach (float z in new[] { -1.35f, 1.35f })
                    Part(go.transform, "Rueda", PrimitiveType.Cylinder, new Vector3(x, 0.33f, z), new Vector3(0.66f, 0.12f, 0.66f), tire, new Vector3(0f, 0f, 90f));
            Part(go.transform, "Faro_DelIzq", PrimitiveType.Cube, new Vector3(-0.6f, 0.72f, 2.16f), new Vector3(0.36f, 0.14f, 0.05f), lamp);
            Part(go.transform, "Faro_DelDer", PrimitiveType.Cube, new Vector3(0.6f, 0.72f, 2.16f), new Vector3(0.36f, 0.14f, 0.05f), lamp);
            Part(go.transform, "Faro_TrasIzq", PrimitiveType.Cube, new Vector3(-0.62f, 0.78f, -2.16f), new Vector3(0.3f, 0.12f, 0.05f), lamp);
            Part(go.transform, "Faro_TrasDer", PrimitiveType.Cube, new Vector3(0.62f, 0.78f, -2.16f), new Vector3(0.3f, 0.12f, 0.05f), lamp);
            foreach (float z in new[] { 2.3f, -2.3f })
            {
                var l = new GameObject("Luz_Alarma").AddComponent<Light>(); l.transform.SetParent(go.transform, false); l.transform.localPosition = new Vector3(0f, 0.9f, z);
                l.type = LightType.Point; l.range = 7f; l.intensity = 3f; l.color = new Color(1f, 0.55f, 0.15f); l.shadows = LightShadows.None; l.enabled = false;
            }
            var c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 0.85f, 0f); c.size = new Vector3(1.85f, 1.45f, 4.4f);
            go.AddComponent<TOBInteractable>();
        }
    }
}
