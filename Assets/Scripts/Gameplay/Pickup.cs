using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Gegenstand, den man aufheben kann. Mit ItemId (z. B. "sandwich") auch verzehrbar.</summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class Pickup : MonoBehaviour, IInteractable
    {
        [SerializeField] string itemId;
        [SerializeField] string nameKey = "object.box";
        [SerializeField] string toolId;

        public string ItemId => itemId;
        /// <summary>Werkzeug für WorkSpots, z. B. "mop", sonst null.</summary>
        public string ToolId => string.IsNullOrEmpty(toolId) ? null : toolId;
        public string DisplayName => string.IsNullOrEmpty(itemId)
            ? GameManager.Instance.T(nameKey)
            : GameManager.Instance.Sim.ItemName(itemId);

        Rigidbody body;
        Collider[] colliders;

        void Awake()
        {
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>();
        }

        public void Setup(string id) => itemId = id;

        public string GetPrompt(Interactor i) => GameManager.Instance.T("prompt.pickup", DisplayName);
        public void Interact(Interactor i) => i.TryHold(this);

        public void AttachTo(Transform anchor)
        {
            body.isKinematic = true;
            foreach (var c in colliders) c.enabled = false;
            transform.SetParent(anchor, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
        }

        public void Detach(Vector3 throwVelocity)
        {
            transform.SetParent(null, true);
            foreach (var c in colliders) c.enabled = true;
            body.isKinematic = false;
            body.linearVelocity = throwVelocity;
        }
    }
}
