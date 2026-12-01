using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Ensucia el hospital: sangre (salpicaduras, charcos, arrastres, manos, huellas, gotas en las paredes), suciedad y
    /// humedad, papeles y cristales por el suelo, muebles volcados, luces que parpadean y algunas en rojo de emergencia.
    /// Turn of Blood → Ambientación → Ensuciar el hospital. Se ejecuta ANTES de «Preparar el juego» (para que el NavMesh lo tenga en cuenta).
    /// </summary>
    public static class TOBAmbientSetup
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private static readonly StringBuilder Log = new();
        private static readonly Dictionary<string, Material> Mats = new();
        private static Mesh quad;

        private static readonly float[] Floors = { -3.6f, 0.0f, 3.67f, 7.27f, 10.87f };
        private static readonly string[] FloorNames = { "Sotano", "PlantaBaja", "Piso1", "Piso2", "Piso3" };

        [MenuItem("Turn of Blood/Ambientación/Ensuciar el hospital")]
        public static void Run()
        {
            Log.Clear(); Mats.Clear();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (GameObject.Find("TOB_Ambientacion")) { Dump("Ya está ensuciado (TOB_Ambientacion)."); return; }
            if (!AssetDatabase.LoadAssetAtPath<Texture2D>(TOBAmbientTextures.Dir + "/blood_splat_0.png")) TOBAmbientTextures.GenerateAll();
            quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            Physics.SyncTransforms();
            var root = new GameObject("TOB_Ambientacion").transform;
            var rnd = new System.Random(99);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

            int floorDecals = 0, wallDecals = 0, papers = 0;
            for (int lv = 0; lv < Floors.Length; lv++)
            {
                var grp = new GameObject(FloorNames[lv]).transform; grp.SetParent(root, false);
                var spots = new List<Vector3>();
                for (int t = 0; t < 1500 && spots.Count < 38; t++)
                {
                    float x = R(-48f, -2f), z = R(-34f, -2f);
                    if (!Physics.Raycast(new Vector3(x, Floors[lv] + 2.3f, z), Vector3.down, out RaycastHit h, 2.8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (h.normal.y < 0.92f || Mathf.Abs(h.point.y - Floors[lv]) > 0.3f) continue;
                    if (Physics.CheckSphere(h.point + Vector3.up * 0.55f, 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (spots.Any(s => (s - h.point).sqrMagnitude < 2.2f)) continue;
                    spots.Add(h.point);
                }
                foreach (var p in spots)
                {
                    float k = R(0, 1); float yaw = R(0, 360);
                    if (k < 0.2f) Floor(grp, p, $"blood_splat_{rnd.Next(4)}", R(1.0f, 1.9f), R(1f, 1.9f), yaw, 0.55f);
                    else if (k < 0.3f) Floor(grp, p, $"blood_pool_{rnd.Next(2)}", R(0.9f, 1.7f), R(0.8f, 1.5f), yaw, 0.7f);
                    else if (k < 0.4f) Floor(grp, p, $"blood_drag_{rnd.Next(2)}", R(2.0f, 3.0f), R(0.6f, 0.9f), yaw, 0.5f);
                    else if (k < 0.52f) { FootTrail(grp, p, yaw, R(6, 11), rnd); }
                    else if (k < 0.7f) Floor(grp, p, $"dirt_blotch_{rnd.Next(3)}", R(1.3f, 2.8f), R(1.3f, 2.8f), yaw, 0.08f);
                    else if (k < 0.78f) Floor(grp, p, "water_stain", R(1.0f, 1.8f), R(1.0f, 1.8f), yaw, 0.7f);
                    else if (k < 0.92f) { int n = rnd.Next(3, 7); for (int i = 0; i < n; i++) { Floor(grp, p + new Vector3(R(-0.7f, 0.7f), 0, R(-0.7f, 0.7f)), $"paper_{rnd.Next(3)}", R(0.26f, 0.34f), R(0.3f, 0.38f), R(0, 360), 0.2f, 0.004f + i * 0.0006f); papers++; } }
                    else Floor(grp, p, "glass_shards", R(0.6f, 1.1f), R(0.6f, 1.1f), yaw, 0.85f);
                    floorDecals++;
                    // pared más cercana
                    if (R(0, 1) < 0.85f)
                    {
                        float best = 99f; RaycastHit bh = default; bool found = false;
                        for (int d = 0; d < 8; d++)
                        {
                            var dir = Quaternion.Euler(0, d * 45f + R(0, 30), 0) * Vector3.forward;
                            if (Physics.Raycast(p + Vector3.up * 1.3f, dir, out RaycastHit wh, 3.2f, ~0, QueryTriggerInteraction.Ignore) && Mathf.Abs(wh.normal.y) < 0.2f && wh.distance < best) { best = wh.distance; bh = wh; found = true; }
                        }
                        if (!found) continue;
                        float w = R(0, 1);
                        if (w < 0.3f) Wall(grp, bh, $"blood_drips_{rnd.Next(2)}", R(0.7f, 1.1f), R(1.6f, 2.4f), 0, Floors[lv] + R(2.0f, 2.6f), 0.6f, true);
                        else if (w < 0.5f) { int n = rnd.Next(1, 4); for (int i = 0; i < n; i++) Wall(grp, bh, $"blood_hand_{rnd.Next(2)}", 0.28f, 0.28f, R(-25, 25), Floors[lv] + R(0.9f, 1.6f), 0.6f, false, new Vector3(R(-0.6f, 0.6f), 0, R(-0.6f, 0.6f))); }
                        else if (w < 0.68f) Wall(grp, bh, $"blood_splat_{rnd.Next(4)}", R(1.0f, 1.8f), R(1f, 1.8f), R(0, 360), Floors[lv] + R(0.7f, 1.9f), 0.55f, false);
                        else if (w < 0.84f) Wall(grp, bh, $"dirt_blotch_{rnd.Next(3)}", R(1.3f, 2.4f), R(1.3f, 2.4f), R(0, 360), Floors[lv] + R(0.6f, 2.0f), 0.08f, false);
                        else Wall(grp, bh, "grime_edge", R(2.4f, 3.4f), 0.55f, 0, Floors[lv] + 0.28f, 0.1f, false);
                        wallDecals++;
                    }
                }
                // pasada por los pasillos: más sangre donde el jugador pasa (arrastres a lo largo, huellas, manos y goteos en las paredes)
                int corr = 0;
                var lines = new[] { (new Vector3(-25f, 0f, -33f), new Vector3(-25f, 0f, -3f)), (new Vector3(-47f, 0f, -10f), new Vector3(-3f, 0f, -10f)), (new Vector3(-47f, 0f, -26f), new Vector3(-3f, 0f, -26f)) };
                foreach (var (la, lb) in lines)
                {
                    float len = (lb - la).magnitude; Vector3 axis = (lb - la).normalized; Vector3 perp = Vector3.Cross(Vector3.up, axis);
                    float yawTex = Mathf.Atan2(-axis.z, axis.x) * Mathf.Rad2Deg, yawFwd = Mathf.Atan2(axis.x, axis.z) * Mathf.Rad2Deg;
                    for (float s = 1.5f; s < len - 1f; s += R(2.4f, 4.2f))
                    {
                        Vector3 q = la + axis * s + perp * R(-0.55f, 0.55f); q.y = Floors[lv] + 2.3f;
                        if (!Physics.Raycast(q, Vector3.down, out RaycastHit fh, 2.8f, ~0, QueryTriggerInteraction.Ignore) || fh.normal.y < 0.92f || Mathf.Abs(fh.point.y - Floors[lv]) > 0.3f) continue;
                        if (Physics.CheckSphere(fh.point + Vector3.up * 0.55f, 0.28f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        var p = fh.point; float k = R(0, 1); corr++;
                        if (k < 0.3f) Floor(grp, p, $"blood_drag_{rnd.Next(2)}", R(2.2f, 3.4f), R(0.6f, 0.95f), yawTex + R(-12, 12), 0.5f);
                        else if (k < 0.5f) FootTrail(grp, p, yawFwd + R(-8, 8), R(8, 13), rnd);
                        else if (k < 0.68f) Floor(grp, p, $"blood_splat_{rnd.Next(4)}", R(1.2f, 2.0f), R(1.2f, 2.0f), R(0, 360), 0.55f);
                        else if (k < 0.8f) Floor(grp, p, $"blood_pool_{rnd.Next(2)}", R(1.0f, 1.7f), R(0.9f, 1.5f), R(0, 360), 0.7f);
                        else { int n = rnd.Next(4, 8); for (int i = 0; i < n; i++) { Floor(grp, p + new Vector3(R(-0.8f, 0.8f), 0, R(-0.8f, 0.8f)), $"paper_{rnd.Next(3)}", R(0.26f, 0.34f), R(0.3f, 0.38f), R(0, 360), 0.2f, 0.004f + i * 0.0006f); papers++; } }
                        for (int sd = -1; sd <= 1; sd += 2)
                        {
                            if (R(0, 1) > 0.6f) continue;
                            if (!Physics.Raycast(p + Vector3.up * 1.3f, perp * sd, out RaycastHit wh, 2.4f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(wh.normal.y) > 0.2f) continue;
                            float w = R(0, 1);
                            if (w < 0.4f) Wall(grp, wh, $"blood_drips_{rnd.Next(2)}", R(0.7f, 1.1f), R(1.6f, 2.4f), 0, Floors[lv] + R(2.0f, 2.6f), 0.6f, true);
                            else if (w < 0.7f) { int n = rnd.Next(1, 4); for (int i = 0; i < n; i++) Wall(grp, wh, $"blood_hand_{rnd.Next(2)}", 0.28f, 0.28f, R(-25, 25), Floors[lv] + R(0.9f, 1.6f), 0.6f, false, new Vector3(R(-0.6f, 0.6f), 0, 0)); }
                            else Wall(grp, wh, $"blood_splat_{rnd.Next(4)}", R(1.1f, 1.9f), R(1.1f, 1.9f), R(0, 360), Floors[lv] + R(0.7f, 1.9f), 0.55f, false);
                            wallDecals++;
                        }
                    }
                }
                Log.AppendLine($"{FloorNames[lv]}: {spots.Count} puntos de suelo + {corr} en pasillos");
            }
            Log.AppendLine($"decals de suelo {floorDecals}, de pared {wallDecals}, papeles {papers}");

            Tip(root, rnd);
            TOBPropKit.Furnish(root, Log);
            Lights(root, rnd);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Dump("OK");
        }

        /// <summary>Materiales de sangre que se cargan en ejecución (Resources/TOBFX): partículas y manchas del golpe.</summary>
        public static void EnsureRuntimeBloodAssets()
        {
            if (!AssetDatabase.LoadAssetAtPath<Texture2D>(TOBAmbientTextures.Dir + "/blood_splat_0.png")) TOBAmbientTextures.GenerateAll();
            const string dir = "Assets/TurnOfBlood/Gameplay/Resources/TOBFX"; Directory.CreateDirectory(dir);
            string pp = dir + "/M_BloodParticle.mat";
            var pm = AssetDatabase.LoadAssetAtPath<Material>(pp);
            if (!pm) { pm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(pm, pp); }
            pm.SetColor("_BaseColor", new Color(0.33f, 0.015f, 0.015f, 1f)); EditorUtility.SetDirty(pm);
            foreach (var n in new[] { "blood_splat_0", "blood_splat_1", "blood_splat_2", "blood_splat_3", "blood_pool_0" })
            {
                string path = $"{dir}/M_{char.ToUpper(n[0])}{n.Substring(1).Replace("blood_splat_", "lood_Splat_").Replace("blood_pool_", "lood_Pool_")}.mat".Replace("M_Blood", "M_Blood");
                path = $"{dir}/M_Blood_{(n.Contains("splat") ? "Splat" : "Pool")}_{n.Substring(n.Length - 1)}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
                ConfigDecal(m, n, 0.65f); EditorUtility.SetDirty(m);
            }
            AssetDatabase.SaveAssets();
        }

        private static void ConfigDecal(Material m, string tex, float smooth)
        {
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TOBAmbientTextures.Dir}/{tex}.png"));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        // ---------------------------------------------------------------- decals
        private static Material M(string tex, float smooth)
        {
            if (Mats.TryGetValue(tex, out var m)) return m;
            string dir = TOBAmbientTextures.Dir + "/Materials"; Directory.CreateDirectory(dir);
            string path = $"{dir}/M_Amb_{tex}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TOBAmbientTextures.Dir}/{tex}.png"));
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetShaderPassEnabled("ShadowCaster", false);
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m); Mats[tex] = m; return m;
        }

        private static GameObject MakeQuad(Transform parent, string name, string tex, float smooth)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = quad;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = M(tex, smooth); r.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            return g;
        }

        private static void Floor(Transform parent, Vector3 p, string tex, float sx, float sy, float yaw, float smooth, float lift = 0.005f)
        {
            var g = MakeQuad(parent, tex, tex, tex.StartsWith("blood") ? 0.65f : smooth);
            g.transform.position = p + Vector3.up * lift; g.transform.rotation = Quaternion.Euler(90f, yaw, 0f); g.transform.localScale = new Vector3(sx, sy, 1f);
        }

        private static void Wall(Transform parent, RaycastHit h, string tex, float sx, float sy, float rot, float worldY, float smooth, bool topAnchored, Vector3? slide = null)
        {
            var g = MakeQuad(parent, tex, tex, tex.StartsWith("blood") ? 0.6f : 0.1f);
            Vector3 n = h.normal; Vector3 pos = new Vector3(h.point.x, worldY, h.point.z) + n * 0.006f;
            if (slide.HasValue) pos += Vector3.Cross(Vector3.up, n).normalized * slide.Value.x;
            if (topAnchored) pos.y -= sy * 0.45f;
            g.transform.position = pos; g.transform.rotation = Quaternion.LookRotation(-n, Vector3.up) * Quaternion.Euler(0, 0, rot); g.transform.localScale = new Vector3(sx, sy, 1f);
        }

        private static void FootTrail(Transform parent, Vector3 start, float yaw, float count, System.Random rnd)
        {
            var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward; var side = Vector3.Cross(Vector3.up, dir);
            for (int i = 0; i < count; i++)
            {
                float s = (i % 2 == 0 ? 1f : -1f); var p = start + dir * (i * 0.72f) + side * (0.14f * s);
                if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit h, 2f, ~0, QueryTriggerInteraction.Ignore) || h.normal.y < 0.92f || Mathf.Abs(h.point.y - start.y) > 0.15f) continue;
                var g = MakeQuad(parent, "Huella", "blood_foot", 0.55f);
                g.transform.position = h.point + Vector3.up * 0.005f; g.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                g.transform.localScale = new Vector3(0.13f * (1f - i / (count * 1.4f)) * 1.6f * s, 0.27f * 1.6f, 1f);   // escala X negativa = pie izquierdo/derecho
            }
        }

        // ---------------------------------------------------------------- muebles volcados y luces
        private static void Tip(Transform root, System.Random rnd)
        {
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var grp = new GameObject("Muebles_Volcados").transform; grp.SetParent(root, false);
            var drag = new GameObject("Arrastres").transform; drag.SetParent(root, false);
            int tipped = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                string n = r.gameObject.name; if (!n.Contains("_P0") && !n.Contains("_B01")) continue;
                bool chair = n.Contains("Chair"); bool cart = n.Contains("IVStand") || n.Contains("MedicalCart") || n.Contains("LaundryCart") || n.Contains("BedsideCart");
                if (!chair && !cart) continue;
                var b = r.bounds; if (b.size.x > 1.6f || b.size.z > 1.6f || b.size.y > 2.2f) continue;
                // nunca en los pasillos principales (para no bloquear rutas ni escaleras)
                if (Mathf.Abs(b.center.x + 25f) < 2.6f || Mathf.Abs(b.center.z + 10f) < 2.6f || Mathf.Abs(b.center.z + 26f) < 2.6f) continue;
                if (rnd.NextDouble() > (chair ? 0.26 : 0.3)) continue;
                var t = r.transform; float floorY = b.min.y;
                Vector3 axis = Quaternion.Euler(0, R(0, 360), 0) * Vector3.right;
                t.RotateAround(b.center, axis, R(78f, 100f));
                var nb = r.bounds; t.position += new Vector3(R(-0.25f, 0.25f), floorY - nb.min.y, R(-0.25f, 0.25f));
                t.SetParent(grp, true); tipped++;
                if (rnd.NextDouble() < 0.35)
                {
                    var g = MakeQuad(drag, "Arrastre", $"blood_drag_{rnd.Next(2)}", 0.6f); g.transform.position = new Vector3(nb.center.x, floorY + 0.006f, nb.center.z);
                    g.transform.rotation = Quaternion.Euler(90f, R(0, 360), 0f); g.transform.localScale = new Vector3(2.4f, 0.8f, 1f);
                }
            }
            Log.AppendLine($"muebles volcados: {tipped}");
        }

        private static void Lights(Transform root, System.Random rnd)
        {
            int flick = 0, red = 0;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional || !l.name.StartsWith("L_P") && !l.name.StartsWith("L_V3_ER")) continue;
                double k = rnd.NextDouble();
                if (k < 0.16) { l.gameObject.AddComponent<TOBLightFlicker>(); flick++; }
                else if (k < 0.24) { l.color = new Color(1f, 0.22f, 0.15f); l.intensity *= 0.9f; red++; }
            }
            Log.AppendLine($"luces: {flick} parpadean, {red} en rojo de emergencia");
        }

        private static void Dump(string end)
        {
            Log.AppendLine(end); Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/AmbientSetup.txt", Log.ToString()); Debug.Log("[TOBAmbientSetup]\n" + Log);
        }
    }
}
