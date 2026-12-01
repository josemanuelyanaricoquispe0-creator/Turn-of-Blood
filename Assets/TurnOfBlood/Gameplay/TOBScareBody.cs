using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Copia visual de un monstruo para los sustos (sin IA ni colisiones). Puede correr libre o "pegar la cara": en ese modo
    /// la cabeza queda exactamente donde se le pide, mirando a la cámara, y se sacude. Corrige después de la animación.
    /// </summary>
    [DefaultExecutionOrder(960)]
    public sealed class TOBScareBody : MonoBehaviour
    {
        public bool lockHead;
        public Vector3 headTarget, toward = Vector3.forward;
        public float thrash;                 // grados de sacudida de la cabeza

        private Transform head, faceCenter;
        private Animator anim;
        private Light lamp;

        /// <summary>Crea la copia a partir del monstruo que ya está en la escena (queda apagada).</summary>
        public static TOBScareBody Make(Animator source, string name)
        {
            if (!source) return null;
            var holder = new GameObject("TOB_CopiaHolder"); holder.SetActive(false);
            var copy = Instantiate(source.gameObject, holder.transform);
            foreach (var b in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(b);
            foreach (var c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            // sin las piezas de la muerte (chorros y tripas): sueltas se ven como pinchos rojos
            foreach (var r in copy.GetComponentsInChildren<Renderer>(true)) r.enabled = !(r.name.EndsWith("_Blood") || r.name.EndsWith("_Gore"));
            foreach (var s in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.updateWhenOffscreen = true;
            copy.transform.localScale = source.transform.lossyScale;
            copy.SetActive(false); copy.transform.SetParent(null, true); Destroy(holder);
            copy.name = name;
            var body = copy.AddComponent<TOBScareBody>();
            body.anim = copy.GetComponent<Animator>(); body.anim.applyRootMotion = false; body.anim.fireEvents = false;    // la copia no tiene quien reciba los pasos body.anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) if (t.name == "DEF-Head") { body.head = t; break; }
            foreach (var t in copy.GetComponentsInChildren<Transform>(true)) if (t.name == "TOB_FaceCenter") { body.faceCenter = t; break; }
            var lg = new GameObject("Luz_Susto"); lg.transform.SetParent(copy.transform, false);
            body.lamp = lg.AddComponent<Light>(); body.lamp.type = LightType.Point; body.lamp.color = new Color(0.75f, 0.82f, 1f);
            body.lamp.intensity = 1.7f; body.lamp.range = 2.4f; body.lamp.shadows = LightShadows.None;
            return body;
        }

        public Light Lamp => lamp;
        /// <summary>Pone la luz del susto del lado de quien mira (si está de espaldas, que se le vea la silueta).</summary>
        public void LightFrom(Vector3 viewer)
        {
            Vector3 d = viewer - HeadPosition; d.y = 0f;
            lamp.transform.position = HeadPosition + d.normalized * 0.9f + Vector3.up * 0.35f;
        }
        /// <summary>Cambia la velocidad de la animación en curso (0 = congelada).</summary>
        public void Speed(float s) { if (anim) anim.speed = s; }
        public Vector3 HeadPosition => faceCenter ? faceCenter.position : head ? head.position : transform.position + Vector3.up * 1.4f;

        public void Show(string state, float speed = 1f, float startAt = 0f)
        {
            gameObject.SetActive(true);
            anim.Rebind();
            int h = Animator.StringToHash(state); if (!anim.HasState(0, h)) h = Animator.StringToHash("Idle");
            if (anim.HasState(0, h)) anim.Play(h, 0, startAt);
            anim.speed = speed; anim.Update(0.02f);
            thrash = 0f;
        }

        public void Hide() { lockHead = false; gameObject.SetActive(false); }

        public void Stand(Vector3 feet, Vector3 lookTo)
        {
            lockHead = false;
            Vector3 d = lookTo - feet; d.y = 0f;
            transform.SetPositionAndRotation(feet, d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d.normalized) : transform.rotation);
            lamp.transform.position = HeadPosition + d.normalized * 0.7f;
        }

        public void Face(Vector3 target, Vector3 towardCamera) { lockHead = true; headTarget = target; toward = towardCamera; Apply(); }

        private void LateUpdate() { if (lockHead) Apply(); }

        private void Apply()
        {
            Vector3 flat = toward; flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(flat.normalized);
            if (head)
            {
                if (thrash > 0f)
                {
                    float t = Time.unscaledTime;
                    head.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 47f) * thrash, toward.normalized)
                                    * Quaternion.AngleAxis(Mathf.Sin(t * 61f + 1.3f) * thrash * 0.7f, Vector3.up) * head.rotation;
                }
                transform.position += headTarget - (faceCenter ? faceCenter.position : head.position);
            }
            lamp.transform.position = headTarget + toward.normalized * 0.42f + Vector3.up * 0.14f;
        }
    }
}
