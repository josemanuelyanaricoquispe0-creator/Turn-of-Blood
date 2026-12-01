using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Anomalías nocturnas del hospital que se ven en las cámaras: puertas que se abren solas y luces que se apagan entre
    /// parpadeos. Cada una avisa en el monitor («ANOMALÍA — CAM 04») y se resuelve yendo hasta el lugar (se cierra la puerta /
    /// vuelve la luz). Contador N/total en el HUD del monitor.
    /// </summary>
    public sealed class TOBAnomalyDirector : MonoBehaviour
    {
        public static int Resolved { get; private set; }
        public static int Total { get; private set; }
        public static string AlertText { get; private set; } = "";

        private class Anomaly
        {
            public Vector3 pos; public int cam; public string what; public bool active, done;
            public TOBDoor door; public Light light; public float lightBase; public Coroutine flick;
        }

        private readonly List<Anomaly> list = new();
        private MateoPlayerController player;
        private float timer = 40f, alertUntil;
        private AudioSource sfx;
        public float firstDelay = 40f, minGap = 35f, maxGap = 70f;

        public static string HudText() => Total > 0 ? $"ANOMALÍAS RESUELTAS {Resolved}/{Total}" : "";

        private void Start()
        {
            var post = TOBGuardPost.Instance; if (!post) { enabled = false; return; }
            sfx = gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 0f;
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Point || l.type == LightType.Spot).ToArray();
            var used = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < post.cams.Length; i++)
            {
                var c = post.cams[i].camera; if (!c) continue;
                Vector3 look = c.transform.position + c.transform.forward * 7f;
                if (c.transform.position.z > 30f || post.cams[i].label.Contains("EXTERIOR") || post.cams[i].label.Contains("GARITA")) continue;   // solo dentro del hospital
                var door = TOBDoor.All.Where(d => !d.isLocker && !used.Contains(d) && Mathf.Abs(d.transform.position.y + 1f - (look.y - 1.5f)) < 2f)
                    .OrderBy(d => (d.transform.position - look).sqrMagnitude).FirstOrDefault();
                if (door && (door.transform.position - look).magnitude < 14f)
                { used.Add(door); list.Add(new Anomaly { pos = door.transform.position, cam = i, what = "PUERTA ABIERTA", door = door }); continue; }
                var light = lights.Where(l => !used.Contains(l) && Mathf.Abs(l.transform.position.y - (look.y + 0.4f)) < 2f)
                    .OrderBy(l => (l.transform.position - look).sqrMagnitude).FirstOrDefault();
                if (light && (light.transform.position - look).magnitude < 14f)
                { used.Add(light); list.Add(new Anomaly { pos = light.transform.position, cam = i, what = "FALLO DE LUZ", light = light, lightBase = light.intensity }); }
            }
            if (list.Count > 10) list.RemoveRange(10, list.Count - 10);
            Total = list.Count; Resolved = 0;
            // orden aleatorio
            var rnd = new System.Random(DateTime.Now.Second);
            for (int i = list.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }

        private void OnDestroy() { Total = 0; Resolved = 0; AlertText = ""; }

        private void Update()
        {
            if (!player) player = FindFirstObjectByType<MateoPlayerController>();
            if (Time.time > alertUntil) AlertText = "";
            timer -= Time.deltaTime;
            if (timer <= 0f)
            {
                var next = list.FirstOrDefault(a => !a.active && !a.done);
                if (next != null) Trigger(next);
                timer = UnityEngine.Random.Range(minGap, maxGap);
            }
            if (!player) return;
            foreach (var a in list)
            {
                if (!a.active || a.done) continue;
                Vector3 d = a.pos - player.transform.position;
                if (Mathf.Abs(d.y) < 2.6f && new Vector2(d.x, d.z).magnitude < 3.6f) Resolve(a);
            }
        }

        private void Trigger(Anomaly a)
        {
            a.active = true;
            var post = TOBGuardPost.Instance;
            AlertText = $"⚠ ANOMALÍA — CAM {a.cam + 1:00}: {a.what}"; alertUntil = Time.time + 10f;
            var clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/CCTV_Alerta"); if (clip) sfx.PlayOneShot(clip, 0.7f);
            if (a.door) a.door.Open(a.door.transform.position + a.door.transform.right * 0.5f, 0.35f, true);
            if (a.light) a.flick = StartCoroutine(Flicker(a));
        }

        private IEnumerator Flicker(Anomaly a)
        {
            for (float t = 0f; t < 3.5f && a.light; t += 0.07f) { a.light.intensity = a.lightBase * (UnityEngine.Random.value > 0.45f ? UnityEngine.Random.Range(0.4f, 1.2f) : 0.02f); yield return new WaitForSeconds(0.07f); }
            if (a.light) a.light.intensity = 0f;     // se queda apagada hasta resolverla
        }

        private void Resolve(Anomaly a)
        {
            a.done = true; a.active = false; Resolved++;
            if (a.door) a.door.Close();
            if (a.light) { if (a.flick != null) StopCoroutine(a.flick); a.light.intensity = a.lightBase; }
            AlertText = "";
            var clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/CCTV_Resuelta"); if (clip) sfx.PlayOneShot(clip, 0.6f);
        }
    }
}
