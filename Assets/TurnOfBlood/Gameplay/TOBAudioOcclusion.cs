using System.Linq;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Oclusión sencilla: si hay paredes o puertas cerradas entre el oído del jugador y esta fuente, el sonido llega más bajo y apagado
    /// (filtro paso-bajo). Una puerta abierta no tapa. Lee Factor (1 = limpio … 0,5 = muy tapado) quien reproduce el sonido.
    /// </summary>
    public sealed class TOBAudioOcclusion : MonoBehaviour
    {
        public float Factor { get; private set; } = 1f;
        public float heightOffset = 1.4f;
        private AudioLowPassFilter lp;
        private Transform listener;
        private float k, target, nextCheck;

        private void Awake()
        {
            lp = GetComponent<AudioLowPassFilter>(); if (!lp) lp = gameObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = 22000f;
        }

        private void Update()
        {
            if (!listener)
            {
                var l = FindFirstObjectByType<AudioListener>(); if (!l) return; listener = l.transform;
            }
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.12f;
                Vector3 a = listener.position, b = transform.position + Vector3.up * heightOffset;
                Vector3 d = b - a; float dist = d.magnitude; float blocks = 0f;
                if (dist > 1.5f)
                {
                    foreach (var h in Physics.RaycastAll(a, d / dist, dist - 0.4f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        var c = h.collider;
                        if (c.transform.IsChildOf(transform) || c.GetComponentInParent<MateoPlayerController>() || c.GetComponentInParent<TOBMonsterAI>()) continue;
                        var door = c.GetComponentInParent<TOBDoor>();
                        if (door) { if (!door.IsOpen) blocks += 0.55f; continue; }
                        blocks += 1f;
                    }
                }
                target = Mathf.Clamp01(blocks * 0.6f);
            }
            k = Mathf.MoveTowards(k, target, Time.deltaTime * 3.5f);
            Factor = Mathf.Lerp(1f, 0.45f, k);
            lp.cutoffFrequency = Mathf.Lerp(22000f, 700f, Mathf.Sqrt(k));
        }
    }
}
