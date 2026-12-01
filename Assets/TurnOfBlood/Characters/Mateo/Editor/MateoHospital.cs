using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>
    /// Crea una COPIA de la escena del hospital V013 con Mateo (prefab Mateo_Jugador) como jugador.
    /// La escena original TOB_Hospital_Prueba_V013 no se modifica.
    /// Menu: Turn of Blood/Mateo/Poner Mateo en Hospital V013
    /// </summary>
    public static class MateoHospital
    {
        /// <summary>Capturas del exterior nocturno de la escena con Mateo (Logs/Noche_*.png).</summary>
        public static void RenderExterior()
        {
            EditorSceneManager.OpenScene(Dst, OpenSceneMode.Single);
            var go = new GameObject("PreviewCam");
            Camera cam = go.AddComponent<Camera>();
            go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
            cam.fieldOfView = 70f; cam.farClipPlane = 900f; cam.clearFlags = CameraClearFlags.Skybox;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            string outDir = System.IO.Path.Combine(Application.dataPath, "..", "Logs");
            var shots = new (string, Vector3, Vector3)[]
            {
                ("Noche_calle_ciudad", new Vector3(-25f, 1.7f, 14f), new Vector3(-8f, 0f, 0f)),
                ("Noche_hacia_hospital", new Vector3(-25f, 1.7f, 22f), new Vector3(-6f, 180f, 0f)),
                ("Noche_cielo_luna", new Vector3(-25f, 1.7f, 14f), new Vector3(-30f, 145f, 0f)),
                ("Noche_vista_alta", new Vector3(-25f, 14f, 40f), new Vector3(8f, 20f, 0f)),
            };
            cam.Render();
            foreach (var (name, pos, euler) in shots)
            {
                cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
                cam.Render(); cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(outDir, name + ".png"), tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            Debug.Log("[MateoHospital] capturas del exterior nocturno en Logs/");
        }

        private const string Src = "Assets/TOB_Blender_V013/Scenes/TOB_Hospital_Prueba_V013.unity";
        public const string Dst = "Assets/TurnOfBlood/Scenes/TOB_Hospital_V013_Mateo.unity";
        private const string Prefab = "Assets/TurnOfBlood/Characters/Mateo/Prefabs/Mateo_Jugador.prefab";

        [MenuItem("Turn of Blood/Mateo/Poner Mateo en Hospital V013")]
        public static void PlaceInHospital()
        {
            var log = new StringBuilder("[MateoHospital]\n");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Dst) != null) AssetDatabase.DeleteAsset(Dst);
            if (!AssetDatabase.CopyAsset(Src, Dst)) { Debug.LogError("[MateoHospital] No se pudo copiar " + Src); return; }
            var scene = EditorSceneManager.OpenScene(Dst, OpenSceneMode.Single);

            // jugador anterior: se desactiva (queda en la escena por si se quiere volver)
            GameObject old = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
                .Select(t => t.gameObject).FirstOrDefault(g => g.name == "Mateo_Prueba_V013");
            Vector3 pos = new Vector3(-25f, 0.04f, -4f);
            float yaw = 180f;
            if (old != null)
            {
                pos = old.transform.position;
                yaw = old.transform.eulerAngles.y;
                old.SetActive(false);
                log.AppendLine($"Jugador anterior desactivado: {old.name} en {pos}, giro {yaw:F0}");
            }

            // otras camaras/oyentes activos (para que la camara de Mateo sea la principal)
            foreach (Camera c in Object.FindObjectsByType<Camera>())
                if (c.gameObject.activeInHierarchy) { c.gameObject.tag = "Untagged"; c.enabled = false; log.AppendLine("Camara desactivada: " + c.name); }
            foreach (AudioListener a in Object.FindObjectsByType<AudioListener>())
                if (a.gameObject.activeInHierarchy) a.enabled = false;

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            var mateo = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            mateo.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Camera cam = mateo.GetComponentInChildren<Camera>(true);
            log.AppendLine($"Mateo colocado en {pos}, giro {yaw:F0}");

            // el sistema del mapa (visibilidad por distancia, luces cercanas, teletransporte F1-F6) sigue a Mateo
            var runtime = Object.FindAnyObjectByType<TurnOfBlood.V013.TOBMapRuntimeV013>();
            if (runtime != null)
            {
                var so = new SerializedObject(runtime);
                so.FindProperty("player").objectReferenceValue = mateo.transform;
                so.FindProperty("playerCamera").objectReferenceValue = cam;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine("TOBMapRuntimeV013 ahora sigue a Mateo (player y playerCamera)");
            }
            else log.AppendLine("Aviso: no se encontro TOBMapRuntimeV013 en la escena");

            log.Append(TOBNocheExterior.Apply());   // ambiente nocturno exterior (cielo, luna, ventanas, farolas)
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("Escena guardada: " + Dst);
            Debug.Log(log.ToString());
        }
    }
}
