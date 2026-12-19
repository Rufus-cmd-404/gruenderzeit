using System;

namespace Gruenderzeit.Simulation
{
    /// <summary>Fahrzeug-Regeln: Verbrauch, Unfallschaden, Tanken, Reparatur.</summary>
    public sealed partial class GameSimulation
    {
        /// <summary>Aufrunden auf ganze Cent, ohne Gleitkomma-Rauschen (36000,000000004 → 36000).</summary>
        static long CeilCents(double cents) => (long)Math.Ceiling(Math.Round(cents, 6));

        public VehicleState Vehicle(string id) =>
            State.Vehicles.Find(v => v.Id == id) ?? throw new ArgumentException("Unbekanntes Fahrzeug: " + id);

        public VehicleDefinition Definition(VehicleState v) => Data.Vehicles.Find(v.DefinitionId);

        /// <summary>Merkt sich, in welchem Fahrzeug der Spieler sitzt (null = zu Fuß).</summary>
        public void SetPlayerVehicle(string vehicleId) => State.Player.InVehicleId = vehicleId;

        public bool HasFuel(string vehicleId) => Vehicle(vehicleId).FuelLiters > 0;

        /// <summary>Leistung sinkt mit dem Zustand: neu 100 %, Schrott 50 %.</summary>
        public double PerformanceFactor(string vehicleId) => 0.5 + 0.5 * Vehicle(vehicleId).Condition;

        /// <summary>Gefahrene Strecke verbucht Sprit und Kilometerstand.</summary>
        public void Drive(string vehicleId, double km)
        {
            if (km <= 0) return;
            var v = Vehicle(vehicleId);
            v.OdometerKm += km;
            v.FuelLiters = Math.Max(0, v.FuelLiters - km * Definition(v).ConsumptionLitersPer100Km / 100.0);
        }

        /// <summary>Unfall mit Aufprallgeschwindigkeit in km/h. Gibt den Schaden (0–1) zurück.</summary>
        public double ApplyCollision(string vehicleId, double impactKmh)
        {
            var v = Vehicle(vehicleId);
            var def = Definition(v);
            if (impactKmh <= def.DamageThresholdKmh) return 0;
            double damage = Math.Min(v.Condition, (impactKmh - def.DamageThresholdKmh) * def.DamagePerKmh);
            v.Condition -= damage;
            return damage;
        }

        public long RefuelCost(string vehicleId)
        {
            var v = Vehicle(vehicleId);
            return CeilCents((Definition(v).TankLiters - v.FuelLiters) * Data.Balance.Fuel.PricePerLiterCents);
        }

        /// <summary>Tanken bis maxLiters oder voll; reicht das Geld nicht, wird so viel getankt, wie bezahlt werden kann.</summary>
        public ActionResult Refuel(string vehicleId, double maxLiters = double.MaxValue)
        {
            var v = Vehicle(vehicleId);
            long price = Data.Balance.Fuel.PricePerLiterCents;
            double liters = Definition(v).TankLiters - v.FuelLiters;
            if (liters < 0.5) return ActionResult.Fail("msg.tank_full");
            liters = Math.Min(liters, maxLiters);
            double affordable = State.Finance.BalanceCents / (double)price;
            liters = Math.Min(liters, Math.Floor(affordable * 10) / 10);
            if (liters < 0.1) return ActionResult.Fail("msg.not_enough_money");
            long cost = CeilCents(liters * price);
            State.Finance.TrySpend(cost, "reason.fuel", v.Id, State.Clock);
            v.FuelLiters += liters;
            return ActionResult.Ok("msg.refueled", liters.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ','), Format.Money(cost), Data.Texts.Get("currency"));
        }

        public long RepairCost(string vehicleId)
        {
            var v = Vehicle(vehicleId);
            return CeilCents((1 - v.Condition) * Definition(v).FullRepairCostCents);
        }

        public ActionResult Repair(string vehicleId)
        {
            var v = Vehicle(vehicleId);
            if (v.Condition >= 0.99) return ActionResult.Fail("msg.no_repair_needed");
            long cost = RepairCost(vehicleId);
            if (!State.Finance.TrySpend(cost, "reason.repair", v.Id, State.Clock)) return ActionResult.Fail("msg.not_enough_money");
            v.Condition = 1;
            return ActionResult.Ok("msg.repaired", Format.Money(cost), Data.Texts.Get("currency"));
        }
    }
}
