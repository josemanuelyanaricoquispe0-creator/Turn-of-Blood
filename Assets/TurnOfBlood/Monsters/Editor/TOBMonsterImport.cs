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
    /// Importa los FBX V005 de mousntro1 y mousntro2 (caminar, correr, ataque, muerte), crea materiales URP, el Animator y el
    /// prefab con IA, NavMeshAgent y la animación de muerte en primera persona.
    /// Turn of Blood → Monstruos → Importar monstruos V005.
    /// </summary>
    public static class TOBMonsterImport
    {
        private const string Root = "Assets/TurnOfBlood/Monsters";

        private sealed class Cfg
        {
            public string name, tex, prefix;
            public string albedo, normal, metal, ao;
            public float walk, run, walkClip, runClip, hit, atkDur, alert, sight;
            public TOBKillRig.Kind kind; public float grab, burst, snap, release;
            public (float t, string c, float v, bool m)[] cues;
        }

        private static readonly Cfg[] All =
        {
            new Cfg { name = "Mousntro1", tex = "Models/Mousntro1/Textures/", prefix = "M1",
                albedo = "T_Mousntro1_V004_Albedo.png", normal = "T_Mousntro1_V004_Normal.png", metal = "T_Mousntro1_V004_URP_MetallicSmoothness.png", ao = "T_Mousntro1_V004_AO.png",
                walk = 0.95f, run = 3.0f, walkClip = 0.95f, runClip = 3.8f, hit = 0.63f, atkDur = 1.3f, alert = 1.2f, sight = 20f,
                kind = TOBKillRig.Kind.Crush, grab = 0.84f, burst = 3.34f, snap = 3.34f, release = 3.34f,
                cues = new[] { (0.84f, "Kill_Agarre", 1f, false), (0.90f, "Mateo_Golpe", 1f, false), (2.04f, "Mateo_Grito_Corto", 1f, false), (2.55f, "Kill_Crujido_Craneo", 1f, false),
                               (3.34f, "Kill_Explosion_Sangre", 1f, false), (3.50f, "M1_Kill_Rugido", 1f, true), (3.90f, "Kill_Cuerpo_Cae", 0.9f, false) } },
            new Cfg { name = "Mousntro2", tex = "Models/Mousntro2/Textures/", prefix = "M2",
                albedo = "T_mousntro2_V004_Albedo.png", normal = "T_mousntro2_V004_Normal.png", metal = "T_mousntro2_V004_MetallicSmoothness.png", ao = "T_mousntro2_V004_AO.png",
                walk = 0.6f, run = 2.7f, walkClip = 0.6f, runClip = 3.0f, hit = 0.68f, atkDur = 1.4f, alert = 1.2f, sight = 28f,
                kind = TOBKillRig.Kind.Split, grab = 0.95f, burst = 2.55f, snap = 3.0f, release = 3.3f,
                cues = new[] { (0.95f, "Kill_Atraviesa", 1f, false), (1.00f, "Mateo_Grito_Largo", 1f, false), (2.25f, "Kill_Huesos", 0.9f, false), (2.30f, "Kill_Desgarro", 1f, false),
                               (2.55f, "Kill_Explosion_Sangre", 0.8f, false), (3.00f, "Kill_Tripas", 0.9f, false), (3.40f, "M2_Kill_Rugido", 1f, true),
                               (3.70f, "Kill_Cuerpo_Cae", 0.9f, false), (3.92f, "Kill_Cuerpo_Cae", 0.8f, false) } },
        };

        [MenuItem("Turn of Blood/Monstruos/Importar monstruos V005")]
        public static void Run()
        {
            var log = new StringBuilder();
            foreach (var c in All) ImportOne(c, log);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            File.WriteAllText("Logs/MonsterImport.txt", log.ToString());
            Debug.Log("[TOBMonsterImport] hecho\n" + log);
        }

        // ------------------------------------------------------------------ materiales
        private static Material Lit(string path, Color col, float smooth, float metal = 0f, Texture2D albedo = null, Texture2D normal = null, Texture2D ms = null, Texture2D ao = null)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", col); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            if (albedo) m.SetTexture("_BaseMap", albedo);
            if (normal) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            if (ms) { m.SetTexture("_MetallicGlossMap", ms); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); }
            if (ao) { m.SetTexture("_OcclusionMap", ao); m.EnableKeyword("_OCCLUSIONMAP"); }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Texture2D Tex(string path, bool normal, bool srgb)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            if (ti != null)
            {
                bool dirty = false;
                var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != want) { ti.textureType = want; dirty = true; }
                if (!normal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material MaterialFor(string matName, Cfg c, Dictionary<string, Material> shared)
        {
            string n = matName.ToLowerInvariant();
            if (n.Contains("blood")) return shared["blood"];
            if (n.Contains("bone")) return shared["bone"];
            if (n.Contains("brain")) return shared["brain"];
            if (n.Contains("organ")) return shared["organ"];
            if (n.Contains("gut")) return shared["gut"];
            if (n.Contains("flesh")) return shared["flesh"];
            if (n.Contains("v004") || n.Contains("mousntro")) return shared["body_" + c.name];
            return null;
        }

        private static Dictionary<string, Material> Materials(Cfg c)
        {
            string md = Root + "/Materials/";
            Directory.CreateDirectory(md);
            var d = new Dictionary<string, Material>
            {
                ["blood"] = Lit(md + "M_Gore_Blood.mat", new Color(0.20f, 0f, 0.008f), 0.93f),
                ["bone"] = Lit(md + "M_Gore_Bone.mat", new Color(0.72f, 0.64f, 0.50f), 0.35f),
                ["brain"] = Lit(md + "M_Gore_Brain.mat", new Color(0.68f, 0.34f, 0.38f), 0.7f),
                ["organ"] = Lit(md + "M_Gore_Organ.mat", new Color(0.32f, 0.04f, 0.06f), 0.65f),
                ["gut"] = Lit(md + "M_Gore_Gut.mat", new Color(0.66f, 0.32f, 0.35f), 0.72f),
                ["flesh"] = Lit(md + "M_Gore_Flesh.mat", new Color(0.44f, 0.05f, 0.06f), 0.55f),
            };
            string tp = Root + "/" + c.tex;
            d["body_" + c.name] = Lit(md + "M_" + c.name + "_Body.mat", Color.white, 1f, 0f,
                Tex(tp + c.albedo, false, true), Tex(tp + c.normal, true, false), Tex(tp + c.metal, false, false), Tex(tp + c.ao, false, false));
            return d;
        }

        // ------------------------------------------------------------------ importación
        private static void ImportOne(Cfg c, StringBuilder log)
        {
            string fbx = $"{Root}/Models/{c.name}/{c.name}.fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            if (imp == null) { log.AppendLine("FALTA " + fbx); return; }
            imp.importCameras = false; imp.importLights = false; imp.importConstraints = false; imp.importVisibility = false;
            imp.animationType = ModelImporterAnimationType.Generic; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true; imp.animationCompression = ModelImporterAnimationCompression.Off;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            imp.optimizeGameObjects = false; imp.isReadable = false; imp.importBlendShapes = true;
            imp.SaveAndReimport();

            // ---- clips: nos quedamos con Walk / Run / Attack / Kill y creamos Idle y Alert a partir del ataque ----
            var defs = imp.defaultClipAnimations;
            log.AppendLine($"== {c.name}: tomas = " + string.Join(" | ", defs.Select(d => $"{d.name}[{d.firstFrame}-{d.lastFrame}]")));
            var list = new List<ModelImporterClipAnimation>();
            ModelImporterClipAnimation atk = null;
            foreach (var d in defs)
            {
                string n = d.name;
                string key = n.EndsWith("Walk") ? "Walk" : n.EndsWith("Run") ? "Run" : n.EndsWith("Attack") ? "Attack" : n.EndsWith("Kill") ? "Kill" : null;
                if (key == null) continue;
                var cl = d; cl.name = key;
                cl.loopTime = key == "Walk" || key == "Run"; cl.loopPose = cl.loopTime;
                cl.lockRootRotation = false; cl.lockRootHeightY = false; cl.lockRootPositionXZ = false;
                if (cl.loopTime)
                    cl.events = new[] { new AnimationEvent { functionName = "Footstep", time = 0.03f }, new AnimationEvent { functionName = "Footstep", time = 0.53f } };
                list.Add(cl);
                if (key == "Attack") atk = cl;
            }
            if (atk != null)
            {
                // ModelImporterClipAnimation es una clase: cada clip nuevo parte de una copia nueva de la toma del ataque
                var idle = imp.defaultClipAnimations.First(d => d.name.EndsWith("Attack"));
                idle.name = "Idle"; idle.lastFrame = idle.firstFrame + 1f; idle.loopTime = true; idle.loopPose = true; idle.events = new AnimationEvent[0];
                var alert = imp.defaultClipAnimations.First(d => d.name.EndsWith("Attack"));
                alert.name = "Alert"; alert.lastFrame = alert.firstFrame + 14f; alert.loopTime = false; alert.loopPose = false; alert.events = new AnimationEvent[0];
                list.Add(idle); list.Add(alert);
            }
            imp.clipAnimations = list.ToArray();
            imp.SaveAndReimport();

            // ---- materiales ----
            var shared = Materials(c);
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().ToArray())
            {
                var mine = MaterialFor(m.name, c, shared);
                log.AppendLine($"   material '{m.name}' -> {(mine ? mine.name : "(sin cambio)")}");
                if (mine) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), mine);
            }
            imp.SaveAndReimport();

            var all = AssetDatabase.LoadAllAssetsAtPath(fbx);
            var clips = all.OfType<AnimationClip>().Where(a => !a.name.StartsWith("__preview")).ToDictionary(a => a.name, a => a, System.StringComparer.Ordinal);
            log.AppendLine("   clips: " + string.Join(", ", clips.Select(k => $"{k.Key}={k.Value.length:F2}s")));

            // ---- Animator ----
            Directory.CreateDirectory(Root + "/Animation");
            string cpath = $"{Root}/Animation/{c.name}.controller";
            AssetDatabase.DeleteAsset(cpath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(cpath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in new[] { "Idle", "Walk", "Run", "Alert", "Attack", "Kill" })
            {
                var s = sm.AddState(st);
                if (clips.TryGetValue(st, out var cl)) s.motion = cl;
                s.writeDefaultValues = true;
                if (st == "Idle") sm.defaultState = s;
            }

            // ---- prefab ----
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var root = new GameObject(c.name);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.name = "Modelo"; inst.transform.SetParent(root.transform, false);
            var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            { var anim0 = inst.GetComponentInChildren<Animator>(); (anim0 ? anim0.gameObject : inst).AddComponent<TOBMonsterAnimRelay>(); }
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                if (smr.name.Contains("Gore") || smr.name.Contains("Blood")) smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.45f; agent.height = 1.9f; agent.baseOffset = 0f; agent.speed = c.walk; agent.acceleration = 12f; agent.angularSpeed = 300f;
            var col = root.AddComponent<CapsuleCollider>(); col.radius = 0.38f; col.height = 1.9f; col.center = new Vector3(0f, 0.95f, 0f);
            var ai = root.AddComponent<TOBMonsterAI>();
            ai.walkSpeed = c.walk; ai.runSpeed = c.run; ai.walkClipSpeed = c.walkClip; ai.runClipSpeed = c.runClip;
            ai.attackHitTime = c.hit; ai.attackDuration = c.atkDur; ai.alertDuration = c.alert; ai.sightRange = c.sight; ai.attackRange = 2.2f;
            ai.soundPrefix = c.prefix; ai.animator = anim; ai.wanderRadius = 60f;

            Transform F(string n) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            var head = F("DEF-Head");
            ai.eyes = head ? head : root.transform; ai.killLookAt = ai.eyes;
            var rig = root.AddComponent<TOBKillRig>();
            rig.kind = c.kind; rig.killState = "Kill"; rig.lookAt = head;
            rig.victimHead = F("DEF-VictimHead"); rig.victimBody = F("DEF-VictimBody"); rig.victimUpper = F("DEF-VictimUpper"); rig.victimLower = F("DEF-VictimLower");
            rig.clipLength = clips.TryGetValue("Kill", out var kc) ? kc.length : 6f;
            rig.grabTime = c.grab; rig.burstTime = c.burst; rig.snapTime = c.snap; rig.releaseTime = c.release;
            rig.cues = c.cues.Select(q => new TOBKillRig.Cue { time = q.t, clip = q.c, volume = q.v, atMonster = q.m }).OrderBy(q => q.time).ToArray();
            ai.killRig = rig;
            log.AppendLine($"   anclas: head={(rig.victimHead ? "ok" : "FALTA")} body={(rig.victimBody ? "ok" : "-")} upper={(rig.victimUpper ? "ok" : "-")} lower={(rig.victimLower ? "ok" : "-")} cabeza={(head ? "ok" : "FALTA")} killLen={rig.clipLength:F2}");

            Directory.CreateDirectory(Root + "/Prefabs");
            string ppath = $"{Root}/Prefabs/{c.name}.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, ppath);
            Object.DestroyImmediate(root);
            log.AppendLine("   prefab " + ppath);
        }
    }
}
