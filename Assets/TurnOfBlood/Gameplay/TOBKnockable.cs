using System.Collections.Generic;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Un objeto (carrito, silla de ruedas, tacho) que una criatura tira al pasar a su lado: sale despedido, hace ruido y se queda
    /// donde cae. Es kinemático hasta que lo golpean y se congela unos segundos después (no gasta física). El ruido atrae a otras criaturas.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class TOBKnockable : MonoBehaviour
    {
        public static int Knocked;
        private static readonly List<TOBMonsterAI> monsters = new();
        private static float nextScan;
        private Rigidbody rb; private float freezeAt; private bool moved; private Vector3 start;
        private static AudioClip clang;

        private void Awake() { rb = GetComponent<Rigidbody>(); rb.isKinematic = true; start = transform.position; }

        public bool Moved => moved;

        private static void Scan()
        {
            if (Time.time < nextScan) return;
            nextScan = Time.time + 0.7f; monsters.Clear();
            foreach (var m in FindObjectsByType<TOBMonsterAI>(FindObjectsSortMode.None)) monsters.Add(m);
        }

        private void Update()
        {
            if (!rb.isKinematic)
            {
                if (Time.time >= freezeAt) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true; }
                return;
            }
            Scan();
            foreach (var m in monsters)
            {
                if (!m || !m.isActiveAndEnabled) continue;
                Vector3 d = transform.position - m.transform.position;
                if (Mathf.Abs(d.y) > 1.6f) continue; d.y = 0f;
                if (d.sqrMagnitude < 1.7f * 1.7f && !moved) { Knock(d.sqrMagnitude < 0.01f ? m.transform.forward : d.normalized); break; }
            }
        }

        public void Knock(Vector3 away)
        {
            moved = true; Knocked++;
            // si hay pared del lado del empujón, sale por el primer lado libre
            Vector3 mid = GetComponent<Collider>() ? GetComponent<Collider>().bounds.center : transform.position + Vector3.up * 0.4f;
            foreach (float ang in new[] { 0f, 55f, -55f, 110f, -110f, 180f })
            {
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * away;
                if (!Physics.Raycast(mid, dir, out RaycastHit hit, 1.3f, ~0, QueryTriggerInteraction.Ignore) || hit.collider.transform.IsChildOf(transform)) { away = dir; break; }
            }
            rb.isKinematic = false; freezeAt = Time.time + 4f;
            rb.AddForce(away * 7.5f + Vector3.up * 2.6f, ForceMode.VelocityChange);
            rb.AddTorque(Random.onUnitSphere * 4f, ForceMode.VelocityChange);
            if (!clang) clang = Resources.Load<AudioClip>("TOBSonidos/Monstruos/Puerta_Golpe");
            if (clang) AudioSource.PlayClipAtPoint(clang, transform.position, 1f);
            TOBNoise.Emit(transform.position, 28f, "objeto");
        }
    }
}
