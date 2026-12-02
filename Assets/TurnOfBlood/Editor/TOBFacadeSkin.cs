using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Piel de concreto envejecido para la fachada y el exterior del edificio: manchas de agua que bajan desde las ventanas, musgo y suciedad
    /// abajo, grietas y relieve. Texturas generadas por código; UV por proyección sobre copias de las mallas (los originales y los colliders no se tocan).
    /// </summary>
    public static class TOBFacadeSkin
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const string Dir = "Assets/TurnOfBlood/Environment/Fachada";

        [MenuItem("Turn of Blood/Ambientación/Fachada de concreto envejecido")]
        public static void Run()
        {
            Directory.CreateDirectory(Dir);
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var color = MakeTexture("T_fachada", false); var normal = MakeTexture("N_fachada", true);

            string meshPath = Dir + "/MallasFachada.asset";
            AssetDatabase.DeleteAsset(meshPath);
            var holder = ScriptableObject.CreateInstance<TOBMeshBag>();
            AssetDatabase.CreateAsset(holder, meshPath);

            var rx = new Regex(@"(Facade|Fachada|Cornice|Parapet|Plinth|Pilaster|Spandrel|Canopy|SideWall|BackWall|ExtWall)", RegexOptions.IgnoreCase);
            var cache = new System.Collections.Generic.Dictionary<Material, Material>();
            var names = new StringBuilder(); int n = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string grp = r.transform.parent ? r.transform.parent.name : "";
                if (!grp.StartsWith("Hospital_") || !rx.IsMatch(r.name)) continue;
                var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                var mesh = Object.Instantiate(mf.sharedMesh); mesh.name = r.name + "_fachada";
                var v = mesh.vertices; var nn = mesh.normals; var uv = new Vector2[v.Length]; var tr = r.transform;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = tr.TransformPoint(v[i]);
                    Vector3 nrm = nn.Length == v.Length ? tr.TransformDirection(nn[i]).normalized : Vector3.forward;
                    if (Mathf.Abs(nrm.y) > 0.7f) uv[i] = new Vector2(p.x / 4f, p.z / 4f);
                    else uv[i] = new Vector2((Mathf.Abs(nrm.x) > Mathf.Abs(nrm.z) ? p.z : p.x) / 4.5f, p.y / 4.5f);
                }
                mesh.uv = uv; mesh.RecalculateTangents();
                AssetDatabase.AddObjectToAsset(mesh, holder); mf.sharedMesh = mesh;
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var o = mats[i]; if (!o) continue;
                    if (!cache.TryGetValue(o, out var m))
                    {
                        // se conserva el shader del mapa (así el brillo no cambia): copia del material con la textura nueva donde el color es claro
                        m = new Material(o) { name = "Fachada_" + o.name };
                        Color c = o.HasProperty("_BaseColor") ? o.GetColor("_BaseColor") : new Color(0.6f, 0.6f, 0.6f);
                        if ((c.r + c.g + c.b) / 3f > 0.25f && m.HasProperty("_BaseMap"))
                        {
                            m.SetTexture("_BaseMap", color);
                            m.SetColor("_BaseColor", new Color(Mathf.Min(1f, c.r * 1.9f), Mathf.Min(1f, c.g * 1.9f), Mathf.Min(1f, c.b * 1.9f), 1f));   // la textura es más oscura que el color plano: se compensa
                        }
                        AssetDatabase.CreateAsset(m, $"{Dir}/M_Fachada_{o.name}.mat"); cache[o] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats; n++;
                if (names.Length < 600) names.Append(r.name).Append(' ');
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/FacadeSkin.txt", $"piezas de fachada con piel nueva: {n}\\n{names}");
            Debug.Log($"[TOBFacadeSkin] {n} piezas");
        }

        private static float Fbm(float x, float y, int oct)
        {
            float a = 0.5f, f = 1f, s = 0f, t = 0f;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x * f + 17.3f * i, y * f + 5.1f * i); t += a; a *= 0.5f; f *= 2.1f; }
            return s / t;
        }

        // textura de 1024: concreto con manchas, chorros de agua, musgo abajo y grietas (devuelve color o mapa de normales)
        private static Texture2D MakeTexture(string name, bool asNormal)
        {
            const int S = 1024; var h = new float[S * S]; var col = new Color[S * S]; var rng = new System.Random(321);
            // grietas: cadenas de puntos
            var crack = new bool[S * S];
            for (int c = 0; c < 9; c++)
            {
                float x = rng.Next(S), y = rng.Next(S / 3, S), ang = (float)(rng.NextDouble() * 6.28);
                for (int k = 0; k < 260; k++)
                {
                    ang += ((float)rng.NextDouble() - 0.5f) * 0.7f; x += Mathf.Cos(ang) * 2f; y += Mathf.Sin(ang) * 2f - 0.6f;
                    int ix = ((int)x % S + S) % S, iy = ((int)y % S + S) % S; crack[iy * S + ix] = true; if (k % 3 == 0) crack[((iy + 1) % S) * S + ix] = true;
                }
            }
            for (int j = 0; j < S; j++)
                for (int i = 0; i < S; i++)
                {
                    float u = i / (float)S, v = j / (float)S;           // v = 0 abajo
                    float tile = (Mathf.Abs(Mathf.Repeat(u * 6f, 1f) - 0.5f) < 0.012f || Mathf.Abs(Mathf.Repeat(v * 4f, 1f) - 0.5f) < 0.012f) ? 1f : 0f;   // juntas de los paneles
                    float baseN = Fbm(u * 9f, v * 9f, 5), fine = Fbm(u * 60f, v * 60f, 3);
                    float streakN = Mathf.PerlinNoise(u * 38f, v * 2.2f + 3f) * Mathf.PerlinNoise(u * 11f + 7f, v * 1.4f);       // chorros verticales
                    float streak = Mathf.SmoothStep(0.15f, 0.5f, streakN) * (0.45f + 0.55f * (1f - v));
                    float grimeBottom = Mathf.SmoothStep(0.55f, 0f, v) * (0.5f + 0.5f * Fbm(u * 14f, v * 5f, 4));
                    float moss = Mathf.SmoothStep(0.62f, 0.8f, Fbm(u * 6f + 20f, v * 6f, 4)) * Mathf.SmoothStep(0.5f, 0f, v);
                    float stain = Mathf.SmoothStep(0.6f, 0.85f, Fbm(u * 3.5f + 40f, v * 3.5f, 4)) * 0.6f;
                    float cr = crack[j * S + i] ? 1f : 0f;
                    float g = 0.95f + (baseN - 0.5f) * 0.45f + (fine - 0.5f) * 0.12f;
                    g -= streak * 0.55f + grimeBottom * 0.42f + stain * 0.24f + tile * 0.12f + cr * 0.5f;
                    var c = new Color(g, g * 0.98f, g * 0.94f);
                    c = Color.Lerp(c, new Color(0.18f, 0.27f, 0.12f) * (0.6f + 0.4f * g), moss * 0.75f);
                    col[j * S + i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                    h[j * S + i] = baseN * 0.5f + fine * 0.25f - tile * 0.35f - cr * 0.6f - streak * 0.1f;
                }
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, asNormal) { wrapMode = TextureWrapMode.Repeat, name = name };
            if (!asNormal) tex.SetPixels(col);
            else
            {
                var nm = new Color[S * S];
                for (int j = 0; j < S; j++)
                    for (int i = 0; i < S; i++)
                    {
                        float dx = h[j * S + (i + 1) % S] - h[j * S + (i + S - 1) % S], dy = h[((j + 1) % S) * S + i] - h[((j + S - 1) % S) * S + i];
                        var n = new Vector3(-dx * 3.2f, -dy * 3.2f, 1f).normalized;
                        nm[j * S + i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                    }
                tex.SetPixels(nm);
            }
            tex.Apply(true);
            string path = $"{Dir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = asNormal ? TextureImporterType.NormalMap : TextureImporterType.Default; ti.maxTextureSize = 1024; ti.mipmapEnabled = true; ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
