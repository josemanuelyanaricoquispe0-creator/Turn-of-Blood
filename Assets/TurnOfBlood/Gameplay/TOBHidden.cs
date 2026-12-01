using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>
    /// Oculta de forma definitiva una pieza original que fue reemplazada. No basta con desactivar el Renderer: el control de
    /// visibilidad del mapa original (TOBMapRuntimeV013) lo vuelve a encender al jugar. El collider sigue funcionando.
    /// </summary>
    public sealed class TOBHidden : MonoBehaviour
    {
        private void Awake()
        {
            foreach (var r in GetComponents<Renderer>()) r.forceRenderingOff = true;
        }
    }
}
