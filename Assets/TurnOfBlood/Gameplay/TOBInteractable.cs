using System;
using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>Objeto con el que se interactúa con la tecla E (silla, computadora...). El aviso lo dibuja TOBInteractor.</summary>
    public sealed class TOBInteractable : MonoBehaviour
    {
        public string prompt = "E — Usar";
        public Func<bool> available;
        public Action<MateoPlayerController> use;
        public bool Available => available == null || available();

        [Tooltip("0 = basta pulsar E. Mayor que 0 = hay que MANTENER E tantos segundos (sale una barra); al completarse se llama a «use».")]
        public float holdSeconds;
        /// <summary>Mientras se mantiene E: progreso de 0 a 1 en cada fotograma (para sonidos o luces que suben poco a poco).</summary>
        public Action<MateoPlayerController, float> holding;
        /// <summary>Se soltó E antes de terminar.</summary>
        public Action<MateoPlayerController> holdCancelled;
        public float Progress { get; set; }
    }
}
