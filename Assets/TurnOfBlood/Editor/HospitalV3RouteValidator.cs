using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TurnOfBlood.Editor
{
    /// <summary>Editor-only smoke test for the generated V3 walking route.</summary>
    public static class HospitalV3RouteValidator
    {
        [MenuItem("Tools/Turn Of Blood/Validar ruta Hospital V3", false, 23)]
        public static void ValidateActiveScene()
        {
            GameObject markerRoot = GameObject.Find("V3_RouteMarkers");
            if (markerRoot == null)
            {
                Debug.LogError("[TOB V3] No se encontraron marcadores de ruta en la escena activa.");
                return;
            }

            Physics.SyncTransforms();
            int tested = 0;
            int missingGround = 0;
            int blocked = 0;
            foreach (Transform marker in markerRoot.GetComponentsInChildren<Transform>(true))
            {
                if (marker == markerRoot.transform) continue;
                tested++;
                Vector3 foot = marker.position;
                if (!Physics.Raycast(foot + Vector3.up * 1.2f, Vector3.down, out RaycastHit ground, 1.5f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    missingGround++;
                    Debug.LogError("[TOB V3] Ruta sin suelo: " + marker.name, marker.gameObject);
                    continue;
                }

                // Matches Mateo's controller dimensions with a 4 cm floor tolerance.
                // Markers are design references.  Use the actual collider surface, not the
                // nominal slab elevation, so a 24 cm slab does not produce a false collision.
                Vector3 testedFoot = ground.point + Vector3.up * 0.02f;
                Vector3 bottom = testedFoot + Vector3.up * 0.34f;
                Vector3 top = testedFoot + Vector3.up * 1.46f;
                Collider[] overlaps = Physics.OverlapCapsule(bottom, top, 0.30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                string names = string.Empty;
                int realBlockers = 0;
                for (int i = 0; i < overlaps.Length; i++)
                {
                    // The next tread is intentionally within the capsule's forward footprint.
                    // It is traversable when its top is below Mateo's 0.30m step offset.
                    bool traversableTread = overlaps[i].name.StartsWith("Peldano fisico") &&
                                           overlaps[i].bounds.max.y <= testedFoot.y + 0.30f;
                    if (traversableTread) continue;
                    realBlockers++;
                    names += (names.Length == 0 ? string.Empty : ", ") + overlaps[i].name;
                }
                if (realBlockers > 0)
                {
                    blocked++;
                    Debug.LogError("[TOB V3] Capsula bloqueada en: " + marker.name + " por " + names, marker.gameObject);
                }
            }

            string message = "[TOB V3] Validacion de " + SceneManager.GetActiveScene().name + ": " + tested +
                             " puntos, " + missingGround + " sin suelo, " + blocked + " bloqueados.";
            if (missingGround == 0 && blocked == 0) Debug.Log(message);
            else Debug.LogError(message);
        }
    }
}
