using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Genera el arte del menu estilo camcorder: fotogramas del fondo grabados en nuestro hospital con vision nocturna
    /// (bucle sin corte), imagen de la pantalla de carga y logo TURN OF BLOOD con efecto sucio.
    /// </summary>
    public static class TOBMenuArt
    {
        public const string ArtDir = "Assets/TurnOfBlood/UI/Menu/Arte";
        public static string FramesDir => Path.Combine(Application.dataPath, "..", "Temp_MenuFrames");
        private const int W = 1280, H = 720, Frames = 360;   // 12 s a 30 fps

        // ------------------------------------------------------------------ fondo y carga
        public static void RenderHospitalShots()
        {
            EditorSceneManager.OpenScene(MateoHospital.Dst, OpenSceneMode.Single);
            var mateo = GameObject.Find("Mateo_Jugador");
            Vector3 basePos = mateo ? mateo.transform.position : new Vector3(-25f, 0.04f, -4f);
            float baseYaw = mateo ? mateo.transform.eulerAngles.y : 180f;
            if (mateo) mateo.SetActive(false);
            foreach (Camera c in Object.FindObjectsByType<Camera>()) c.enabled = false;

            var camGo = new GameObject("MenuCam");
            Camera cam = camGo.AddComponent<Camera>();
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            cam.fieldOfView = 62f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 120f;
            var rt = new RenderTexture(W, H, 24);
            cam.targetTexture = rt;

            var vol = new GameObject("NV_Volume").AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 200; vol.sharedProfile = NightVisionProfile();
            var ir = new GameObject("IR").AddComponent<Light>();
            ir.type = LightType.Spot; ir.range = 16f; ir.spotAngle = 85f; ir.innerSpotAngle = 40f; ir.intensity = 3.2f;
            ir.color = new Color(0.8f, 1f, 0.8f); ir.shadows = LightShadows.Soft;
            // tubo fluorescente que parpadea al fondo del pasillo
            var tubeGo = new GameObject("Tubo");
            var tube = tubeGo.AddComponent<Light>();
            tube.type = LightType.Point; tube.range = 7f; tube.color = new Color(0.9f, 1f, 0.95f); tube.shadows = LightShadows.None;
            Quaternion baseRot = Quaternion.Euler(0f, baseYaw, 0f);
            tubeGo.transform.position = basePos + baseRot * new Vector3(0f, 2.55f, 5.5f);

            Directory.CreateDirectory(FramesDir);
            foreach (string f in Directory.GetFiles(FramesDir, "*.png")) File.Delete(f);
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var rnd = new System.Random(5);
            float[] flicker = new float[Frames];
            for (int i = 0; i < Frames; i++) flicker[i] = 1f;
            foreach (int start in new[] { 40, 41, 43, 150, 151, 152, 154, 260, 262, 263, 300 }) flicker[start] = 0.05f;
            for (int i = 0; i < Frames; i++)
            {
                float t = i / (float)Frames * Mathf.PI * 2f;   // bucle perfecto
                Vector3 sway = new Vector3(Mathf.Sin(t) * 0.05f, 1.55f + Mathf.Sin(t * 2f) * 0.012f, 0.6f + Mathf.Sin(t) * 0.04f);
                cam.transform.SetPositionAndRotation(basePos + baseRot * sway,
                    baseRot * Quaternion.Euler(1.5f + Mathf.Sin(t * 2f + 1f) * 1.2f, -14f + Mathf.Sin(t) * 6f, Mathf.Sin(t + 0.5f) * 0.6f));
                ir.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
                tube.intensity = 2.2f * flicker[i] * (0.92f + 0.08f * (float)rnd.NextDouble());
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(FramesDir, $"f_{i:000}.png"), tex.EncodeToPNG());
            }

            // pantalla de carga: mirando al suelo con papeles abandonados cerca del inicio
            var rt2 = new RenderTexture(W, H, 24);
            cam.targetTexture = rt2;
            Renderer papers = Object.FindObjectsByType<Renderer>()
                .Where(r => r.name.Contains("AbandonedRecords"))
                .OrderBy(r => (r.bounds.center - basePos).sqrMagnitude).FirstOrDefault();
            Vector3 target = papers ? papers.bounds.center : basePos + baseRot * new Vector3(0, 0, 2f);
            cam.transform.position = target + new Vector3(0.6f, 1.35f, -0.5f);
            cam.transform.LookAt(target);
            ir.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
            tube.intensity = 0f;
            cam.Render(); cam.Render();
            RenderTexture.active = rt2;
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            Directory.CreateDirectory(ArtDir);
            File.WriteAllBytes(Path.Combine(FramesDir, "carga.png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            Debug.Log($"[TOBMenuArt] {Frames} fotogramas del fondo + carga en {FramesDir} (papeles: {(papers ? papers.name : "ninguno")})");
        }

        public static VolumeProfile NightVisionProfile()
        {
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var ca = prof.Add<ColorAdjustments>(true);
            ca.postExposure.Override(1.8f); ca.contrast.Override(28f);
            var mix = prof.Add<ChannelMixer>(true);
            mix.redOutRedIn.Override(9f); mix.redOutGreenIn.Override(18f); mix.redOutBlueIn.Override(3f);
            mix.greenOutRedIn.Override(30f); mix.greenOutGreenIn.Override(59f); mix.greenOutBlueIn.Override(11f);
            mix.blueOutRedIn.Override(15f); mix.blueOutGreenIn.Override(30f); mix.blueOutBlueIn.Override(5f);
            var vg = prof.Add<Vignette>(true);
            vg.intensity.Override(0.62f); vg.smoothness.Override(0.5f);
            var bl = prof.Add<Bloom>(true);
            bl.intensity.Override(1.4f); bl.threshold.Override(0.75f);
            var ld = prof.Add<LensDistortion>(true);
            ld.intensity.Override(-0.2f); ld.scale.Override(0.97f);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            return prof;
        }

        // ------------------------------------------------------------------ logo
        /// <summary>Logo "TURN OF BLOOD": "TURN OF" blanco sucio con salpicaduras; "BLOOD" desvaneciendose y desenfocado.</summary>
        public static void BuildLogo()
        {
            const int LW = 2048, LH = 420;
            // letras rasterizadas antes con ffmpeg (Arial Black) en Temp_MenuFrames/turnof.png y blood.png
            Texture2D LoadWord(string n) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, false); t.LoadImage(File.ReadAllBytes(Path.Combine(FramesDir, n))); return t; }
            Texture2D wa = LoadWord("turnof.png"), wb = LoadWord("blood.png");
            RectInt BBox(Texture2D t) { int x0 = t.width, x1 = 0, y0 = t.height, y1 = 0; var c = t.GetPixels32(); for (int y = 0; y < t.height; y++) for (int x = 0; x < t.width; x++) if (c[y * t.width + x].a > 10) { x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y); } return new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1); }
            RectInt ba = BBox(wa), bb = BBox(wb);
            var px = new Color[LW * LH];
            int oy = (LH - ba.height) / 2;
            void Blit(Texture2D t, RectInt b, int ox) { for (int y = 0; y < b.height; y++) for (int x = 0; x < b.width; x++) { int X = ox + x, Y = oy + y; if (X < 0 || X >= LW || Y < 0 || Y >= LH) continue; float a = t.GetPixel(b.x + x, b.y + y).a; px[Y * LW + X] = new Color(a, a, a, a); } }
            Blit(wa, ba, 30);
            float split = 30 + ba.width + 60;
            Blit(wb, bb, (int)split);
            float end = split + bb.width;
            var outPx = new Color[px.Length];
            var rnd = new System.Random(9);
            // manchas: ruido de varias escalas que se come la letra (grunge) + salpicaduras alrededor
            for (int y = 0; y < LH; y++)
            for (int x = 0; x < LW; x++)
            {
                int i = y * LW + x;
                float cov = Mathf.Max(px[i].r, px[i].a);
                float n1 = Mathf.PerlinNoise(x * 0.012f, y * 0.012f);
                float n2 = Mathf.PerlinNoise(x * 0.05f + 31f, y * 0.05f + 7f);
                float n3 = Mathf.PerlinNoise(x * 0.18f + 3f, y * 0.18f + 91f);
                float grime = n1 * 0.5f + n2 * 0.35f + n3 * 0.15f;
                float erosion = Mathf.Clamp01((grime - 0.62f) * 4f);
                float a2 = cov * (1f - erosion);
                float tone = 0.93f - 0.25f * n2;
                bool second = x > split - 20f;
                if (second)
                {
                    float fade = Mathf.Clamp01(1f - (x - split) / Mathf.Max(1f, end - split) * 0.85f);
                    a2 *= 0.35f + 0.35f * fade;
                    tone *= 0.85f;
                    outPx[i] = new Color(tone * 0.62f, tone * 0.12f, tone * 0.1f, a2 * 1.25f);   // sangre seca
                    continue;
                }
                outPx[i] = new Color(tone, tone, tone * 0.98f, a2);
            }
            // desenfoque de "BLOOD" (caja 9x9 aproximada en dos pasadas)
            BoxBlur(outPx, LW, LH, (int)split - 30, LW, 6);
            // salpicaduras pequenas cerca de "TURN OF"
            for (int s = 0; s < 260; s++)
            {
                int cx = (int)(rnd.NextDouble() * split), cy = (int)(LH * (0.2 + rnd.NextDouble() * 0.6));
                float r = (float)(0.6 + rnd.NextDouble() * (rnd.NextDouble() < 0.1 ? 6 : 2.2));
                for (int dy = -8; dy <= 8; dy++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r) continue;
                    int xx = cx + dx, yy = cy + dy;
                    if (xx < 0 || yy < 0 || xx >= LW || yy >= LH) continue;
                    int i = yy * LW + xx;
                    outPx[i] = new Color(0.9f, 0.9f, 0.88f, Mathf.Max(outPx[i].a, 0.85f * (1f - d / (r + 0.01f))));
                }
            }
            var logo = new Texture2D(LW, LH, TextureFormat.RGBA32, false);
            logo.SetPixels(outPx); logo.Apply();
            Directory.CreateDirectory(ArtDir);
            string path = ArtDir + "/T_Logo_TurnOfBlood.png";
            File.WriteAllBytes(path, logo.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
            Debug.Log("[TOBMenuArt] logo: " + path);
        }

        private static void BoxBlur(Color[] px, int w, int h, int x0, int x1, int r)
        {
            x0 = Mathf.Max(0, x0);
            var tmp = (Color[])px.Clone();
            for (int y = 0; y < h; y++)
            for (int x = x0; x < x1; x++)
            {
                Color acc = Color.clear; int n = 0;
                for (int k = -r; k <= r; k++) { int xx = Mathf.Clamp(x + k, 0, w - 1); acc += px[y * w + xx]; n++; }
                tmp[y * w + x] = acc / n;
            }
            for (int y = 0; y < h; y++)
            for (int x = x0; x < x1; x++)
            {
                Color acc = Color.clear; int n = 0;
                for (int k = -r; k <= r; k++) { int yy = Mathf.Clamp(y + k, 0, h - 1); acc += tmp[yy * w + x]; n++; }
                px[y * w + x] = acc / n;
            }
        }
    }
}
