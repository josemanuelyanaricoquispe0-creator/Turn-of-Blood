using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Prueba automatica en Play Mode con teclado/raton virtuales: camina, corre, se agacha, salta y usa el equipo.
    /// Linea de comandos (sin -quit): -executeMethod TurnOfBlood.EditorTools.MateoPlayTest.Run
    /// Informe: Logs/MateoPlayTest_report.txt
    /// </summary>
    [InitializeOnLoad]
    public static class MateoPlayTest
    {
        private const string Key = "MateoPlayTest.Running";
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/Test_Mateo_Jugador.unity";

        private static Keyboard kb;
        private static Mouse mouse;
        private static float t0 = -1f;
        private static readonly StringBuilder Log = new();
        private static readonly HashSet<string> Done = new();
        private static int errors;
        private static Vector3 p0;
        private static GameObject player;
        private static Animator anim;
        private static InputSettings.BackgroundBehavior prevBg;
        private static InputSettings.EditorInputBehaviorInPlayMode prevEd;

        static MateoPlayTest()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        private static bool Hospital => SessionState.GetBool("MateoPlayTest.Hospital", false);
        private static string Suffix => Hospital ? "_hospital" : "";

        /// <summary>Misma prueba dentro de la copia del hospital V013 con Mateo.</summary>
        public static void RunHospital()
        {
            SessionState.SetBool("MateoPlayTest.Hospital", true);
            SessionState.SetString("MateoPlayTest.Scene", MateoHospital.Dst);
            Run();
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(SessionState.GetString("MateoPlayTest.Scene", ScenePath));
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorSceneManager.playModeStartScene = null;   // la prueba usa su propia escena, no el menú
            EditorApplication.isPlaying = true;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            if (t0 < 0f)
            {
                t0 = Time.time;
                Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0;
                Application.logMessageReceived += (c, s, type) => { if (type is LogType.Error or LogType.Exception) { errors++; Log.AppendLine("ERROR: " + c); } };
                prevBg = InputSystem.settings.backgroundBehavior; prevEd = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                kb = InputSystem.AddDevice<Keyboard>("TestKeyboard");
                mouse = InputSystem.AddDevice<Mouse>("TestMouse");
                player = GameObject.Find("Mateo_Jugador");
                anim = player.GetComponentInChildren<Animator>();
                Log.AppendLine("Inicio prueba. Jugador: " + (player ? "OK" : "FALTA"));
            }
            float t = Time.time - t0;

            var keys = new List<Key>();
            bool rmb = false;
            if (t is > 1f and < 3f) keys.Add(UnityEngine.InputSystem.Key.W);
            if (t is > 3.2f and < 5f) { keys.Add(UnityEngine.InputSystem.Key.W); keys.Add(UnityEngine.InputSystem.Key.LeftShift); }
            Pulse(t, 5.3f, UnityEngine.InputSystem.Key.C, keys);
            if (t is > 6.6f and < 7.6f) keys.Add(UnityEngine.InputSystem.Key.W);
            Pulse(t, 8.0f, UnityEngine.InputSystem.Key.C, keys);
            Pulse(t, 9.6f, UnityEngine.InputSystem.Key.Space, keys);
            Pulse(t, 12.0f, UnityEngine.InputSystem.Key.Digit1, keys);
            Pulse(t, 14.6f, UnityEngine.InputSystem.Key.F, keys);
            Pulse(t, 15.4f, UnityEngine.InputSystem.Key.F, keys);
            Pulse(t, 16.0f, UnityEngine.InputSystem.Key.Digit2, keys);
            bool lmb = false;
            if (t >= 20.8f && t < 21.1f) rmb = true;          // clic derecho: subir a los ojos
            if (t >= 22.0f && t < 22.6f) keys.Add(UnityEngine.InputSystem.Key.R);   // (pila llena: no cambia)
            if (t >= 24.5f && t < 24.8f) lmb = true;          // clic izquierdo: bajar
            if (t >= 37.0f && t < 37.3f) rmb = true;          // con las manos vacias: saca la camara y la sube
            if (t >= 42.5f && t < 42.8f) lmb = true;
            Pulse(t, 45.0f, UnityEngine.InputSystem.Key.Digit2, keys);
            Pulse(t, 27.0f, UnityEngine.InputSystem.Key.Digit2, keys);
            Pulse(t, 30.0f, UnityEngine.InputSystem.Key.Digit3, keys);
            Pulse(t, 33.0f, UnityEngine.InputSystem.Key.Digit3, keys);
            InputSystem.QueueStateEvent(kb, new KeyboardState(keys.ToArray()));
            var ms = new MouseState();
            if (rmb) ms = ms.WithButton(MouseButton.Right);
            if (lmb) ms = ms.WithButton(MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, ms);

            var ctrl = player.GetComponent<MateoPlayerController>();
            Check(t, 1.0f, "p0", () => { p0 = player.transform.position; return "pos inicial " + p0; });
            Check(t, 11.9f, "suelo", () => $"sigue sobre el suelo: y={player.transform.position.y:F2}, isGrounded={player.GetComponent<CharacterController>().isGrounded}");
            Check(t, 2.9f, "caminar", () => $"caminar: {Dist():F2} m en 1.9 s, Speed={anim.GetFloat("Speed"):F2}, estado={State(0)}");
            Check(t, 3.1f, "p1", () => { p0 = player.transform.position; return ""; });
            Check(t, 4.9f, "correr", () => $"correr: {Dist():F2} m en 1.8 s, Speed={anim.GetFloat("Speed"):F2}");
            Check(t, 6.5f, "agachado", () => $"agachado: IsCrouched={ctrl.IsCrouched}, estado={State(0)}, altura capsula={player.GetComponent<CharacterController>().height:F2}");
            Check(t, 6.6f, "p2", () => { p0 = player.transform.position; return ""; });
            Check(t, 7.6f, "caminarAgachado", () => $"caminar agachado: {Dist():F2} m en 1 s, estado={State(0)}");
            Check(t, 9.4f, "depie", () => $"de pie: IsCrouched={ctrl.IsCrouched}, estado={State(0)}");
            Check(t, 10.15f, "salto", () => $"salto: estado={State(0)}, altura pies={player.transform.position.y:F2}");
            Check(t, 11.8f, "aterrizaje", () => $"tras salto: estado={State(0)}, y={player.transform.position.y:F2}");
            Check(t, 14.3f, "linterna", () => $"linterna en mano: padre={Parent("GEO-Linterna")}, luz={Light()}, capa equipo={anim.GetLayerWeight(1):F2}, estado={State(1)}");
            Check(t, 15.2f, "luzF", () => $"F apaga: luz={Light()}");
            Check(t, 20.0f, "camara", () => $"cambio a camara: linterna={Parent("GEO-Linterna")}, camara={Parent("GEO-Camara_Nocturna")}, estado={State(1)}");
            Check(t, 23.5f, "ojos", () => $"camara a los ojos: camara={Parent("GEO-Camara_Nocturna")}, vision nocturna={NV():F2}, estado={State(1)}");
            Check(t, 26.5f, "bajar", () => $"bajar camara: camara={Parent("GEO-Camara_Nocturna")}, vision nocturna={NV():F2}, estado={State(1)}");
            Check(t, 29.6f, "guardarCam", () => $"guardar camara: camara={Parent("GEO-Camara_Nocturna")}, capa equipo={anim.GetLayerWeight(1):F2}");
            Check(t, 32.6f, "cuaderno", () => $"cuaderno en mano: padre={Parent("GEO-Cuaderno")}, estado={State(1)}");
            Check(t, 35.8f, "guardarCuad", () => $"guardar cuaderno: padre={Parent("GEO-Cuaderno")}, capa equipo={anim.GetLayerWeight(1):F2}");

            if (!Hospital) Check(t, 19.6f, "teleport", () => { Teleport(new Vector3(-8f, 0.05f, 4f), 0f); return "jugador movido a la sala oscura"; });
            
            
            Check(t, 20.3f, "fotoNormal", () => { Shot("Mateo_Unity_FP_sala_oscura" + Suffix); return "captura primera persona (sala oscura)"; });
            Check(t, 23.6f, "fotoNV", () => { Shot("Mateo_Unity_FP_camara_NV" + Suffix); return "captura vista camara NV"; });
            Check(t, 41.8f, "ojosVacio", () => $"clic derecho con manos vacias: camara={Parent("GEO-Camara_Nocturna")}, NV={NV():F2}, estado={State(1)}");
            Check(t, 44.6f, "bajar2", () => $"clic izquierdo: camara={Parent("GEO-Camara_Nocturna")}, NV={NV():F2}, estado={State(1)}");
            Check(t, 48.0f, "guardar2", () => $"tecla 2: camara={Parent("GEO-Camara_Nocturna")}, capa equipo={anim.GetLayerWeight(1):F2}");
            if (t > 48.5f)
            {
                Log.AppendLine($"Errores/excepciones en consola: {errors}");
                File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "MateoPlayTest_report" + Suffix + ".txt"), Log.ToString());
                InputSystem.settings.backgroundBehavior = prevBg; InputSystem.settings.editorInputBehaviorInPlayMode = prevEd;
                SessionState.SetBool(Key, false);
                EditorApplication.update -= Tick;
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => EditorApplication.Exit(0);
            }
        }

        private static string Diag(string tag)
        {
            var eq = player.GetComponent<MateoEquipment>();
            var f = typeof(MateoEquipment).GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            string s = string.Join(", ", f.Where(x => x.FieldType == typeof(bool) || x.FieldType == typeof(string) || x.FieldType.IsEnum).Select(x => x.Name + "=" + x.GetValue(eq)));
            return $"{tag}: rmb={Mouse.current?.rightButton.isPressed} mouseCurrent={Mouse.current?.name} input={player.GetComponent<MateoPlayerController>().InputEnabled} {s}";
        }

        private static void Teleport(Vector3 pos, float yaw)
        {
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            cc.enabled = true;
        }

        private static void Shot(string name)
        {
            Camera cam = player.GetComponent<MateoPlayerController>().PlayerCamera;
            var rt = new RenderTexture(1280, 720, 24);
            RenderTexture prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render(); cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            // la camara superpuesta del HUD no se dibuja con Camera.Render manual: se dibuja aparte sobre magenta y se compone (solo captura)
            Camera hud = cam.GetComponentsInChildren<Camera>(true).FirstOrDefault(c => c != cam);
            if (hud != null)
            {
                var hd = hud.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                var prevType = hd.renderType; var prevClear = hud.clearFlags; var prevTarget = hud.targetTexture; Color prevBg = hud.backgroundColor;
                var rt2 = new RenderTexture(1280, 720, 24);
                hd.renderType = UnityEngine.Rendering.Universal.CameraRenderType.Base;
                hud.clearFlags = CameraClearFlags.SolidColor; hud.backgroundColor = Color.magenta; hud.targetTexture = rt2; hud.Render();
                hd.renderType = prevType; hud.clearFlags = prevClear; hud.targetTexture = prevTarget; hud.backgroundColor = prevBg;
                RenderTexture.active = rt2;
                var h = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                h.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); h.Apply();
                Color[] a = tex.GetPixels(), b = h.GetPixels();
                for (int i = 0; i < a.Length; i++)
                {
                    Color c = b[i];
                    float key = Mathf.Clamp01((c.r + c.b) * 0.5f - c.g);   // 1 = magenta puro (fondo)
                    float alpha = 1f - Mathf.Clamp01((key - 0.6f) / 0.4f);
                    if (alpha > 0f) a[i] = Color.Lerp(a[i], c, alpha);
                }
                tex.SetPixels(a); tex.Apply();
                rt2.Release();
            }
            File.WriteAllBytes(Path.Combine(Application.dataPath, "..", "Logs", name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            rt.Release();
        }

        private static void Pulse(float t, float at, Key k, List<Key> keys) { if (t >= at && t < at + 0.08f) keys.Add(k); }

        private static void Check(float t, float at, string id, System.Func<string> f)
        {
            if (t < at || Done.Contains(id)) return;
            Done.Add(id);
            string s = f();
            if (!string.IsNullOrEmpty(s)) Log.AppendLine($"[{at,5:F1}s] {s}");
        }

        private static float Dist() => Vector3.ProjectOnPlane(player.transform.position - p0, Vector3.up).magnitude;

        private static string State(int layer)
        {
            AnimatorStateInfo st = anim.GetCurrentAnimatorStateInfo(layer);
            string[] names = { "Locomocion", "Agachado", "Crouch_Enter", "Crouch_Exit", "Jump_Start", "Jump_Air", "Jump_Land", "Vacio",
                "Linterna_Sacar", "Linterna_Sostener", "Linterna_Guardar", "Camara_Sacar", "Camara_Sostener", "Camara_Guardar",
                "Camara_Subir", "Camara_Ojos_Sostener", "Camara_Bajar", "Cuaderno_Sacar", "Cuaderno_Sostener", "Cuaderno_Guardar" };
            return names.FirstOrDefault(n => st.IsName(n)) ?? "?";
        }

        private static string Parent(string n)
        {
            Transform tr = player.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
            return tr ? tr.parent.name : "FALTA";
        }

        private static string Light()
        {
            Light l = player.GetComponentsInChildren<Light>(true).FirstOrDefault(x => x.name == "Luz_Linterna");
            return l ? (l.enabled ? "encendida" : "apagada") : "FALTA";
        }

        private static float NV()
        {
            Volume v = player.GetComponentsInChildren<Volume>(true).FirstOrDefault();
            return v ? v.weight : -1f;
        }
    }
}
