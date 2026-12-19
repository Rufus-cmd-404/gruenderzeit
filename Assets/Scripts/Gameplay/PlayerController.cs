using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Gruenderzeit.Gameplay
{
    /// <summary>First-Person-Controller (CharacterController + Input System). Im Fahrzeug nur Umschauen.</summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerController : MonoBehaviour
    {
        const float EyeHeight = 1.65f;

        [SerializeField] Transform cameraPivot;
        [SerializeField] float walkSpeed = 4f;
        [SerializeField] float runSpeed = 6.5f;
        [SerializeField] float jumpHeight = 1.0f;
        [SerializeField] float gravity = -18f;
        [SerializeField] float mouseSensitivity = 0.12f;

        CharacterController controller;
        float pitch, seatYaw;
        float verticalVelocity, stepDistance;
        Vector3 startPosition;
        Quaternion startRotation;

        public bool InVehicle { get; private set; }
        GameManager Game => GameManager.Instance;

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
            Game.SimulationReplaced += RestorePose;
            Game.BeforeSave += StorePose;
        }

        void OnDestroy()
        {
            if (Game == null) return;
            Game.SimulationReplaced -= RestorePose;
            Game.BeforeSave -= StorePose;
        }

        void StorePose()
        {
            if (InVehicle) return; // im Fahrzeug zählt die Fahrzeugposition
            var p = transform.position;
            Game.Sim.State.Player.Pose = new WorldPose { Valid = true, X = p.x, Y = p.y, Z = p.z, Yaw = transform.eulerAngles.y };
        }

        void RestorePose()
        {
            if (InVehicle) LeaveSeat();
            var pose = Game.Sim.State.Player.Pose;
            if (pose.Valid) Teleport(new Vector3((float)pose.X, (float)pose.Y, (float)pose.Z), (float)pose.Yaw);
            else Teleport(startPosition, startRotation.eulerAngles.y);
        }

        public void Teleport(Vector3 position, float yaw)
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            controller.enabled = !InVehicle;
            pitch = 0f;
            verticalVelocity = 0f;
        }

        /// <summary>Kamera wandert auf den Fahrersitz, der Körper wird abgeschaltet.</summary>
        /// <summary>Blickrichtung im Fahrzeug setzen (Prüfwerkzeug).</summary>
        public void LookInSeat(float down, float right)
        {
            pitch = down;
            seatYaw = right;
        }

        public void EnterSeat(Transform seat)
        {
            InVehicle = true;
            controller.enabled = false;
            cameraPivot.SetParent(seat, false);
            cameraPivot.localPosition = Vector3.zero;
            cameraPivot.localRotation = Quaternion.identity;
            pitch = 0f;
            seatYaw = 0f;
        }

        public void LeaveSeat()
        {
            InVehicle = false;
            cameraPivot.SetParent(transform, false);
            cameraPivot.localPosition = new Vector3(0f, EyeHeight, 0f);
            cameraPivot.localRotation = Quaternion.identity;
            pitch = 0f;
            controller.enabled = true;
        }

        /// <summary>Schrittgeräusch nach dem Namen des Materials unter den Füßen.</summary>
        string StepSound()
        {
            if (!Physics.Raycast(transform.position + Vector3.up * 0.3f, Vector3.down, out var hit, 1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                || !hit.collider.TryGetComponent<Renderer>(out var r) || r.sharedMaterial == null) return "step_hard";
            string m = r.sharedMaterial.name;
            return m.StartsWith("Grass") ? "step_grass" : m.StartsWith("Wood") ? "step_wood" : "step_hard";
        }

        void Update()
        {
            if (Game.InputBlocked) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            // Mit offenem Handy gehört die Maus der Oberfläche; umsehen mit gehaltener rechter Taste
            bool canLook = !Game.CursorFree || mouse.rightButton.isPressed;
            Vector2 look = canLook ? mouse.delta.ReadValue() * mouseSensitivity : Vector2.zero;
            if (InVehicle)
            {
                seatYaw = Mathf.Clamp(seatYaw + look.x, -120f, 120f);
                pitch = Mathf.Clamp(pitch - look.y, -60f, 60f);
                cameraPivot.localRotation = Quaternion.Euler(pitch, seatYaw, 0f);
                return;
            }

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

            if (!controller.isGrounded || move == Vector2.zero) return;
            stepDistance += speed * Time.deltaTime;
            if (stepDistance < (speed > walkSpeed ? 2.4f : 1.7f)) return;
            stepDistance = 0f;
            GameAudio.Play(StepSound());
        }
    }
}
