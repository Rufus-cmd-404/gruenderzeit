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
            string cur = Game.T("currency");
            if (kind == Kind.FuelPump)
                return Game.T("prompt.refuel", Simulation.Format.Money(Game.Data.Balance.Fuel.PricePerLiterCents), cur);
            var v = NearbyVehicle();
            return v == null ? Game.T("prompt.repair_ok")
                : Game.T("prompt.repair", Simulation.Format.Money(Game.Sim.RepairCost(v.VehicleId)), cur);
        }

        public void Interact(Interactor i)
        {
            var v = NearbyVehicle();
            if (v == null) { Game.Show(Game.T("msg.vehicle_not_here")); return; }
            Game.Show(kind == Kind.FuelPump ? Game.Sim.Refuel(v.VehicleId) : Game.Sim.Repair(v.VehicleId));
        }
    }
}
