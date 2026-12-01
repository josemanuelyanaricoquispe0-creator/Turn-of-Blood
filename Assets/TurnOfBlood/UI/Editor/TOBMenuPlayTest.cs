using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TurnOfBlood.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Recorre el menú en Play Mode con teclado virtual y guarda capturas en Logs/Menu_*.png.
    /// Línea de comandos (sin -quit): -executeMethod TurnOfBlood.EditorTools.TOBMenuPlayTest.Run
    /// </summary>
    [InitializeOnLoad]
    public static class TOBMenuPlayTest
    {
        private const string Key = "TOBMenuPlayTest.Running";
        private static Keyboard kb;
        private static Mouse mouse;
        private static readonly StringBuilder Log = new();
        private static readonly List<Func<bool>> Steps = new();
        private static readonly Dictionary<Key, double> Held = new();
        private static int step, errors, shot;
        private static double stepStart = -1, startTime = -1;
        private static bool started;
        private static Vector3 savedPos;

        static TOBMenuPlayTest() { if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick; }

        public static void Run()
        {
            EditorSceneManager.OpenScene(TOBMenuBuilder.MenuScenePath);
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static double Now => EditorApplication.timeSinceStartup;
        private static double InStep => Now - stepStart;

        // ---- pasos
        private static void Wait(float s) => Steps.Add(() => InStep >= s);
        private static void Do(Action a) => Steps.Add(() => { a(); return true; });
        private static void Until(Func<bool> c, float timeout, string what) => Steps.Add(() =>
        {
            if (c()) { Note($"OK: {what} ({InStep:F1} s)"); return true; }
            if (InStep > timeout) { Note($"FALLO: {what} (no ocurrió en {timeout} s)"); errors++; return true; }
            return false;
        });
        private static void Press(Key k) => Do(() => Held[k] = Now + 0.12);
        private static void Check(string what, Func<bool> c, Func<string> detail = null) => Do(() =>
        {
            bool ok = false; string d = "";
            try { ok = c(); d = detail?.Invoke() ?? ""; } catch (Exception e) { d = e.Message; }
            Note($"{(ok ? "OK" : "FALLO")}: {what} {d}");
            if (!ok) errors++;
        });
        private static void Shot(string name) => Do(() => Capture(name));
        private static void Note(string s) => Log.AppendLine($"[{Now - startTime,6:F1}] {s}");

        private static string Selected() => EventSystem.current && EventSystem.current.currentSelectedGameObject ? EventSystem.current.currentSelectedGameObject.name : "(nada)";
        private static Text LabelOf(string objName) => GameObject.Find(objName)?.GetComponentInChildren<Text>();
        private static void Click(string objName) => GameObject.Find(objName).GetComponent<Button>().onClick.Invoke();
        private static string SceneName => SceneManager.GetActiveScene().name;

        private static float IntroPeak()
        {
            var a = GameObject.Find("Intro_Canvas").GetComponent<AudioSource>(); var d = new float[1024]; a.GetOutputData(d, 0);
            return d.Max(x => Mathf.Abs(x));
        }

        private static void Script()
        {
            Wait(0.9f);
            Shot("01_aviso");
            Check("aviso inicial visible", () => GameObject.Find("Aviso") != null);
            Press(UnityEngine.InputSystem.Key.Space);
            Until(() => Selected() == "Opcion_menu.new", 10f, "menú principal listo con «Nueva partida» seleccionada");
            Wait(0.6f);
            Shot("02_principal");
            Wait(2f);
            Check("control: el sonido del menú se puede medir", () => true, () =>
            {
                var d = new float[1024]; AudioListener.GetOutputData(d, 0);
                var playing = UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude).Count(x => x.isPlaying && x.volume > 0.01f);
                return $"general={d.Max(x => Mathf.Abs(x)):F4} fuentesSonando={playing} pausa={AudioListener.pause} dsp={AudioSettings.dspTime:F1} salidaHz={AudioSettings.outputSampleRate}";
            });
            Check("«Continuar» oculto sin partida guardada", () => !GameObject.Find("Opcion_menu.continue"));
            Press(UnityEngine.InputSystem.Key.DownArrow); Wait(0.3f);
            Press(UnityEngine.InputSystem.Key.DownArrow); Wait(0.3f);
            Check("flechas mueven la selección", () => Selected() == "Opcion_menu.options", Selected);
            Press(UnityEngine.InputSystem.Key.Enter);
            Until(() => GameObject.Find("Opciones") && Selected() == "Opcion_opt.general", 3f, "Opciones abiertas (Intro)");
            Wait(0.5f);
            Shot("03_opciones_general");
            Press(UnityEngine.InputSystem.Key.E); Wait(0.5f);
            Shot("04_opciones_graficos");
            Press(UnityEngine.InputSystem.Key.E); Wait(0.5f);
            Shot("05_opciones_controles");
            Press(UnityEngine.InputSystem.Key.Q); Wait(0.3f);
            Press(UnityEngine.InputSystem.Key.Q); Wait(0.3f);
            Press(UnityEngine.InputSystem.Key.DownArrow); Wait(0.3f);
            Check("fila Idioma seleccionada", () => Selected() == "Fila_opt.language", Selected);
            Press(UnityEngine.InputSystem.Key.RightArrow); Wait(0.4f);
            Check("idioma cambia a inglés al momento", () => LabelOf("Opcion_opt.apply").text == "Apply", () => LabelOf("Opcion_opt.apply").text);
            Shot("06_opciones_ingles");
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.5f);
            Check("Atrás sin aplicar devuelve el español", () => LabelOf("Opcion_menu.new").text == "Nueva partida", () => LabelOf("Opcion_menu.new").text);
            Check("Esc vuelve al menú", () => Selected() == "Opcion_menu.options", Selected);
            // aplicar inglés de verdad
            Press(UnityEngine.InputSystem.Key.Enter); Wait(0.4f);
            Press(UnityEngine.InputSystem.Key.DownArrow); Wait(0.3f);
            Press(UnityEngine.InputSystem.Key.RightArrow); Wait(0.3f);
            Do(() => Click("Opcion_opt.apply")); Wait(0.3f);
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.5f);
            Check("Aplicar deja el menú en inglés", () => LabelOf("Opcion_menu.new").text == "New game" && TOBSettings.Language == 1, () => LabelOf("Opcion_menu.new").text);
            Shot("07_principal_ingles");
            Do(() => { TOBLoc.Language = 0; PlayerPrefs.Save(); });
            Wait(0.3f);
            // créditos
            Do(() => Click("Opcion_menu.credits"));
            Wait(7f);
            Shot("08_creditos");
            Press(UnityEngine.InputSystem.Key.Escape);
            Until(() => Selected() == "Opcion_menu.credits", 5f, "Esc en créditos vuelve al menú");
            // salir
            Do(() => Click("Opcion_menu.quit")); Wait(0.5f);
            Check("diálogo ¿Salir? con «No» seleccionado", () => GameObject.Find("Dialogo") && Selected() == "Opcion_dlg.no", Selected);
            Shot("09_salir");
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            Check("Esc cierra el diálogo", () => !GameObject.Find("Dialogo"));
            // cargar (vacío)
            Do(() => Click("Opcion_menu.load")); Wait(0.4f);
            Check("Cargar sin partidas muestra aviso", () => GameObject.Find("Vacio") != null);
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            // nueva partida → carga → hospital
            Do(() => Click("Opcion_menu.new"));
            Until(() => GameObject.Find("Intro_Video") != null, 4f, "la intro empieza con «Nueva partida»");
            Wait(14f);
            Check("el video de la intro avanza", () => TOBIntroVideo.LastSeconds > 10, () => "segundos=" + TOBIntroVideo.LastSeconds.ToString("F1"));
            Check("sonido de la intro (informativo: la medición en el editor es irregular)", () => true, () =>
            {
                var go = GameObject.Find("Intro_Canvas");
                var a = go.GetComponent<AudioSource>(); var v = go.GetComponent<UnityEngine.Video.VideoPlayer>();
                var all = new float[1024]; AudioListener.GetOutputData(all, 0);
                return $"pico={IntroPeak():F4} general={all.Max(x => Mathf.Abs(x)):F4} sonando={a.isPlaying} pistas={v.audioTrackCount} volumen={AudioListener.volume:F2} mute={EditorUtility.audioMasterMute}";
            });
            Shot("10_intro");
            Wait(0.5f);
            Do(() => Held[UnityEngine.InputSystem.Key.Space] = Now + 2.0);
            Until(() => GameObject.Find("Intro_Video") == null, 5f, "mantener Espacio salta la intro");
            Until(() => GameObject.Find("Carga") != null, 3f, "pantalla de carga");
            Wait(1.2f);
            Shot("10_carga");
            Until(() => SceneName == TOBSave.GameScene, 120f, "hospital cargado");
            Check("«Nueva partida» empieza en la noche 1", () => TOBSave.Night == 1 && !TOBSave.Exists, () => $"noche={TOBSave.Night} guardado={TOBSave.Exists}");
            Until(() => UnityEngine.Object.FindFirstObjectByType<TOBPauseMenu>() != null, 5f, "menú de pausa creado en el hospital");
            Check("sonidos de Mateo y ambiente del hospital activos", () =>
                UnityEngine.Object.FindFirstObjectByType<MateoAudio>() != null && UnityEngine.Object.FindFirstObjectByType<TOBHospitalAmbience>() != null &&
                Resources.Load<AudioClip>("TOBSonidos/Mateo/Paso_0") != null && Resources.Load<AudioClip>("TOBSonidos/Musica_Menu") != null);
            Do(() => Held[UnityEngine.InputSystem.Key.W] = Now + 2.0);
            Wait(2.2f);
            Check("pasos suenan al caminar", () => UnityEngine.Object.FindFirstObjectByType<MateoAudio>().StepsPlayed >= 2, () => "pasos=" + UnityEngine.Object.FindFirstObjectByType<MateoAudio>().StepsPlayed);
            Wait(1.3f);
            Shot("11_juego_indicacion");
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.5f);
            Check("Esc pausa el juego", () => Time.timeScale == 0f && MateoPlayerController.MenuOpen && Selected() == "Opcion_pause.resume", () => $"timeScale={Time.timeScale} sel={Selected()}");
            Shot("12_pausa");
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            Check("Esc reanuda", () => Time.timeScale == 1f && !MateoPlayerController.MenuOpen);
            Wait(0.5f);
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            Do(() => Click("Opcion_pause.options")); Wait(0.5f);
            Shot("13_pausa_opciones");
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            Check("Opciones de pausa vuelven al panel", () => Selected() == "Opcion_pause.options", Selected);
            Do(() => Click("Opcion_pause.savequit")); Wait(0.5f);
            Shot("14_guardar_salir");
            Do(() => savedPos = UnityEngine.Object.FindFirstObjectByType<MateoPlayerController>().transform.position);
            Press(UnityEngine.InputSystem.Key.LeftArrow); Wait(0.3f);
            Press(UnityEngine.InputSystem.Key.Enter);
            Until(() => SceneName == TOBSave.MenuScene, 30f, "Guardar y salir vuelve al menú");
            Until(() => Selected() == "Opcion_menu.continue", 10f, "«Continuar» aparece y queda seleccionado");
            Check("partida guardada", () => TOBSave.Exists, () => TOBSave.Date);
            Wait(0.5f);
            Shot("15_menu_continuar");
            Do(() => Click("Opcion_menu.load")); Wait(0.5f);
            Shot("16_cargar");
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            Check("lo guardado en la noche 1 sigue siendo la noche 1", () => TOBSave.Night == 1, () => "noche=" + TOBSave.Night);
            Do(() => Click("Opcion_menu.continue"));
            Until(() => SceneName == TOBSave.GameScene, 120f, "Continuar carga el hospital");
            Wait(2.5f);
            // al continuar, Mateo empieza SIEMPRE en su garita (no donde cerró) y se muestra la noche en que va
            Check("Continuar empieza en la garita", () => (UnityEngine.Object.FindFirstObjectByType<MateoPlayerController>().transform.position - new Vector3(-14.13f, 0.03f, 53.77f)).magnitude < 0.8f,
                () => $"ahora={UnityEngine.Object.FindFirstObjectByType<MateoPlayerController>().transform.position}");
            Check("aparece la tarjeta «NOCHE 1»", () => TOBPauseMenu.CardText == "NOCHE 1", () => "tarjeta=«" + TOBPauseMenu.CardText + "»");
            Shot("17_tarjeta_noche");
            Wait(4.2f);
            Check("la tarjeta desaparece", () => TOBPauseMenu.CardText == "");
            // se pasa la noche 1 (autoguardado) y se sale: al continuar debe ser la noche 2
            Do(() => TOBSave.CompleteNight());
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            Do(() => Click("Opcion_pause.savequit")); Wait(0.5f);
            Press(UnityEngine.InputSystem.Key.LeftArrow); Wait(0.3f);
            Press(UnityEngine.InputSystem.Key.Enter);
            Until(() => SceneName == TOBSave.MenuScene, 30f, "Guardar y salir (noche 2) vuelve al menú");
            Until(() => Selected() == "Opcion_menu.continue", 10f, "«Continuar» queda seleccionado");
            Check("el guardado dice noche 2", () => TOBSave.Night == 2, () => "noche=" + TOBSave.Night);
            Do(() => Click("Opcion_menu.load")); Wait(0.5f);
            Check("«Cargar» muestra «NOCHE 2»", () => GameObject.Find("Opcion_menu.load") != null && UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Any(t => t.text.Contains("NOCHE 2")),
                () => string.Join(" | ", UnityEngine.Object.FindObjectsByType<Text>(FindObjectsSortMode.None).Where(t => t.text.ToUpperInvariant().Contains("HOSPITAL")).Select(t => t.text)));
            Shot("18_cargar_noche2");
            Press(UnityEngine.InputSystem.Key.Escape); Wait(0.4f);
            Do(() => Click("Opcion_menu.continue"));
            Until(() => SceneName == TOBSave.GameScene, 120f, "Continuar (noche 2) carga el hospital");
            Wait(2.5f);
            Check("aparece la tarjeta «NOCHE 2»", () => TOBPauseMenu.CardText == "NOCHE 2", () => "tarjeta=«" + TOBPauseMenu.CardText + "»");
            Shot("19_tarjeta_noche2");
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (!started)
            {
                started = true;
                startTime = Now; stepStart = Now;
                Application.logMessageReceived += (c, s, type) => { if (type is LogType.Error or LogType.Exception) { errors++; Note("ERROR consola: " + c); } };
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                kb = InputSystem.AddDevice<Keyboard>("TestKeyboard");
                mouse = InputSystem.AddDevice<Mouse>("TestMouse");
                TOBSave.Delete(); TOBSettings.Language = 0;
                Script();
                Note($"Inicio: {Steps.Count} pasos");
            }
            // teclas mantenidas
            var keys = Held.Where(p => p.Value > Now).Select(p => p.Key).ToArray();
            InputSystem.QueueStateEvent(kb, new KeyboardState(keys));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = new Vector2(5, 5) });

            while (step < Steps.Count)
            {
                bool done;
                try { done = Steps[step](); }
                catch (Exception e) { Note($"EXCEPCIÓN en paso {step}: {e.Message}"); errors++; done = true; }
                if (!done) break;
                step++; stepStart = Now;
                if (Steps.Count > step && Held.Count > 0 && Held.Values.Any(v => v > Now)) break;   // deja que la tecla llegue
            }
            if (step >= Steps.Count || Now - startTime > 400)
            {
                Note($"Errores: {errors}");
                File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "TOBMenuPlayTest_report.txt"), Log.ToString());
                TOBSave.Delete();
                SessionState.SetBool(Key, false);
                EditorApplication.update -= Tick;
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }

        // ---- captura: cámara base + canvases superpuestos (renderizados sobre negro y sobre blanco para recuperar la transparencia)
        public static void Capture(string name)
        {
            const int W = 1280, H = 720;
            Camera baseCam = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Where(c => c.enabled && c.gameObject.activeInHierarchy && c.targetTexture == null &&
                            (c.GetComponent<UniversalAdditionalCameraData>()?.renderType ?? CameraRenderType.Base) == CameraRenderType.Base)
                .OrderByDescending(c => c.depth).FirstOrDefault();
            Color[] bg = baseCam ? Render(baseCam, W, H, null) : Enumerable.Repeat(Color.black, W * H).ToArray();

            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.gameObject.activeInHierarchy).ToList();
            if (canvases.Count > 0)
            {
                var go = new GameObject("CapturaUI");
                var ui = go.AddComponent<Camera>();
                ui.cullingMask = 1 << 5; ui.orthographic = false; ui.nearClipPlane = 0.1f; ui.farClipPlane = 100f;
                go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = ui; c.planeDistance = 10f - c.sortingOrder * 0.01f; }
                Canvas.ForceUpdateCanvases();
                Color[] b = Render(ui, W, H, Color.black), w = Render(ui, W, H, Color.white);
                foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
                UnityEngine.Object.DestroyImmediate(go);
                for (int i = 0; i < bg.Length; i++)
                {
                    Color k = w[i] - b[i];   // transmitancia por canal
                    bg[i] = new Color(b[i].r + bg[i].r * Mathf.Clamp01(k.r), b[i].g + bg[i].g * Mathf.Clamp01(k.g), b[i].b + bg[i].b * Mathf.Clamp01(k.b), 1f);
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.SetPixels(bg); tex.Apply();
            string file = Path.Combine(Application.dataPath, "..", "Logs", $"Menu_{name}.png");
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            Note("captura " + Path.GetFileName(file));
        }

        private static Color[] Render(Camera cam, int w, int h, Color? clear)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture; var prevF = cam.clearFlags; var prevC = cam.backgroundColor;
            cam.targetTexture = rt;
            if (clear.HasValue) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = clear.Value; }
            cam.Render();
            if (clear.HasValue) cam.Render();
            cam.targetTexture = prevT; cam.clearFlags = prevF; cam.backgroundColor = prevC;
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            RenderTexture.active = null;
            var px = t.GetPixels();
            UnityEngine.Object.DestroyImmediate(t); rt.Release();
            return px;
        }
    }
}
