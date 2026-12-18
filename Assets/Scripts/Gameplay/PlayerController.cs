using UnityEngine;
using UnityEngine.InputSystem;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Einfacher First-Person-Controller (CharacterController + Input System).</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        [SerializeField] Transform cameraPivot;
        [SerializeField] float walkSpeed = 4f;
        [SerializeField] float runSpeed = 6.5f;
        [SerializeField] float jumpHeight = 1.0f;
        [SerializeField] float gravity = -18f;
        [SerializeField] float mouseSensitivity = 0.12f;

        CharacterController controller;
        float pitch;
        float verticalVelocity;
        Vector3 startPosition;
        Quaternion startRotation;

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            startPosition = transform.position;
            startRotation = transform.rotation;
        }

        void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            GameManager.Instance.SimulationReplaced += ResetPosition;
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.SimulationReplaced -= ResetPosition;
        }

        /// <summary>M0: Spielerposition wird nicht gespeichert, nach Laden/Neustart geht es zum Startpunkt.</summary>
        void ResetPosition()
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(startPosition, startRotation);
            controller.enabled = true;
        }

        void Update()
        {
            if (GameManager.Instance.Paused) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            Vector2 look = mouse.delta.ReadValue() * mouseSensitivity;
            transform.Rotate(0f, look.x, 0f);
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);

            Vector2 move = Vector2.zero;
            if (kb.wKey.isPressed) move.y += 1;
            if (kb.sKey.isPressed) move.y -= 1;
            if (kb.dKey.isPressed) move.x += 1;
            if (kb.aKey.isPressed) move.x -= 1;
            move = Vector2.ClampMagnitude(move, 1f);
            float speed = kb.leftShiftKey.isPressed ? runSpeed : walkSpeed;
            Vector3 horizontal = (transform.right * move.x + transform.forward * move.y) * speed;

            if (controller.isGrounded)
            {
                verticalVelocity = -2f;
                if (kb.spaceKey.wasPressedThisFrame) verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            }
            verticalVelocity += gravity * Time.deltaTime;
            controller.Move((horizontal + Vector3.up * verticalVelocity) * Time.deltaTime);
        }
    }
}
