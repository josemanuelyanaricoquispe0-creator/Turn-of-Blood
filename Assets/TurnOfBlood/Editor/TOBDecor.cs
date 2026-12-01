using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Carteles sobre las puertas, señales de salida con luz roja, cuadros y afiches, pintadas con sangre, escombros del techo, tubos
    /// colgando que parpadean y una escena armada por piso (camilla volcada con rastro de sangre). Imágenes en Environment/Decor.
    /// </summary>
    public static class TOBDecor
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const string Dir = "Assets/TurnOfBlood/Environment/Decor";
        private static readonly (string id, float x0, float x1, float c)[] Cols = { ("W1", 0.3f, 7.8f, 4.05f), ("W2", 8.0f, 15.6f, 11.8f), ("W3", 15.8f, 23.4f, 19.6f), ("E1", 26.6f, 34.2f, 30.4f), ("E2", 34.4f, 42.0f, 38.2f), ("E3", 42.2f, 49.7f, 45.95f) };
        private static readonly (string id, float door, float back)[] Bands = { ("S", 8.5f, 0.3f), ("M", 11.5f, 17.9f), ("T", 24.5f, 18.1f), ("N", 27.5f, 35.7f) };
        private static readonly float[] LevelZ = { -3.6f, 0f, 3.6f, 7.2f, 10.8f };
        private static readonly Dictionary<string, Material> Cache = new();
        private static System.Random rnd;
        private static float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
        private static Mesh quad;

        private static readonly Dictionary<string, string> Sign = new()
        {
            ["habitacion"] = "habitacion", ["uti"] = "uti", ["quirofano"] = "quirofano", ["consulta"] = "consultorio", ["enfermeria"] = "enfermeria",
            ["morgue"] = "morgue", ["almacen"] = "almacen", ["archivo"] = "archivo", ["taller"] = "prohibido", ["lavanderia"] = "lavanderia",
            ["laboratorio"] = "laboratorio", ["oficina"] = "oficina", ["vestuario"] = "vestuario", ["farmacia"] = "farmacia", ["cafeteria"] = "cafeteria",
            ["cocina"] = "prohibido", ["espera"] = "espera",
        };

        private static Material Mat(string tex, float emission = 0f, bool clip = false, string folder = Dir)
        {
            string key = tex + emission + clip;
            if (Cache.TryGetValue(key, out var m) && m) return m;
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{tex}.png"); if (!t) return null;
            string path = $"{Dir}/M_{tex}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", t); m.SetFloat("_Smoothness", 0.15f); m.enableInstancing = true;
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetTexture("_EmissionMap", t); m.SetColor("_EmissionColor", Color.white * emission);
            }
            if (clip) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.35f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
            EditorUtility.SetDirty(m); Cache[key] = m; return m;
        }

        private static Material Flat(string name, Color c, float emission = 0f)
        {
            string path = $"{Dir}/M_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.1f); m.enableInstancing = true;
            if (emission > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * emission); }
            EditorUtility.SetDirty(m); return m;
        }

        // lámina que mira hacia n
        private static Transform Card(string name, Transform parent, Vector3 pos, Vector3 n, float w, float h, Material m, float roll = 0f)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-n, Vector3.up) * Quaternion.Euler(0, 0, roll));
            g.transform.localScale = new Vector3(w, h, 1f);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g.transform;
        }

        private static bool OnWall(Vector3 from, Vector3 dir, float max, out RaycastHit h) =>
            Physics.Raycast(from, dir, out h, max, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(h.normal.y) < 0.2f && h.collider.name.Contains("_Wall");

        private static GameObject Cube(string n, Transform p, Vector3 pos, Vector3 size, Material m, Quaternion rot)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(p, false); g.transform.SetPositionAndRotation(pos, rot); g.transform.localScale = size;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        private static Light PointLight(Transform p, Vector3 pos, Color c, float intensity, float range)
        {
            var g = new GameObject("TOB_Luz_Decor"); g.transform.SetParent(p, false); g.transform.position = pos;
            var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            return l;
        }

        [MenuItem("Turn of Blood/Ambientación/Carteles, cuadros y escenas")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (GameObject.Find("TOB_Decoracion")) return;
            AssetDatabase.Refresh(); Cache.Clear(); rnd = new System.Random(2611);
            quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Physics.SyncTransforms();
            var root = new GameObject("TOB_Decoracion").transform;
            int signs = 0, arts = 0, writes = 0, debris = 0, scenes = 0;
            var debrisMat = Flat("Escombro", new Color(0.45f, 0.44f, 0.39f));
            var tubeMat = Flat("Tubo", new Color(0.75f, 0.85f, 0.82f), 1.4f);

            for (int lv = 0; lv < LevelZ.Length; lv++)
            {
                var g = new GameObject("Nivel_" + lv).transform; g.SetParent(root, false);
                float fy = LevelZ[lv] + (lv >= 2 ? 0.07f : 0f);
                foreach (var b in Bands)
                    foreach (var c in Cols)
                    {
                        string cell = b.id + c.id;
                        if (!TOBPropKit.Use.TryGetValue(cell, out var uses)) continue;
                        string use = uses[lv]; if (!Sign.TryGetValue(use, out var key)) continue;
                        float zDoor = -b.door, zBack = -b.back, toHall = Mathf.Sign(zDoor - zBack);
                        // cartel encima de la puerta, mirando al pasillo
                        if (OnWall(new Vector3(-c.c, fy + 2.55f, zDoor + toHall * 0.8f), new Vector3(0, 0, -toHall), 1.2f, out var h))
                        { Card("TOB_Cartel", g, h.point + h.normal * 0.015f, h.normal, 1.0f, 0.25f, Mat("cartel_" + key), R(-2.5f, 2.5f)); signs++; }
                        // cuadros, afiches, reloj en las paredes de la sala
                        Vector3 center = new Vector3(-(c.x0 + c.x1) * 0.5f, fy + 1.75f, (zDoor + zBack) * 0.5f);
                        int want = use is "oficina" or "consulta" or "enfermeria" or "habitacion" or "archivo" or "espera" ? 2 : 1;
                        for (int k = 0; k < want; k++)
                        {
                            Vector3 dir = rnd.Next(3) switch { 0 => Vector3.left, 1 => Vector3.right, _ => new Vector3(0, 0, -toHall) };
                            Vector3 side = Vector3.Cross(Vector3.up, dir) * R(-2.2f, 2.2f);
                            if (!OnWall(center + side, dir, 6f, out var wh)) continue;
                            int kind = rnd.Next(5);
                            var (tex, w, ht) = kind switch { 0 => ("cuadro_retrato", 0.46f, 0.58f), 1 => ("cuadro_paisaje", 0.46f, 0.58f), 2 => ("calendario", 0.36f, 0.48f), 3 => ("reloj", 0.4f, 0.4f), _ => ("afiche_normas", 0.4f, 0.54f) };
                            Card("TOB_Cuadro", g, wh.point + wh.normal * 0.018f, wh.normal, w, ht, Mat(tex, 0f, tex == "reloj"), R(-9f, 9f)); arts++;
                        }
                    }

                // pasillos CS (z=-10) y CN (z=-26)
                foreach (var z in new[] { -10f, -26f })
                {
                    // salida con luz roja en un extremo
                    float end = z == -10f ? -1f : 1f;
                    if (OnWall(new Vector3(end > 0 ? -4f : -45f, fy + 2.5f, z), new Vector3(end, 0, 0), 6f, out var eh))
                    {
                        Card("TOB_Salida", g, eh.point + eh.normal * 0.02f, eh.normal, 1.0f, 0.25f, Mat("salida", 0.9f));
                        PointLight(g, eh.point + eh.normal * 0.5f + Vector3.up * 0.1f, new Color(1f, 0.08f, 0.04f), 1.6f, 5.5f); signs++;
                    }
                    // pintadas
                    for (int k = 0; k < 2; k++)
                    {
                        float side = rnd.Next(2) == 0 ? 1f : -1f;
                        if (!OnWall(new Vector3(-R(5f, 45f), fy + 1.75f, z), new Vector3(0, 0, side), 2.5f, out var ph)) continue;
                        string[] w = { "pintada_no_mires", "pintada_mienten", "pintada_sal", "pintada_solo", "pintada_vuelve" };
                        Card("TOB_Pintada", g, ph.point + ph.normal * 0.016f, ph.normal, 1.7f, 0.85f, Mat(w[rnd.Next(w.Length)], 0f, true), R(-6f, 6f)); writes++;
                    }
                    // escombros del techo
                    for (int k = 0; k < 6; k++)
                    {
                        var at = new Vector3(-R(3f, 47f), fy + 1.5f, z + R(-1.0f, 1.0f));
                        if (!Physics.Raycast(at, Vector3.down, out var fh, 2.2f, ~0, QueryTriggerInteraction.Ignore) || fh.normal.y < 0.9f || Mathf.Abs(fh.point.y - fy) > 0.25f) continue;
                        int n = rnd.Next(4, 9);
                        for (int i = 0; i < n; i++)
                        {
                            bool tile = i < 2;
                            var size = tile ? new Vector3(R(0.3f, 0.55f), 0.02f, R(0.25f, 0.5f)) : new Vector3(R(0.04f, 0.14f), R(0.02f, 0.07f), R(0.04f, 0.14f));
                            Cube("TOB_Escombro", g, fh.point + new Vector3(R(-0.5f, 0.5f), size.y * 0.5f + 0.005f, R(-0.4f, 0.4f)), size, debrisMat, Quaternion.Euler(R(-6f, 6f), R(0f, 360f), R(-6f, 6f)));
                        }
                        debris++;
                    }
                }
                // tubo fluorescente colgando que parpadea
                {
                    var pos = new Vector3(-R(8f, 42f), fy + 2.55f, rnd.Next(2) == 0 ? -10f : -26f);
                    var tube = Cube("TOB_TuboColgando", g, pos, new Vector3(1.15f, 0.045f, 0.045f), tubeMat, Quaternion.Euler(0f, R(-20f, 20f), R(22f, 34f)));
                    var l = PointLight(g, pos + Vector3.down * 0.3f, new Color(0.7f, 0.86f, 0.85f), 1.5f, 6f);
                    l.gameObject.AddComponent<TOBLightFlicker>();
                }
                // escena armada: camilla volcada y rastro de sangre hacia una puerta
                var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/TurnOfBlood/Environment/Props/camilla_sangre/camilla_sangre.fbx");
                var matG = AssetDatabase.LoadAssetAtPath<Material>("Assets/TurnOfBlood/Environment/Props/camilla_sangre/M_camilla_sangre.mat");
                var drag = Mat("blood_drag_0", 0f, true, "Assets/TurnOfBlood/Environment/Ambient");
                var col = Cols[lv % Cols.Length];
                float zc = -10f;
                if (model && matG)
                {
                    var holder = new GameObject("TOB_Escena").transform; holder.SetParent(g, false);
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(model); inst.transform.SetParent(holder, false);
                    foreach (var r in inst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = matG;
                    holder.SetPositionAndRotation(new Vector3(-col.c - 2.2f, fy, zc - 0.65f), Quaternion.Euler(0f, 90f, 0f));
                    inst.transform.localRotation = Quaternion.Euler(0f, 0f, 90f) * inst.transform.localRotation;     // de costado
                    var rs = inst.GetComponentsInChildren<Renderer>(); var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    inst.transform.position += Vector3.up * (fy - bb.min.y);
                    bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                    var bc = new GameObject("Colision").AddComponent<BoxCollider>(); bc.transform.SetParent(holder, true); bc.transform.SetPositionAndRotation(bb.center, Quaternion.identity); bc.size = bb.size;
                    if (drag)
                        for (int i = 0; i < 3; i++)
                        {
                            var p = new Vector3(-col.c - 1.3f + i * 0.65f, fy + 0.012f + i * 0.001f, zc - 0.4f - i * 0.35f);
                            Card("TOB_Rastro", holder, p, Vector3.up, 1.1f, 0.5f, drag).rotation = Quaternion.Euler(90f, R(15f, 35f), 0f);
                        }
                    scenes++;
                }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"[Decor] carteles {signs}, cuadros {arts}, pintadas {writes}, escombros {debris}, escenas {scenes}");
        }
    }
}
