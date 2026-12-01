using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Vive en el objeto del Animator: reenvía los eventos de animación (pasos…) a la IA del monstruo.
    /// (Archivo propio: Unity solo guarda bien un componente si el archivo se llama como la clase.)
    /// </summary>
    public sealed class TOBMonsterAnimRelay : MonoBehaviour
    {
        private TOBMonsterAI ai;
        private void Awake() { ai = GetComponentInParent<TOBMonsterAI>(); }
        public void Footstep() { if (!ai) ai = GetComponentInParent<TOBMonsterAI>(); if (ai) ai.Footstep(); }
        public void KillEvent(string what) { }
        public void AttackHit() { }
    }
}
