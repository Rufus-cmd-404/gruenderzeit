using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Werkzeug kehrt an seinen Platz zurück, wenn ein Spiel neu gestartet oder geladen wird.</summary>
    [RequireComponent(typeof(Pickup))]
    public sealed class ToolHome : MonoBehaviour
    {
        Vector3 position;
        Quaternion rotation;

        void Start()
        {
            position = transform.position;
            rotation = transform.rotation;
            GameManager.Instance.SimulationReplaced += Return;
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.SimulationReplaced -= Return;
        }

        void Return()
        {
            var interactor = GetComponentInParent<Interactor>();
            if (interactor != null) interactor.Drop();
            var body = GetComponent<Rigidbody>();
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.position = position;
            body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
        }
    }
}
