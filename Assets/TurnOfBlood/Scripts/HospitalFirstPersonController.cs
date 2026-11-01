using UnityEngine;
using UnityEngine.InputSystem;

namespace TurnOfBlood
{
    /// <summary>Minimal first person controller used by the generated hospital prototype.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class HospitalFirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.2f;
        [SerializeField] private float runSpeed = 7f;
        [SerializeField] private float gravity = -22f;
        [SerializeField] private float interactionRange = 3f;
        [Header("Look")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float mouseSensitivity = 0.12f;

        private CharacterController characterController;
        private float verticalVelocity;
        private float pitch;
        private bool cursorLocked;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            if (cameraPivot == null && Camera.main != null)
                cameraPivot = Camera.main.transform;
        }

        private void Start() => SetCursor(true);

        private void Update()
        {
            if (Keyboard.current == null || Mouse.current == null) return;
            if (Keyboard.current.escapeKey.wasPressedThisFrame) SetCursor(false);
            if (Mouse.current.leftButton.wasPressedThisFrame && !cursorLocked) SetCursor(true);

            if (cursorLocked)
            {
                Look();
                Move();
                if (Keyboard.current.eKey.wasPressedThisFrame) TryInteract();
            }
        }

        private void Look()
        {
            Vector2 delta = Mouse.current.delta.ReadValue() * mouseSensitivity;
            pitch = Mathf.Clamp(pitch - delta.y, -82f, 82f);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            transform.Rotate(Vector3.up * delta.x);
        }

        private void Move()
        {
            Vector2 input = Vector2.zero;
            if (Keyboard.current.wKey.isPressed) input.y += 1f;
            if (Keyboard.current.sKey.isPressed) input.y -= 1f;
            if (Keyboard.current.dKey.isPressed) input.x += 1f;
            if (Keyboard.current.aKey.isPressed) input.x -= 1f;
            input = Vector2.ClampMagnitude(input, 1f);

            float speed = (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed)
                ? runSpeed : walkSpeed;
            Vector3 movement = transform.right * input.x + transform.forward * input.y;
            if (characterController.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
            movement.y = verticalVelocity;
            characterController.Move(movement * speed * Time.deltaTime);
        }

        private void TryInteract()
        {
            if (cameraPivot == null) return;
            if (Physics.Raycast(cameraPivot.position, cameraPivot.forward, out RaycastHit hit, interactionRange,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                HospitalDoor door = hit.collider.GetComponentInParent<HospitalDoor>();
                if (door != null) door.Toggle();
            }
        }

        private void SetCursor(bool locked)
        {
            cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
