using UnityEngine;

namespace TurnOfBlood
{
    /// <summary>A light-weight hinged door.  The generator places the pivot at its hinge.</summary>
    public sealed class HospitalDoor : MonoBehaviour
    {
        [SerializeField] private float openAngle = 92f;
        [SerializeField] private float openSpeed = 220f;
        [SerializeField] private bool startsOpen;

        private bool isOpen;
        private Quaternion closedRotation;
        private Quaternion openRotation;

        private void Awake()
        {
            closedRotation = transform.localRotation;
            openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
            isOpen = startsOpen;
            if (startsOpen) transform.localRotation = openRotation;
        }

        private void Update()
        {
            Quaternion target = isOpen ? openRotation : closedRotation;
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, target, openSpeed * Time.deltaTime);
        }

        public void Toggle() => isOpen = !isOpen;
    }
}
