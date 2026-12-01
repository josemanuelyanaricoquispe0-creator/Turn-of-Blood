using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using TurnOfBlood.V013;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Ambiente nocturno para el exterior del hospital: cielo con luna y estrellas (skybox generado),
    /// luz de luna tenue, ventanas encendidas escasas en los edificios de la ciudad (malla combinada, sin luces reales)
    /// y farolas calidas. Pensado para Intel Iris Xe: pocas luces, sin sombras extra, 3 draw calls para todas las ventanas.
    /// </summary>
    public static class TOBNocheExterior
    {
        private const string Dir = "Assets/TurnOfBlood/Environment/Noche";
        private static readonly string[] BuildingRoles = { "city_block", "city_near_building", "urban_building", "v009_landmark", "v009_infill", "v009_retail" };

        [MenuItem("Turn of Blood/Ambiente/Aplicar noche a la escena abierta")]
        public static void ApplyToOpenScene()
        {
            string r = Apply();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log(r);
        }

        public static string Apply()
        {
            var log = new StringBuilder("[TOBNocheExterior]\n");
            Directory.CreateDirectory(Dir);

            // ------------------------------------------------ luna (luz direccional existente o nueva)
            Light moon = Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional && l.name.Contains("Luna"))
                         ?? Object.FindObjectsByType<Light>().FirstOrDefault(l => l.type == LightType.Directional);
            if (moon == null) { moon = new GameObject("Luna").AddComponent<Light>(); moon.type = LightType.Directional; }
            moon.transform.rotation = Quaternion.Euler(38f, 145f, 0f);
            moon.color = new Color(0.5f, 0.58f, 0.8f);
            moon.intensity = 0.07f;   // muy tenue: la linterna y la camara son las que iluminan
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.75f;
            Vector3 moonDir = -moon.transform.forward;   // hacia donde esta la luna en el cielo
            RenderSettings.sun = moon;
            log.AppendLine($"Luna: {moon.name}, intensidad {moon.intensity}, direccion {moonDir}");

            // ------------------------------------------------ cielo
            Texture2D sky = BuildSkyTexture(moonDir, 4096, 2048);
            string skyPath = Dir + "/T_Cielo_Noche.png";
            File.WriteAllBytes(skyPath, sky.EncodeToPNG());
            AssetDatabase.ImportAsset(skyPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(skyPath);
            ti.textureShape = TextureImporterShape.Texture2D; ti.mipmapEnabled = false; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp;
            ti.maxTextureSize = 4096; ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.sRGBTexture = true;
            ti.SaveAndReimport();
            var skyMat = new Material(Shader.Find("Skybox/Panoramic"));
            skyMat.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(skyPath));
            skyMat.SetFloat("_Mapping", 1f);       // latitud-longitud
            skyMat.SetFloat("_ImageType", 0f);     // 360
            skyMat.SetFloat("_Exposure", 0.65f);
            skyMat.SetFloat("_Rotation", 0f);
            SaveAsset(skyMat, Dir + "/M_Cielo_Noche.mat");
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.012f, 0.015f, 0.024f);
            RenderSettings.ambientEquatorColor = new Color(0.007f, 0.008f, 0.012f);
            RenderSettings.ambientGroundColor = new Color(0.003f, 0.003f, 0.004f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.006f, 0.008f, 0.012f);
            RenderSettings.fogDensity = 0.0055f;
            foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include)) { c.clearFlags = CameraClearFlags.Skybox; c.farClipPlane = Mathf.Max(c.farClipPlane, 900f); }
            log.AppendLine("Cielo nocturno con estrellas y luna: " + skyPath);

            // ------------------------------------------------ ventanas encendidas
            var runtime = Object.FindAnyObjectByType<TOBMapRuntimeV013>();
            var buildings = new List<TOBRenderEntry13>();
            if (runtime != null && runtime.entries != null)
            {
                runtime.entries = runtime.entries.Where(e => e != null && e.renderer != null && !e.renderer.name.StartsWith("Ventanas_")).ToArray();
                buildings = runtime.entries.Where(e => BuildingRoles.Contains(e.role)).GroupBy(e => e.renderer).Select(g => g.First()).ToList();
            }
            // edificios lejanos de la ciudad: su material de dia es blanco y emisivo (brilla de noche); copia nocturna oscura
            int swapped = 0;
            var nightCopies = new Dictionary<Material, Material>();
            foreach (TOBRenderEntry13 be in buildings)
            {
                Material[] ms = be.renderer.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < ms.Length; i++)
                {
                    Material m = ms[i];
                    if (m == null || !m.HasProperty("_EmissionColor")) continue;
                    Color em = m.GetColor("_EmissionColor");
                    Color bc = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.black;
                    bool glowingGrey = (em.maxColorComponent > 0.2f && Mathf.Abs(em.r - em.b) < 0.05f) || bc.grayscale > 0.6f;   // blanco o brillo gris de dia
                    if (!glowingGrey) continue;
                    if (!nightCopies.TryGetValue(m, out Material nm))
                    {
                        nm = new Material(m) { name = m.name + "_Noche" };
                        nm.SetColor("_BaseColor", new Color(0.06f, 0.065f, 0.08f));
                        nm.SetColor("_EmissionColor", Color.black);
                        nm.DisableKeyword("_EMISSION");
                        SaveAsset(nm, $"{Dir}/{nm.name}.mat");
                        nm = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/{nm.name}.mat");
                        nightCopies[m] = nm;
                    }
                    ms[i] = nm; changed = true;
                }
                if (changed) { be.renderer.sharedMaterials = ms; swapped++; }
            }
            log.AppendLine($"Edificios lejanos oscurecidos (sin brillo de dia): {swapped}");

            GameObject old = GameObject.Find("Noche_Ventanas");
            if (old) Object.DestroyImmediate(old);
            var parent = new GameObject("Noche_Ventanas");
            var palettes = new[]
            {
                ("Calida", new Color(1.0f, 0.72f, 0.38f) * 1.1f, 0.55f),
                ("Tenue", new Color(0.85f, 0.55f, 0.28f) * 0.9f, 0.3f),
                ("TV", new Color(0.45f, 0.62f, 1.0f) * 1.1f, 0.15f),
            };
            var mats = new Material[palettes.Length];
            for (int i = 0; i < palettes.Length; i++)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                mat.SetColor("_BaseColor", palettes[i].Item2);
                SaveAsset(mat, $"{Dir}/M_Ventana_{palettes[i].Item1}.mat");
                mats[i] = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/M_Ventana_{palettes[i].Item1}.mat");
            }
            string meshPath = Dir + "/MSH_Ventanas_Noche.asset";
            if (AssetDatabase.LoadAssetAtPath<Object>(meshPath) != null) AssetDatabase.DeleteAsset(meshPath);
            var container = new Mesh { name = "Ventanas_Contenedor" };
            AssetDatabase.CreateAsset(container, meshPath);
            var newEntries = new List<TOBRenderEntry13>();
            Mesh quad = Quad();
            var rnd = new System.Random(1313);
            int lit = 0, total = 0, bi = 0;
            foreach (TOBRenderEntry13 be in buildings)
            {
                var lists = palettes.Select(_ => new List<CombineInstance>()).ToArray();
                Bounds b = be.renderer.bounds;
                if (b.size.y < 5f) continue;
                for (int face = 0; face < 4; face++)
                {
                    Vector3 n = face switch { 0 => Vector3.forward, 1 => Vector3.back, 2 => Vector3.right, _ => Vector3.left };
                    Vector3 side = Vector3.Cross(Vector3.up, n);
                    float width = Mathf.Abs(Vector3.Dot(b.size, side));
                    float depth = Mathf.Abs(Vector3.Dot(b.size, n));
                    if (width < 4f) continue;
                    Vector3 faceCenter = b.center + n * (depth * 0.5f + 0.04f);
                    int cols = Mathf.FloorToInt((width - 1.5f) / 2.8f);
                    int rows = Mathf.FloorToInt((b.size.y - 2.0f) / 3.2f);
                    for (int row = 0; row < rows; row++)
                    for (int col = 0; col < cols; col++)
                    {
                        total++;
                        if (rnd.NextDouble() > 0.07) continue;   // ~7 % encendidas: ciudad lejana, casi todo apagado
                        float x = (col - (cols - 1) * 0.5f) * 2.8f;
                        float y = b.min.y + 1.6f + row * 3.2f + 0.7f;
                        Vector3 p = new Vector3(faceCenter.x, y, faceCenter.z) + side * x;
                        double pick = rnd.NextDouble();
                        int k = pick < palettes[0].Item3 ? 0 : pick < palettes[0].Item3 + palettes[1].Item3 ? 1 : 2;
                        Matrix4x4 m = Matrix4x4.TRS(p, Quaternion.LookRotation(-n, Vector3.up), new Vector3(1.15f, 1.35f, 1f));
                        lists[k].Add(new CombineInstance { mesh = quad, transform = m });
                        lit++;
                    }
                }
                // una malla por edificio (submallas = colores); se enciende/apaga junto con su edificio
                var used = Enumerable.Range(0, palettes.Length).Where(i => lists[i].Count > 0).ToArray();
                if (used.Length == 0) continue;
                var subs = used.Select(i =>
                {
                    var sm = new Mesh();
                    sm.CombineMeshes(lists[i].ToArray(), true, true);
                    return new CombineInstance { mesh = sm, transform = Matrix4x4.identity };
                }).ToArray();
                var mesh = new Mesh { name = "Ventanas_Edificio_" + bi, indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(subs, false, false);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, container);
                var go = new GameObject("Ventanas_Edificio_" + bi);
                go.transform.SetParent(parent.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = used.Select(i => mats[i]).ToArray();
                mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                newEntries.Add(new TOBRenderEntry13 { renderer = mr, group = be.group, role = "noche_ventanas", distance = be.distance });
                bi++;
            }
            if (runtime != null)
            {
                runtime.entries = runtime.entries.Concat(newEntries).ToArray();
                EditorUtility.SetDirty(runtime);
            }
            log.AppendLine($"Ventanas: {buildings.Count} edificios, {lit} encendidas de {total} posibles, {newEntries.Count} mallas (siguen la visibilidad de su edificio)");

            // ------------------------------------------------ farolas
            GameObject oldL = GameObject.Find("Noche_Farolas");
            if (oldL) Object.DestroyImmediate(oldL);
            var lampsParent = new GameObject("Noche_Farolas");
            int lamps = 0, lampIndex = 0;
            if (runtime != null && runtime.entries != null)
                foreach (var e in runtime.entries.Where(e => e != null && e.renderer != null && e.role == "urban_lamp"))
                {
                    if (lampIndex++ % 3 != 0) continue;   // zona abandonada: solo una de cada tres farolas funciona
                    Bounds b = e.renderer.bounds;
                    var lg = new GameObject("Farola_Luz_" + lamps);
                    lg.transform.SetParent(lampsParent.transform, false);
                    lg.transform.position = new Vector3(b.center.x, b.max.y - 0.35f, b.center.z);
                    var l = lg.AddComponent<Light>();
                    l.type = LightType.Point; l.range = 8f; l.intensity = 0.9f; l.color = new Color(1f, 0.72f, 0.42f); l.shadows = LightShadows.None;
                    lamps++;
                }
            log.AppendLine($"Farolas que funcionan: {lamps} de {lampIndex}");
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        private static void SaveAsset(Object o, string path)
        {
            if (AssetDatabase.LoadAssetAtPath<Object>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(o, path);
        }

        private static Mesh Quad()
        {
            var m = new Mesh();
            m.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            m.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        /// <summary>Panorama equirrectangular (mapeo del shader Skybox/Panoramic) con degradado nocturno, estrellas, via lactea tenue y luna.</summary>
        private static Texture2D BuildSkyTexture(Vector3 moonDir, int w, int h)
        {
            var px = new Color[w * h];
            var rnd = new System.Random(77);
            Vector3 band = new Vector3(0.3f, 0.35f, 0.88f).normalized;   // plano de la via lactea
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h;
                float lat = (1f - v) * Mathf.PI;
                float elev = 90f - lat * Mathf.Rad2Deg;
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w;
                    float lon = (0.5f - u) * 2f * Mathf.PI;
                    var d = new Vector3(Mathf.Sin(lat) * Mathf.Cos(lon), Mathf.Cos(lat), Mathf.Sin(lat) * Mathf.Sin(lon));
                    float t = Mathf.Clamp01(elev / 70f);
                    Color c = Color.Lerp(new Color(0.045f, 0.05f, 0.07f), new Color(0.006f, 0.009f, 0.02f), Mathf.Sqrt(t));
                    if (elev < 12f && elev > -5f) c += new Color(0.035f, 0.022f, 0.012f) * (1f - Mathf.Abs(elev - 2f) / 12f);   // resplandor tenue de la ciudad
                    if (elev < 0f) c = Color.Lerp(c, new Color(0.008f, 0.009f, 0.012f), Mathf.Clamp01(-elev / 8f));
                    float bandD = Mathf.Abs(Vector3.Dot(d, band));
                    if (elev > 5f) c += new Color(0.018f, 0.02f, 0.03f) * Mathf.Pow(Mathf.Clamp01(1f - bandD / 0.22f), 2f);
                    // luna: disco + halo
                    float ang = Vector3.Angle(d, moonDir);
                    if (ang < 1.6f)
                    {
                        float k = Mathf.Clamp01((1.6f - ang) / 0.15f);
                        float crater = 0.88f + 0.12f * Mathf.PerlinNoise(d.x * 120f + 3f, d.z * 120f + d.y * 60f);
                        c = Color.Lerp(c, new Color(0.95f, 0.96f, 1f) * crater, k);
                    }
                    else c += new Color(0.12f, 0.14f, 0.2f) * Mathf.Exp(-(ang - 1.6f) / 5f) * 0.6f + new Color(0.03f, 0.035f, 0.05f) * Mathf.Exp(-(ang - 1.6f) / 22f);
                    px[y * w + x] = c;
                }
            }
            // estrellas (mas densas lejos del horizonte), algunas mas brillantes con brillo en cruz suave
            int stars = 5200;
            for (int i = 0; i < stars; i++)
            {
                double uu = rnd.NextDouble();
                double cz = rnd.NextDouble();                    // uniforme en la esfera (hemisferio superior)
                float lat = Mathf.Acos((float)cz);
                float elev = 90f - lat * Mathf.Rad2Deg;
                if (elev < 4f) continue;
                int x = (int)(uu * w);
                int y = (int)((1f - lat / Mathf.PI) * h);
                float b = Mathf.Pow((float)rnd.NextDouble(), 6f) * 1.6f + 0.12f;
                b *= Mathf.Clamp01((elev - 4f) / 18f);
                Color tint = rnd.NextDouble() < 0.15 ? new Color(1f, 0.85f, 0.7f) : rnd.NextDouble() < 0.2 ? new Color(0.75f, 0.85f, 1f) : Color.white;
                Splat(px, w, h, x, y, tint * b, b > 0.8f ? 2 : 1);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static void Splat(Color[] px, int w, int h, int cx, int cy, Color c, int r)
        {
            for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int x = (cx + dx + w) % w, y = cy + dy;
                if (y < 0 || y >= h) continue;
                float fall = Mathf.Exp(-(dx * dx + dy * dy) / (r > 1 ? 1.2f : 0.45f));
                px[y * w + x] += c * fall;
            }
        }
    }
}
