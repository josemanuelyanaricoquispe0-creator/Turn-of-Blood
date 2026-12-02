using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace TurnOfBlood
{
    /// <summary>
    /// Jugador Mateo: movimiento con CharacterController (las animaciones son "in place"),
    /// camara en primera persona (ojos) o tercera persona (V), agacharse (C / Ctrl) y saltar (Espacio).
    /// La capa base del Animator se maneja desde aqui; el equipo (linterna/camara/cuaderno) lo maneja MateoEquipment.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class MateoPlayerController : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private Animator animator;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform eyeSocket;
        [SerializeField] private Renderer[] headRenderers;

        [Header("Velocidades (m/s) - coinciden con el paso de las animaciones")]
        [SerializeField] private float walkSpeed = 1.5f;
        [SerializeField] private float runSpeed = 4.3f;
        [SerializeField] private float crouchSpeed = 0.45f;
        [SerializeField] private float acceleration = 7f;
        [SerializeField] private float gravity = -18f;
        [SerializeField] private float jumpVelocity = 4.6f;

        [Header("Camara")]
        [SerializeField] private bool firstPerson = true;
        [SerializeField] private float mouseSensitivity = 0.12f;
        [SerializeField] private float firstPersonForwardOffset = 0.07f;
        [SerializeField] private float thirdPersonDistance = 2.6f;
        [SerializeField] private float thirdPersonHeight = 1.55f;
        [SerializeField] private float thirdPersonSide = 0.35f;

        [Header("Capsula")]
        [SerializeField] private float standHeight = 1.8f;
        [SerializeField] private float crouchHeight = 1.15f;

        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private const string Loco = "Locomocion", Crouch = "Agachado";

        private enum Phase { Ground, CrouchEnter, Crouched, CrouchExit, JumpStart, JumpAir, JumpLand }

        private CharacterController cc;
        private Phase phase = Phase.Ground;
        private Vector3 planarVelocity;
        private float verticalVelocity, yaw, pitch, ungroundedTime;
        private bool jumpApplied, cursorLocked;

        public bool FirstPerson => firstPerson;
        public bool InputEnabled => cursorLocked;
        public Camera PlayerCamera => playerCamera;
        /// <summary>Lo activa el menu de pausa: congela el control del jugador.</summary>
        public static bool MenuOpen;
        /// <summary>Si hay menu de pausa en la escena, Esc lo gestiona el menu.</summary>
        public static bool EscHandledByMenu;
        public void ResumeControl() => SetCursor(true);
        public void ReleaseControl() => SetCursor(false);
        public float Yaw => yaw;
        /// <summary>true = otro script (muerte, escena de corte) controla la camara.</summary>
        public bool CameraOverride;
        /// <summary>Bloquea el movimiento pero deja mirar (escondites, escenas).</summary>
        public bool MoveLocked;
        /// <summary>Sentado o en mitad de una animación: el ratón no gira el cuerpo (si no, parecía que se movía).</summary>
        public bool BodyLocked;
        /// <summary>Limita la mirada alrededor de LookCenterYaw (dentro de un armario).</summary>
        public bool LookClamp;
        public float LookCenterYaw, LookRange = 55f;
        /// <summary>Golpes de camara (daño): se aplican a la vista y se apagan solos.</summary>
        public float KickPitch, KickYaw, KickRoll;
        public void Teleport(Vector3 pos, float newYaw)
        {
            if (cc == null) cc = GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, newYaw, 0f));
            yaw = newYaw; pitch = 0f; planarVelocity = Vector3.zero; verticalVelocity = 0f;
            if (cc) cc.enabled = true;
        }
        public void SetYaw(float y) { yaw = y; }
        public bool IsCrouched => phase is Phase.CrouchEnter or Phase.Crouched;

        public void Configure(Animator anim, Camera cam, Transform eyes, Renderer[] head)
        {
            animator = anim; playerCamera = cam; eyeSocket = eyes; headRenderers = head;
        }

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        }

        private void Start()
        {
            SetCursor(true);
            ApplyHeadVisibility();
        }

        private void Update()
        {
            Keyboard k = Keyboard.current;
            Mouse m = Mouse.current;
            if (k == null || m == null) return;
            if (MenuOpen) return;
            if (k.escapeKey.wasPressedThisFrame && !EscHandledByMenu) SetCursor(false);
            if (m.leftButton.wasPressedThisFrame && !cursorLocked) SetCursor(true);
            if (!firstPerson) { firstPerson = true; ApplyHeadVisibility(); }      // el juego es solo en primera persona (se quitó la tecla V)

            if (cursorLocked)
            {
                Vector2 d = m.delta.ReadValue() * mouseSensitivity * TurnOfBlood.UI.TOBSettings.Sensitivity;
                if (TurnOfBlood.UI.TOBSettings.InvertY) d.y = -d.y;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
                if (LookClamp) yaw = LookCenterYaw + Mathf.Clamp(Mathf.DeltaAngle(LookCenterYaw, yaw), -LookRange, LookRange);
                if (!BodyLocked) transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }

            Vector2 input = Vector2.zero;
            if (cursorLocked)
            {
                if (k.wKey.isPressed) input.y += 1f;
                if (k.sKey.isPressed) input.y -= 1f;
                if (k.dKey.isPressed) input.x += 1f;
                if (k.aKey.isPressed) input.x -= 1f;
            }
            if (MoveLocked) input = Vector2.zero;
            input = Vector2.ClampMagnitude(input, 1f);
            bool run = k.leftShiftKey.isPressed && input.y > 0.1f && !MoveLocked;

            if (!MoveLocked) HandleStates(k);

            float target = phase switch
            {
                Phase.Crouched or Phase.CrouchEnter or Phase.CrouchExit => crouchSpeed,
                _ => run ? runSpeed : walkSpeed
            };
            if (phase is Phase.CrouchEnter or Phase.CrouchExit or Phase.JumpLand) target *= 0.5f;
            Vector3 wish = (transform.right * input.x + transform.forward * input.y) * target;
            planarVelocity = Vector3.MoveTowards(planarVelocity, wish, acceleration * Time.deltaTime);

            if (cc.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
            verticalVelocity += gravity * Time.deltaTime;
            if (cc.enabled) cc.Move((planarVelocity + Vector3.up * verticalVelocity) * Time.deltaTime);

            ungroundedTime = cc.isGrounded ? 0f : ungroundedTime + Time.deltaTime;
            if (animator) animator.SetFloat(SpeedId, planarVelocity.magnitude, 0.08f, Time.deltaTime);

            float h = IsCrouched ? crouchHeight : standHeight;
            cc.height = Mathf.MoveTowards(cc.height, h, 2.5f * Time.deltaTime);
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
        }

        private void HandleStates(Keyboard k)
        {
            AnimatorStateInfo st = animator ? animator.GetCurrentAnimatorStateInfo(0) : default;
            bool crouchKey = k.cKey.wasPressedThisFrame || k.leftCtrlKey.wasPressedThisFrame;
            switch (phase)
            {
                case Phase.Ground:
                    if (k.spaceKey.wasPressedThisFrame && cc.isGrounded) { Play("Jump_Start", 0.08f); phase = Phase.JumpStart; jumpApplied = false; }
                    else if (crouchKey) { Play("Crouch_Enter", 0.12f); phase = Phase.CrouchEnter; }
                    else if (ungroundedTime > 0.25f && verticalVelocity < -3f) { Play("Jump_Air", 0.2f); phase = Phase.JumpAir; }
                    break;
                case Phase.CrouchEnter:
                    if (st.IsName("Crouch_Enter") && st.normalizedTime >= 0.97f) { Play(Crouch, 0.1f); phase = Phase.Crouched; }
                    break;
                case Phase.Crouched:
                    if (crouchKey && CanStand()) { Play("Crouch_Exit", 0.12f); phase = Phase.CrouchExit; }
                    break;
                case Phase.CrouchExit:
                    if (st.IsName("Crouch_Exit") && st.normalizedTime >= 0.97f) { Play(Loco, 0.12f); phase = Phase.Ground; }
                    break;
                case Phase.JumpStart:
                    if (st.IsName("Jump_Start"))
                    {
                        if (!jumpApplied && st.normalizedTime >= 0.55f) { verticalVelocity = jumpVelocity; jumpApplied = true; }
                        if (jumpApplied && st.normalizedTime >= 0.97f) { Play("Jump_Air", 0.1f); phase = Phase.JumpAir; }
                    }
                    if (jumpApplied && cc.isGrounded && verticalVelocity <= 0f) { Play("Jump_Land", 0.08f); phase = Phase.JumpLand; }
                    break;
                case Phase.JumpAir:
                    if (cc.isGrounded && verticalVelocity <= 0f) { Play("Jump_Land", 0.08f); phase = Phase.JumpLand; }
                    break;
                case Phase.JumpLand:
                    if (st.IsName("Jump_Land") && st.normalizedTime >= 0.95f) { Play(Loco, 0.15f); phase = Phase.Ground; }
                    break;
            }
        }

        private bool CanStand()
        {
            Vector3 bottom = transform.position + Vector3.up * (cc.radius + 0.05f);
            return !Physics.SphereCast(bottom, cc.radius * 0.95f, Vector3.up, out _, standHeight - cc.radius * 2f,
                ~0, QueryTriggerInteraction.Ignore);
        }

        private void Play(string state, float fade)
        {
            if (animator) animator.CrossFadeInFixedTime(state, fade, 0);
        }

        private void LateUpdate()
        {
            if (playerCamera == null || CameraOverride) return;
            KickPitch = Mathf.MoveTowards(KickPitch, 0f, (4f + Mathf.Abs(KickPitch) * 6f) * Time.deltaTime);
            KickYaw = Mathf.MoveTowards(KickYaw, 0f, (4f + Mathf.Abs(KickYaw) * 6f) * Time.deltaTime);
            KickRoll = Mathf.MoveTowards(KickRoll, 0f, (6f + Mathf.Abs(KickRoll) * 5f) * Time.deltaTime);
            Quaternion look = Quaternion.Euler(pitch + KickPitch, yaw + KickYaw, KickRoll);
            Transform c = playerCamera.transform;
            if (firstPerson && eyeSocket != null)
            {
                c.SetPositionAndRotation(eyeSocket.position + transform.forward * firstPersonForwardOffset, look);
            }
            else
            {
                Vector3 pivot = transform.position + Vector3.up * (IsCrouched ? thirdPersonHeight * 0.7f : thirdPersonHeight);
                Vector3 desired = pivot + look * new Vector3(thirdPersonSide, 0f, -thirdPersonDistance);
                Vector3 dir = desired - pivot;
                if (Physics.SphereCast(pivot, 0.2f, dir.normalized, out RaycastHit hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(transform))
                    desired = pivot + dir.normalized * Mathf.Max(0.3f, hit.distance - 0.05f);
                c.SetPositionAndRotation(desired, look);
            }
        }

        private void ApplyHeadVisibility()
        {
            if (headRenderers == null) return;
            foreach (Renderer r in headRenderers)
                if (r) r.shadowCastingMode = firstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        private void SetCursor(bool locked)
        {
            cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
