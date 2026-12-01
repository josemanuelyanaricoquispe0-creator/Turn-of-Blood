using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// "Piel" de hospital abandonado para paredes, pisos y techos: azulejos rotos abajo y pintura descascarada arriba, baldosas ajedrez
    /// gastadas y paneles de techo manchados. Texturas generadas por código y UV por proyección (no toca los modelos originales ni
    /// los colliders: se crean copias de las mallas con UV nuevas).
    /// </summary>
    public static class TOBWallSkin
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const string Dir = "Assets/TurnOfBlood/Environment/Piel";
        private static readonly float[] Floors = { -3.6f, 0.0f, 3.67f, 7.27f, 10.87f };

        [MenuItem("Turn of Blood/Ambientación/Paredes, piso y techo abandonados")]
        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var wall = Mat("Pared", Tex("T_pared", 1024, 1024, WallPixel), 0.12f);
            var floor = Mat("Piso", Tex("T_piso", 1024, 1024, FloorPixel), 0.35f);
            var ceil = Mat("Techo", Tex("T_techo", 1024, 1024, CeilPixel), 0.05f);

            string meshPath = Dir + "/MallasPiel.asset";
            AssetDatabase.DeleteAsset(meshPath);
            var holder = ScriptableObject.CreateInstance<TOBMeshBag>();
            AssetDatabase.CreateAsset(holder, meshPath);

            int nW = 0, nF = 0, nC = 0;
            var rx = new Regex(@"^SM_(B01|P00|P01|P02|P03)_(Wall|Floor|CeilFree)");
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                var m = rx.Match(r.name); if (!m.Success) continue;
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                string kind = m.Groups[2].Value;
                var mesh = Object.Instantiate(mf.sharedMesh); mesh.name = r.name + "_piel";
                float baseY = Floors.Where(f => f <= r.bounds.min.y + 0.6f).DefaultIfEmpty(Floors[0]).Max();
                var v = mesh.vertices; var n = mesh.normals; var uv = new Vector2[v.Length];
                var tr = r.transform;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = tr.TransformPoint(v[i]);
                    Vector3 nn = n.Length == v.Length ? tr.TransformDirection(n[i]).normalized : Vector3.up;
                    if (Mathf.Abs(nn.y) > 0.7f) uv[i] = kind == "CeilFree" ? new Vector2(p.x / 2.4f, p.z / 2.4f) : new Vector2(p.x / 2.4f, p.z / 2.4f);
                    else uv[i] = new Vector2((Mathf.Abs(nn.x) > Mathf.Abs(nn.z) ? p.z : p.x) / 3.0f, (p.y - baseY) / 3.6f);
                }
                mesh.uv = uv; mesh.RecalculateTangents();
                AssetDatabase.AddObjectToAsset(mesh, holder);
                mf.sharedMesh = mesh;
                var mat = kind == "Wall" ? wall : kind == "Floor" ? floor : ceil;
                r.sharedMaterials = Enumerable.Repeat(mat, Mathf.Max(1, r.sharedMaterials.Length)).ToArray();
                if (kind == "Wall") nW++; else if (kind == "Floor") nF++; else nC++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Piel] paredes {nW}, pisos {nF}, techos {nC}");
        }

        // ------------------------------------------------------------------ materiales y texturas
        private static Material Mat(string name, Texture2D t, float smooth)
        {
            string path = $"{Dir}/M_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", t); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m); return m;
        }

        private static Texture2D Tex(string name, int w, int h, System.Func<float, float, Color> f)
        {
            string path = $"{Dir}/{name}.png";
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x / (float)w, y / (float)h);
            t.SetPixels(px); t.Apply(); File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path); ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 4; ti.maxTextureSize = 1024; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Hash(int a, int b) { unchecked { int h = a * 374761393 + b * 668265263; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue; } }

        // ruido que se repite sin costura en u (y en v si wrapV)
        private static float Noise(float u, float v, float scale, float seed, bool wrapV = false)
        {
            float r = scale / (2f * Mathf.PI);
            float a = Mathf.PerlinNoise(seed + 50f + r * Mathf.Cos(u * 2f * Mathf.PI), seed + 50f + r * Mathf.Sin(u * 2f * Mathf.PI) + v * scale * 1.1f);
            if (!wrapV) return a;
            float b = Mathf.PerlinNoise(seed + 90f + r * Mathf.Cos(v * 2f * Mathf.PI), seed + 20f + r * Mathf.Sin(v * 2f * Mathf.PI) + u * 0f);
            return (a + b) * 0.5f;
        }

        private static float Fbm(float u, float v, float scale, float seed, bool wrapV = false) =>
            Noise(u, v, scale, seed, wrapV) * 0.6f + Noise(u, v, scale * 2.7f, seed + 7f, wrapV) * 0.28f + Noise(u, v, scale * 7f, seed + 13f, wrapV) * 0.12f;

        private static Color WallPixel(float u, float v)
        {
            float y = v * 3.6f, x = u * 3.0f;                       // metros
            float grime = Fbm(u, v, 6f, 3f);
            Color c;
            if (y < 1.22f)
            {
                const float s = 0.15f; int cx = Mathf.FloorToInt(x / s), cy = Mathf.FloorToInt(y / s);
                float fx = x / s - cx, fy = y / s - cy; float h = Hash(cx % 20, cy);
                c = Color.Lerp(new Color(0.46f, 0.57f, 0.50f), new Color(0.62f, 0.68f, 0.60f), h);
                if (h > 0.955f) c = Color.Lerp(new Color(0.20f, 0.16f, 0.13f), new Color(0.36f, 0.30f, 0.24f), Fbm(u, v, 60f, 9f));   // azulejo caído
                else
                {
                    if (h < 0.09f && Mathf.Abs(fy - (fx * (h * 8f) + 0.2f)) < 0.045f) c *= 0.45f;                                    // grieta
                    c *= 0.92f + 0.16f * fx * (1f - fy);                                                                             // brillo del esmalte
                }
                if (fx < 0.045f || fy < 0.05f) c = new Color(0.24f, 0.23f, 0.19f);                                                  // junta
                c = Color.Lerp(c, new Color(0.13f, 0.10f, 0.06f), Mathf.Clamp01((0.35f - y) * 2.2f + (grime - 0.55f) * 1.4f));
            }
            else if (y < 1.31f) c = new Color(0.17f, 0.14f, 0.11f) * (0.85f + 0.3f * Noise(u, v, 40f, 4f));                         // listón
            else
            {
                c = new Color(0.66f, 0.65f, 0.56f) * (0.93f + 0.14f * Fbm(u, v, 14f, 1f));
                float peel = Fbm(u, v, 7f, 11f);
                if (peel > 0.665f) c = Color.Lerp(new Color(0.38f, 0.33f, 0.27f), new Color(0.52f, 0.47f, 0.39f), Fbm(u, v, 40f, 5f));   // yeso al descubierto
                else if (peel > 0.65f) c = new Color(0.72f, 0.70f, 0.61f);                                                           // borde levantado
                float drip = Mathf.Clamp01((Noise(u, 0.13f, 38f, 21f) - 0.60f) * 5f) * Mathf.Clamp01((y - 1.5f) / 1.6f);
                c = Color.Lerp(c, new Color(0.27f, 0.21f, 0.11f), drip * 0.7f);                                                        // chorreras de humedad
                c = Color.Lerp(c, new Color(0.30f, 0.27f, 0.15f), Mathf.Clamp01((y - 2.55f + (grime - 0.5f) * 1.6f) * 1.4f) * 0.75f);   // mancha desde el techo
                if (Fbm(u, v, 90f, 31f) > 0.70f && grime > 0.54f) c *= 0.55f;                                                          // moho
            }
            c *= 0.82f + 0.36f * Fbm(u, v, 3f, 8f);
            c.a = 1f; return c;
        }

        private static Color FloorPixel(float u, float v)
        {
            float x = u * 2.4f, z = v * 2.4f; const float s = 0.4f;
            int cx = Mathf.FloorToInt(x / s), cz = Mathf.FloorToInt(z / s); float fx = x / s - cx, fz = z / s - cz;
            float h = Hash(cx % 6, cz % 6);
            Color c = ((cx + cz) & 1) == 0 ? new Color(0.52f, 0.50f, 0.42f) : new Color(0.19f, 0.25f, 0.23f);
            c *= 0.88f + 0.22f * h;
            float wear = Fbm(u, v, 9f, 41f, true);
            c = Color.Lerp(c, new Color(0.33f, 0.30f, 0.24f), Mathf.Clamp01((wear - 0.52f) * 3.5f));
            if (h > 0.93f && Mathf.Abs(fz - fx * 0.7f - 0.15f) < 0.018f) c *= 0.4f;
            if (fx < 0.015f || fz < 0.015f) c = new Color(0.10f, 0.09f, 0.07f);
            float dirt = Fbm(u, v, 5f, 57f, true);
            c = Color.Lerp(c, new Color(0.11f, 0.08f, 0.05f), Mathf.Clamp01((dirt - 0.54f) * 3f) * 0.75f);
            c *= 0.9f + 0.2f * Noise(u, v, 160f, 3f, true);
            c.a = 1f; return c;
        }

        private static Color CeilPixel(float u, float v)
        {
            float x = u * 2.4f, z = v * 2.4f; const float s = 0.6f;
            int cx = Mathf.FloorToInt(x / s), cz = Mathf.FloorToInt(z / s); float fx = x / s - cx, fz = z / s - cz;
            float h = Hash(cx % 4 + 3, cz % 4 + 5);
            Color c = new Color(0.52f, 0.51f, 0.45f) * (0.9f + 0.2f * Noise(u, v, 130f, 6f, true));
            float stain = Fbm(u, v, 8f, 71f, true);
            if (stain > 0.56f) c = Color.Lerp(c, new Color(0.30f, 0.20f, 0.09f), Mathf.Clamp01((stain - 0.56f) * 6f) * 0.8f);
            if (h > 0.9f) c = new Color(0.025f, 0.022f, 0.02f);                                             // panel caído
            if (fx < 0.025f || fz < 0.025f) c = new Color(0.26f, 0.26f, 0.24f);
            c.a = 1f; return c;
        }
    }
}
