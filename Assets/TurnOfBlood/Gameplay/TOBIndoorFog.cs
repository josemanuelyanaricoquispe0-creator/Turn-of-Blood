using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>Niebla densa y polvo solo dentro del hospital: al entrar sube la densidad de la niebla; fuera vuelve la de la noche.</summary>
    public sealed class TOBIndoorFog : MonoBehaviour
    {
        public Vector3 min = new Vector3(-50f, -6f, -36f), max = new Vector3(0.6f, 15f, 0.8f);
        public float insideDensity = 0.068f;
        public Color insideColor = new Color(0.006f, 0.008f, 0.009f);
        private float outDensity; private Color outColor; private float k;
        private Transform cam;

        private void Start() { outDensity = RenderSettings.fogDensity; outColor = RenderSettings.fogColor; RenderSettings.fog = true; }

        private void Update()
        {
            if (!cam) { var p = FindFirstObjectByType<MateoPlayerController>(); if (p && p.PlayerCamera) cam = p.PlayerCamera.transform; else if (Camera.main) cam = Camera.main.transform; else return; }
            Vector3 c = cam.position;
            bool inside = c.x > min.x && c.x < max.x && c.y > min.y && c.y < max.y && c.z > min.z && c.z < max.z;
            k = Mathf.MoveTowards(k, inside ? 1f : 0f, Time.deltaTime * 0.8f);
            RenderSettings.fogDensity = Mathf.Lerp(outDensity, insideDensity, k);
            RenderSettings.fogColor = Color.Lerp(outColor, insideColor, k);
        }

        private void OnDisable() { RenderSettings.fogDensity = outDensity; RenderSettings.fogColor = outColor; }
    }
}
