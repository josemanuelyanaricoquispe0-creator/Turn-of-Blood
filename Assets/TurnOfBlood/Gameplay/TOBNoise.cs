using System;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Registro de ruidos del mundo (alarma de auto, generador, puerta que revienta, gritos). Quien hace ruido llama a Emit;
    /// el director de cacerías y los monstruos escuchan Emitted y van hacia el último ruido fuerte.
    /// </summary>
    public static class TOBNoise
    {
        /// <summary>posición, radio en metros, quién lo hizo.</summary>
        public static event Action<Vector3, float, string> Emitted;
        public static Vector3 LastPosition { get; private set; }
        public static float LastRadius { get; private set; }
        public static float LastTime { get; private set; } = -999f;
        public static string LastSource { get; private set; } = "";

        public static void Emit(Vector3 position, float radius, string source = "")
        {
            LastPosition = position; LastRadius = radius; LastTime = Time.time; LastSource = source;
            Emitted?.Invoke(position, radius, source);
        }

        public static float Age => Time.time - LastTime;
    }
}
