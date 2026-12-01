using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TurnOfBlood
{
    /// <summary>
    /// Reproduce sobre Mateo las animaciones hechas en Blender (V017 puertas y armario, V016 silla) y mueve la cámara con su cabeza.
    /// Cada clip se hizo respecto a un "punto de interacción": origen en el suelo (centro de la puerta / armario / silla) y un eje
    /// "hacia dentro" (away). Aquí se coloca a Mateo en ese punto; si la bisagra queda al otro lado se refleja el modelo (usa la otra mano).
    /// </summary>
    [DefaultExecutionOrder(900)]
    public sealed class TOBInteraccion : MonoBehaviour
    {
        [Serializable] private class Clip { public string name; public int frames; public bool hasDoor; public float[] door; }
        [Serializable] private class Data { public Clip[] clips; }

        private static readonly Dictionary<string, AnimationClip> Clips = new();
        private static readonly Dictionary<string, Clip> Curves = new();

        private MateoPlayerController player;
        private CharacterController cc;
        private Animator animator;
        private Transform model, headBone;
        private Camera cam;
        private PlayableGraph graph;
        private AnimationClipPlayable playable;
        private Vector3 modelScale, headScale;
        private bool active, mirrored;
        private SkinnedMeshRenderer[] skins;
        private Transform rightHand;
        private float blend;
        private Vector3 camFrom; private Quaternion camFromRot;
        private Vector3? lookAt;
        private float lookYawExtra, lookPitchExtra;

        public bool Busy { get; private set; }
        public bool Holding => active;

        public static TOBInteraccion For(MateoPlayerController p)
        {
            var c = p.GetComponent<TOBInteraccion>(); if (!c) c = p.gameObject.AddComponent<TOBInteraccion>();
            c.Setup(p); return c;
        }

        private static void Load()
        {
            if (Clips.Count > 0 && Clips.ContainsKey("Sit_Down") && Clips["Sit_Down"]) return;
            Clips.Clear(); Curves.Clear();
            foreach (var a in Resources.LoadAll<AnimationClip>("Interacciones/Mateo_Interacciones_V017")) Clips[a.name] = a;
            var json = Resources.Load<TextAsset>("Interacciones/Mateo_Interacciones_curvas");
            if (json) foreach (var c in JsonUtility.FromJson<Data>(json.text).clips) Curves[c.name] = c;
        }

        private void Setup(MateoPlayerController p)
        {
            if (player) return;
            player = p; cc = p.GetComponent<CharacterController>(); cam = p.PlayerCamera;
            animator = p.GetComponentInChildren<Animator>();
            if (animator)
            {
                model = animator.transform;
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.EndsWith("Head") && t.name.Contains("mixamorig") && !headBone) headBone = t;
                    if (t.name == "mixamorig:RightHand") rightHand = t;
                }
            }
        }

        /// <summary>¿Hay animaciones cargadas para usar?</summary>
        public bool Ready { get { Load(); return animator && model && cam && Clips.ContainsKey("Door_Push_Open_R"); } }

        public static float Length(string clip) { Load(); return Clips.TryGetValue(clip, out var a) ? a.length : 0f; }

        /// <summary>Ángulo (grados, como en Blender) de la hoja en el instante t del clip.</summary>
        public static float DoorAngle(string clip, float time)
        {
            if (!Curves.TryGetValue(clip, out var c) || c.door == null || c.door.Length == 0) return 0f;
            float f = Mathf.Clamp(time * 30f, 0f, c.door.Length - 1); int i = (int)f; int j = Mathf.Min(i + 1, c.door.Length - 1);
            return Mathf.Lerp(c.door[i], c.door[j], f - i);
        }

        /// <summary>
        /// Coloca a Mateo en el punto de interacción. away = hacia dónde "empuja" el clip (desde quien lo hace);
        /// leafDir = de la bisagra hacia el borde libre (Vector3.zero si no hay puerta).
        /// </summary>
        public void Begin(Vector3 origin, Vector3 away, Vector3 leafDir)
        {
            Load();
            away.y = 0f; away.Normalize();
            camFrom = cam.transform.position; camFromRot = cam.transform.rotation; blend = 0f;
            if (!active)
            {
                modelScale = model.localScale; if (headBone) headScale = headBone.localScale;
                cam.nearClipPlane = 0.03f;
            }
            // las manos no desaparecen: la malla no se descarta aunque su caja quede fuera de la vista
            skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true); foreach (var sk in skins) sk.updateWhenOffscreen = true;
            active = true; Busy = true; lookAt = null; player.BodyLocked = true; LookAhead = false; lookYawExtra = lookPitchExtra = 0f;
            player.MoveLocked = true; player.CameraOverride = true;
            if (cc) cc.enabled = false;
            float yaw = Quaternion.LookRotation(away).eulerAngles.y;
            player.Teleport(origin, yaw);
            if (cc) cc.enabled = false;
            player.MoveLocked = true; player.CameraOverride = true;
            mirrored = leafDir != Vector3.zero && Vector3.Dot(Vector3.Cross(Vector3.up, away), leafDir) < 0f;
            model.localScale = new Vector3(Mathf.Abs(modelScale.x) * (mirrored ? -1f : 1f), modelScale.y, modelScale.z);
        }

        private void Sample(string clip, float time)
        {
            if (!Clips.TryGetValue(clip, out var a)) return;
            if (!graph.IsValid() || playable.GetAnimationClip() != a)
            {
                if (graph.IsValid()) graph.Destroy();
                graph = PlayableGraph.Create("TOB_Interaccion");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "anim", animator);
                playable = AnimationClipPlayable.Create(graph, a);
                playable.SetApplyFootIK(false);
                output.SetSourcePlayable(playable);
            }
            playable.SetTime(Mathf.Clamp(time, 0f, Mathf.Max(0f, a.length - 0.001f)));
            graph.Evaluate(0f);
        }

        private string curClip; private float curTime;
        private bool HandClip => curClip == "Locker_Open_R" || curClip == "Locker_Close_Outside_R";

        /// <summary>Reproduce un clip entero; onStep(tiempo) cada fotograma (para mover la puerta y sonar).</summary>
        public IEnumerator Play(string clip, Action<float> onStep = null, float speed = 1f)
        {
            float len = Length(clip);
            curClip = clip;
            for (float t = 0f; t < len; t += Time.deltaTime * speed)
            {
                if (TurnOfBlood.UI.TOBPlayerDeath.Active) yield break;
                curTime = t; onStep?.Invoke(t);
                yield return null;
            }
            curTime = len; onStep?.Invoke(len);
        }

        /// <summary>Se queda repitiendo un clip (teclear sentado) hasta que se llame a otro.</summary>
        public void Hold(string clip) { curClip = clip; curTime = 0f; holdLoop = true; }
        public void StopHold() { holdLoop = false; }
        private bool holdLoop;

        public bool LookAhead;   // mirar al frente (dentro del armario, para no ver el propio pecho)

        public void Look(Vector3? worldPoint, float yaw = 0f, float pitch = 0f) { lookAt = worldPoint; lookYawExtra = yaw; lookPitchExtra = pitch; }

        private void LateUpdate()
        {
            if (!active || string.IsNullOrEmpty(curClip)) return;
            if (holdLoop) { float l = Length(curClip); if (l > 0f) curTime = Mathf.Repeat(curTime + Time.deltaTime, l); }
            if (headBone) headBone.localScale = headScale;
            Sample(curClip, curTime);
            DriveCamera();
        }

        private void DriveCamera()
        {
            if (!cam || !headBone) return;
            Vector3 fwd = player.transform.forward;
            Vector3 eye = headBone.position + Vector3.up * 0.1f + fwd * 0.07f;
            headBone.localScale = Vector3.one * 0.001f;          // la cabeza no tapa ni se ve por dentro
            Vector3 target;
            if (lookAt.HasValue) target = lookAt.Value;
            else if (LookAhead) target = eye + fwd * 1.6f + Vector3.down * 0.25f;
            else
            {
                Vector3 hand = rightHand ? rightHand.position : eye + fwd;
                // abriendo o cerrando el armario por fuera, la camara baja hasta la mano en el tirador
                target = Vector3.Lerp(eye + fwd * 0.8f + Vector3.down * 0.25f, hand, HandClip ? 0.85f : 0.45f);
            }
            Vector3 dir = target - eye; if (dir.sqrMagnitude < 0.01f) dir = fwd;
            Quaternion rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            var e = rot.eulerAngles;
            float pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -30f, lookAt.HasValue ? 42f : HandClip ? 52f : 32f);
            rot = Quaternion.Euler(pitch + lookPitchExtra, e.y + lookYawExtra, 0f);
            blend = Mathf.MoveTowards(blend, 1f, Time.deltaTime * 3.5f);
            float s = Mathf.SmoothStep(0f, 1f, blend);
            cam.transform.SetPositionAndRotation(Vector3.Lerp(camFrom, eye, s), Quaternion.Slerp(camFromRot, rot, s));
        }

        /// <summary>Devuelve el control: Mateo queda donde terminó la animación (sobre el suelo del punto de partida).</summary>
        public void End(Vector3? feet = null, float? yaw = null)
        {
            if (!active) return;
            Vector3 pos = player.transform.position;
            Vector3 end = feet ?? (headBone ? new Vector3(headBone.position.x, pos.y, headBone.position.z) : pos);
            float y = yaw ?? cam.transform.eulerAngles.y;
            if (graph.IsValid()) graph.Destroy();
            model.localScale = modelScale; if (headBone) headBone.localScale = headScale;
            holdLoop = false; curClip = null; active = false; Busy = false; player.BodyLocked = false;
            player.Teleport(end, y);
            if (cc) cc.enabled = true;
            player.CameraOverride = false; player.MoveLocked = false;
            animator.Rebind(); animator.Update(0f);
        }

        private void OnDisable() { if (graph.IsValid()) graph.Destroy(); }
    }
}
