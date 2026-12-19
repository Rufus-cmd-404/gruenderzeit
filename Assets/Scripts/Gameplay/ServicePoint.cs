using UnityEngine;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Zapfsäule oder Werkstatt-Annahme: wirkt auf ein eigenes Fahrzeug in der Nähe.</summary>
    public sealed class ServicePoint : MonoBehaviour, IInteractable
    {
        public enum Kind { FuelPump, Workshop }

        [SerializeField] Kind kind;
        [SerializeField] float vehicleRadius = 9f;

        GameManager Game => GameManager.Instance;

        VehicleController NearbyVehicle()
        {
            VehicleController best = null;
            float bestDist = vehicleRadius;
            foreach (var v in FindObjectsByType<VehicleController>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(v.transform.position, transform.position);
                if (d <= bestDist) { best = v; bestDist = d; }
            }
            return best;
        }

        public string GetPrompt(Interactor i)
        {
            return kind == Kind.FuelPump
                ? Game.T("prompt.refuel", Simulation.Format.Money(Game.Data.Balance.Fuel.PricePerLiterCents), Game.T("currency"))
                : Game.T("prompt.repair");
        }

        public void Interact(Interactor i)
        {
            var v = NearbyVehicle();
            if (v == null) { Game.Show(Game.T("msg.vehicle_not_here")); return; }
            Game.OpenMenu(kind == Kind.FuelPump ? FuelMenu(v.VehicleId) : RepairMenu(v.VehicleId));
        }

        string Money(long cents) => Simulation.Format.Money(cents) + " " + Game.T("currency");

        WorldMenu FuelMenu(string id)
        {
            var state = Game.Sim.Vehicle(id);
            double tank = Game.Sim.Definition(state).TankLiters;
            long perLiter = Game.Data.Balance.Fuel.PricePerLiterCents;
            var menu = new WorldMenu
            {
                Title = Game.T("shop.fuel"),
                Info = () => Game.T("shop.fuel_info", Mathf.RoundToInt((float)state.FuelLiters), tank),
            };
            foreach (int liters in new[] { 10, 20 })
                menu.Options.Add(new WorldMenu.Option
                {
                    Text = Game.T("shop.fuel_liters", liters),
                    Price = Money(liters * perLiter),
                    Enabled = () => tank - state.FuelLiters >= liters && Game.Sim.State.Finance.CanAfford(liters * perLiter),
                    Run = () => Game.Show(Game.Sim.Refuel(id, liters)),
                    CloseAfter = false,
                });
            menu.Options.Add(new WorldMenu.Option
            {
                Text = Game.T("shop.fuel_full"),
                Price = Money(Game.Sim.RefuelCost(id)),
                Run = () => Game.Show(Game.Sim.Refuel(id)),
            });
            return menu;
        }

        WorldMenu RepairMenu(string id)
        {
            var state = Game.Sim.Vehicle(id);
            var menu = new WorldMenu
            {
                Title = Game.T("shop.workshop"),
                Info = () => Game.T("shop.repair_info", Mathf.RoundToInt((float)state.Condition * 100f)),
            };
            long cost = Game.Sim.RepairCost(id);
            menu.Options.Add(new WorldMenu.Option
            {
                Text = Game.T("shop.repair"),
                Detail = Game.T("shop.repair_detail"),
                Price = Money(cost),
                Enabled = () => state.Condition < 0.99 && Game.Sim.State.Finance.CanAfford(cost),
                Run = () => Game.Show(Game.Sim.Repair(id)),
            });
            return menu;
        }
    }
}
