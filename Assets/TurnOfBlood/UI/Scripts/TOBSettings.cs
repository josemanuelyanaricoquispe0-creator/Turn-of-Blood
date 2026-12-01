using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TurnOfBlood.UI
{
    /// <summary>Opciones del jugador guardadas en PlayerPrefs. Se aplican al arrancar y al pulsar «Aplicar».</summary>
    public static class TOBSettings
    {
        private const string P = "TOB.";

        public static int Language { get => PlayerPrefs.GetInt(P + "lang", DefaultLanguage()); set => PlayerPrefs.SetInt(P + "lang", value); }
        public static bool ShowTutorials { get => GetB("tutorials", true); set => SetB("tutorials", value); }
        public static bool ShowHints { get => GetB("hints", true); set => SetB("hints", value); }
        public static bool InvertY { get => GetB("invertY", false); set => SetB("invertY", value); }
        public static bool Subtitles { get => GetB("subtitles", true); set => SetB("subtitles", value); }
        public static float Sensitivity { get => PlayerPrefs.GetFloat(P + "sens", 1f); set => PlayerPrefs.SetFloat(P + "sens", value); }
        public static float Volume { get => PlayerPrefs.GetFloat(P + "volume", 0.8f); set => PlayerPrefs.SetFloat(P + "volume", value); }
        public static int Quality { get => PlayerPrefs.GetInt(P + "quality", 1); set => PlayerPrefs.SetInt(P + "quality", value); }
        public static int Shadows { get => PlayerPrefs.GetInt(P + "shadows", 1); set => PlayerPrefs.SetInt(P + "shadows", value); }
        public static bool DisableMotionBlur { get => GetB("noblur", true); set => SetB("noblur", value); }
        public static bool VSync { get => GetB("vsync", true); set => SetB("vsync", value); }
        public static bool Fullscreen { get => GetB("fullscreen", true); set => SetB("fullscreen", value); }
        public static int ResolutionIndex { get => PlayerPrefs.GetInt(P + "res", -1); set => PlayerPrefs.SetInt(P + "res", value); }
        public static float Gamma { get => PlayerPrefs.GetFloat(P + "gamma", 2.2f); set => PlayerPrefs.SetFloat(P + "gamma", value); }

        private static bool GetB(string k, bool d) => PlayerPrefs.GetInt(P + k, d ? 1 : 0) == 1;
        private static void SetB(string k, bool v) => PlayerPrefs.SetInt(P + k, v ? 1 : 0);
        private static int DefaultLanguage() => Application.systemLanguage == SystemLanguage.English ? 1 : 0;

        public static void ResetDefaults()
        {
            int lang = Language;
            foreach (string k in new[] { "tutorials", "hints", "invertY", "subtitles", "sens", "volume", "quality", "shadows", "noblur", "vsync", "fullscreen", "res", "gamma" })
                PlayerPrefs.DeleteKey(P + k);
            Language = lang;   // el idioma no se restaura: así el jugador no pierde el menú que entiende
        }

        /// <summary>Resoluciones únicas de la pantalla (ancho x alto).</summary>
        public static List<Resolution> Resolutions()
        {
            var list = Screen.resolutions.GroupBy(r => (r.width, r.height)).Select(g => g.Last()).OrderBy(r => r.width).ThenBy(r => r.height).ToList();
            if (list.Count == 0) list.Add(new Resolution { width = 1280, height = 720 });
            return list;
        }

        public static string ResolutionLabel(Resolution r)
        {
            int g = Gcd(r.width, r.height);
            int aw = r.width / g, ah = r.height / g;
            if (aw == 8 && ah == 5) { aw = 16; ah = 10; }
            return $"{r.width} X {r.height} [{aw}:{ah}]";
        }

        private static int Gcd(int a, int b) { while (b != 0) { (a, b) = (b, a % b); } return Mathf.Max(1, a); }

        public static int CurrentResolutionIndex()
        {
            var list = Resolutions();
            int idx = ResolutionIndex;
            if (idx >= 0 && idx < list.Count) return idx;
            int best = list.FindIndex(r => r.width == Screen.width && r.height == Screen.height);
            return best >= 0 ? best : list.Count - 1;
        }

        private static Volume gammaVolume;

        public static void Apply(bool applyScreen = true)
        {
            AudioListener.volume = Volume;
            int levels = QualitySettings.names.Length;
            if (levels > 0) QualitySettings.SetQualityLevel(Mathf.Clamp(Mathf.RoundToInt(Quality / 2f * (levels - 1)), 0, levels - 1), true);
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            QualitySettings.shadows = Shadows switch { 0 => UnityEngine.ShadowQuality.Disable, 1 => UnityEngine.ShadowQuality.HardOnly, _ => UnityEngine.ShadowQuality.All };
            foreach (var cam in Camera.allCameras)   // en URP las sombras se cortan por cámara
                if (cam.TryGetComponent(out UniversalAdditionalCameraData d)) d.renderShadows = Shadows > 0;
            if (applyScreen && !Application.isEditor)
            {
                var list = Resolutions();
                Resolution r = list[CurrentResolutionIndex()];
                Screen.SetResolution(r.width, r.height, Fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
            }
            ApplyGamma();
        }

        /// <summary>Gamma con un Volume global propio (LiftGammaGain): 2.2 = neutro, valores mayores aclaran.</summary>
        public static void ApplyGamma()
        {
            if (gammaVolume == null)
            {
                var go = new GameObject("TOB_Gamma_Volume");
                Object.DontDestroyOnLoad(go);
                gammaVolume = go.AddComponent<Volume>();
                gammaVolume.isGlobal = true; gammaVolume.priority = 50;
                gammaVolume.profile = ScriptableObject.CreateInstance<VolumeProfile>();
                gammaVolume.profile.Add<LiftGammaGain>(true);
            }
            if (gammaVolume.profile.TryGet(out LiftGammaGain lgg))
            {
                float g = Mathf.Clamp((Gamma - 2.2f) * 0.6f, -0.5f, 0.5f);
                lgg.gamma.Override(new Vector4(1f, 1f, 1f, g));
                lgg.active = Mathf.Abs(g) > 0.001f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot() => Apply(false);
    }

    /// <summary>Partida guardada simple (un hueco): la noche en la que va Mateo (al continuar empieza en su garita) y, por si hace falta, su posición.</summary>
    public static class TOBSave
    {
        private const string K = "TOB.save.";
        public const string GameScene = "TOB_Hospital_V013_Mateo";
        public const string MenuScene = "TOB_Menu_Principal";

        /// <summary>true cuando la escena del juego debe colocar a Mateo en la posición guardada.</summary>
        public static bool LoadPending;

        public static bool Exists => PlayerPrefs.GetInt(K + "has", 0) == 1;
        public static Vector3 Position => new(PlayerPrefs.GetFloat(K + "x"), PlayerPrefs.GetFloat(K + "y"), PlayerPrefs.GetFloat(K + "z"));
        public static float Yaw => PlayerPrefs.GetFloat(K + "yaw");
        public static string Date => PlayerPrefs.GetString(K + "date", "");

        public const int LastNight = 5;
        /// <summary>Noche en la que va el jugador (1 a 5). Sin guardado es la 1.</summary>
        public static int Night => Mathf.Clamp(PlayerPrefs.GetInt(K + "night", 1), 1, LastNight);
        /// <summary>true cuando ya se pasaron las cinco noches.</summary>
        public static bool Finished => PlayerPrefs.GetInt(K + "night", 1) > LastNight;

        /// <summary>
        /// Se llama al terminar una noche (a las 06:00): queda guardada la siguiente. Es un autoguardado, así que
        /// «Continuar» aparece aunque el jugador muera o cierre el juego sin usar «Guardar y salir».
        /// </summary>
        public static void CompleteNight()
        {
            PlayerPrefs.SetInt(K + "night", PlayerPrefs.GetInt(K + "night", 1) + 1);
            PlayerPrefs.SetInt(K + "has", 1);
            PlayerPrefs.SetString(K + "date", System.DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            PlayerPrefs.Save();
        }

        public static void Save(Vector3 pos, float yaw)
        {
            PlayerPrefs.SetInt(K + "has", 1);
            PlayerPrefs.SetFloat(K + "x", pos.x); PlayerPrefs.SetFloat(K + "y", pos.y); PlayerPrefs.SetFloat(K + "z", pos.z);
            PlayerPrefs.SetFloat(K + "yaw", yaw);
            PlayerPrefs.SetString(K + "date", System.DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            PlayerPrefs.Save();
        }

        public static void Delete()
        {
            foreach (string s in new[] { "has", "x", "y", "z", "yaw", "date", "night" }) PlayerPrefs.DeleteKey(K + s);
            PlayerPrefs.Save();
        }
    }
}
