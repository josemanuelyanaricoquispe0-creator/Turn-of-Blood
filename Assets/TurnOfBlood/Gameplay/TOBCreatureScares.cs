using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Los sustos propios de cada criatura (parte del director del miedo). Se disparan por el lugar (quirófano, morgue, camas,
    /// camillas tapadas) y también dentro del ciclo de tensión. Ninguno hace daño: los que matan son los perseguidores.
    /// </summary>
    public sealed partial class TOBScareDirector
    {
        private readonly Dictionary<string, TOBScareBody> creatures = new();
        private readonly Dictionary<string, float> lastUse = new();
        private readonly List<(Transform at, string scare)> places = new();
        private float nextPlaceCheck, nextPlaceScare;
        private Vector3? eyesAt;                       // ojos y dientes del Sonriente en la oscuridad
        private float eyesAlpha;
        private Texture2D dot;

        public static readonly string[] CreatureScareNames =
            { "enfermera", "mojada", "cirujano", "morgue", "sonriente", "vendado", "techo", "cosidos", "manos", "paredes", "largo", "corredor", "puerta" };

        private void FindPlaces()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                string n = t.name;
                if (n == "TXT_P00_HallSign" || n == "TXT_P00_HallWayfinding") { t.gameObject.SetActive(false); continue; }
                if (!n.StartsWith("Atrezo_")) continue;
                string s = n.Contains("mesa_operaciones") ? "cirujano" : n.Contains("nevera_morgue") || n.Contains("mesa_autopsia") ? "morgue"
                    : n.Contains("cuerpo_tapado") || n.Contains("camilla_sangre") ? "manos" : n.Contains("Atrezo_cama") ? "vendado" : null;
                if (s != null) places.Add((t, s));
            }
            nextPlaceScare = Time.time + 45f;
            StartCoroutine(Preload());
        }

        // las crea (apagadas) una por fotograma al empezar, para que no haya un tirón justo en el susto
        private IEnumerator Preload()
        {
            foreach (var id in new[] { "la_que_sale", "paciente_sin_mandibula", "larguirucho", "enfermera_sin_cara", "mujer_mojada", "cirujano_boca_cosida",
                                       "cadaver_morgue", "sonriente", "paciente_vendado", "camina_techo", "cosidos", "manos_camilla", "atraviesa_paredes" })
            {
                Creature(id);
                yield return null;
            }
        }

        // al pasar junto al sitio de una criatura, a veces actúa
        private void Places()
        {
            if (Time.time < nextPlaceCheck) return;
            nextPlaceCheck = Time.time + 0.7f;
            if (!autoCycle || Time.time < nextPlaceScare || busy || !Calm()) return;
            foreach (var (at, scare) in places)
            {
                if (!at || !SameFloor(at.position) || Flat(at.position) > 3.2f || !Rested(scare, 260f)) continue;
                if (Random.value > 0.35f) { nextPlaceScare = Time.time + 6f; return; }
                if (Force(scare)) { nextPlaceScare = Time.time + Random.Range(55f, 90f); return; }
            }
        }

        private bool Rested(string scare, float seconds) => !lastUse.TryGetValue(scare, out float t) || Time.time - t > seconds;

        private TOBScareBody Creature(string id)
        {
            if (creatures.TryGetValue(id, out var b) && b) return b;
            var prefab = Resources.Load<GameObject>("TOBCriaturas/" + id);
            if (!prefab) return null;
            var anim = prefab.GetComponentInChildren<Animator>(true);
            b = TOBScareBody.Make(anim, "TOB_Criatura_" + id);
            creatures[id] = b;
            return b;
        }

        private static float FaceDistance(string id) => id switch
        {
            "sonriente" => 0.80f, "manos_camilla" => 0.72f, "cosidos" => 0.78f, "camina_techo" => 0.55f, "mujer_mojada" => 0.50f,
            "cirujano_boca_cosida" => 0.60f, "paciente_vendado" => 0.52f, _ => 0.48f,
        };

        private bool CreatureScare(string name)
        {
            if (busy) return false;
            IEnumerator r = name switch
            {
                "enfermera" => Nurse(), "mojada" => Wet(), "cirujano" => Surgeon(), "morgue" => Morgue(), "sonriente" => Smiler(),
                "vendado" => Bandaged(), "techo" => Ceiling(), "cosidos" => Stitched(), "manos" => Hands(), "paredes" => ThroughWall(),
                "largo" => Tall(), "corredor" => Runner(), _ => null,
            };
            if (r == null) return false;
            // los que necesitan sitio libre delante lo comprueban antes de empezar
            if (name is "enfermera" or "cosidos" && !Ahead(new[] { 7f, 6f, 5f, 4f }, out _)) return false;
            if (name is "mojada" or "sonriente" or "corredor" && !Ahead(new[] { 6f, 5f, 4f, 3f }, out _)) return false;
            if (name is "cirujano" or "morgue" or "largo" && !Ahead(new[] { 3.2f, 2.6f, 2f, 1.6f }, out _)) return false;
            if (name is "paredes" && !WallAhead(out _, out _)) return false;
            lastUse[name] = Time.time;
            StartCoroutine(r);
            return true;
        }

        // ------------------------------------------------------------ ayudas
        private Vector3 AwayFrom(Vector3 p) => p * 2f - player.transform.position;
        private bool Looking(Vector3 p, float degrees = 35f) => AngleTo(p) < degrees;

        private IEnumerator WaitSeen(Vector3 at, float near, float lookSeconds, float timeout)
        {
            float seen = 0f;
            for (float t = 0f; t < timeout && Alive(); t += Time.deltaTime)
            {
                if (Looking(at)) seen += Time.deltaTime;
                if (Flat(at) < near || seen >= lookSeconds) yield break;
                yield return null;
            }
        }

        private IEnumerator Tape(float seconds = 0.22f)
        {
            Sound("Glitch_Corto", Cam.position, 0.9f, 0f);
            for (float t = 0f; t < seconds; t += Time.deltaTime) { noise = 1f; yield return null; }
            noise = 0f;
        }

        private void Line(string clip, Vector3 at, float volume = 1f) => Sound(clip, at, volume, 0.7f);

        private void TakeCamera(out float fov, out float near)
        {
            var cam = player.PlayerCamera; fov = cam.fieldOfView; near = cam.nearClipPlane;
            cam.nearClipPlane = 0.02f; player.MoveLocked = true; player.CameraOverride = true;
        }

        private void GiveCamera(float fov, float near)
        {
            var cam = player.PlayerCamera; cam.fieldOfView = fov; cam.nearClipPlane = near;
            if (Alive()) { player.CameraOverride = false; player.MoveLocked = false; }
        }

        private IEnumerator BlackAndBreathe(float hold = 0.9f)
        {
            TOBScreenFade.Set(1f);
            yield return new WaitForSeconds(hold);
            Sound("Jugador_Jadeo", Cam.position, 0.95f, 0f);
            yield return TOBScreenFade.To(0f, 1.1f);
        }

        // ------------------------------------------------------------ 1. la enfermera sin cara
        private IEnumerator Nurse()
        {
            var b = Creature("enfermera_sin_cara");
            if (!b || !Ahead(new[] { 7f, 6f, 5f, 4f }, out Vector3 p)) yield break;
            busy = true; Silence();
            b.Show("Special", 0f); b.Stand(p, AwayFrom(p)); b.LightFrom(Cam.position); b.Lamp.intensity = 1.6f; b.Lamp.range = 3f;
            yield return new WaitForSeconds(0.8f);
            Line("Voz_enfermera", p + Vector3.up * 1.5f);
            yield return WaitSeen(p, 3.4f, 3f, 8f);
            b.Speed(1f);
            yield return new WaitForSeconds(0.9f);
            Sound("Kill_Huesos", p + Vector3.up * 1.6f, 1f);
            yield return new WaitForSeconds(1.0f);
            yield return Tape();
            b.Hide();
            for (float t = 0f; t < 6f && Alive() && AngleTo(p) < 100f; t += Time.deltaTime) yield return null;   // cuando te das la vuelta…
            busy = false;
            if (Alive()) yield return FaceScare(0.15f, false, b, "Attack", "Grito_enfermera_sin_cara", FaceDistance("enfermera_sin_cara"), 1.2f, 0.3f);
        }

        // ------------------------------------------------------------ 2. la mujer mojada: solo se la ve con los relámpagos
        private IEnumerator Wet()
        {
            var b = Creature("mujer_mojada");
            if (!b || !Ahead(new[] { 6f, 5f, 4f, 3f }, out Vector3 p)) yield break;
            busy = true; Silence();
            var bolt = new GameObject("TOB_Relampago").AddComponent<Light>();
            bolt.type = LightType.Point; bolt.color = new Color(0.75f, 0.82f, 1f); bolt.range = 11f; bolt.intensity = 0f; bolt.name = "Luz_Susto";
            Darken(true);
            Line("Voz_mojada", p + Vector3.up * 1.5f);
            yield return new WaitForSeconds(1.6f);
            b.Show("Idle"); b.Stand(p + Vector3.up * 0.55f, player.transform.position); b.Lamp.intensity = 0f;
            bolt.transform.position = Vector3.Lerp(p, player.transform.position, 0.35f) + Vector3.up * 2.4f;
            Sound("Amb_Trueno", Cam.position, 1f, 0f);
            foreach (float i in new[] { 9f, 0f, 6f, 0f }) { bolt.intensity = i; b.gameObject.SetActive(i > 0f); yield return new WaitForSeconds(i > 0f ? 0.16f : 0.07f); }
            b.Hide();
            yield return new WaitForSeconds(2.4f);
            if (Alive())
            {
                b.Show("Alert", 1.3f, 0.2f); b.Lamp.intensity = 0.7f;
                Sound("Grito_mujer_mojada", Cam.position, 1f, 0f);
                for (float t = 0f; t < 0.62f; t += Time.deltaTime)
                {
                    b.thrash = 7f;
                    b.Face(Cam.position + Cam.forward * FaceDistance("mujer_mojada"), -Cam.forward);
                    bolt.transform.position = Cam.position + Vector3.up * 0.6f; bolt.intensity = Mathf.Repeat(t, 0.2f) < 0.12f ? 1.7f : 0f;
                    yield return null;
                }
                b.Hide();
            }
            Destroy(bolt.gameObject);
            yield return new WaitForSeconds(1.4f);
            Darken(false);
            busy = false;
        }

        // ------------------------------------------------------------ 3. el cirujano: las luces se apagan y salta
        private IEnumerator Surgeon()
        {
            var b = Creature("cirujano_boca_cosida");
            if (!b || !Ahead(new[] { 3.2f, 2.6f, 2f, 1.6f }, out Vector3 p)) yield break;
            busy = true; Silence();
            Sound("Susto_Metal_Golpe", p, 1f); Darken(true);
            yield return new WaitForSeconds(1.1f);
            b.Show("Idle", 0.6f); b.Stand(p, player.transform.position); b.Lamp.intensity = 2.4f; b.Lamp.range = 3f;
            Line("Voz_cirujano", p + Vector3.up * 1.2f);
            yield return new WaitForSeconds(3.2f);
            b.Hide(); Sound("Susto_Metal_Golpe", p, 1f);
            yield return new WaitForSeconds(0.9f);
            if (Alive())
            {
                b.Show("Special", 1.4f); b.Stand(p, player.transform.position);
                Sound("Susto_Metal_Chirrido", p, 1f);
                for (float t = 0f; t < 0.62f; t += Time.deltaTime)
                {
                    float k = t / 0.62f;
                    Vector3 goal = player.transform.position; goal.y = p.y;
                    b.Stand(Vector3.Lerp(p, Vector3.MoveTowards(goal, p, 0.8f), k * k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.55f, player.transform.position);
                    yield return null;
                }
            }
            Darken(false); b.Hide(); busy = false;
            if (Alive()) yield return FaceScare(0f, false, b, "Attack", "Grito_cirujano_boca_cosida", FaceDistance("cirujano_boca_cosida"), 1.5f, 0.3f);
        }

        // ------------------------------------------------------------ 4. el cadáver de la morgue
        private IEnumerator Morgue()
        {
            var b = Creature("cadaver_morgue");
            if (!b || !Ahead(new[] { 3.2f, 2.6f, 2f, 1.6f }, out Vector3 p)) yield break;
            busy = true; Silence();
            yield return new WaitForSeconds(0.6f);
            Sound("Susto_Metal_Golpe", Behind(3f), 1f);                      // golpe en otra puerta, detrás
            for (float t = 0f; t < 2.6f && Alive() && AngleTo(p) < 70f; t += Time.deltaTime) yield return null;
            if (!Ahead(new[] { 2.4f, 2f, 1.6f }, out p)) p = player.transform.position + Vector3.ProjectOnPlane(Cam.forward, Vector3.up).normalized * 1.8f;
            b.Show("Special", 1f); b.Stand(p, player.transform.position); b.Lamp.intensity = 2f;
            Sound("Susto_Metal_Arrastre", p, 1f);
            yield return new WaitForSeconds(1.25f);
            Sound("Kill_Huesos", p, 1f);
            for (float t = 0f; t < 0.55f && Alive(); t += Time.deltaTime)
            {
                Vector3 goal = player.transform.position; goal.y = p.y;
                p = Vector3.MoveTowards(p, goal, 1.6f * Time.deltaTime);
                b.Stand(p, player.transform.position);
                yield return null;
            }
            b.Hide(); busy = false;
            if (Alive()) yield return FaceScare(0f, false, b, "Attack", "Grito_cadaver_morgue", FaceDistance("cadaver_morgue"), 1.6f, 0.3f);
        }

        // ------------------------------------------------------------ 5. el Sonriente: en la oscuridad, ojos y dientes
        private IEnumerator Smiler()
        {
            var b = Creature("sonriente");
            if (!b || !Ahead(new[] { 6f, 5f, 4f, 3f }, out Vector3 p)) yield break;
            busy = true; Silence();
            Darken(true);
            yield return new WaitForSeconds(1.2f);
            eyesAt = p + Vector3.up * 0.98f; eyesAlpha = 0f;
            Sound("Susto_Risa", p + Vector3.up, 0.9f);
            for (float t = 0f; t < 0.8f; t += Time.deltaTime) { eyesAlpha = t / 0.8f; yield return null; }
            eyesAlpha = 1f;
            yield return WaitSeen(p, 3f, 2.6f, 7f);
            eyesAt = null;                                                   // al «alumbrarlo» no hay nadie
            yield return new WaitForSeconds(0.25f);
            Darken(false);
            yield return new WaitForSeconds(1.9f);
            Line("Voz_sonriente", Behind(0.6f));
            yield return new WaitForSeconds(3.2f);
            busy = false;
            if (Alive()) yield return FaceScare(0f, true, b, "Attack", "Grito_sonriente", FaceDistance("sonriente"), 1.4f, 0.25f);
        }

        private void DrawSmile()
        {
            if (eyesAt == null || !player || !player.PlayerCamera) return;
            var cam = player.PlayerCamera;
            Vector3 s = cam.WorldToScreenPoint(eyesAt.Value);
            if (s.z <= 0.3f) return;
            if (!dot)
            {
                dot = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                for (int x = 0; x < 32; x++)
                    for (int y = 0; y < 32; y++)
                        dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((16f - Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f))) / 5f)));
                dot.Apply();
            }
            float u = Screen.height / (2f * s.z * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));      // píxeles por metro
            float cx = s.x, cy = Screen.height - s.y, a = eyesAlpha;
            foreach (float side in new[] { -1f, 1f })
            {
                GUI.color = new Color(1f, 0.97f, 0.85f, a);
                float r = 0.05f * u; GUI.DrawTexture(new Rect(cx + side * 0.10f * u - r * 0.5f, cy - r * 0.5f, r, r), dot);
            }
            for (int i = -7; i <= 7; i++)                                     // la sonrisa: dos filas de dientes en media luna
            {
                float x = i / 7f, curve = (1f - x * x) * 0.075f;
                GUI.color = new Color(0.9f, 0.83f, 0.58f, a * 0.9f);
                float w = 0.026f * u, h = (0.045f - 0.018f * Mathf.Abs(x)) * u;
                GUI.DrawTexture(new Rect(cx + x * 0.17f * u - w * 0.5f, cy + (0.13f + curve * 0.6f) * u, w * 0.85f, h), dot);
                GUI.DrawTexture(new Rect(cx + x * 0.16f * u - w * 0.5f, cy + (0.17f + curve) * u, w * 0.85f, h * 0.8f), dot);
            }
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------ 6. el paciente vendado: te agarra el tobillo y trepa
        private IEnumerator Bandaged()
        {
            var b = Creature("paciente_vendado");
            if (!b) yield break;
            busy = true; Silence();
            Vector3 under = player.transform.position + Vector3.ProjectOnPlane(Cam.forward, Vector3.up).normalized * 0.8f;
            Sound("Susto_Rasguno", under, 0.9f);
            yield return new WaitForSeconds(1.8f);
            Sound("Susto_Rasguno", under, 1f);
            Line("Voz_vendado", under);
            yield return new WaitForSeconds(3.4f);
            if (!Alive()) { busy = false; yield break; }
            TakeCamera(out float fov, out float near);
            var cam = player.PlayerCamera;
            Vector3 eye = cam.transform.position; Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Quaternion ahead = Quaternion.LookRotation(f), down = Quaternion.LookRotation((f * 0.55f - Vector3.up).normalized, f);
            Sound("Kill_Agarre", eye, 1f, 0f);
            b.Show("Special", 1.2f); b.Lamp.intensity = 0.9f;
            Vector3 low = new Vector3(eye.x, player.transform.position.y + 0.25f, eye.z) + f * 0.75f;
            for (float t = 0f; t < 0.7f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.25f);
                cam.transform.SetPositionAndRotation(eye - Vector3.up * 0.12f * Mathf.Sin(Mathf.Min(1f, t / 0.3f) * Mathf.PI) + Random.insideUnitSphere * 0.012f, Quaternion.Slerp(ahead, down, k));
                b.Face(low, (eye - low).normalized);
                yield return null;
            }
            Sound("Grito_paciente_vendado", eye, 1f, 0f);
            for (float t = 0f; t < 1.5f && Alive(); t += Time.deltaTime)     // trepa hasta tu cara
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.1f);
                Quaternion look = Quaternion.Slerp(down, ahead, k);
                cam.transform.SetPositionAndRotation(eye + Random.insideUnitSphere * 0.018f, look * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 9f) * 3f));
                Vector3 target = Vector3.Lerp(low, eye + f * FaceDistance("paciente_vendado"), k);
                b.thrash = 12f * k;
                b.Face(target, (eye - target).normalized);
                redFlash = t > 1.1f && Mathf.Repeat(t, 0.18f) < 0.07f ? 0.35f : 0f;
                yield return null;
            }
            redFlash = 0f; b.Hide();
            TOBScreenFade.Set(1f);
            GiveCamera(fov, near);
            yield return BlackAndBreathe();
            busy = false;
        }

        // ------------------------------------------------------------ 7. la que camina por el techo: cae colgando delante
        private IEnumerator Ceiling()
        {
            var b = Creature("camina_techo");
            if (!b) yield break;
            busy = true; Silence();
            Sound("Susto_Tuberia", Cam.position + Vector3.up * 2f, 0.8f);
            yield return new WaitForSeconds(1.6f);
            Sound("Golpes_Puerta", Cam.position + Vector3.up * 1.8f, 0.8f);       // golpes encima
            yield return new WaitForSeconds(2.8f);
            if (!Alive()) { busy = false; yield break; }
            TakeCamera(out float fov, out float near);
            var cam = player.PlayerCamera;
            Vector3 eye = cam.transform.position; Vector3 f = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            Quaternion r0 = cam.transform.rotation, level = Quaternion.LookRotation(f);
            b.Show("Attack", 1f); b.Lamp.intensity = 1.0f;
            Sound("Grito_camina_techo", eye, 1f, 0f);
            Vector3 end = eye + f * FaceDistance("camina_techo");
            for (float t = 0f; t < 1.7f && Alive(); t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / 0.16f);
                Vector3 target = Vector3.Lerp(end + Vector3.up * 1.2f, end, k * k) + Vector3.up * Mathf.Sin(t * 17f) * 0.05f * Mathf.Exp(-t * 3f);
                cam.transform.SetPositionAndRotation(eye + Random.insideUnitSphere * 0.012f, Quaternion.Slerp(r0, level, t * 7f) * Quaternion.Euler(0f, 0f, Random.Range(-2f, 2f)));
                b.thrash = t > 0.7f ? 13f : 0f;
                b.Face(target, -f);
                redFlash = t > 0.8f && Mathf.Repeat(t, 0.2f) < 0.07f ? 0.3f : 0f;
                yield return null;
            }
            redFlash = 0f; b.Hide();
            TOBScreenFade.Set(1f);
            GiveCamera(fov, near);
            yield return BlackAndBreathe();
            busy = false;
        }

        // ------------------------------------------------------------ 8. los cosidos: una cabeza, luego la otra, y gritan
        private IEnumerator Stitched()
        {
            var b = Creature("cosidos");
            if (!b || !Ahead(new[] { 7f, 6f, 5f, 4f }, out Vector3 p)) yield break;
            busy = true; Silence();
            b.Show("Idle", 0.3f); b.Stand(p, AwayFrom(p)); b.LightFrom(Cam.position); b.Lamp.intensity = 1.6f; b.Lamp.range = 3f;
            Sound("Susto_Gorgoteo", p + Vector3.up, 0.8f);
            yield return WaitSeen(p, 3.8f, 3f, 9f);
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) { b.Stand(p, Vector3.Slerp(AwayFrom(p) - p, player.transform.position - p, t / 0.5f) + p); yield return null; }
            b.Show("Special", 1f); b.Stand(p, player.transform.position);
            Line("Voz_cosidos", p + Vector3.up * 1.5f);
            yield return new WaitForSeconds(2.45f);
            b.Hide(); busy = false;
            if (Alive()) yield return FaceScare(0f, false, b, "Attack", "Grito_cosidos", FaceDistance("cosidos"), 1.5f, 0.3f);
        }

        // ------------------------------------------------------------ 9. muchas manos: te tapan la pantalla
        private IEnumerator Hands()
        {
            var b = Creature("manos_camilla");
            if (!b) yield break;
            busy = true; Silence();
            Sound("Susto_Rasguno", Cam.position + Cam.forward, 0.8f);
            Line("Voz_manos", Cam.position + Cam.forward);
            yield return new WaitForSeconds(2.2f);
            if (!Alive()) { busy = false; yield break; }
            TakeCamera(out float fov, out float near);
            var cam = player.PlayerCamera; Vector3 eye = cam.transform.position; Quaternion r0 = cam.transform.rotation;
            Vector3 f = cam.transform.forward, up = cam.transform.up;
            Darken(true);
            b.Show("Attack", 1.25f); b.Lamp.intensity = 0.65f;
            Sound("Grito_manos_camilla", eye, 1f, 0f);
            for (float t = 0f; t < 1.75f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 1.25f);
                b.thrash = 6f * k;
                b.Face(eye + f * Mathf.Lerp(1.7f, 0.42f, k * k) - up * Mathf.Lerp(0.55f, 0.02f, k), -f);
                cam.transform.SetPositionAndRotation(eye + Random.insideUnitSphere * 0.02f * k, r0 * Quaternion.Euler(0f, 0f, Random.Range(-4f, 4f) * k));
                redFlash = t > 1.3f && Mathf.Repeat(t, 0.2f) < 0.08f ? 0.4f : 0f;
                yield return null;
            }
            redFlash = 0f; b.Hide(); Darken(false);
            TOBScreenFade.Set(1f);
            GiveCamera(fov, near);
            yield return BlackAndBreathe(1.8f);
            busy = false;
        }

        // ------------------------------------------------------------ 10. la que atraviesa paredes
        private bool WallAhead(out Vector3 start, out Vector3 dir)
        {
            dir = Vector3.ProjectOnPlane(Cam.forward, Vector3.up).normalized; start = default;
            Vector3 chest = player.transform.position + Vector3.up * 1.2f;
            if (!Physics.Raycast(chest, dir, out RaycastHit hit, 7.5f, ~0, QueryTriggerInteraction.Ignore) || hit.distance < 2.2f) return false;
            start = hit.point + dir * 0.45f; start.y = player.transform.position.y;
            return true;
        }

        private IEnumerator ThroughWall()
        {
            var b = Creature("atraviesa_paredes");
            if (!b || !WallAhead(out Vector3 p, out _)) yield break;
            busy = true; Silence();
            yield return new WaitForSeconds(1.2f);
            b.Show("Walk", 1f); b.Stand(p, player.transform.position); b.Lamp.intensity = 2.4f;
            Sound("Susto_Lamento", p + Vector3.up, 0.9f);
            for (float t = 0f; t < 9f && Alive() && Flat(p) > 1.1f; t += Time.deltaTime)
            {
                Vector3 goal = player.transform.position; goal.y = p.y;
                p = Vector3.MoveTowards(p, goal, (Flat(p) < 2.4f ? 2.4f : 0.85f) * Time.deltaTime);
                b.Stand(p, player.transform.position);
                yield return null;
            }
            if (Alive())
            {
                Sound("Grito_atraviesa_paredes", Cam.position, 1f, 0f);
                b.Show("Attack", 1.7f, 0.3f); b.Lamp.intensity = 0.7f;
                for (float t = 0f; t < 0.65f; t += Time.deltaTime)
                {
                    b.thrash = 14f;
                    b.Face(Cam.position + Cam.forward * 0.5f + Random.insideUnitSphere * 0.02f, -Cam.forward);
                    redFlash = Mathf.Repeat(t, 0.2f) < 0.07f ? 0.3f : 0f;
                    yield return null;
                }
                redFlash = 0f;
                yield return Tape(0.18f);
            }
            b.Hide();
            busy = false;
        }

        // ------------------------------------------------------------ 11. el Larguirucho: se endereza y te deja caer la cabeza
        private IEnumerator Tall()
        {
            var b = Creature("larguirucho");
            if (!b || !Ahead(new[] { 3.2f, 2.6f, 2f, 1.6f }, out Vector3 p)) yield break;
            busy = true; Silence();
            b.Show("Special", 0f); b.Stand(p, player.transform.position); b.Lamp.intensity = 2.4f; b.Lamp.range = 3.5f;
            yield return WaitSeen(p, 1.6f, 0.8f, 6f);
            b.Speed(1f);
            Sound("Kill_Huesos", p + Vector3.up * 2f, 1f);
            yield return new WaitForSeconds(1.9f);
            b.Hide(); busy = false;
            if (Alive()) yield return FaceScare(0f, false, b, "Attack", "Grito_larguirucho", FaceDistance("larguirucho"), 1.4f, 0.3f);
        }

        // ------------------------------------------------------------ 12. el paciente sin mandíbula: parpadeo, más cerca, corre
        private IEnumerator Runner()
        {
            var b = Creature("paciente_sin_mandibula");
            if (!b || !Ahead(new[] { 6f, 5f, 4f, 3f }, out Vector3 far)) yield break;
            yield return BlinkScare(far, b, "Grito_paciente_sin_mandibula", FaceDistance("paciente_sin_mandibula"));
        }

        // «está al fondo… se apaga la luz… sigue ahí… se apaga… ¡PUM! en tu cara»
        private IEnumerator BlinkScare(Vector3 far, TOBScareBody b, string scream, float dist)
        {
            busy = true; Silence();
            b.Show("Idle", 0.5f); b.Stand(far, player.transform.position); b.LightFrom(Cam.position); b.Lamp.intensity = 1.5f; b.Lamp.range = 3f;
            Sound("Susto_Susurro", far + Vector3.up * 1.4f, 0.8f);
            float seen = 0f;
            for (float t = 0f; t < 3.5f && Alive() && seen < 1.1f; t += Time.deltaTime) { if (Looking(far, 30f)) seen += Time.deltaTime; yield return null; }
            // primer apagón
            Darken(true); b.Hide(); Sound("Susto_Metal_Golpe", Cam.position, 0.5f, 0f);
            yield return new WaitForSeconds(0.55f);
            Darken(false);
            // sigue al fondo, mirándote
            b.Show("Alert", 0.15f, 0.1f); b.Stand(far, player.transform.position); b.LightFrom(Cam.position); b.Lamp.intensity = 1.5f;
            if (TOBStorm.Instance && TOBStorm.Rain > 0.4f) TOBStorm.Instance.Strike(false);          // un relámpago la muestra más
            yield return new WaitForSeconds(1.1f);
            // segundo apagón: silencio largo
            Darken(true); b.Hide(); Sound("Susto_Metal_Golpe", Cam.position, 0.6f, 0f);
            yield return new WaitForSeconds(1.3f);
            Darken(false);
            busy = false;
            if (!Alive()) yield break;
            Sound("Grito_Cara_" + Random.Range(0, 2), Cam.position, 1f, 0f);           // doble grito: más pegada
            yield return FaceScare(0f, false, b, "Attack", scream, dist, 2f, 0.3f);
        }


    }
}
