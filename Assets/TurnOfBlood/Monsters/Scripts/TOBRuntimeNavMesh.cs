using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace TurnOfBlood
{
    /// <summary>
    /// Si la escena no trae NavMesh, lo construye al empezar a partir de los colliders (así los monstruos pueden caminar
    /// por el hospital sin tener que hornearlo a mano). Cuando el hospital tenga su NavMesh horneado en el editor, este
    /// componente no hace nada. Se añade solo en escenas con TOBMonsterAI.
    /// </summary>
    public sealed class TOBRuntimeNavMesh : MonoBehaviour
    {
        public float maxExtent = 220f;
        public LayerMask layers = ~0;
        public float buildSeconds { get; private set; }
        public bool Built { get; private set; }

        private NavMeshDataInstance instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => TryCreate();
            TryCreate();
        }

        private static void TryCreate()
        {
            if (FindFirstObjectByType<TOBRuntimeNavMesh>() || !FindFirstObjectByType<TOBMonsterAI>()) return;
            new GameObject("TOB_NavMesh_Runtime").AddComponent<TOBRuntimeNavMesh>();
        }

        private void Start()
        {
            if (NavMesh.CalculateTriangulation().vertices.Length > 0) { Built = true; return; }   // ya hay NavMesh
            float t0 = Time.realtimeSinceStartup;
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            foreach (var p in FindObjectsByType<MateoPlayerController>(FindObjectsSortMode.None))
                markups.Add(new NavMeshBuildMarkup { root = p.transform, ignoreFromBuild = true });
            foreach (var m in FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None))
                markups.Add(new NavMeshBuildMarkup { root = m.transform, ignoreFromBuild = true });

            Bounds b = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
            foreach (var c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
            {
                if (c.isTrigger || !c.enabled) continue;
                if (first) { b = c.bounds; first = false; } else b.Encapsulate(c.bounds);
            }
            if (first) return;
            Vector3 size = Vector3.Min(b.size + Vector3.one * 4f, new Vector3(maxExtent * 2f, 60f, maxExtent * 2f));
            Bounds area = new Bounds(b.center, size);
            NavMeshBuilder.CollectSources(area, layers, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByID(0), sources, area, Vector3.zero, Quaternion.identity);
            if (data == null) return;
            instance = NavMesh.AddNavMeshData(data);
            buildSeconds = Time.realtimeSinceStartup - t0;
            Built = true;
            Debug.Log($"[TOBRuntimeNavMesh] NavMesh construido en {buildSeconds:F1} s ({sources.Count} fuentes, área {area.size.x:F0}×{area.size.z:F0} m)");
        }

        private void OnDestroy() { if (instance.valid) NavMesh.RemoveNavMeshData(instance); }
    }
}
