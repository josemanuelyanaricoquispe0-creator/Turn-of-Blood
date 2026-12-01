using System.Collections;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Sustos de puerta y de oído (parte del director): alguien justo detrás de la puerta que abres, la puerta que se te
    /// cierra en la cara, y el ruido a tu espalda que, cuando te giras a mirar, ya lo tienes encima.
    /// </summary>
    public sealed partial class TOBScareDirector
    {
        private static readonly string[] CloseUps =
            { "enfermera_sin_cara", "paciente_sin_mandibula", "cadaver_morgue", "larguirucho", "la_que_sale", "cosidos", "cirujano_boca_cosida", "mujer_mojada" };
        private string lastCloseUp = "";

        private TOBScareBody CloseUp(out string id)
        {
            do id = CloseUps[Random.Range(0, CloseUps.Length)]; while (id == lastCloseUp);
            lastCloseUp = id;
            return Creature(id);
        }

        private IEnumerator Jump(float quiet, bool fromSide)
        {
            var b = CloseUp(out string id);
            if (!b) { yield return FaceScare(quiet, fromSide); yield break; }
            string state = id == "mujer_mojada" || id == "la_que_sale" ? "Alert" : "Attack";
            yield return FaceScare(quiet, fromSide, b, state, "Grito_" + id, FaceDistance(id), 1.6f, 0.3f);
        }

        private bool Behind_Door()
        {
            if (busy) return false;
            StartCoroutine(Jump(0f, Random.value < 0.5f)); return true;
        }

        private bool SlamInFace()
        {
            if (busy) return false;
            var d = TOBDoor.Nearest(player.transform.position + Vector3.ProjectOnPlane(Cam.forward, Vector3.up).normalized, 2.4f);
            if (!d || !d.IsOpen || d.isLocker) return false;
            StartCoroutine(SlamRoutine(d)); return true;
        }

        private IEnumerator SlamRoutine(TOBDoor d)
        {
            busy = true;
            d.Close(0.12f);
            Sound("Grito_Cara_" + Random.Range(0, 2), d.transform.position + Vector3.up * 1.4f, 0.55f, 0.6f);
            var cam = player.PlayerCamera; float fov = cam.fieldOfView;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime) { cam.fieldOfView = fov + Random.Range(-5f, 5f) * (1f - t / 0.35f); yield return null; }
            cam.fieldOfView = fov;
            Silence();
            yield return new WaitForSeconds(2.2f);
            Sound("Golpes_Puerta", d.transform.position + Vector3.up * 1.2f, 1f);
            yield return new WaitForSeconds(1.8f);
            // …y cuando te das la vuelta para irte, está ahí
            for (float t = 0f; t < 7f && Alive() && AngleTo(d.transform.position) < 100f; t += Time.deltaTime) yield return null;
            busy = false;
            if (Calm()) yield return Jump(0f, false);
        }

        private bool Listen()
        {
            if (busy) return false;
            StartCoroutine(ListenRoutine()); return true;
        }

        private IEnumerator ListenRoutine()
        {
            busy = true;
            Silence();
            yield return new WaitForSeconds(1.4f);
            Vector3 at = Behind(2.6f);
            string[] noises = { "Susto_Susurro", "Golpes_Puerta", "Susto_Rasguno", "Susto_Llanto", "Voz_detras", "Voz_mateo" };
            Sound(noises[Random.Range(0, noises.Length)], at, 1f);
            // espera a que te gires a mirar de dónde vino
            for (float t = 0f; t < 8f && Alive() && AngleTo(at) > 45f; t += Time.deltaTime) yield return null;
            bool looked = Alive() && AngleTo(at) <= 45f;
            if (looked) yield return new WaitForSeconds(Random.Range(0.5f, 1.1f));     // no hay nada…
            busy = false;
            if (!Calm()) yield break;
            if (looked) yield return Jump(0f, true);
            else Sound("Susto_Susurro", Behind(0.5f), 1f);
        }
    }
}
