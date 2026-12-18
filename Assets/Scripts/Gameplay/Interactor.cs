using UnityEngine;
using UnityEngine.InputSystem;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Hängt an der Kamera: Blickstrahl, E = benutzen, linke Maus = Gegenstand verwenden, G = ablegen.</summary>
    public sealed class Interactor : MonoBehaviour
    {
        [SerializeField] float reach = 2.5f;
        [SerializeField] Transform handAnchor;

        public Pickup Held { get; private set; }
        public string Prompt { get; private set; }

        GameManager Game => GameManager.Instance;

        void Update()
        {
            Prompt = null;
            if (Game.Paused) return;

            IInteractable target = null;
            if (Physics.Raycast(transform.position, transform.forward, out var hit, reach, ~0, QueryTriggerInteraction.Ignore))
                target = hit.collider.GetComponentInParent<IInteractable>();
            if (target is Pickup p && p == Held) target = null;

            if (target != null) Prompt = target.GetPrompt(this);
            else if (Held != null)
                Prompt = string.IsNullOrEmpty(Held.ItemId)
                    ? Game.T("prompt.drop_held")
                    : Game.T("prompt.use_held", Held.DisplayName);

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            if (kb.eKey.wasPressedThisFrame && target != null) target.Interact(this);
            if (mouse.leftButton.wasPressedThisFrame) UseHeld();
            if (kb.gKey.wasPressedThisFrame) Drop();
        }

        public bool TryHold(Pickup pickup)
        {
            if (Held != null) { Game.Show(Game.T("msg.hands_full")); return false; }
            Held = pickup;
            pickup.AttachTo(handAnchor);
            return true;
        }

        void UseHeld()
        {
            if (Held == null || string.IsNullOrEmpty(Held.ItemId)) return;
            Game.Show(Game.Sim.ConsumeItem(Held.ItemId));
            Destroy(Held.gameObject);
            Held = null;
        }

        public void Drop()
        {
            if (Held == null) return;
            Held.Detach(transform.forward * 1.5f);
            Held = null;
        }
    }
}
