using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>Conecta en ejecución la silla con el puesto del guardia (los delegados no se serializan en la escena).</summary>
    public sealed class TOBGuardBoot : MonoBehaviour
    {
        public TOBInteractable chair;

        private void Start()
        {
            var post = GetComponent<TOBGuardPost>();
            if (!chair || !post) return;
            chair.available = () => post.CanSit;
            chair.use = p => post.OnSit(p);
        }
    }
}
