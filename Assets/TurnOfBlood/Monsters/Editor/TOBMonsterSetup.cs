using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Crea las escenas de prueba de monstruos con un monstruo PROVISIONAL (cápsula) para validar la IA, la muerte y las
    /// apariciones. Cuando lleguen los modelos reales se sustituye la cápsula por el prefab del monstruo.
    /// Turn of Blood → Monstruos → Crear escenas de prueba.
    /// </summary>
    public static class TOBMonsterSetup
    {
        public const string HunterScene = "Assets/TurnOfBlood/Scenes/Test_Monstruo_IA.unity";
        public const string ApparitionScene = "Assets/TurnOfBlood/Scenes/Test_Monstruo_Aparicion.unity";
        private const string PlayerPrefab = "Assets/TurnOfBlood/Characters/Mateo/Prefabs/Mateo_Jugador.prefab";
        private const string MatPath = "Assets/TurnOfBlood/Monsters/Materials/M_Test_Monstruo.mat";
        private const string MatPathFloor = "Assets/TurnOfBlood/Monsters/Materials/M_Test_Suelo.mat";

        [MenuItem("Turn of Blood/Monstruos/Crear escenas de prueba")]
        public static void BuildAll()
        {
            Directory.CreateDirectory("Assets/TurnOfBlood/Monsters/Materials");
            BuildHunter();
            BuildApparition();
            AssetDatabase.SaveAssets();
            Debug.Log("[TOBMonsterSetup] escenas de prueba creadas");
        }

        private static Material Mat(string path, Color c)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.color = c; EditorUtility.SetDirty(m);
            return m;
        }

        private static void Room(Material floorMat)
        {
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Suelo"; floor.transform.localScale = new Vector3(6f, 1f, 6f);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            Box("Muro_N", new Vector3(0f, 1.5f, 30f), new Vector3(60f, 3f, 0.3f), floorMat);
            Box("Muro_S", new Vector3(0f, 1.5f, -30f), new Vector3(60f, 3f, 0.3f), floorMat);
            Box("Muro_E", new Vector3(30f, 1.5f, 0f), new Vector3(0.3f, 3f, 60f), floorMat);
            Box("Muro_O", new Vector3(-30f, 1.5f, 0f), new Vector3(0.3f, 3f, 60f), floorMat);
        }

        private static GameObject Box(string n, Vector3 pos, Vector3 size, Material m)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = n; b.transform.position = pos; b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = m;
            return b;
        }

        private static void Base(out Material monsterMat, out Material floorMat)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) Object.DestroyImmediate(c.gameObject);
            Light sun = Object.FindFirstObjectByType<Light>();
            if (sun) { sun.intensity = 0.35f; sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f); }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.23f, 0.26f);
            floorMat = Mat(MatPathFloor, new Color(0.3f, 0.31f, 0.34f));
            monsterMat = Mat(MatPath, new Color(0.75f, 0.72f, 0.68f));
            Room(floorMat);
        }

        private static GameObject Player(Vector3 pos)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
            var p = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            p.transform.position = pos;
            return p;
        }

        /// <summary>Monstruo provisional: cápsula de 1,9 m con la IA y un NavMeshAgent. Reutilizable para el prefab real.</summary>
        public static GameObject PlaceholderMonster(string name, Vector3 pos, Material mat, bool withAI)
        {
            var root = new GameObject(name);
            root.transform.position = pos;
            var vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            vis.name = "Visual"; vis.transform.SetParent(root.transform, false);
            vis.transform.localPosition = new Vector3(0f, 0.95f, 0f); vis.transform.localScale = new Vector3(0.7f, 0.95f, 0.7f);
            Object.DestroyImmediate(vis.GetComponent<Collider>());
            vis.GetComponent<Renderer>().sharedMaterial = mat;
            var eyes = new GameObject("Ojos").transform; eyes.SetParent(root.transform, false); eyes.localPosition = new Vector3(0f, 1.7f, 0.2f);
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.45f; agent.height = 1.9f; agent.baseOffset = 0f;
            if (withAI)
            {
                var ai = root.AddComponent<TOBMonsterAI>();
                ai.eyes = eyes; ai.killLookAt = eyes;
            }
            return root;
        }

        private static void BuildHunter()
        {
            Base(out Material mm, out Material fm);
            // muro largo que corta la línea de visión (para probar que no ve a través de paredes)
            Box("Muro_Vision", new Vector3(0f, 1.5f, 0f), new Vector3(24f, 3f, 0.3f), fm);
            Player(new Vector3(0f, 0.05f, -12f));
            var m = PlaceholderMonster("Monstruo_Provisional", new Vector3(0f, 0f, 14f), mm, true);
            var pts = new Transform[2];
            for (int i = 0; i < 2; i++) { var t = new GameObject("Patrulla_" + i).transform; t.position = new Vector3(i == 0 ? -10f : 10f, 0f, 14f); pts[i] = t; }
            m.GetComponent<TOBMonsterAI>().patrolPoints = pts;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), HunterScene);
        }

        private static void BuildApparition()
        {
            Base(out Material mm, out Material fm);
            Player(new Vector3(0f, 0.05f, -12f));
            var m = PlaceholderMonster("Aparicion_Provisional", new Vector3(-6f, 0f, -4f), mm, false);
            Object.DestroyImmediate(m.GetComponent<NavMeshAgent>());
            var ap = m.AddComponent<TOBApparition>();
            ap.visual = m.transform.Find("Visual").gameObject;
            var pts = new Transform[3];
            Vector3[] p = { new Vector3(-6f, 0f, -4f), new Vector3(-6f, 0f, 0f), new Vector3(-6f, 0f, 5f) };
            for (int i = 0; i < 3; i++) { var t = new GameObject("Camino_" + i).transform; t.position = p[i]; pts[i] = t; }
            ap.path = pts; ap.walkSpeed = 1.6f; ap.cooldown = 3f; ap.lookVanishSeconds = 30f;
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), ApparitionScene);
        }
    }
}
