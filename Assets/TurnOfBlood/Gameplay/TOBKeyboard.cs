using System.Collections.Generic;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Teclado de la garita: cada hijo "Tecla" se hunde cuando un dedo de Mateo está encima, y mientras teclea se van
    /// hundiendo las teclas que quedan bajo sus manos. Al empezar a teclear el teclado se coloca justo bajo los dedos.
    /// </summary>
    [DefaultExecutionOrder(950)]
    public sealed class TOBKeyboard : MonoBehaviour
    {
        private readonly List<Transform> keys = new();
        private float[] baseY, press;
        private readonly List<Transform> tips = new();
        private float nextTap;
        private Vector3 home;
        private bool placed;

        private void Start()
        {
            foreach (Transform c in transform) if (c.name == "Tecla") keys.Add(c);
            baseY = new float[keys.Count]; press = new float[keys.Count];
            for (int i = 0; i < keys.Count; i++) baseY[i] = keys[i].localPosition.y;
            home = transform.position;
        }

        private void FindTips()
        {
            var p = FindFirstObjectByType<MateoPlayerController>(); if (!p) return;
            foreach (var t in p.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("mixamorig:") && t.name.Contains("Hand") && (t.name.EndsWith("Index3") || t.name.EndsWith("Middle3") || t.name.EndsWith("Ring3") || t.name.EndsWith("Thumb3")))
                    tips.Add(t);
        }

        private int Nearest(Vector3 p, float max)
        {
            int best = -1; float d = max * max;
            for (int i = 0; i < keys.Count; i++)
            {
                Vector3 k = keys[i].position; float q = (k.x - p.x) * (k.x - p.x) + (k.z - p.z) * (k.z - p.z);
                if (q < d) { d = q; best = i; }
            }
            return best;
        }

        private void LateUpdate()
        {
            if (keys.Count == 0) return;
            var post = TOBGuardPost.Instance; bool typing = post && post.Typing;
            if (tips.Count == 0) FindTips();
            if (typing && tips.Count > 0)
            {
                if (!placed)
                {
                    Vector3 sum = Vector3.zero; foreach (var t in tips) sum += t.position; sum /= tips.Count;
                    Vector3 target = new Vector3(Mathf.Clamp(sum.x, home.x - 0.2f, home.x + 0.2f), home.y, Mathf.Clamp(sum.z, home.z - 0.12f, home.z + 0.08f));
                    transform.position = Vector3.MoveTowards(transform.position, target, Time.deltaTime * 0.6f);
                    if ((transform.position - target).sqrMagnitude < 1e-6f) placed = true;
                }
                foreach (var t in tips)
                    if (t.position.y < home.y + 0.045f) { int i = Nearest(t.position, 0.025f); if (i >= 0) press[i] = 1f; }
                if (Time.time >= nextTap)
                {
                    nextTap = Time.time + Random.Range(0.06f, 0.16f);
                    var t = tips[Random.Range(0, tips.Count)];
                    int i = Nearest(t.position + new Vector3(Random.Range(-0.03f, 0.03f), 0f, Random.Range(-0.02f, 0.02f)), 0.2f); if (i >= 0) press[i] = 1f;
                }
            }
            else placed = false;
            for (int i = 0; i < keys.Count; i++)
            {
                press[i] = Mathf.MoveTowards(press[i], 0f, Time.deltaTime * 6f);
                var lp = keys[i].localPosition; lp.y = baseY[i] - 0.007f * Mathf.Clamp01(press[i] * 1.6f); keys[i].localPosition = lp;
            }
        }
    }
}
