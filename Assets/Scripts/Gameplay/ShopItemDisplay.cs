using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Ware in der Auslage. E = kaufen, die Ware landet direkt in der Hand.</summary>
    public sealed class ShopItemDisplay : MonoBehaviour, IInteractable
    {
        [SerializeField] string itemId;
        [SerializeField] GameObject visualTemplate;

        GameManager Game => GameManager.Instance;

        public string GetPrompt(Interactor i)
        {
            var item = Game.Data.Items.Find(itemId);
            return item == null ? null : Game.T("prompt.buy", Game.Sim.ItemName(itemId), Simulation.Format.Money(item.PriceCents) + " " + Game.T("currency"));
        }

        public void Interact(Interactor i)
        {
            if (i.Held != null) { Game.Show(Game.T("msg.hands_full")); return; }
            var result = Game.Sim.BuyItem(itemId);
            Game.Show(result);
            if (!result.Success) return;

            var copy = Instantiate(visualTemplate);
            copy.name = itemId;
            foreach (var c in copy.GetComponentsInChildren<Collider>()) c.enabled = true;
            copy.AddComponent<Rigidbody>();
            var pickup = copy.AddComponent<Pickup>();
            pickup.Setup(itemId);
            i.TryHold(pickup);
        }
    }
}
