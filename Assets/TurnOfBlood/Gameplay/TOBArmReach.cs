using System;
using System.Linq;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Brazo que alcanza un punto (la manilla de una puerta), la gira y empuja. IK de dos huesos que se aplica en LateUpdate
    /// sobre la pose del Animator, sirve para Mateo (mixamorig) y para los monstruos (DEF-UpperArm.R ...). No toca los modelos.
    /// </summary>
    public sealed class TOBArmReach : MonoBehaviour
    {
        private Transform upper, lower, hand;
        private float l1, l2, handLen = 0.09f, sideSign = 1f;
        private float t = -1f, total;
        private Vector3 knob, push, poleHint;
        private Action onTouch, onDone; private bool touched;
        private float weight, twist;

        public bool Ready => upper && lower && hand;
        public float ReachLength => Ready ? l1 + l2 + handLen : 0f;
        public Vector3 Shoulder => upper ? upper.position : transform.position;
        public bool Busy => t >= 0f;
        public float LastTouchDistance { get; private set; } = -1f;

        public static TOBArmReach ForMateo(GameObject mateo)
        {
            var anim = mateo.GetComponentInChildren<Animator>(); if (!anim) return null;
            var a = mateo.GetComponent<TOBArmReach>() ?? mateo.AddComponent<TOBArmReach>();
            if (a.Ready) return a;
            Transform U = null, L = null, H = null;
            foreach (var tr in anim.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "mixamorig:RightArm") U = tr; else if (tr.name == "mixamorig:RightForeArm") L = tr; else if (tr.name == "mixamorig:RightHand") H = tr;
            }
            a.Bind(U, L, H, 0.09f, 1f); return a;
        }

        public static TOBArmReach ForMonster(GameObject monster, float handLength)
        {
            var a = monster.GetComponent<TOBArmReach>() ?? monster.AddComponent<TOBArmReach>();
            if (a.Ready) return a;
            Transform U = null, L = null, H = null;
            foreach (var tr in monster.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name.EndsWith("UpperArm.R")) U = tr; else if (tr.name.EndsWith("Forearm.R")) L = tr; else if (tr.name.EndsWith("Hand.R")) H = tr;
            }
            a.Bind(U, L, H, handLength, 1f); return a;
        }

        public void Bind(Transform u, Transform l, Transform h, float handLength, float side)
        {
            upper = u; lower = l; hand = h; handLen = handLength; sideSign = side;
            if (Ready) { l1 = Vector3.Distance(upper.position, lower.position); l2 = Vector3.Distance(lower.position, hand.position); }
        }

        /// <summary>Alarga el brazo hasta la manilla; en el momento del contacto llama a <paramref name="touch"/> (abrir la puerta).</summary>
        public void Play(Vector3 knobPos, Vector3 pushDir, Action touch, Action done = null, float duration = 1.35f)
        {
            if (!Ready || Busy) { touch?.Invoke(); done?.Invoke(); return; }
            knob = knobPos; push = pushDir.normalized; onTouch = touch; onDone = done; total = duration; t = 0f; touched = false;
            poleHint = -Vector3.up * 1f + transform.right * (0.55f * sideSign) - transform.forward * 0.15f;
        }

        private void LateUpdate()
        {
            if (t < 0f || !Ready) return;
            t += Time.deltaTime;
            float u = t / total;
            // fases: 0-.34 alcanza, .34-.5 gira la manilla, .5-.72 empuja, .72-1 vuelve
            float reachW = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .34f, u)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.72f, 1f, u)));
            twist = -48f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.34f, .46f, u)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.5f, .6f, u)));
            Vector3 target = knob + push * (0.28f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.5f, .72f, u)));
            bool fire = false; if (!touched && u >= .5f) { touched = true; fire = true; }
            weight = reachW;
            Apply(target);
            if (fire) { LastTouchDistance = Vector3.Distance(hand.position, knob); onTouch?.Invoke(); }
            if (t >= total) { t = -1f; weight = 0f; var d = onDone; onDone = null; d?.Invoke(); }
        }

        private void Apply(Vector3 target)
        {
            Vector3 S = upper.position;
            Vector3 d = target - S; float dist = d.magnitude; if (dist < 0.01f) return;
            Vector3 dir = d / dist;
            Vector3 wrist = target - dir * handLen;
            Vector3 dw = wrist - S; float reach = Mathf.Min(dw.magnitude, (l1 + l2) * 0.998f); Vector3 wd = dw.normalized;
            float a = (l1 * l1 - l2 * l2 + reach * reach) / (2f * reach); float h = Mathf.Sqrt(Mathf.Max(l1 * l1 - a * a, 0f));
            Vector3 perp = Vector3.ProjectOnPlane(poleHint, wd); perp = perp.sqrMagnitude < 1e-4f ? Vector3.down : perp.normalized;
            Vector3 E = S + wd * a + perp * h; Vector3 W = S + wd * reach;
            upper.rotation = Quaternion.Slerp(upper.rotation, Quaternion.FromToRotation(lower.position - S, E - S) * upper.rotation, weight);
            Vector3 Ec = lower.position;
            lower.rotation = Quaternion.Slerp(lower.rotation, Quaternion.FromToRotation(hand.position - Ec, W - Ec) * lower.rotation, weight);
            Vector3 axis = (hand.position - lower.position).normalized;
            hand.rotation = Quaternion.AngleAxis(twist, axis) * hand.rotation;
        }
    }
}
