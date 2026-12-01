using System.Collections.Generic;
using System.IO;
using System.Linq;
using TurnOfBlood.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Genera los sprites del menú, el skin (Resources/TOB_UISkin), la escena TOB_Menu_Principal y la lista de Build Settings.
    /// Menú: Turn of Blood → Menú → Construir menú principal.
    /// Línea de comandos: -executeMethod TurnOfBlood.EditorTools.TOBMenuBuilder.BuildAll
    /// </summary>
    public static class TOBMenuBuilder
    {
        public const string MenuScenePath = "Assets/TurnOfBlood/Scenes/TOB_Menu_Principal.unity";
        private const string UiDir = TOBMenuArt.ArtDir + "/UI";
        private const string SkinPath = "Assets/TurnOfBlood/UI/Resources/TOB_UISkin.asset";

        [MenuItem("Turn of Blood/Menú/Construir menú principal")]
        public static void BuildAll()
        {
            if (File.Exists(Path.Combine(TOBMenuArt.FramesDir, "turnof.png"))) TOBMenuArt.BuildLogo();
            BuildSprites();
            var skin = BuildSkin();
            BuildScene(skin);
            SetBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log("[TOBMenuBuilder] menú listo: " + MenuScenePath);
        }

        // ------------------------------------------------------------ sprites
        private static float RoundRect(float x, float y, float cx, float cy, float hw, float hh, float r)
        {
            float qx = Mathf.Abs(x - cx) - (hw - r), qy = Mathf.Abs(y - cy) - (hh - r);
            float outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
            return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - r;   // <0 dentro
        }

        private delegate Color Shade(float x, float y);

        private static void Save(string name, int w, int h, Shade f, Vector4 border, bool sprite = true)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = f(x + 0.5f, y + 0.5f);
            t.SetPixels(px); t.Apply();
            Directory.CreateDirectory(UiDir);
            string path = $"{UiDir}/{name}.png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.spriteBorder = border;
            ti.SaveAndReimport();
        }

        private static float Band(float d, float halfWidth) => Mathf.Clamp01(halfWidth + 0.5f - Mathf.Abs(d));
        private static float Inside(float d) => Mathf.Clamp01(0.5f - d);

        private static void BuildSprites()
        {
            // cápsula: interior gris muy oscuro translúcido, borde gris claro de 2 px y brillo suave
            Save("UI_Capsula", 200, 84, (x, y) =>
            {
                float d = RoundRect(x, y, 100, 42, 90, 32, 32);
                float fill = Inside(d), edge = Band(d, 1.1f);
                float glow = d > 0 ? Mathf.Exp(-d / 3.5f) * 0.35f : 0f;
                Color c = new(0.07f, 0.07f, 0.07f, 0.55f * fill);
                c = Color.Lerp(c, new Color(0.86f, 0.86f, 0.86f, 1f), edge);
                if (d > 1.5f) c = new Color(0.9f, 0.9f, 0.9f, glow);
                return c;
            }, new Vector4(42, 42, 42, 42));
            // panel: negro 78 %, esquinas redondeadas, borde gris tenue de 1 px
            Save("UI_Panel", 96, 96, (x, y) =>
            {
                float d = RoundRect(x, y, 48, 48, 47, 47, 20);
                Color c = new(0f, 0f, 0f, 0.8f * Inside(d));
                return Color.Lerp(c, new Color(0.55f, 0.55f, 0.55f, 0.55f), Band(d + 0.6f, 0.5f) * Inside(d - 0.5f));
            }, new Vector4(30, 30, 30, 30));
            // caja (casillas y desplegables)
            Save("UI_Caja", 48, 48, (x, y) =>
            {
                float d = RoundRect(x, y, 24, 24, 23, 23, 4);
                Color c = new(0f, 0f, 0f, 0.65f * Inside(d));
                return Color.Lerp(c, new Color(0.72f, 0.72f, 0.72f, 1f), Band(d + 1.2f, 0.9f) * Inside(d - 0.5f));
            }, new Vector4(10, 10, 10, 10));
            // marca de la casilla
            Save("UI_Marca", 48, 48, (x, y) =>
            {
                float d = Mathf.Min(Seg(x, y, 11, 25, 20, 14), Seg(x, y, 20, 14, 38, 35));
                return new Color(1, 1, 1, Mathf.Clamp01(3.6f - d));
            }, Vector4.zero);
            // flecha hacia abajo
            Save("UI_Flecha", 36, 24, (x, y) =>
            {
                float t = (y - 3f) / 18f;          // 0 abajo (punta) .. 1 arriba
                float half = t * 15f;
                float a = (y > 3f && y < 21f) ? Mathf.Clamp01(half - Mathf.Abs(x - 18f) + 0.5f) : 0f;
                return new Color(1, 1, 1, a);
            }, Vector4.zero);
            // punto suave (círculo de carga)
            Save("UI_Punto", 32, 32, (x, y) =>
            {
                float d = new Vector2(x - 16, y - 16).magnitude;
                return new Color(1, 1, 1, Mathf.Clamp01(13f - d));
            }, Vector4.zero);
            // degradado a negro hacia la derecha
            Save("UI_FundidoDerecha", 256, 4, (x, y) =>
            {
                float t = Mathf.Clamp01(x / 256f);
                return new Color(0, 0, 0, Mathf.SmoothStep(0f, 1f, t) * 0.97f);
            }, Vector4.zero);
            Save("UI_Blanco", 8, 8, (x, y) => Color.white, Vector4.zero);
        }

        private static float Seg(float px, float py, float ax, float ay, float bx, float by)
        {
            Vector2 p = new(px, py), a = new(ax, ay), b = new(bx, by);
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        // ------------------------------------------------------------ skin
        private static Sprite S(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"{UiDir}/{n}.png");

        private static TOBUISkin BuildSkin()
        {
            string loading = TOBMenuArt.ArtDir + "/T_Carga.png";
            var ti = (TextureImporter)AssetImporter.GetAtPath(loading);
            if (ti != null) { ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None; ti.SaveAndReimport(); }

            Directory.CreateDirectory(Path.GetDirectoryName(SkinPath));
            var skin = AssetDatabase.LoadAssetAtPath<TOBUISkin>(SkinPath);
            if (!skin) { skin = ScriptableObject.CreateInstance<TOBUISkin>(); AssetDatabase.CreateAsset(skin, SkinPath); }
            skin.regular = AssetDatabase.LoadAssetAtPath<Font>("Assets/TurnOfBlood/UI/Fonts/CourierPrime-Regular.ttf");
            skin.bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/TurnOfBlood/UI/Fonts/CourierPrime-Bold.ttf");
            skin.capsule = S("UI_Capsula"); skin.panel = S("UI_Panel"); skin.box = S("UI_Caja"); skin.check = S("UI_Marca");
            skin.arrow = S("UI_Flecha"); skin.dot = S("UI_Punto"); skin.fadeRight = S("UI_FundidoDerecha"); skin.white = S("UI_Blanco");
            skin.logo = AssetDatabase.LoadAssetAtPath<Sprite>(TOBMenuArt.ArtDir + "/T_Logo_TurnOfBlood.png");
            skin.loadingImage = AssetDatabase.LoadAssetAtPath<Texture2D>(loading);
            skin.background = AssetDatabase.LoadAssetAtPath<VideoClip>(TOBMenuArt.ArtDir + "/V_Fondo_Menu_NV.mp4");
            EditorUtility.SetDirty(skin);
            Debug.Log($"[TOBMenuBuilder] skin: fuente={(skin.regular ? "ok" : "FALTA")}/{(skin.bold ? "ok" : "FALTA")}, logo={(skin.logo ? "ok" : "FALTA")}, carga={(skin.loadingImage ? "ok" : "FALTA")}, video={(skin.background ? "ok" : "FALTA")}, capsula={(skin.capsule ? "ok" : "FALTA")}");
            return skin;
        }

        // ------------------------------------------------------------ escena
        private static void BuildScene(TOBUISkin skin)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Camara_Menu");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.cullingMask = 0;   // todo es interfaz
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            camGo.AddComponent<AudioListener>();
            camGo.tag = "MainCamera";
            var menu = new GameObject("TOB_Menu_Principal").AddComponent<TOBMainMenu>();
            menu.skin = skin;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.skybox = null;
            EditorSceneManager.SaveScene(scene, MenuScenePath);
        }

        private static void SetBuildScenes()
        {
            var wanted = new[] { MenuScenePath, MateoHospital.Dst, "Assets/TurnOfBlood/Scenes/Test_Mateo_Jugador.unity" };
            var list = wanted.Where(File.Exists).Select(p => new EditorBuildSettingsScene(p, true)).ToList();
            foreach (var s in EditorBuildSettings.scenes)
                if (!wanted.Contains(s.path)) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
            Debug.Log("[TOBMenuBuilder] Build Settings: " + string.Join(" | ", list.Select(s => s.path)));
        }
    }
}
