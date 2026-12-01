using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Datos de la animación de muerte de un monstruo (huesos ancla del FBX, tiempos y sonidos). Los rellena el importador.
    /// </summary>
    public sealed class TOBKillRig : MonoBehaviour
    {
        public enum Kind { Crush, Split }

        [System.Serializable]
        public struct Cue { public float time; public string clip; public float volume; public bool atMonster; }

        public Kind kind;
        public string killState = "Kill";
        public Transform victimHead, victimBody, victimUpper, victimLower, lookAt;
        public float clipLength = 6f, grabTime = 0.84f, burstTime = 3.34f, releaseTime = 3.3f, snapTime = 3f;
        public Cue[] cues;
    }
}
