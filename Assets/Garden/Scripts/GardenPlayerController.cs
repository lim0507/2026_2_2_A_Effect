using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SkillTree.Garden
{
    /// <summary>
    /// Small self-contained third-person controller for the garden scene.
    /// It uses the project's Input System package, so it works with Unity's
    /// "Input System Package (New)" project setting.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class GardenPlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float sprintSpeed = 7f;
        [SerializeField] private float jumpHeight = 1.25f;
        [SerializeField] private float gravity = -22f;

        [Header("Camera")]
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Camera followCamera;
        [SerializeField] private float lookSensitivity = 0.12f;
        [SerializeField] private float minimumPitch = -28f;
        [SerializeField] private float maximumPitch = 62f;
        [SerializeField] private bool lockCursorOnPlay = true;

        private CharacterController characterController;
        private float verticalVelocity;
        private float pitch = 12f;
        private float yaw;

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            yaw = transform.eulerAngles.y;
        }

        private void Start()
        {
            if (lockCursorOnPlay) LockCursor();
        }

        private void Update()
        {
            HandleCursor();
            HandleLook();

            if (characterController == null) return;

            bool grounded = characterController.isGrounded;
            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;
            if (grounded && JumpPressed())
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);

            verticalVelocity += gravity * Time.deltaTime;
            Vector2 input = ReadMovement();
            Vector3 direction = transform.right * input.x + transform.forward * input.y;
            if (direction.sqrMagnitude > 1f) direction.Normalize();

            float speed = SprintHeld() ? sprintSpeed : walkSpeed;
            Vector3 motion = direction * speed + Vector3.up * verticalVelocity;
            characterController.Move(motion * Time.deltaTime);
        }

        /// <summary>Used by the editor scene builder to wire the generated camera safely.</summary>
        public void Configure(Transform pivot, Camera camera)
        {
            cameraPivot = pivot;
            followCamera = camera;
        }

        private void HandleCursor()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (lockCursorOnPlay && mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                LockCursor();
            }
#endif
        }

        private void HandleLook()
        {
            if (Cursor.lockState != CursorLockMode.Locked) return;

#if ENABLE_INPUT_SYSTEM
            Mouse mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;
            yaw += delta.x;
            pitch = Mathf.Clamp(pitch - delta.y, minimumPitch, maximumPitch);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (cameraPivot != null) cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
#endif
        }

        private Vector2 ReadMovement()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return Vector2.zero;

            float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f) -
                      (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
            float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f) -
                      (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
            return new Vector2(x, y).normalized;
#else
            return Vector2.zero;
#endif
        }

        private bool SprintHeld()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            return keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
#else
            return false;
#endif
        }

        private bool JumpPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
            return false;
#endif
        }

        private static void LockCursor()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }
}
