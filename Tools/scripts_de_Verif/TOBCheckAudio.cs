using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TurnOfBlood.EditorTools
{
    /// <summary>Solo en la copia de pruebas: comprueba que cada sonido cambiado se carga por su nombre.</summary>
    public static class TOBCheckAudio
    {
        public static void Run()
        {
            var log = new StringBuilder();
            foreach (var n in new[] { "Puerta_Abrir_0", "Puerta_Abrir_1", "Puerta_Abrir_2", "Puerta_Cerrar_Suave", "Jugador_Respira_Miedo_Loop", "Jugador_Respira_Escondido_Loop",
                     "M2_Respira_Loop", "M3_Paso_0", "M3_Paso_1", "M3_Paso_2", "M3_Paso_3", "Zarpazo_Impacto", "Zarpazo_Impacto_2", "Kill_Cuerpo_Cae", "Taquilla_Abrir", "Taquilla_Cerrar" })
            {
                var all = Resources.LoadAll<AudioClip>("TOBSonidos/Monstruos").Count(c => c.name == n);
                var clip = Resources.Load<AudioClip>("TOBSonidos/Monstruos/" + n);
                log.AppendLine($"{n}: {(clip ? $"{clip.length:F2} s" : "NO CARGA")} (archivos con ese nombre: {all})");
            }
            File.WriteAllText("Logs/CheckAudio.txt", log.ToString());
        }
    }
}
