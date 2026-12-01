using System;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Salud mental de Mateo (0 a 100). Baja con los sustos, al ver criaturas y al andar solo por el hospital; sube en la garita y al
    /// marcar rondas. En 0 se desmaya (muerte por colapso). La mala racha se multiplica según la noche (TOBNight.Multiplier).
    /// </summary>
    public static class TOBSanity
    {
        public static float Value { get; private set; } = 100f;
        public static string LastCause { get; private set; } = "";
        public static bool Collapsed => Value <= 0f;
        public static event Action<float, string> Hurt;

        public static void Reset() { Value = 100f; LastCause = ""; }

        /// <summary>Un susto o una herida mental. El tamaño ya viene pensado para la noche 1; se multiplica solo.</summary>
        public static void Hit(float amount, string cause = "")
        {
            if (amount <= 0f || !TOBNight.Running) return;
            float real = amount * TOBNight.Multiplier;
            Value = Mathf.Max(0f, Value - real);
            LastCause = cause;
            Hurt?.Invoke(real, cause);
        }

        public static void Heal(float amount) { Value = Mathf.Min(100f, Value + amount); }

        /// <summary>Solo para pruebas y depuración.</summary>
        public static void Set(float value) { Value = Mathf.Clamp(value, 0f, 100f); }
    }
}
