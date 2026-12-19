using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Verkaufsschild vor einem Gebäude. E = kaufen.</summary>
    public sealed class SaleSign : MonoBehaviour, IInteractable
    {
        [SerializeField] string propertyId;

        GameManager Game => GameManager.Instance;

        public string GetPrompt(Interactor i) => Game.T("prompt.buy", Game.T("property." + propertyId),
            Simulation.Format.Money(Game.Data.Properties.Find(propertyId).PriceCents) + " " + Game.T("currency"));

        public void Interact(Interactor i)
        {
            long price = Game.Data.Properties.Find(propertyId).PriceCents;
            var menu = new WorldMenu { Title = Game.T("property." + propertyId), Info = () => Game.T("property_info." + propertyId) };
            menu.Options.Add(new WorldMenu.Option
            {
                Text = Game.T("shop.property"),
                Price = Simulation.Format.Money(price) + " " + Game.T("currency"),
                Enabled = () => Game.Sim.State.Finance.CanAfford(price),
                Run = () => Game.Show(Game.Sim.BuyProperty(propertyId)),
            });
            Game.OpenMenu(menu);
        }
    }
}
