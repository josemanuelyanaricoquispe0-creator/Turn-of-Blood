using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Importa las 13 criaturas (FBX de RECURSOS_3D/Monstruos13): material URP, Animator con sus clips, punto «TOB_FaceCenter»
    /// (centro de la cara, para pegarla a la cámara) y prefab en Resources/TOBCriaturas. Las tres que persiguen llevan además
    /// IA y NavMeshAgent. Turn of Blood → Monstruos → Importar las 13 criaturas.
    /// </summary>
    public static class TOBCreatureImport
    {
        private const string Models = "Assets/TurnOfBlood/Monsters/Models13";
        private const string Prefabs = "Assets/TurnOfBlood/Monsters/Resources/TOBCriaturas";
        private const string Anims = "Assets/TurnOfBlood/Monsters/Animation13";

        private sealed class Cfg
        {
            public float height, modelHeight, smooth = 0.28f;
            public Vector3 face;                    // centro de la cara en unidades del modelo de Tripo (x, y, z)
            public string prefix;                   // solo las que persiguen
            public float walk, run, walkClip, runClip;
        }

        private static readonly Dictionary<string, Cfg> All = new()
        {
            ["atraviesa_paredes"] = new Cfg { height = 1.72f, modelHeight = 1f, face = new Vector3(0f, -0.06f, 0.91f) },
            ["cadaver_morgue"] = new Cfg { height = 1.15f, modelHeight = 0.85f, face = new Vector3(0f, -0.01f, 0.71f), smooth = 0.45f },
            ["camina_techo"] = new Cfg { height = 1.85f, modelHeight = 1f, face = new Vector3(0f, -0.12f, 0.39f) },
            ["cirujano_boca_cosida"] = new Cfg { height = 1.45f, modelHeight = 1f, face = new Vector3(0f, -0.20f, 0.77f) },
            ["cosidos"] = new Cfg { height = 1.85f, modelHeight = 1f, face = new Vector3(0.02f, -0.09f, 0.87f) },
            ["enfermera_sin_cara"] = new Cfg { height = 1.72f, modelHeight = 1f, face = new Vector3(0f, -0.06f, 0.915f) },
            ["manos_camilla"] = new Cfg { height = 0.95f, modelHeight = 0.82f, face = new Vector3(0f, -0.13f, 0.46f) },
            ["mujer_mojada"] = new Cfg { height = 1.00f, modelHeight = 1f, face = new Vector3(0f, -0.14f, 0.77f), smooth = 0.6f },
            ["paciente_vendado"] = new Cfg { height = 1.25f, modelHeight = 0.94f, face = new Vector3(0f, -0.18f, 0.80f) },
            ["sonriente"] = new Cfg { height = 1.45f, modelHeight = 1f, face = new Vector3(0f, -0.17f, 0.68f) },
            ["la_que_sale"] = new Cfg { height = 1.68f, modelHeight = 1f, face = new Vector3(0f, -0.08f, 0.905f), prefix = "M3", walk = 0.9f, run = 3.2f, walkClip = 0.9f, runClip = 3.2f },
            ["paciente_sin_mandibula"] = new Cfg { height = 1.82f, modelHeight = 1f, face = new Vector3(0f, -0.08f, 0.91f), prefix = "M4", walk = 0.95f, run = 3.0f, walkClip = 1.0f, runClip = 3.0f },
            ["larguirucho"] = new Cfg { height = 2.40f, modelHeight = 1f, face = new Vector3(0f, -0.07f, 0.925f), prefix = "M5", walk = 1.0f, run = 3.1f, walkClip = 1.15f, runClip = 3.4f },
        };

        [MenuItem("Turn of Blood/Monstruos/Importar las 13 criaturas")]
        public static void Run()
        {
            var log = new StringBuilder();
            Directory.CreateDirectory(Prefabs); Directory.CreateDirectory(Anims);
            AssetDatabase.Refresh();
            foreach (var kv in All) One(kv.Key, kv.Value, log);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Directory.CreateDirectory("Logs"); File.WriteAllText("Logs/CreatureImport.txt", log.ToString());
            Debug.Log("[TOBCreatureImport] hecho\n" + log);
        }

        private static Texture2D Tex(string path, bool normal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != want || ti.maxTextureSize != 1024) { ti.textureType = want; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void One(string id, Cfg c, StringBuilder log)
        {
            string dir = $"{Models}/{id}", fbx = $"{dir}/{id}.fbx";
            var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
            if (imp == null) { log.AppendLine("FALTA " + fbx); return; }
            imp.importCameras = false; imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true; imp.optimizeGameObjects = false; imp.isReadable = false;
            imp.animationCompression = ModelImporterAnimationCompression.KeyframeReduction;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.SaveAndReimport();

            var list = new List<ModelImporterClipAnimation>();
            foreach (var d in imp.defaultClipAnimations)
            {
                string n = d.name.Split('|').Last();
                if (list.Any(x => x.name == n)) continue;
                d.name = n;
                bool loop = n is "Idle" or "Walk" or "Run" || (id == "paciente_vendado" && n == "Special");
                d.loopTime = loop; d.loopPose = loop;
                if (n is "Walk" or "Run")
                    d.events = new[] { new AnimationEvent { functionName = "Footstep", time = 0.03f }, new AnimationEvent { functionName = "Footstep", time = 0.53f } };
                list.Add(d);
            }
            imp.clipAnimations = list.ToArray();
            imp.SaveAndReimport();

            // material
            string mpath = $"{dir}/M_{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mpath);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mpath); }
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", c.smooth); m.SetFloat("_Metallic", 0f);
            var col = Tex($"{dir}/T_{id}_color.png", false); if (col) m.SetTexture("_BaseMap", col);
            var nor = Tex($"{dir}/T_{id}_normal.png", true); if (nor) { m.SetTexture("_BumpMap", nor); m.EnableKeyword("_NORMALMAP"); }
            EditorUtility.SetDirty(m);
            foreach (var em in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().ToArray())
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), em.name), m);
            imp.SaveAndReimport();

            var clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(a => !a.name.StartsWith("__preview"))
                .GroupBy(a => a.name).ToDictionary(g => g.Key, g => g.First());

            string cpath = $"{Anims}/{id}.controller";
            AssetDatabase.DeleteAsset(cpath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(cpath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var kv in clips)
            {
                var s = sm.AddState(kv.Key); s.motion = kv.Value; s.writeDefaultValues = true;
                if (kv.Key == "Idle") sm.defaultState = s;
            }

            var root = new GameObject(id);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
            inst.name = "Modelo"; inst.transform.SetParent(root.transform, false);
            var anim = inst.GetComponent<Animator>(); if (!anim) anim = inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.sharedMaterials = Enumerable.Repeat(m, smr.sharedMaterials.Length).ToArray();
                smr.updateWhenOffscreen = true;
            }

            var head = inst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "DEF-Head");
            Transform faceT = null;
            if (head)
            {
                float k = c.height / c.modelHeight;
                faceT = new GameObject("TOB_FaceCenter").transform;
                faceT.position = new Vector3(-c.face.x * k, c.face.z * k, -c.face.y * k);   // Blender (x,y,z) → Unity (-x,z,-y)
                faceT.SetParent(head, true);
            }

            if (c.prefix != null)
            {
                inst.AddComponent<TOBMonsterAnimRelay>();
                anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.4f; agent.height = 1.9f; agent.speed = c.walk; agent.acceleration = 12f; agent.angularSpeed = 320f;
                var cap = root.AddComponent<CapsuleCollider>(); cap.radius = 0.34f; cap.height = 1.8f; cap.center = new Vector3(0f, 0.9f, 0f);
                var ai = root.AddComponent<TOBMonsterAI>();
                ai.walkSpeed = c.walk; ai.runSpeed = c.run; ai.walkClipSpeed = c.walkClip; ai.runClipSpeed = c.runClip;
                ai.attackHitTime = 0.4f; ai.attackDuration = 1.3f; ai.alertDuration = 1.4f; ai.sightRange = 18f; ai.attackRange = 1.9f;
                ai.soundPrefix = c.prefix; ai.animator = anim; ai.wanderRadius = 30f;
                ai.eyes = faceT ? faceT : root.transform; ai.killLookAt = ai.eyes; ai.closeKill = true; ai.killDuration = 3.2f;
                ai.screamClip = "Grito_" + id;
            }

            string ppath = $"{Prefabs}/{id}.prefab";
            bool hasHead = faceT;
            PrefabUtility.SaveAsPrefabAsset(root, ppath);
            Object.DestroyImmediate(root);
            log.AppendLine($"{id}: clips [{string.Join(", ", clips.Select(k => $"{k.Key} {k.Value.length:F2}s"))}] cabeza {(hasHead ? "ok" : "FALTA")}{(c.prefix != null ? " · persigue" : "")}");
        }
    }
}
