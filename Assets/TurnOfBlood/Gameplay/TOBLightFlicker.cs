using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>Luz que se estabiliza casi siempre y de vez en cuando parpadea en ráfagas (fluorescente enfermo).</summary>
    [RequireComponent(typeof(Light))]
    public sealed class TOBLightFlicker : MonoBehaviour
    {
        public float baseIntensity = -1f;
        public Vector2 gapRange = new Vector2(3f, 14f);
        public Vector2 burstRange = new Vector2(0.3f, 1.4f);
        public float depth = 0.9f;

        private Light l; private float next, burstEnd, seed;

        private void Awake() { l = GetComponent<Light>(); if (baseIntensity < 0f) baseIntensity = l.intensity; seed = Random.value * 100f; next = Time.time + Random.Range(0f, gapRange.y); }

        private void Update()
        {
            if (Time.time >= next) { burstEnd = Time.time + Random.Range(burstRange.x, burstRange.y); next = burstEnd + Random.Range(gapRange.x, gapRange.y); }
            if (Time.time < burstEnd)
            {
                float n = Mathf.PerlinNoise(Time.time * 28f, seed);
                l.intensity = baseIntensity * (n > 0.45f ? Mathf.Lerp(0.35f, 1.1f, n) : 1f - depth);
            }
            else l.intensity = baseIntensity;
        }
    }
}
