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

        public void Interact(Interactor i) => Game.Show(Game.Sim.BuyProperty(propertyId));
    }
}
