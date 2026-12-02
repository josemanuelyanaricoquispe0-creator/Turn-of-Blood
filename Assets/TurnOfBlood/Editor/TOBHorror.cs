using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Terror: viste la garita (pintura, piso, afiches, luces), llena la recepción (filas de asientos, sillas de ruedas, cuerpo,
    /// carteles, altar con velas) y añade por el hospital cuerpos colgados, pintadas, luces rojas y la figura de los sustos.
    /// </summary>
    public static class TOBHorror
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const string Dir = "Assets/TurnOfBlood/Environment/Decor";
        private static readonly float[] Floors = { -3.6f, 0f, 3.67f, 7.27f, 10.87f };
        private static System.Random rnd;
        private static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        private static Mesh quad;
        private static Transform root;
        private static int placed, cards;

        private static Material Mat(string tex, bool clip = false, string folder = Dir, float emission = 0f)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{tex}.png"); if (!t) return null;
            string path = $"{Dir}/M_terror_{tex}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", t); m.SetFloat("_Smoothness", 0.12f); m.enableInstancing = true;
            if (clip) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.35f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
            if (emission > 0f) { m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", Color.white * emission); }
            EditorUtility.SetDirty(m); return m;
        }

        private static Material Color_(string name, Color c, float emission = 0f)
        {
            string path = $"{Dir}/M_terror_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.1f);
            if (emission > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * emission); }
            EditorUtility.SetDirty(m); return m;
        }

        private static Transform Card(Vector3 pos, Vector3 n, float w, float h, Material m, float roll = 0f)
        {
            var g = new GameObject("TOB_Lamina"); g.transform.SetParent(root, false);
            Vector3 up = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
            g.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-n, up) * Quaternion.Euler(0, 0, roll));
            g.transform.localScale = new Vector3(w, h, 1f);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cards++; return g.transform;
        }

        // lámina pegada a la primera pared que se encuentre
        private static bool OnWall(Vector3 from, Vector3 dir, float max, float w, float h, Material m, float roll = 0f)
        {
            if (!m || !Physics.Raycast(from, dir, out var hit, max, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > 0.2f || !hit.collider.name.Contains("_Wall")) return false;
            // que no sobresalga: los cuatro costados tienen que tener pared detrás
            Vector3 side = Vector3.Cross(Vector3.up, hit.normal).normalized;
            foreach (var o in new[] { side * (w * 0.45f), -side * (w * 0.45f) })
                if (!Physics.Raycast(hit.point + hit.normal * 0.2f + o, -hit.normal, 0.35f, ~0, QueryTriggerInteraction.Ignore)) return false;
            Card(hit.point + hit.normal * 0.022f, hit.normal, w, h, m, roll); return true;
        }

        private static Light Lamp(Vector3 pos, Color c, float intensity, float range, bool flicker = true)
        {
            var g = new GameObject("TOB_Luz_Terror"); g.transform.SetParent(root, false); g.transform.position = pos;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            if (flicker) g.AddComponent<TOBLightFlicker>();
            return l;
        }

        // modelo real apoyado en el suelo, solo si cabe
        private static Transform Put(string name, Vector3 pos, float yaw, bool solid = true, bool force = false)
        {
            if (!force && Physics.Raycast(pos + Vector3.up * 1.2f, Vector3.down, out var fh, 2f, ~0, QueryTriggerInteraction.Ignore) && fh.normal.y > 0.9f && Mathf.Abs(fh.point.y - pos.y) < 0.25f) pos.y = fh.point.y;
            var t = TOBPropKit.Load(name, 0f); if (!t) return null;
            t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var rs = t.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            if (!force && Physics.CheckBox(b.center + Vector3.up * 0.05f, Vector3.Max(b.extents - new Vector3(0.04f, 0.08f, 0.04f), Vector3.one * 0.02f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            { Object.DestroyImmediate(t.gameObject); return null; }
            t.SetParent(root, true);
            if (solid)
            {
                var bc = new GameObject("Colision_" + name).AddComponent<BoxCollider>(); bc.transform.position = b.center; bc.size = b.size; bc.transform.SetParent(t, true);
                Physics.SyncTransforms();
            }
            placed++; return t;
        }

        [MenuItem("Turn of Blood/Ambientación/Terror, garita y recepción")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (GameObject.Find("TOB_Terror")) return;
            AssetDatabase.Refresh(); rnd = new System.Random(1313); placed = cards = 0;
            quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Physics.SyncTransforms();
            root = new GameObject("TOB_Terror").transform;
            Reception();
            Hospital();
            Figure();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"[Terror] modelos {placed}, láminas {cards}");
        }

        // ------------------------------------------------------------------ recepción (hall x -34..-16, z 0..-8,5)
        private static void Reception()
        {
            const float y = 0f;
            // filas de asientos a los lados, dejando libre el paso central (x -27,8..-22,2)
            foreach (var x in new[] { -32.4f, -29.9f, -20.1f, -17.6f })
                foreach (var z in new[] { -2.2f, -4.0f })
                    Put(rnd.NextDouble() < 0.25 ? "asientos_rotos" : "asientos", new Vector3(x, y, z + R(-0.15f, 0.15f)), R(-5f, 5f) + (x < -25f ? 0f : 0f));
            foreach (var (x, z, a) in new[] { (-28.4f, -1.4f, 40f), (-21.6f, -2.8f, -65f), (-28.6f, -6.4f, 150f) }) Put("silla_ruedas", new Vector3(x, y, z), a);
            if (!Put("camilla_sangre", new Vector3(-21.8f, y, -5.2f), 12f)) Put("camilla_sangre", new Vector3(-28.3f, y, -4.6f), -8f);
            Put("cuerpo_tapado", new Vector3(-21.4f, y, -1.7f), 75f);
            foreach (var (x, z) in new[] { (-33.4f, -0.9f), (-16.6f, -0.9f), (-33.4f, -7.6f), (-16.6f, -7.6f) }) Put("maceta", new Vector3(x, y, z), R(0f, 360f));
            if (!Put("maquina_bebidas", new Vector3(-33.5f, y, -5.8f), -90f)) Put("maquina_bebidas", new Vector3(-31.5f, y, -7.8f), 0f);
            Put("bebedero", new Vector3(-16.45f, 0.55f, -3.2f), -90f, true, true);
            foreach (var (n, x, z) in new[] { ("cajas", -31.6f, -0.9f), ("cajas", -18.4f, -7.7f), ("tacho", -28.3f, -0.8f), ("tacho", -21.7f, -7.7f), ("silla_caida", -29.2f, -5.5f),
                         ("silla_caida", -19.2f, -5.9f), ("silla_caida", -23.4f, -6.9f), ("escombros", -31.0f, -6.6f), ("escombros", -17.8f, -4.9f), ("carro_ropa", -33.2f, -3.0f),
                         ("andadera", -27.9f, -3.0f), ("extintor", -33.9f, -1.8f), ("portasueros", -22.1f, -3.9f), ("fotos_expedientes", -24.0f, -7.4f), ("telefono", -26.3f, -5.9f) })
                Put(n, new Vector3(x, y, z), R(0f, 360f), n is not ("fotos_expedientes" or "telefono"));
            // altar: velas, muñeca y fotos junto a la entrada
            Put("velas", new Vector3(-28.2f, y, -7.5f), 20f, false); Put("muneca", new Vector3(-27.85f, y, -7.3f), 30f, false); Put("velas", new Vector3(-27.6f, y, -7.7f), 200f, false);
            Lamp(new Vector3(-27.9f, 0.45f, -7.4f), new Color(1f, 0.55f, 0.2f), 1.1f, 3f);

            // carteles y pintadas en las paredes del hall (se prueban varias posiciones hasta dar con pared)
            var wall = new (string tex, float w, float h, bool clip)[]
            {
                ("nombre_hospital", 3.4f, 0.64f, false), ("recepcion", 2.0f, 0.48f, false), ("directorio", 1.2f, 0.83f, false), ("aviso_visitas", 0.7f, 0.5f, false),
                ("desaparecida", 0.46f, 0.62f, false), ("desaparecida", 0.46f, 0.62f, false), ("mapa_hospital", 1.1f, 0.8f, false), ("pintada_no_entres", 2.0f, 1.0f, true),
                ("pintada_despiertos", 1.8f, 0.9f, true), ("manos", 1.1f, 1.1f, true), ("manos", 0.9f, 0.9f, true), ("desaparecida", 0.46f, 0.62f, false),
            };
            var spots = new List<(Vector3 from, Vector3 dir)>();
            foreach (var x in new[] { -32.5f, -30f, -28f, -22f, -20f, -17.5f, -25f }) { spots.Add((new Vector3(x, 0f, -4f), Vector3.back)); spots.Add((new Vector3(x, 0f, -4f), Vector3.forward)); }
            foreach (var z in new[] { -2f, -4f, -6f }) { spots.Add((new Vector3(-30f, 0f, z), Vector3.left)); spots.Add((new Vector3(-20f, 0f, z), Vector3.right)); }
            var free = spots.OrderBy(_ => rnd.Next()).ToList();
            foreach (var (tex, w, h, clip) in wall)
            {
                float hgt = tex is "nombre_hospital" or "recepcion" ? 2.55f : R(1.45f, 1.85f);
                for (int i = 0; i < free.Count; i++)
                    if (OnWall(free[i].from + Vector3.up * hgt, free[i].dir, 8f, w, h, Mat(tex, clip), tex.StartsWith("desap") ? R(-6f, 6f) : 0f)) { free.RemoveAt(i); break; }
            }
            // rastro de arrastre desde la entrada hacia el pasillo
            var drag = Mat("blood_drag_0", true, "Assets/TurnOfBlood/Environment/Ambient");
            if (drag) for (int i = 0; i < 6; i++) Card(new Vector3(-25.4f + R(-0.2f, 0.2f) - i * 0.12f, 0.014f + i * 0.0006f, -1.4f - i * 1.25f), Vector3.up, 0.8f, 1.5f, drag, R(-8f, 8f));
            Lamp(new Vector3(-25f, 2.6f, -6.8f), new Color(1f, 0.25f, 0.18f), 1.2f, 7f);
            Lamp(new Vector3(-30.5f, 2.5f, -3f), new Color(0.65f, 0.8f, 0.85f), 1.1f, 6f);
            Lamp(new Vector3(-19.5f, 2.5f, -3f), new Color(0.65f, 0.8f, 0.85f), 1.0f, 6f);
        }

        // ------------------------------------------------------------------ por todo el hospital
        private static void Hospital()
        {
            string[] writes = { "pintada_detras", "pintada_corre", "pintada_despiertos", "pintada_313", "pintada_no_entres" };
            var rope = Color_("Cuerda", new Color(0.18f, 0.13f, 0.08f));
            for (int lv = 0; lv < Floors.Length; lv++)
            {
                float y = Floors[lv] + 0.02f;
                foreach (var z in new[] { -10f, -26f })
                {
                    for (int k = 0; k < 3; k++)
                    {
                        float x = -R(4f, 46f), side = rnd.Next(2) == 0 ? 1f : -1f;
                        OnWall(new Vector3(x, y + 1.7f, z), new Vector3(0, 0, side), 2.5f, 1.5f, 0.75f, Mat(writes[rnd.Next(writes.Length)], true), R(-8f, 8f));
                        OnWall(new Vector3(x + R(1.5f, 3f), y + 1.25f, z), new Vector3(0, 0, -side), 2.5f, 0.8f, 0.8f, Mat("manos", true), R(-20f, 20f));
                    }
                    // cuerpo tapado colgado del techo, pegado a un costado
                    for (int tries = 0; tries < 8; tries++)
                    {
                        float x = -R(5f, 45f), hz = z + (rnd.Next(2) == 0 ? 1.0f : -1.0f);
                        if (Physics.CheckBox(new Vector3(x, y + 1.35f, hz), new Vector3(0.45f, 0.9f, 0.28f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
                        var body = Hanged(new Vector3(x, y + 0.45f, hz), R(0f, 360f)); if (!body) break;
                        var line = GameObject.CreatePrimitive(PrimitiveType.Cylinder); line.name = "Cuerda"; Object.DestroyImmediate(line.GetComponent<Collider>());
                        line.transform.SetParent(root, false); line.transform.position = new Vector3(x, y + 2.55f, hz); line.transform.localScale = new Vector3(0.025f, 0.35f, 0.025f);
                        line.GetComponent<Renderer>().sharedMaterial = rope;
                        line.transform.SetParent(body, true);
                        body.gameObject.SetActive(false);          // ya no cuelgan siempre: aparecen con los relámpagos de la tormenta (TOBStorm)
                        break;
                    }
                }
                // luz roja de emergencia (más en el sótano)
                int reds = lv == 0 ? 3 : 1;
                for (int i = 0; i < reds; i++) Lamp(new Vector3(-R(5f, 45f), y + 2.45f, rnd.Next(2) == 0 ? -10f : -26f), new Color(1f, 0.07f, 0.03f), 1.5f, 6.5f);
                // altar con velas y muñeca
                for (int tries = 0; tries < 12; tries++)
                {
                    float x = -R(5f, 45f), side = rnd.Next(2) == 0 ? 1f : -1f, z = (rnd.Next(2) == 0 ? -10f : -26f) + side * 1.05f;
                    if (Mathf.Abs(x + 25f) < 3f || !Put("velas", new Vector3(x, y, z), R(0f, 360f), false)) continue;
                    Put("muneca", new Vector3(x + 0.35f, y, z), side > 0 ? 180f : 0f, false);
                    Lamp(new Vector3(x, y + 0.4f, z - side * 0.1f), new Color(1f, 0.55f, 0.2f), 0.9f, 2.8f);
                    break;
                }
                for (int tries = 0; tries < 12; tries++)
                    if (Put("cuerpo_tapado", new Vector3(-R(5f, 45f), y, (rnd.Next(2) == 0 ? -10f : -26f) + (rnd.Next(2) == 0 ? 0.95f : -0.95f)), 90f + R(-8f, 8f), false)) break;
            }
        }

        // el cuerpo tapado en vertical: colgado por los pies (cabeza abajo) o de pie para la figura
        private static Transform Hanged(Vector3 feet, float yaw, bool upright = false)
        {
            var t = TOBPropKit.Load("cuerpo_tapado", 0f); if (!t) return null;
            Object.DestroyImmediate(t.GetComponent<LODGroup>());
            var holder = new GameObject("TOB_Colgado").transform; holder.SetParent(root, false);
            t.SetParent(holder, false); t.localRotation = Quaternion.Euler(upright ? 90f : -90f, 0f, 0f);
            var rs = t.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            t.position += holder.position - new Vector3(b.center.x, b.min.y, b.center.z);
            holder.SetPositionAndRotation(feet, Quaternion.Euler(0f, yaw, 0f));
            placed++; return holder;
        }

        // la figura que aparece y desaparece (la mueve TOBScareDirector)
        private static void Figure()
        {
            var f = Hanged(Vector3.zero, 0f, true); if (!f) return;
            f.name = "Figura";
            var glow = new GameObject("Luz_Figura"); glow.transform.SetParent(f, false); glow.transform.localPosition = new Vector3(0f, 1.5f, 0.8f);
            var gl = glow.AddComponent<Light>(); gl.type = LightType.Point; gl.color = new Color(0.7f, 0.8f, 0.9f); gl.intensity = 1.3f; gl.range = 2.6f; gl.shadows = LightShadows.None;
            f.gameObject.SetActive(false);
        }
    }
}
