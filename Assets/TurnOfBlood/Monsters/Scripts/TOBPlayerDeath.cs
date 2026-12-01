using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TurnOfBlood.UI
{
    /// <summary>
    /// Secuencia de muerte de Mateo: el control se corta, la cámara se acerca a la cara del monstruo con temblor y
    /// pulso rojo, fundido a negro y pantalla «HAS MUERTO» con Reintentar / Menú principal.
    /// </summary>
    public sealed class TOBPlayerDeath : MonoBehaviour
    {
        public static bool Active { get; private set; }
        /// <summary>true cuando ya salió la pantalla con los botones.</summary>
        public static bool MenuShown { get; private set; }

        private MateoPlayerController player;
        private Transform killer, lookAt;
        private float duration;
        private Image red, black;
        private Canvas canvas;
        private TOBUISkin skin;
        private TOBKillRig rig;
        private TurnOfBlood.TOBMonsterAI ai;

        /// <summary>
        /// Muerte con la animación real del monstruo, en primera persona: la cámara va pegada al hueso ancla de la víctima
        /// (la cabeza que agarran / la mitad de arriba), mira al monstruo, tiembla, se tiñe de sangre al estallar y cae.
        /// </summary>
        public static void BeginClip(MateoPlayerController player, TurnOfBlood.TOBMonsterAI ai, TOBKillRig rig)
        {
            if (Active || !player || !rig || !ai) return;
            var go = new GameObject("TOB_Muerte");
            var d = go.AddComponent<TOBPlayerDeath>();
            d.player = player; d.ai = ai; d.rig = rig; d.duration = Mathf.Max(2f, rig.clipLength);
            Active = true; MenuShown = false;
            d.StartCoroutine(d.RunClip());
        }

        private IEnumerator RunClip()
        {
            skin = TOBUISkin.Load();
            MateoPlayerController.MenuOpen = true;
            player.ReleaseControl();
            Cursor.visible = false;
            player.CameraOverride = true;
            Camera cam = player.PlayerCamera;
            BuildOverlay();
            TOBDamageFX.SoftReset();
            // luz fría pegada a la cámara (la linterna que se cae) para que se vea al monstruo en la oscuridad
            var lg = new GameObject("TOB_LuzMuerte"); lg.transform.SetParent(cam.transform, false); lg.transform.localPosition = new Vector3(0f, 0.25f, -0.35f);
            var lt = lg.AddComponent<Light>(); lt.type = LightType.Point; lt.color = new Color(0.72f, 0.82f, 1f); lt.intensity = 1.8f; lt.range = 8f; lt.shadows = LightShadows.None;

            // 1) el monstruo se coloca de cara al jugador de modo que la «cabeza» de la víctima quede en los ojos de Mateo
            var agent = ai.GetComponent<UnityEngine.AI.NavMeshAgent>();
            if (agent) { agent.isStopped = true; agent.enabled = false; }
            var animator = rig.GetComponentInChildren<Animator>();
            Vector3 to = player.transform.position - ai.transform.position; to.y = 0f;
            if (to.sqrMagnitude > 0.01f) ai.transform.rotation = Quaternion.LookRotation(to.normalized);
            if (animator)
            {
                animator.applyRootMotion = false; animator.speed = 1f;
                animator.Play(rig.killState, 0, 0f); animator.Update(0f);
                Vector3 delta = cam.transform.position - rig.victimHead.position; delta.y = 0f;
                ai.transform.position += delta;
                animator.Update(0f);
            }
            // el cuerpo de Mateo se acopla a las anclas de la víctima (sube con el agarre; en Split se parte en dos mitades)
            var followers = new System.Collections.Generic.List<Follower>();
            Transform modelRoot = player.GetComponentInChildren<Animator>() ? player.GetComponentInChildren<Animator>().transform : null;
            Transform headBone = null;
            if (modelRoot)
            {
                var pa = modelRoot.GetComponent<Animator>(); if (pa) pa.enabled = false;
                foreach (var tr in modelRoot.GetComponentsInChildren<Transform>(true)) if (tr.name == "mixamorig:Head") headBone = tr;
                if (rig.kind == TOBKillRig.Kind.Split && rig.victimUpper && rig.victimLower)
                {
                    var lowerGo = Instantiate(modelRoot.gameObject, modelRoot.position, modelRoot.rotation);
                    var la = lowerGo.GetComponent<Animator>(); if (la) la.enabled = false;
                    foreach (var r in lowerGo.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    foreach (var tr in lowerGo.GetComponentsInChildren<Transform>(true)) if (tr.name == "mixamorig:Spine") tr.localScale = Vector3.zero;       // la mitad de abajo no lleva torso
                    foreach (var tr in modelRoot.GetComponentsInChildren<Transform>(true)) if (tr.name == "mixamorig:LeftUpLeg" || tr.name == "mixamorig:RightUpLeg") tr.localScale = Vector3.zero; // la de arriba no lleva piernas
                    followers.Add(new Follower(modelRoot, rig.victimUpper)); followers.Add(new Follower(lowerGo.transform, rig.victimLower));
                    splitClone = lowerGo;
                }
                else followers.Add(new Follower(modelRoot, rig.victimBody ? rig.victimBody : rig.victimHead));
            }
            Camera main = cam; float fov0 = main.fieldOfView;
            var voice = new GameObject("TOB_Muerte_Voz").AddComponent<AudioSource>();
            voice.transform.SetParent(transform, false); voice.spatialBlend = 0f; voice.playOnAwake = false;

            var cues = rig.cues ?? new TOBKillRig.Cue[0];
            int ci = 0; bool burstDone = false, ripDone = false; float burstAt = -1f;
            Transform lookT = rig.lookAt ? rig.lookAt : ai.transform;

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                while (ci < cues.Length && cues[ci].time <= t)
                {
                    var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + cues[ci].clip);
                    if (c)
                    {
                        if (cues[ci].atMonster) AudioSource.PlayClipAtPoint(c, ai.transform.position + Vector3.up * 1.5f, cues[ci].volume);
                        else voice.PlayOneShot(c, cues[ci].volume);
                    }
                    ci++;
                }
                bool after = t >= rig.burstTime;
                foreach (var f in followers) f.Update();
                if (after && rig.kind == TOBKillRig.Kind.Crush && headBone) headBone.localScale = Vector3.zero;   // la cabeza estalló
                Transform follow = (rig.kind == TOBKillRig.Kind.Crush && after && rig.victimBody) ? rig.victimBody : rig.victimHead;
                Vector3 pos = follow.position + (follow == rig.victimBody ? Vector3.up * 0.25f : Vector3.zero);
                Vector3 dir = lookT.position - pos; if (dir.sqrMagnitude < 0.0001f) dir = ai.transform.forward;
                Quaternion look = Quaternion.LookRotation(dir.normalized, Vector3.up);
                // temblor: crece mientras la sujetan, golpe fuerte al estallar
                float grab = Mathf.Clamp01((t - rig.grabTime) / Mathf.Max(0.1f, rig.burstTime - rig.grabTime));
                float shake = 0.35f + 2.4f * grab * grab;
                if (after) { if (burstAt < 0f) burstAt = t; shake += 4f * Mathf.Exp(-(t - burstAt) * 4f); }
                Quaternion jitter = Quaternion.Euler((Mathf.PerlinNoise(t * 19f, 1f) - 0.5f) * shake, (Mathf.PerlinNoise(t * 17f, 9f) - 0.5f) * shake, (Mathf.PerlinNoise(t * 13f, 4f) - 0.5f) * shake * 2f);
                float roll = 0f;
                if (rig.kind == TOBKillRig.Kind.Split)
                {
                    float pull = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(rig.releaseTime - 1.1f, rig.releaseTime + 0.5f, t));
                    roll = -38f * pull;                                // la mitad de arriba se inclina al tirar
                    if (t > rig.releaseTime) roll -= 55f * Mathf.SmoothStep(0f, 1f, (t - rig.releaseTime) / 0.7f);
                }
                cam.transform.SetPositionAndRotation(pos, look * jitter * Quaternion.Euler(0f, 0f, roll));
                cam.fieldOfView = Mathf.Lerp(fov0, 62f, Mathf.SmoothStep(0f, 1f, grab * 0.6f));
                if (!ripDone && rig.kind == TOBKillRig.Kind.Split && t >= rig.releaseTime - 0.75f) { ripDone = true; TOBDamageFX.Burst(0.8f); }
                if (!burstDone && rig.kind == TOBKillRig.Kind.Crush && after) { burstDone = true; TOBDamageFX.Burst(1f); }
                if (rig.kind == TOBKillRig.Kind.Split && t >= rig.snapTime && !burstDone) { burstDone = true; TOBDamageFX.Burst(0.6f); }
                float b = Mathf.SmoothStep(0f, 1f, (t - (duration - 1.0f)) / 1.0f);
                black.color = new Color(0f, 0f, 0f, b);
                yield return null;
            }
            cam.fieldOfView = fov0;
            black.color = Color.black;
            red.color = Color.clear;
            ShowMenu();
        }

        private GameObject splitClone;

        /// <summary>Mantiene la posición/rotación de un objeto relativa a un ancla que se mueve con la animación.</summary>
        private sealed class Follower
        {
            private readonly Transform obj, anchor; private readonly Vector3 localPos; private readonly Quaternion localRot;
            public Follower(Transform obj, Transform anchor)
            {
                this.obj = obj; this.anchor = anchor;
                localPos = Quaternion.Inverse(anchor.rotation) * (obj.position - anchor.position);
                localRot = Quaternion.Inverse(anchor.rotation) * obj.rotation;
            }
            public void Update() { if (obj && anchor) obj.SetPositionAndRotation(anchor.position + anchor.rotation * localPos, anchor.rotation * localRot); }
        }

        public static void Begin(MateoPlayerController player, Transform killer, Transform lookAt, float duration = 3.2f)
        {
            if (Active || !player) return;
            var go = new GameObject("TOB_Muerte");
            var d = go.AddComponent<TOBPlayerDeath>();
            d.player = player; d.killer = killer; d.lookAt = lookAt; d.duration = Mathf.Max(1.5f, duration);
            Active = true; MenuShown = false;
            d.StartCoroutine(d.Run());
        }

        private void OnDestroy() { Active = false; MenuShown = false; }

        private string titleKey = "death.title";

        /// <summary>Final sin monstruo (colapso por salud mental o despido): la cámara cae al suelo o se funde a negro y sale la pantalla con su título.</summary>
        public static void BeginEnding(MateoPlayerController player, string titleKey, bool faint)
        {
            if (Active || !player) return;
            var go = new GameObject("TOB_Muerte");
            var d = go.AddComponent<TOBPlayerDeath>();
            d.player = player; d.titleKey = titleKey;
            Active = true; MenuShown = false;
            d.StartCoroutine(d.RunEnding(faint));
        }

        private IEnumerator RunEnding(bool faint)
        {
            skin = TOBUISkin.Load();
            MateoPlayerController.MenuOpen = true;
            player.ReleaseControl();
            Cursor.visible = false;
            player.CameraOverride = true;
            Camera cam = player.PlayerCamera;
            Vector3 p0 = cam.transform.position; Quaternion r0 = cam.transform.rotation;
            BuildOverlay();
            float dur = faint ? 3.4f : 1.8f;
            float side = Random.value < 0.5f ? -1f : 1f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / dur);
                if (faint)
                {
                    // las rodillas ceden: la cámara baja casi al suelo, se inclina y se nubla
                    float fall = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.2f));
                    cam.transform.SetPositionAndRotation(p0 + Vector3.down * (1.05f * fall), r0 * Quaternion.Euler(-22f * fall, 0f, 62f * side * fall));
                    red.color = new Color(0.2f, 0f, 0f, 0.35f * Mathf.Sin(k * Mathf.PI));
                    black.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, (t - 1.2f) / (dur - 1.2f)));
                }
                else black.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }
            black.color = Color.black; red.color = Color.clear;
            ShowMenu();
        }

        private Vector3? pinFace;                      // primer plano: dónde tiene que quedar la cara en cada fotograma

        // después de la animación: se mueve el cuerpo para que la cara quede justo delante de los ojos
        private void LateUpdate()
        {
            if (pinFace.HasValue && killer && lookAt) killer.position += pinFace.Value - lookAt.position;
        }

        private IEnumerator Run()
        {
            skin = TOBUISkin.Load();
            MateoPlayerController.MenuOpen = true;
            player.ReleaseControl();
            Cursor.visible = false;
            player.CameraOverride = true;
            Camera cam = player.PlayerCamera;
            Vector3 p0 = cam.transform.position; Quaternion r0 = cam.transform.rotation; float fov0 = cam.fieldOfView;
            BuildOverlay();
            // primer plano (las criaturas nuevas): la cara llena la pantalla y la cámara la sigue mientras muerde
            bool close = lookAt && lookAt.name == "TOB_FaceCenter";
            AudioSource voice = null; int bites = 0;
            if (close)
            {
                cam.nearClipPlane = 0.02f;
                foreach (var r in player.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;   // el cuerpo de Mateo tapaba la cara
                var lamp = new GameObject("TOB_LuzMuerte").AddComponent<Light>(); lamp.transform.SetParent(cam.transform, false); lamp.transform.localPosition = new Vector3(0f, 0.2f, -0.1f);
                lamp.type = LightType.Point; lamp.color = new Color(0.75f, 0.82f, 1f); lamp.intensity = 0.7f; lamp.range = 3f; lamp.shadows = LightShadows.None;
                voice = gameObject.AddComponent<AudioSource>(); voice.spatialBlend = 0f; voice.playOnAwake = false;
                TOBDamageFX.SoftReset();
            }
            Vector3 dir = Vector3.forward;
            if (close)
            {
                dir = killer.position - p0; dir.y = 0f;
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                dir.Normalize();
                killer.rotation = Quaternion.LookRotation(-dir);
            }
            string[] biteSounds = { "Mateo_Grito_Corto", "Kill_Desgarro", "Kill_Crujido_Craneo", "Kill_Cuerpo_Cae" };
            float[] biteTimes = { 0.35f, 0.95f, 1.55f, 2.6f };

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                if (close && bites < biteTimes.Length && t >= biteTimes[bites])
                {
                    var c = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + biteSounds[bites]); if (c) voice.PlayOneShot(c, 1f);
                    if (bites == 1 || bites == 2) TOBDamageFX.Burst(bites == 1 ? 0.55f : 0.9f);
                    bites++;
                }
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (duration * (close ? 0.07f : 0.55f))));
                Vector3 face = lookAt ? lookAt.position : killer.position + Vector3.up * 1.6f;
                Vector3 away = p0 - face; away.y *= 0.25f;
                Vector3 pos = Vector3.Lerp(p0, face + away.normalized * 0.9f, k);
                if (close)                                  // la cámara no se mueve (así nunca se mete en una pared): viene la cara
                {
                    float lunge = Mathf.Max(0f, Mathf.Sin((t - 0.35f) * 10.5f));
                    pinFace = p0 + dir * (Mathf.Lerp(0.95f, 0.5f, k) - 0.08f * lunge) - Vector3.up * 0.02f + Random.insideUnitSphere * 0.012f;
                    face = p0 + dir; pos = p0;
                }
                Quaternion look = Quaternion.LookRotation(face - pos, Vector3.up);
                float shake = Mathf.Lerp(0.3f, 3.2f, k);
                Quaternion jitter = Quaternion.Euler((Mathf.PerlinNoise(t * 18f, 1f) - 0.5f) * shake, (Mathf.PerlinNoise(t * 17f, 9f) - 0.5f) * shake, (Mathf.PerlinNoise(t * 13f, 4f) - 0.5f) * shake * 2f);
                cam.transform.SetPositionAndRotation(pos, Quaternion.Slerp(r0, look, k) * jitter);
                cam.fieldOfView = Mathf.Lerp(fov0, close ? 58f : 38f, k);
                red.color = new Color(0.55f, 0f, 0f, (0.12f + 0.2f * Mathf.Sin(t * 13f) * k) * k);
                float b = Mathf.SmoothStep(0f, 1f, (t - (duration - 0.9f)) / 0.9f);
                black.color = new Color(0f, 0f, 0f, b);
                yield return null;
            }
            black.color = Color.black;
            red.color = Color.clear;
            ShowMenu();
        }

        private void BuildOverlay()
        {
            canvas = TOBUI.Canvas("Muerte_Canvas", 300);
            canvas.transform.SetParent(transform, false);
            red = TOBUI.Image(canvas.transform, "Rojo", skin.white, Color.clear, false); red.rectTransform.Stretch();
            black = TOBUI.Image(canvas.transform, "Negro", skin.white, Color.clear, false); black.rectTransform.Stretch();
        }

        private void ShowMenu()
        {
            Transform c = canvas.transform;
            black.raycastTarget = true;
            var title = TOBUI.LocText(c, "Titulo", titleKey, skin.bold, 64, new Color(0.78f, 0.12f, 0.1f), TextAnchor.MiddleCenter, 0.3f);
            title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0, 150), new Vector2(1400, 120));
            var retry = TOBUI.MenuItem(c, skin, "death.retry", 36, new Vector2(0.5f, 0.5f), new Vector2(0, -10), Retry);
            var menu = TOBUI.MenuItem(c, skin, "death.menu", 36, new Vector2(0.5f, 0.5f), new Vector2(0, -100), ToMenu);
            TOBUI.ChainVertical(new Selectable[] { retry, menu });
            TOBUI.EnsureEventSystem();
            Cursor.visible = true; Cursor.lockState = CursorLockMode.None;
            TOBUIAudio.Suppress();
            retry.Select();
            MenuShown = true;
        }

        private void Retry()
        {
            Cleanup();
            if (TOBSave.Exists) { TOBSave.LoadPending = true; SceneManager.LoadScene(TOBSave.GameScene); }
            else { TOBSave.LoadPending = false; ReloadActive(); }
        }

        private void ToMenu()
        {
            Cleanup();
            if (Application.CanStreamedLevelBeLoaded(TOBSave.MenuScene)) SceneManager.LoadScene(TOBSave.MenuScene);
            else ReloadActive();
        }

        private static void ReloadActive()
        {
            Scene s = SceneManager.GetActiveScene();
#if UNITY_EDITOR
            if (!Application.CanStreamedLevelBeLoaded(s.name)) { UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(s.path, new LoadSceneParameters(LoadSceneMode.Single)); return; }
#endif
            SceneManager.LoadScene(s.name);
        }

        private void Cleanup()
        {
            MateoPlayerController.MenuOpen = false;
            TurnOfBlood.TOBPlayerHealth.ResetHealth();
            TOBUIStack.Clear();
            Active = false; MenuShown = false;
        }
    }
}
