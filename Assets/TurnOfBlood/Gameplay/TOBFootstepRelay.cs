using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Receptor del evento «Footstep» que traen las animaciones de caminar de Mateo. Los pasos del jugador ya los suena
    /// MateoAudio según la velocidad; este componente solo evita el aviso «has no receiver» de la consola.
    /// </summary>
    public sealed class TOBFootstepRelay : MonoBehaviour
    {
        public void Footstep() { }
    }
}
