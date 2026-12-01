using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Pose sentada de Mateo sobre la animación de reposo (no toca el modelo): la cadera baja al asiento, las piernas se doblan con IK
    /// (rodillas hacia delante, pies en el suelo) y las manos van al teclado. Se aplica en LateUpdate con un peso 0..1.
    /// </summary>
    public sealed class TOBSitPose : MonoBehaviour
    {
        public float weight;
        private Transform root;
        private Transform lUp, lLo, lFoot, rUp, rLo, rFoot, lArm, lFore, lHand, rArm, rFore, rHand;
        private float lenLeg1, lenLeg2, lenArm1, lenArm2;
        private Vector3 baseLocal; private Quaternion footOffset;
        private Vector3 seatForward = Vector3.forward, footL, footR, handL, handR;
        private float drop = 0.42f;
        private bool bound;

        public static TOBSitPose For(GameObject mateo)
        {
            var anim = mateo.GetComponentInChildren<Animator>(); if (!anim) return null;
            var s = anim.GetComponent<TOBSitPose>() ?? anim.gameObject.AddComponent<TOBSitPose>();
            if (!s.bound) s.Bind(anim.transform);
            return s.bound ? s : null;
        }

        private void Bind(Transform rootT)
        {
            root = rootT;
            foreach (var t in rootT.GetComponentsInChildren<Transform>(true))
                switch (t.name)
                {
                    case "mixamorig:LeftUpLeg": lUp = t; break; case "mixamorig:LeftLeg": lLo = t; break; case "mixamorig:LeftFoot": lFoot = t; break;
                    case "mixamorig:RightUpLeg": rUp = t; break; case "mixamorig:RightLeg": rLo = t; break; case "mixamorig:RightFoot": rFoot = t; break;
                    case "mixamorig:LeftArm": lArm = t; break; case "mixamorig:LeftForeArm": lFore = t; break; case "mixamorig:LeftHand": lHand = t; break;
                    case "mixamorig:RightArm": rArm = t; break; case "mixamorig:RightForeArm": rFore = t; break; case "mixamorig:RightHand": rHand = t; break;
                }
            bound = lUp && lLo && lFoot && rUp && rLo && rFoot && lArm && lFore && lHand && rArm && rFore && rHand;
            if (!bound) return;
            lenLeg1 = Vector3.Distance(lUp.position, lLo.position); lenLeg2 = Vector3.Distance(lLo.position, lFoot.position);
            lenArm1 = Vector3.Distance(lArm.position, lFore.position); lenArm2 = Vector3.Distance(lFore.position, lHand.position);
            baseLocal = root.localPosition;
            footOffset = Quaternion.Inverse(Quaternion.LookRotation(Flat(root.forward))) * lFoot.rotation;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

        /// <summary>Define dónde están los pies y el teclado (mundo) y hacia dónde mira el asiento.</summary>
        public void Setup(Vector3 chairFloor, Vector3 forward, Vector3 keyboard)
        {
            seatForward = Flat(forward); Vector3 right = Vector3.Cross(Vector3.up, seatForward);
            footL = chairFloor + seatForward * 0.42f - right * 0.15f; footR = chairFloor + seatForward * 0.46f + right * 0.15f;
            handL = keyboard - right * 0.13f; handR = keyboard + right * 0.13f;
            baseLocal = root.localPosition;
        }

        public void Release() { weight = 0f; if (root) root.localPosition = baseLocal; }

        private void LateUpdate()
        {
            if (!bound || weight <= 0.001f) return;
            root.localPosition = baseLocal + Vector3.down * drop * weight;      // la cadera baja al asiento
            Vector3 kneePole = seatForward * 1f + Vector3.up * 0.25f;
            TwoBone(lUp, lLo, lFoot, footL + Vector3.up * 0.085f, kneePole + Vector3.Cross(Vector3.up, seatForward) * -0.15f, lenLeg1, lenLeg2, weight);
            TwoBone(rUp, rLo, rFoot, footR + Vector3.up * 0.085f, kneePole + Vector3.Cross(Vector3.up, seatForward) * 0.15f, lenLeg1, lenLeg2, weight);
            lFoot.rotation = Quaternion.Slerp(lFoot.rotation, Quaternion.LookRotation(seatForward) * footOffset, weight);
            rFoot.rotation = Quaternion.Slerp(rFoot.rotation, Quaternion.LookRotation(seatForward) * footOffset, weight);
            Vector3 right = Vector3.Cross(Vector3.up, seatForward);
            TwoBone(lArm, lFore, lHand, handL, -Vector3.up * 0.8f - right * 0.7f - seatForward * 0.2f, lenArm1, lenArm2, weight);
            TwoBone(rArm, rFore, rHand, handR, -Vector3.up * 0.8f + right * 0.7f - seatForward * 0.2f, lenArm1, lenArm2, weight);
        }

        private static void TwoBone(Transform U, Transform L, Transform E, Vector3 target, Vector3 poleHint, float l1, float l2, float w)
        {
            Vector3 S = U.position; Vector3 d = target - S; float dist = d.magnitude; if (dist < 0.01f) return;
            Vector3 dir = d / dist; float reach = Mathf.Min(dist, (l1 + l2) * 0.998f);
            float a = (l1 * l1 - l2 * l2 + reach * reach) / (2f * reach); float h = Mathf.Sqrt(Mathf.Max(l1 * l1 - a * a, 0f));
            Vector3 perp = Vector3.ProjectOnPlane(poleHint, dir); perp = perp.sqrMagnitude < 1e-4f ? Vector3.up : perp.normalized;
            Vector3 elbow = S + dir * a + perp * h; Vector3 end = S + dir * reach;
            U.rotation = Quaternion.Slerp(U.rotation, Quaternion.FromToRotation(L.position - S, elbow - S) * U.rotation, w);
            Vector3 ec = L.position;
            L.rotation = Quaternion.Slerp(L.rotation, Quaternion.FromToRotation(E.position - ec, end - ec) * L.rotation, w);
        }
    }
}
