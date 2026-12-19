using UnityEngine;
using UnityEngine.InputSystem;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Hängt an der Kamera: Blickstrahl, E = benutzen, F = einsteigen, linke Maus = Gegenstand verwenden, G = ablegen.</summary>
    public sealed class Interactor : MonoBehaviour
    {
        [SerializeField] float reach = 3f;
        [SerializeField] float assistRadius = 0.15f;
        [SerializeField] Transform handAnchor;

        /// <summary>Wie weit der dicke Suchstrahl hinter dem ersten Treffer noch greifen darf (nicht durch Wände).</summary>
        const float AssistDepth = 0.3f;

        public Pickup Held { get; private set; }
        public PlayerController Player { get; private set; }
        public string Prompt { get; private set; }
        public IInteractable Target { get; private set; }

        GameManager Game => GameManager.Instance;

        void Awake() => Player = GetComponentInParent<PlayerController>();

        void Update()
        {
            Prompt = null;
            Target = null;
            if (Game.InputBlocked) return;

            var target = FindTarget();
            Target = target;

            if (target != null) Prompt = target.GetPrompt(this);
            else if (Held != null)
                Prompt = string.IsNullOrEmpty(Held.ItemId)
                    ? Game.T("prompt.drop_held")
                    : Game.T("prompt.use_held", Held.DisplayName);

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            if (kb.eKey.wasPressedThisFrame && target != null) target.Interact(this);
            if (kb.eKey.isPressed && target is IWorkable workable) workable.Work(this, Time.deltaTime);
            if (kb.fKey.wasPressedThisFrame && target is VehicleController vehicle && !Player.InVehicle) vehicle.Enter(Player);
            if (mouse.leftButton.wasPressedThisFrame && !Game.CursorFree) UseHeld();
            if (kb.gKey.wasPressedThisFrame) Drop();
        }

        /// <summary>
        /// Der Spieler liegt auf der Ebene "Ignore Raycast" (DefaultRaycastLayers schließt sie aus),
        /// sonst blockiert der eigene Körper den Strahl.
        /// Erst ein genauer Strahl. Trifft er nichts Benutzbares, hilft ein dicker Suchstrahl, damit auch kleine
        /// Gegenstände leicht zu treffen sind. Der Suchstrahl darf nur knapp hinter den ersten Treffer greifen.
        /// </summary>
        public IInteractable FindTarget()
        {
            Vector3 origin = transform.position, dir = transform.forward;
            float limit = reach;
            if (Physics.Raycast(origin, dir, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var direct = Usable(hit.collider);
                if (direct != null) return direct;
                limit = Mathf.Min(reach, hit.distance + AssistDepth);
            }

            IInteractable best = null;
            float bestDist = float.MaxValue;
            foreach (var h in Physics.SphereCastAll(origin, assistRadius, dir, limit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var candidate = Usable(h.collider);
                if (candidate == null || h.distance <= 0f || h.distance >= bestDist) continue;
                best = candidate;
                bestDist = h.distance;
            }
            return best;
        }

        IInteractable Usable(Collider c)
        {
            var i = c.GetComponentInParent<IInteractable>();
            return i is Pickup p && p == Held ? null : i;
        }

        public bool TryHold(Pickup pickup)
        {
            if (Held != null) { Game.Show(Game.T("msg.hands_full")); return false; }
            Held = pickup;
            pickup.AttachTo(handAnchor);
            GameAudio.Play("pickup");
            return true;
        }

        void UseHeld()
        {
            if (Held == null || string.IsNullOrEmpty(Held.ItemId)) return;
            Game.Show(Game.Sim.ConsumeItem(Held.ItemId));
            RemoveHeld();
        }

        /// <summary>Gegenstand aus der Hand entfernen (verbraucht, eingeladen, abgegeben).</summary>
        public void RemoveHeld()
        {
            if (Held == null) return;
            Destroy(Held.gameObject);
            Held = null;
        }

        public void Drop()
        {
            if (Held == null) return;
            Held.Detach(transform.forward * 1.5f);
            GameAudio.Play("drop");
            Held = null;
        }
    }
}
