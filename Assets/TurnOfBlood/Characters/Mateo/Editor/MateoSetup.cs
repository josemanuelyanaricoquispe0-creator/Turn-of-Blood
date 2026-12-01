using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Configura a Mateo (Blender V015) como jugador: importacion Generic, Animator con capas,
    /// prefab con CharacterController y escena de prueba. Menu: Turn of Blood/Mateo/Configurar jugador.
    /// Linea de comandos: -executeMethod TurnOfBlood.EditorTools.MateoSetup.BuildAll
    /// </summary>
    public static class MateoSetup
    {
        private const string Root = "Assets/TurnOfBlood/Characters/Mateo";
        private const string Fbx = Root + "/Models/Mateo_V015.fbx";
        private const string ControllerPath = Root + "/Animation/Mateo.controller";
        private const string MaskPath = Root + "/Animation/Mateo_TorsoBrazos.mask";
        private const string PrefabPath = Root + "/Prefabs/Mateo_Jugador.prefab";
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/Test_Mateo_Jugador.unity";

        private static readonly HashSet<string> LoopClips = new()
        {
            "Idle", "Caminar", "Correr", "Jump_Air", "Crouch_Idle", "Crouch_Walk",
            "Linterna_Sostener", "Camara_Sostener", "Camara_Ojos_Sostener", "Cuaderno_Sostener"
        };

        private static readonly string[] EquipClips =
        {
            "Linterna_Sacar", "Linterna_Sostener", "Linterna_Guardar",
            "Camara_Sacar", "Camara_Sostener", "Camara_Guardar", "Camara_Subir", "Camara_Ojos_Sostener", "Camara_Bajar",
            "Cuaderno_Sacar", "Cuaderno_Sostener", "Cuaderno_Guardar"
        };

        private static readonly string[] HeadKeys = { "Rostro", "Cabello", "Mechones", "Gorra", "Cejas", "Ojo_", "Cicatriz" };

        // velocidad nativa del paso (m/s) medida en Blender (V009/V010)
        private const float WalkNative = 0.565f, RunNative = 1.96f, CrouchNative = 0.339f;
        private const float WalkSpeed = 1.1f, RunSpeed = 2.8f, CrouchSpeed = 0.45f;
        // reproduccion de los ciclos: algo mas rapida que el paso nativo, sin llegar a verse acelerada (en 1a persona el leve deslizamiento no se nota)
        private const float WalkTimeScale = 1.75f, RunTimeScale = 1.3f;

        [MenuItem("Turn of Blood/Mateo/Configurar jugador")]
        public static void BuildAll()
        {
            var log = new StringBuilder();
            ConfigureImporter(log);
            Dictionary<string, AnimationClip> clips = LoadClips(log);
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            AvatarMask mask = BuildMask(model, log);
            AnimatorController controller = BuildController(clips, mask, log);
            GameObject prefab = BuildPrefab(model, controller, log);
            BuildScene(prefab, log);
            Verify(prefab, clips, log);
            AssetDatabase.SaveAssets();
            Debug.Log("[MateoSetup]\n" + log);
            File.WriteAllText(Path.Combine(Application.dataPath, "..", "Logs", "MateoSetup_report.txt"), log.ToString());
        }

        private static void ConfigureImporter(StringBuilder log)
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.importBlendShapes = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            mi.SaveAndReimport();
            // texturas incrustadas -> carpeta Textures
            if (mi.ExtractTextures(Root + "/Textures")) { AssetDatabase.Refresh(); mi.SaveAndReimport(); }

            ModelImporterClipAnimation[] defs = mi.defaultClipAnimations;
            var outClips = new List<ModelImporterClipAnimation>();
            foreach (ModelImporterClipAnimation c in defs)
            {
                string name = c.takeName.Contains("|") ? c.takeName.Split('|').Last() : c.takeName;
                c.name = name;
                c.loopTime = LoopClips.Contains(name);
                c.loopPose = false;
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = false;
                outClips.Add(c);
            }
            mi.clipAnimations = outClips.ToArray();
            mi.SaveAndReimport();
            log.AppendLine($"Importador: Generic, {outClips.Count} clips: " + string.Join(", ", outClips.Select(c => c.name + (c.loopTime ? "(loop)" : ""))));
        }

        private static Dictionary<string, AnimationClip> LoadClips(StringBuilder log)
        {
            var d = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name, c => c);
            log.AppendLine($"Clips cargados: {d.Count}");
            return d;
        }

        private static AvatarMask BuildMask(GameObject model, StringBuilder log)
        {
            var mask = new AvatarMask();
            mask.AddTransformPath(model.transform, true);
            int on = 0;
            for (int i = 0; i < mask.transformCount; i++)
            {
                string p = mask.GetTransformPath(i);
                bool upper = p.Contains("mixamorig:Spine1");
                mask.SetTransformActive(i, upper);
                if (upper) on++;
            }
            AssetDatabase.DeleteAsset(MaskPath);
            AssetDatabase.CreateAsset(mask, MaskPath);
            log.AppendLine($"Mascara torso+brazos: {on}/{mask.transformCount} transforms");
            return mask;
        }

        private static AnimatorController BuildController(Dictionary<string, AnimationClip> clips, AvatarMask mask, StringBuilder log)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;
            AnimatorState loco = ac.CreateBlendTreeInController("Locomocion", out BlendTree lt, 0);
            Blend1D(lt, new[] { (clips["Idle"], 0f, 1f), (clips["Caminar"], WalkSpeed, WalkTimeScale), (clips["Correr"], RunSpeed, RunTimeScale) });
            AnimatorState crouch = ac.CreateBlendTreeInController("Agachado", out BlendTree ct, 0);
            Blend1D(ct, new[] { (clips["Crouch_Idle"], 0f, 1f), (clips["Crouch_Walk"], CrouchSpeed, CrouchSpeed / CrouchNative) });
            foreach (string s in new[] { "Crouch_Enter", "Crouch_Exit", "Jump_Start", "Jump_Air", "Jump_Land" })
                sm.AddState(s).motion = clips[s];
            sm.defaultState = loco;

            var esm = new AnimatorStateMachine { name = "Equipo", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(esm, ac);
            AnimatorState empty = esm.AddState("Vacio");
            foreach (string s in EquipClips) esm.AddState(s).motion = clips[s];
            esm.defaultState = empty;
            ac.AddLayer(new AnimatorControllerLayer
            {
                name = "Equipo", stateMachine = esm, avatarMask = mask, blendingMode = AnimatorLayerBlendingMode.Override, defaultWeight = 0f
            });
            EditorUtility.SetDirty(ac);
            log.AppendLine("Animator: capa Base (Locomocion, Agachado, Crouch_Enter/Exit, Jump_Start/Air/Land) + capa Equipo (" + EquipClips.Length + " estados)");
            return ac;
        }

        private static void Blend1D(BlendTree t, (AnimationClip clip, float threshold, float timeScale)[] items)
        {
            t.blendType = BlendTreeType.Simple1D;
            t.blendParameter = "Speed";
            t.useAutomaticThresholds = false;
            foreach (var it in items) t.AddChild(it.clip, it.threshold);
            ChildMotion[] ch = t.children;
            for (int i = 0; i < ch.Length; i++) ch[i].timeScale = items[i].timeScale;
            t.children = ch;
        }

        private static GameObject BuildPrefab(GameObject model, AnimatorController ac, StringBuilder log)
        {
            var root = new GameObject("Mateo_Jugador");
            var cc = root.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.28f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.3f; cc.slopeLimit = 45f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = "Mateo_Modelo";
            inst.transform.SetParent(root.transform, false);
            Animator anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // orientacion: que Mateo mire hacia +Z del jugador
            Transform eyes = inst.GetComponentsInChildren<Transform>(true).First(t => t.name == "SOCKET-Ojos_FPS");
            Transform head = inst.GetComponentsInChildren<Transform>(true).First(t => t.name == "mixamorig:Head");
            Vector3 fwd = Vector3.ProjectOnPlane(eyes.position - head.position, Vector3.up);
            if (Vector3.Dot(fwd, Vector3.forward) < 0f) inst.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            log.AppendLine($"Orientacion: frente del modelo {fwd.normalized} -> rotacion modelo {inst.transform.localEulerAngles.y}");

            var camGo = new GameObject("CamaraJugador");
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f; cam.fieldOfView = 70f; cam.tag = "MainCamera";
            camGo.AddComponent<AudioListener>();
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = true;
            camGo.tag = "MainCamera";

            Renderer[] headR = inst.GetComponentsInChildren<Renderer>(true).Where(r => HeadKeys.Any(k => r.name.Contains(k))).ToArray();
            var ctrl = root.AddComponent<MateoPlayerController>();
            ctrl.Configure(anim, cam, eyes, headR);
            var eq = root.AddComponent<MateoEquipment>();
            eq.Configure(anim, ctrl);
            root.AddComponent<MateoCamcorderHUD>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            log.AppendLine($"Prefab: {PrefabPath} (cabeza oculta en 1a persona: {headR.Length} mallas)");
            return prefab;
        }

        private static void BuildScene(GameObject prefab, StringBuilder log)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) Object.DestroyImmediate(c.gameObject);
            Light sun = Object.FindFirstObjectByType<Light>();
            if (sun) { sun.intensity = 0.6f; sun.transform.rotation = Quaternion.Euler(40f, -30f, 0f); }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.07f, 0.075f, 0.09f);   // dentro de la sala cerrada queda muy oscuro

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo"; floor.transform.localScale = new Vector3(4f, 1f, 4f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.35f, 0.36f, 0.38f) };
            AssetDatabase.CreateAsset(floorMat, Root + "/Prefabs/M_Suelo_Prueba.mat");
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            Box("Muro_N", new Vector3(0f, 1.5f, 20f), new Vector3(40f, 3f, 0.3f), floorMat);
            Box("Muro_S", new Vector3(0f, 1.5f, -20f), new Vector3(40f, 3f, 0.3f), floorMat);
            Box("Muro_E", new Vector3(20f, 1.5f, 0f), new Vector3(0.3f, 3f, 40f), floorMat);
            Box("Muro_O", new Vector3(-20f, 1.5f, 0f), new Vector3(0.3f, 3f, 40f), floorMat);
            Box("Tunel_Agacharse", new Vector3(7f, 1.45f, 6f), new Vector3(2.5f, 0.3f, 3f), floorMat);   // techo bajo: hay que agacharse
            Box("Tunel_Pared_I", new Vector3(5.6f, 0.7f, 6f), new Vector3(0.3f, 1.4f, 3f), floorMat);
            Box("Tunel_Pared_D", new Vector3(8.4f, 0.7f, 6f), new Vector3(0.3f, 1.4f, 3f), floorMat);
            Box("Obstaculo_Saltar", new Vector3(4f, 0.2f, 3f), new Vector3(2f, 0.4f, 0.6f), floorMat);
            Box("Sala_Oscura_Techo", new Vector3(-8f, 3f, 6f), new Vector3(8f, 0.2f, 8f), floorMat);   // zona oscura para la vision nocturna
            Box("Sala_Oscura_Pared_N", new Vector3(-8f, 1.5f, 10f), new Vector3(8f, 3f, 0.2f), floorMat);
            Box("Sala_Oscura_Pared_O", new Vector3(-12f, 1.5f, 6f), new Vector3(0.2f, 3f, 8f), floorMat);
            Box("Sala_Oscura_Pared_E", new Vector3(-4f, 1.5f, 6f), new Vector3(0.2f, 3f, 8f), floorMat);
            Box("Sala_Oscura_Pared_S1", new Vector3(-10.5f, 1.5f, 2f), new Vector3(3f, 3f, 0.2f), floorMat);   // puerta en el centro del muro sur
            Box("Sala_Oscura_Pared_S2", new Vector3(-5.5f, 1.5f, 2f), new Vector3(3f, 3f, 0.2f), floorMat);
            Box("Sala_Oscura_Dintel", new Vector3(-8f, 2.6f, 2f), new Vector3(2f, 0.8f, 0.2f), floorMat);
            for (int i = 0; i < 4; i++) Box("Sala_Oscura_Caja_" + i, new Vector3(-10.5f + i * 1.6f, 0.45f + (i % 2) * 0.3f, 8.6f - (i % 3) * 1.2f), new Vector3(0.9f, 0.9f + (i % 2) * 0.6f, 0.9f), floorMat);

            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            player.transform.position = new Vector3(0f, 0.05f, 0f);

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            AssetDatabase.CreateAsset(prof, Root + "/Prefabs/VP_Test_Mateo.asset");
            vol.sharedProfile = prof;

            EditorSceneManager.SaveScene(scene, ScenePath);
            log.AppendLine($"Escena de prueba: {ScenePath}");
        }

        private static void Box(string n, Vector3 pos, Vector3 size, Material m)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = n; b.transform.position = pos; b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = m;
        }

        private static void Verify(GameObject prefab, Dictionary<string, AnimationClip> clips, StringBuilder log)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Transform model = inst.transform.Find("Mateo_Modelo");
            Transform T(string n) => model.GetComponentsInChildren<Transform>(true).First(t => t.name == n);
            Transform rh = T("mixamorig:RightHand"), head = T("mixamorig:Head"), eyes = T("SOCKET-Ojos_FPS");
            log.AppendLine("--- Verificacion ---");
            foreach (var kv in clips.OrderBy(k => k.Key))
            {
                AnimationClip c = kv.Value;
                c.SampleAnimation(model.gameObject, 0f);
                float hz = rh.position.y, ez = eyes.position.y;
                log.AppendLine($"{kv.Key,-22} {c.length:F2}s loop={c.isLooping} manoDer.y={hz:F3} ojos.y={ez:F3}");
            }
            // referencias de Blender: Camara_Ojos_Sostener f1 mano derecha z=1.593; Caminar f1 z=0.924
            clips["Camara_Ojos_Sostener"].SampleAnimation(model.gameObject, 0f);
            float a = rh.position.y;
            clips["Caminar"].SampleAnimation(model.gameObject, 0f);
            float b = rh.position.y;
            log.AppendLine($"Comparacion con Blender: Ojos mano.y {a:F3} (Blender 1.593)  Caminar mano.y {b:F3} (Blender 0.924)");
            var props = new[] { "GEO-Linterna", "GEO-Camara_Nocturna", "GEO-Cuaderno" };
            var socks = new[] { "SOCKET_GUARDADO_Linterna", "SOCKET_MANO_Linterna_L", "SOCKET_GUARDADO_Camara_Nocturna", "SOCKET_MANO_Camara_Arriba",
                "SOCKET_MANO_Camara_Lateral", "SOCKET_MANO_Camara_Izq", "SOCKET_GUARDADO_Cuaderno", "SOCKET_MANO_Cuaderno", "SOCKET-Ojos_FPS" };
            foreach (string n in props.Concat(socks))
                log.AppendLine($"  {(model.GetComponentsInChildren<Transform>(true).Any(t => t.name == n) ? "OK " : "FALTA")} {n}");
            int mats = model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().Count();
            int noTex = model.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Distinct().Count(m => m && m.shader.name.Contains("Error"));
            log.AppendLine($"Materiales: {mats} (shader de error: {noTex}); shader ejemplo: {model.GetComponentInChildren<Renderer>().sharedMaterial.shader.name}");
            Object.DestroyImmediate(inst);
        }

        /// <summary>Render de comprobacion de la escena (tercera persona) a PNG.</summary>
        public static void RenderPreview()
        {
            EditorSceneManager.OpenScene(ScenePath);
            GameObject player = GameObject.Find("Mateo_Jugador");
            var go = new GameObject("PreviewCam");
            Camera cam = go.AddComponent<Camera>();
            go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
            var rt = new RenderTexture(900, 1100, 24);
            cam.targetTexture = rt; cam.fieldOfView = 35f;
            string outDir = Path.Combine(Application.dataPath, "..", "Logs");
            cam.Render(); cam.Render();   // calentamiento (el primer fotograma en batchmode sale sin inicializar)
            foreach (var (name, pos) in new[] { ("frente", new Vector3(0.6f, 1.2f, 4.2f)), ("lado", new Vector3(4.2f, 1.2f, 0.4f)), ("tres_cuartos", new Vector3(-2.6f, 1.4f, 3.2f)) })
            {
                cam.transform.position = player.transform.position + pos;
                cam.transform.LookAt(player.transform.position + Vector3.up * 0.95f);
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"Mateo_Unity_{name}.png"), tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            Debug.Log("[MateoSetup] Preview renderizado en Logs/");
        }
    }
}
