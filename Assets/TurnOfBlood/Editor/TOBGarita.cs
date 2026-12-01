using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Viste la garita con los modelos generados: silla, monitores con pantalla encendida, teclado con teclas que se hunden,
    /// radio, termo, lámpara, consola, casillero y objetos de pared. Va después de TOBGuardSetup (usa sus puntos).
    /// </summary>
    public static class TOBGarita
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const float Desk = 0.772f;

        [MenuItem("Turn of Blood/Guardia/Vestir la garita")]
        public static void Run()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (GameObject.Find("TOB_Garita_Objetos") || !GameObject.Find("TOB_Guardia")) return;
            var root = new GameObject("TOB_Garita_Objetos").transform;
            var log = new StringBuilder("[Garita]");
            var all = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            void Off(Renderer r) { r.enabled = false; if (!r.GetComponent<TOBHidden>()) r.gameObject.AddComponent<TOBHidden>(); }
            void Hide(string prefix) { foreach (var r in all) if (r.name.StartsWith(prefix)) Off(r); }

            Transform Put(string name, Vector3 pos, float yaw, bool solid = false, float scale = 1f)
            {
                var t = TOBPropKit.Load(name, 0f); if (!t) { log.Append(" falta " + name); return null; }
                Object.DestroyImmediate(t.GetComponent<LODGroup>());
                t.SetParent(root, false); t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); t.localScale = Vector3.one * scale;
                if (solid)
                {
                    var rs = t.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    var bc = new GameObject("Colision_" + name).AddComponent<BoxCollider>(); bc.transform.SetParent(root, false);
                    bc.transform.position = b.center; bc.size = b.size;
                }
                return t;
            }

            // silla: la original sigue siendo la que se pulsa (collider), se ve la nueva
            var chair = all.FirstOrDefault(r => r.name == "SM_V3_BoothChair");
            if (chair && Put("silla_guardia", new Vector3(chair.bounds.center.x, chair.bounds.min.y, chair.bounds.center.z), 0f)) Off(chair);

            // monitores nuevos mirando a la silla, con las dos pantallas encendidas
            var mon = Put("monitor_crt", new Vector3(-11.8f, Desk, 54.92f), 180f, false, 0.85f);
            if (mon)
            {
                Hide("SM_V3_CCTVMonitor");
                var screen = Screen();
                foreach (var side in new[] { -0.23f, 0.23f })
                {
                    Vector3 from = new Vector3(-11.8f + side, Desk + 0.57f, 54.2f);
                    foreach (var mf in mon.GetComponentsInChildren<MeshFilter>())
                    {
                        var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; Physics.SyncTransforms();
                        if (mc.Raycast(new Ray(from, Vector3.forward), out RaycastHit h, 1.5f))
                        {
                            var q = new GameObject("Pantalla"); q.transform.SetParent(root, false);
                            q.transform.position = h.point + Vector3.back * 0.012f; q.transform.localScale = new Vector3(0.23f, 0.17f, 1f);
                            q.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                            var r = q.AddComponent<MeshRenderer>(); r.sharedMaterial = screen; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        }
                        Object.DestroyImmediate(mc);
                    }
                }
            }

            Keyboard(root);

            if (Put("radio", new Vector3(-12.43f, Desk, 54.98f), 170f)) { Hide("SM_V3_BoothRadio"); Hide("SM_V3_RadioAerial"); Hide("SM_V3_RadioDial"); }
            if (Put("termo_taza", new Vector3(-11.18f, Desk, 54.55f), 200f)) Hide("SM_V3_Mug");
            if (Put("lampara_mesa", new Vector3(-11.1f, Desk, 54.98f), 165f)) Hide("SM_V3_DeskLamp");
            Put("cenicero_periodico", new Vector3(-12.38f, Desk, 54.55f), 15f, false, 0.85f);
            if (Put("archivador", new Vector3(-11.12f, 0f, 52.4f), -90f, false, 0.82f)) { Hide("SM_V3_BoothFileCabinet"); Hide("SM_V3_FilePull"); Hide("SM_V3_Logbook"); }
            var cab = root.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "Atrezo_archivador");
            if (cab && TOBPropKit.TopY(cab, new Vector3(-11.12f, 0f, 52.4f), out float topCab)) Put("ventilador", new Vector3(-11.12f, topCab, 52.4f), -60f);
            Put("panel_control", new Vector3(-12.15f, 0f, 52.08f), 0f, true, 0.9f);
            Put("casillero_guardia", new Vector3(-13.3f, 0f, 52.08f), 0f, true, 0.9f);
            Put("llavero", new Vector3(-10.86f, 1.25f, 53.4f), -90f);
            Put("botiquin", new Vector3(-11.35f, 1.4f, 51.93f), 0f);
            Paint(root);
            log.Append($" objetos {root.childCount}");
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        private const string Art = "Assets/TurnOfBlood/Environment/Decor";

        private static Material Tex(string name, bool clip = false)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Art}/{name}.png"); if (!t) return null;
            var m = Lit("M_Garita_" + name, Color.white, 0.12f, null, null);
            m.SetTexture("_BaseMap", t);
            if (clip) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.35f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; }
            EditorUtility.SetDirty(m); return m;
        }

        // rectángulo a-b-c-d (abajo izq, abajo der, arriba der, arriba izq visto de frente) con coordenadas de textura dadas
        private static void Face(Transform root, string name, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvMin, Vector2 uvMax, Material m)
        {
            if (!m) return;
            var mesh = new Mesh { name = name, vertices = new[] { a, b, c, d }, triangles = new[] { 0, 2, 1, 0, 3, 2 },
                uv = new[] { uvMin, new Vector2(uvMax.x, uvMin.y), uvMax, new Vector2(uvMin.x, uvMax.y) } };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject(name); g.transform.SetParent(root, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // pared interior: from → to de izquierda a derecha mirándola; y0..y1 en metros (la textura cubre 2,8 m de alto)
        private static void Wall(Transform root, Vector3 from, Vector3 to, float y0, float y1, Material m)
        {
            float len = Vector3.Distance(from, to);
            Face(root, "Pared_Garita", new Vector3(from.x, y0, from.z), new Vector3(to.x, y0, to.z), new Vector3(to.x, y1, to.z), new Vector3(from.x, y1, from.z),
                new Vector2(0f, y0 / 2.8f), new Vector2(len / 2.8f, y1 / 2.8f), m);
        }

        private static void Poster(Transform root, Vector3 pos, Vector3 normal, float w, float h, Material m, float roll = 0f)
        {
            if (!m) return;
            Vector3 right = Vector3.Cross(normal, Vector3.up).normalized, up = Vector3.up;
            var q = Quaternion.AngleAxis(roll, normal); right = q * right; up = q * up;
            Vector3 x = right * (w * 0.5f), y = up * (h * 0.5f);
            Face(root, "Afiche_Garita", pos - x - y, pos + x - y, pos + x + y, pos - x + y, Vector2.zero, Vector2.one, m);
        }

        private static void Paint(Transform root)
        {
            var wall = Tex("pared_garita"); var floor = Tex("piso_garita");
            const float x0 = -15.288f, x1 = -10.712f, z0 = 51.712f, z1 = 55.288f;
            Wall(root, new Vector3(x1, 0, z0), new Vector3(x0, 0, z0), 0f, 2.8f, wall);              // norte
            Wall(root, new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), 0f, 2.8f, wall);              // oeste
            Wall(root, new Vector3(x0, 0, z0), new Vector3(x0, 0, 52.65f), 0f, 2.8f, wall);          // este, a los lados de la puerta
            Wall(root, new Vector3(x0, 0, 53.86f), new Vector3(x0, 0, z1), 0f, 2.8f, wall);
            Wall(root, new Vector3(x0, 0, 52.65f), new Vector3(x0, 0, 53.86f), 2.25f, 2.8f, wall);
            Wall(root, new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), 0f, 0.885f, wall);            // sur, bajo y sobre la ventana
            Wall(root, new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), 2.245f, 2.8f, wall);
            Wall(root, new Vector3(x0, 0, z1), new Vector3(-14.9f, 0, z1), 0.885f, 2.245f, wall);
            Wall(root, new Vector3(-11.1f, 0, z1), new Vector3(x1, 0, z1), 0.885f, 2.245f, wall);
            Face(root, "Piso_Garita", new Vector3(x0, 0.012f, z0), new Vector3(x1, 0.012f, z0), new Vector3(x1, 0.012f, z1), new Vector3(x0, 0.012f, z1),
                Vector2.zero, new Vector2((x1 - x0) / 2.4f, (z1 - z0) / 2.4f), floor);
            Face(root, "Alfombra", new Vector3(-12.5f, 0.016f, 52.95f), new Vector3(-11.1f, 0.016f, 52.95f), new Vector3(-11.1f, 0.016f, 54.3f), new Vector3(-12.5f, 0.016f, 54.3f),
                Vector2.zero, Vector2.one, Lit("M_Garita_Alfombra", new Color(0.24f, 0.05f, 0.04f), 0.02f));

            Vector3 n = Vector3.forward, w = Vector3.left, e = Vector3.right;
            Poster(root, new Vector3(-12.2f, 1.52f, z0 + 0.012f), n, 0.95f, 0.68f, Tex("mapa_hospital"));
            Poster(root, new Vector3(-13.3f, 2.12f, z0 + 0.012f), n, 0.5f, 0.34f, Tex("aviso_visitas"), 3f);
            Poster(root, new Vector3(-11.0f, 2.05f, z0 + 0.012f), n, 0.42f, 0.57f, Tex("desaparecida"), -4f);
            Poster(root, new Vector3(x1 - 0.012f, 1.55f, 54.45f), w, 0.9f, 0.63f, Tex("corcho"));
            Poster(root, new Vector3(x1 - 0.012f, 1.62f, 52.45f), w, 0.5f, 0.67f, Tex("normas_turno"), 2f);
            Poster(root, new Vector3(x1 - 0.012f, 2.25f, 53.4f), w, 0.9f, 0.45f, Tex("pintada_313", true));
            Poster(root, new Vector3(x0 + 0.012f, 1.55f, 54.5f), e, 0.5f, 0.68f, Tex("desaparecida"), -3f);
            Poster(root, new Vector3(x0 + 0.012f, 1.5f, 52.15f), e, 0.46f, 0.32f, Tex("nota_guardia"), 6f);
            Poster(root, new Vector3(x0 + 0.012f, 1.05f, 54.9f), e, 0.5f, 0.5f, Tex("manos", true), 12f);
            Poster(root, new Vector3(-12.9f, 0.5f, z1 - 0.012f), Vector3.back, 0.7f, 0.7f, Tex("manos", true), -8f);

            // foco rojo sobre la puerta y bombilla cálida que parpadea
            var red = new GameObject("Foco_Rojo").transform; red.SetParent(root, false); red.position = new Vector3(x0 + 0.08f, 2.45f, 53.25f);
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.DestroyImmediate(ball.GetComponent<Collider>()); ball.transform.SetParent(red, false);
            ball.transform.localScale = Vector3.one * 0.12f; ball.GetComponent<Renderer>().sharedMaterial = Lit("M_Garita_Foco", new Color(0.5f, 0.02f, 0.01f), 0.4f, new Color(1.6f, 0.05f, 0.02f));
            var rl = red.gameObject.AddComponent<Light>(); rl.type = LightType.Point; rl.color = new Color(1f, 0.1f, 0.05f); rl.intensity = 0.9f; rl.range = 3.2f; rl.shadows = LightShadows.None;
            var warm = new GameObject("Bombilla").transform; warm.SetParent(root, false); warm.position = new Vector3(-13.1f, 2.45f, 53.2f);
            var wl = warm.gameObject.AddComponent<Light>(); wl.type = LightType.Point; wl.color = new Color(1f, 0.72f, 0.42f); wl.intensity = 1.1f; wl.range = 4.5f; wl.shadows = LightShadows.None;
            warm.gameObject.AddComponent<TOBLightFlicker>();
        }

        private static Material Lit(string name, Color color, float smooth, Color? emission = null, Texture2D tex = null)
        {
            string path = $"Assets/TurnOfBlood/Environment/Ambient/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", color); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
            if (tex) { m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex); }
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", emission.Value); }
            EditorUtility.SetDirty(m); return m;
        }

        // pantalla de fósforo verde con líneas y ventanitas de cámaras
        private static Material Screen()
        {
            const string path = "Assets/TurnOfBlood/Environment/Ambient/T_Pantalla_CRT.asset";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!t)
            {
                t = new Texture2D(128, 96, TextureFormat.RGB24, false); var rnd = new System.Random(5);
                for (int y = 0; y < 96; y++)
                    for (int x = 0; x < 128; x++)
                    {
                        bool frame = x % 64 < 2 || y % 48 < 2;
                        float v = 0.10f + 0.07f * (float)rnd.NextDouble() + (((x / 9) + (y / 11)) % 3) * 0.05f;
                        if (y % 3 == 0) v *= 0.55f;
                        if (frame) v = 0.02f;
                        t.SetPixel(x, y, new Color(v * 0.45f, v * 1.35f, v * 0.9f));
                    }
                t.Apply(); AssetDatabase.CreateAsset(t, path);
            }
            return Lit("M_Pantalla_CRT", Color.black, 0.6f, Color.white * 1.15f, t);
        }

        private static void Keyboard(Transform root)
        {
            var post = Object.FindFirstObjectByType<TOBGuardPost>();
            Vector3 at = post && post.keyboardPoint ? post.keyboardPoint.position : new Vector3(-11.8f, Desk, 54.53f);
            var kb = new GameObject("Teclado_Garita").transform; kb.SetParent(root, false); kb.position = new Vector3(at.x, Desk, at.z);
            var body = Lit("M_Teclado_Base", new Color(0.46f, 0.43f, 0.34f), 0.3f);
            var cap = Lit("M_Teclado_Tecla", new Color(0.72f, 0.69f, 0.58f), 0.35f, new Color(0.03f, 0.035f, 0.03f));
            var dark = Lit("M_Teclado_Oscura", new Color(0.30f, 0.29f, 0.27f), 0.35f);
            GameObject Box(string n, Vector3 lp, Vector3 s, Material m)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(kb, false); g.transform.localPosition = lp; g.transform.localScale = s;
                var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return g;
            }
            Box("Base", new Vector3(0f, 0.009f, 0f), new Vector3(0.47f, 0.018f, 0.175f), body);
            const float u = 0.029f;
            int[] count = { 15, 14, 13, 12 };
            for (int row = 0; row < 4; row++)
                for (int i = 0; i < count[row]; i++)
                {
                    float x = -0.213f + row * 0.008f + i * u * (14.5f / 14f);
                    Box("Tecla", new Vector3(x, 0.024f, 0.056f - row * u), new Vector3(u - 0.005f, 0.012f, u - 0.006f), i == 0 || i == count[row] - 1 ? dark : cap);
                }
            Box("Tecla", new Vector3(0f, 0.024f, 0.056f - 4 * u), new Vector3(0.17f, 0.012f, u - 0.006f), cap);   // barra espaciadora
            kb.gameObject.AddComponent<TOBKeyboard>();
        }
    }
}
