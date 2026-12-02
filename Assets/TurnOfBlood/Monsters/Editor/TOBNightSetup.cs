using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Coloca en la escena los postes de ronda (TOB_Rondas/TOB_Ronda_*): un poste con una placa y un piloto rojo/verde.
    /// Cada punto tiene varias posiciones candidatas; se elige la primera que cae en el NavMesh y se alcanza a pie desde la garita.
    /// El director de la noche (TOBNight) activa los que toquen cada noche.
    /// </summary>
    public static class TOBNightSetup
    {
        private const string ScenePath = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const float P0 = 0f, P1 = 3.67f, P2 = 7.27f, P3 = 10.87f, B1 = -3.6f;

        private struct Spot { public string key; public Vector3[] candidates; public Spot(string k, params Vector3[] c) { key = k; candidates = c; } }

        private static Spot[] Spots()
        {
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
            return new[]
            {
                new Spot("porton", V(-14f, 0f, 50f), V(-18f, 0f, 46f), V(-12f, 0f, 40f), V(-25f, 0f, 36f)),
                new Spot("plaza", V(-25f, 0f, 12f), V(-30f, 0f, 14f), V(-20f, 0f, 14f), V(-25f, 0f, 20f)),
                new Spot("ambulancias", V(-45f, 0f, 10f), V(-5f, 0f, 10f), V(-48f, 0f, 16f), V(-2f, 0f, 16f)),
                new Spot("bosque1", V(-70f, 0f, 14f), V(-65f, 0f, 24f), V(-75f, 0f, 0f), V(60f, 0f, 10f)),
                new Spot("bosque2", V(-25f, 0f, -75f), V(-25f, 0f, -70f), V(-60f, 0f, -60f), V(10f, 0f, -60f), V(-100f, 0f, -20f)),
                new Spot("recepcion", V(-31f, P0, -6f), V(-19f, P0, -6f), V(-25f, P0, -14f)),
                new Spot("pb_este", V(-8f, P0, -10f), V(-12f, P0, -10f), V(-8f, P0, -26f)),
                new Spot("p1_descanso", V(-25f, P1, -14f), V(-25f, P1, -20f), V(-25f, P1, -8f)),
                new Spot("p1_este", V(-8f, P1, -10f), V(-12f, P1, -10f), V(-8f, P1, -26f)),
                new Spot("p2_descanso", V(-25f, P2, -20f), V(-25f, P2, -14f), V(-25f, P2, -8f)),
                new Spot("p3_descanso", V(-25f, P3, -20f), V(-25f, P3, -14f), V(-25f, P3, -8f)),
                new Spot("sotano", V(-25f, B1, -10f), V(-25f, B1, -16f), V(-25f, B1, -22f)),
            };
        }

        [MenuItem("Turn of Blood/Noches/Colocar postes de ronda")]
        public static void Run()
        {
            var log = new StringBuilder();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var old = GameObject.Find("TOB_Rondas");
            if (old) Object.DestroyImmediate(old);
            var root = new GameObject("TOB_Rondas").transform;
            var mateo = Object.FindFirstObjectByType<MateoPlayerController>();
            Vector3 from = mateo ? mateo.transform.position : new Vector3(-25f, 0f, -4f);
            if (NavMesh.SamplePosition(from, out NavMeshHit fh, 8f, NavMesh.AllAreas)) from = fh.position;
            var steel = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.16f, 0.17f, 0.18f) };
            var plate = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.55f, 0.52f, 0.42f) };
            AssetDatabase.CreateFolder("Assets/TurnOfBlood", "Generated");
            AssetDatabase.CreateAsset(steel, "Assets/TurnOfBlood/Generated/TOB_RondaAcero.mat");
            AssetDatabase.CreateAsset(plate, "Assets/TurnOfBlood/Generated/TOB_RondaPlaca.mat");
            MakeRainMaterial();
            MakeBeaconMaterial();
            int placed = 0;
            foreach (var s in Spots())
            {
                Vector3? pos = null;
                foreach (var c in s.candidates)
                {
                    if (!NavMesh.SamplePosition(c, out NavMeshHit h, 4f, NavMesh.AllAreas)) continue;
                    if (Mathf.Abs(h.position.y - c.y) > 1.2f) continue;
                    var path = new NavMeshPath();
                    if (!NavMesh.CalculatePath(from, h.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    pos = h.position; break;
                }
                if (pos == null) { log.AppendLine("SIN POSICIÓN alcanzable para " + s.key); continue; }
                Build(root, s.key, pos.Value, steel, plate);
                log.AppendLine($"{s.key}: {pos.Value:F1}");
                placed++;
            }
            log.AppendLine($"Postes colocados: {placed} de {Spots().Length}");
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/NightSetup.txt", log.ToString());
            Debug.Log("[TOBNightSetup]\n" + log);
        }


        /// <summary>Material de las gotas de lluvia (translúcido, sin luz): Resources/TOB_Lluvia.mat.</summary>
        private static void MakeRainMaterial()
        {
            const string dir = "Assets/TurnOfBlood/Gameplay/Resources";
            Directory.CreateDirectory(dir);
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(0.8f, 0.88f, 0.98f, 0.55f));
            AssetDatabase.CreateAsset(m, dir + "/TOB_Lluvia.mat");
        }

        /// <summary>Material de la baliza roja que marca la ronda activa (aditivo, sin luz): Resources/TOB_Baliza.mat.</summary>
        private static void MakeBeaconMaterial()
        {
            const string dir = "Assets/TurnOfBlood/Gameplay/Resources";
            Directory.CreateDirectory(dir);
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f); m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAMODULATE_ON"); m.renderQueue = 3000;
            m.SetColor("_BaseColor", new Color(1f, 0.12f, 0.06f, 0.32f));
            AssetDatabase.CreateAsset(m, dir + "/TOB_Baliza.mat");
        }

        private static void Build(Transform root, string key, Vector3 pos, Material steel, Material plate)
        {
            var go = new GameObject("TOB_Ronda_" + key); go.transform.SetParent(root, false); go.transform.position = pos;
            Part(go.transform, "Poste", PrimitiveType.Cylinder, new Vector3(0f, 0.55f, 0f), new Vector3(0.09f, 0.55f, 0.09f), steel, true);
            Part(go.transform, "Base", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(0.34f, 0.03f, 0.34f), steel, false);
            var box = Part(go.transform, "Placa", PrimitiveType.Cube, new Vector3(0f, 1.18f, 0f), new Vector3(0.34f, 0.26f, 0.07f), plate, true);
            var led = Part(go.transform, "Luz", PrimitiveType.Sphere, new Vector3(0f, 1.18f, 0.05f), Vector3.one * 0.075f, null, false);
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); m.EnableKeyword("_EMISSION"); m.color = new Color(0.07f, 0.07f, 0.07f);
            led.GetComponent<Renderer>().sharedMaterial = m;
            AssetDatabase.CreateAsset(m, $"Assets/TurnOfBlood/Generated/TOB_RondaLed_{key}.mat");
            // el aviso mira hacia el centro del hospital para que la placa se vea al llegar
            var c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 0.6f, 0f); c.size = new Vector3(0.5f, 1.3f, 0.5f);
            go.AddComponent<TOBInteractable>();
        }

        private static GameObject Part(Transform parent, string name, PrimitiveType t, Vector3 lp, Vector3 ls, Material mat, bool collide)
        {
            var g = GameObject.CreatePrimitive(t); g.name = name; g.transform.SetParent(parent, false);
            g.transform.localPosition = lp; g.transform.localScale = ls;
            if (mat) g.GetComponent<Renderer>().sharedMaterial = mat;
            var col = g.GetComponent<Collider>(); if (col) Object.DestroyImmediate(col);
            return g;
        }
    }
}
