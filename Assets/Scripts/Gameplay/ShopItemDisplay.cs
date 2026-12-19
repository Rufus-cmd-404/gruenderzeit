using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Ware in der Auslage. E öffnet das Menü mit allen Waren des Ladens, Gekauftes landet direkt in der Hand.</summary>
    public sealed class ShopItemDisplay : MonoBehaviour, IInteractable
    {
        [SerializeField] string itemId;
        [SerializeField] GameObject visualTemplate;

        GameManager Game => GameManager.Instance;

        public string GetPrompt(Interactor i) => Game.T("prompt.shop");

        public string ItemId => itemId;

        public void Interact(Interactor i)
        {
            var menu = new WorldMenu { Title = Game.T("shop.kiosk") };
            foreach (var display in transform.parent.GetComponentsInChildren<ShopItemDisplay>())
            {
                var shown = display;
                var item = Game.Data.Items.Find(shown.itemId);
                menu.Options.Add(new WorldMenu.Option
                {
                    Text = Game.Sim.ItemName(item.Id),
                    Detail = Effects(item),
                    Price = Simulation.Format.Money(item.PriceCents) + " " + Game.T("currency"),
                    Enabled = () => Game.Sim.State.Finance.CanAfford(item.PriceCents),
                    Run = () => shown.Buy(i),
                });
            }
            Game.OpenMenu(menu);
        }

        /// <summary>Wirkung als Symbole mit Zahl, z. B. ":food: +15 :water: -5".</summary>
        string Effects(Simulation.ItemDefinition item)
        {
            var parts = new System.Collections.Generic.List<string>();
            void Part(string icon, double value)
            {
                if (value != 0) parts.Add($":{icon}: {(value > 0 ? "+" : "")}{value}");
            }
            Part("food", item.Hunger);
            Part("water", item.Thirst);
            Part("energy", item.Energy);
            return string.Join(" ", parts);
        }

        public void Buy(Interactor i)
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
