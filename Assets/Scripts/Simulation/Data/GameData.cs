using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Gruenderzeit.Simulation
{
    public enum DifficultyLevel { Easy, Normal, Hard }
    public enum CompetitorBehavior { Passive, Reactive, Aggressive }
    public enum InsolvencyRule { BankRescueOnce, ReloadLastSave, DeleteSave }

    /// <summary>Werte eines Schwierigkeitsgrads (Assets/Data/difficulty.json).</summary>
    public sealed class DifficultySettings
    {
        public long StartMoneyCents { get; set; }
        public double VanStartCondition { get; set; }
        public double CreditLimitRatio { get; set; }
        public double StartInterestRate { get; set; }
        public double NeedsDecayFactor { get; set; }
        public double CostVolatilityFactor { get; set; }
        public double PriceSensitivityFactor { get; set; }
        public CompetitorBehavior CompetitorBehavior { get; set; }
        public double DemolishRefundRatio { get; set; }
        public InsolvencyRule InsolvencyRule { get; set; }
    }

    public sealed class DifficultyTable
    {
        public int SchemaVersion { get; set; }
        public DifficultySettings Easy { get; set; }
        public DifficultySettings Normal { get; set; }
        public DifficultySettings Hard { get; set; }

        public DifficultySettings Get(DifficultyLevel level)
        {
            switch (level)
            {
                case DifficultyLevel.Easy: return Easy;
                case DifficultyLevel.Hard: return Hard;
                default: return Normal;
            }
        }
    }

    public sealed class ClockConfig
    {
        public int DayStartMinute { get; set; }
        public int DayEndMinute { get; set; }
        public double RealSecondsPerGameMinute { get; set; }
    }

    public sealed class NeedsConfig
    {
        public double StartValue { get; set; }
        public double HungerPerHour { get; set; }
        public double ThirstPerHour { get; set; }
        public double EnergyPerHour { get; set; }
        public double NightHungerLoss { get; set; }
        public double NightThirstLoss { get; set; }
        public int SleepAllowedFromMinute { get; set; }
        public double SleepAllowedBelowEnergy { get; set; }
    }

    public sealed class FuelConfig
    {
        public long PricePerLiterCents { get; set; }
    }

    public sealed class StartConfig
    {
        public string VehicleDefinitionId { get; set; }
        public string VehicleInstanceId { get; set; }
        public double FuelRatio { get; set; }
    }

    /// <summary>Balance-Startwerte (Assets/Data/balance.json).</summary>
    public sealed class BalanceConfig
    {
        public int SchemaVersion { get; set; }
        public ClockConfig Clock { get; set; }
        public NeedsConfig Needs { get; set; }
        public FuelConfig Fuel { get; set; }
        public StartConfig Start { get; set; }
    }

    /// <summary>Fahrzeugtyp (Assets/Data/vehicles.json): Physik, Verbrauch, Schaden, Preise.</summary>
    public sealed class VehicleDefinition
    {
        public string Id { get; set; }
        public double TankLiters { get; set; }
        public double ConsumptionLitersPer100Km { get; set; }
        public double MassKg { get; set; }
        public int CargoSlots { get; set; }
        public double PayloadKg { get; set; }
        public double MotorTorqueNm { get; set; }
        public double BrakeTorqueNm { get; set; }
        public double MaxSteerDeg { get; set; }
        public double MaxSpeedKmh { get; set; }
        public double MaxReverseKmh { get; set; }
        public double CenterOfMassHeight { get; set; }
        /// <summary>Seitenhaftung der Reifen (1 = etwa 1 g).</summary>
        public double TireGrip { get; set; }
        /// <summary>Die Lenkung begrenzt den Einschlag so, dass etwa diese Querbeschleunigung erreicht wird.</summary>
        public double MaxLateralG { get; set; }
        public double SpringNPerM { get; set; }
        public double DamperNsPerM { get; set; }
        /// <summary>Stabilisator je Achse: Kraft bei voll unterschiedlich eingefederten Rädern.</summary>
        public double AntiRollN { get; set; }
        public double DamageThresholdKmh { get; set; }
        public double DamagePerKmh { get; set; }
        public long FullRepairCostCents { get; set; }
        public long PurchasePriceCents { get; set; }
    }

    public sealed class VehicleCatalog
    {
        public int SchemaVersion { get; set; }
        public List<VehicleDefinition> Vehicles { get; set; } = new List<VehicleDefinition>();

        public VehicleDefinition Find(string id) => Vehicles.Find(v => v.Id == id);
    }

    public sealed class ItemDefinition
    {
        public string Id { get; set; }
        public long PriceCents { get; set; }
        public double Hunger { get; set; }
        public double Thirst { get; set; }
        public double Energy { get; set; }
    }

    public sealed class ItemCatalog
    {
        public int SchemaVersion { get; set; }
        public List<ItemDefinition> Items { get; set; } = new List<ItemDefinition>();

        public ItemDefinition Find(string id) => Items.Find(i => i.Id == id);
    }

    /// <summary>Alle statischen Spieldaten. Wird einmal geladen und nie verändert.</summary>
    public sealed class GameData
    {
        public DifficultyTable Difficulty { get; private set; }
        public BalanceConfig Balance { get; private set; }
        public ItemCatalog Items { get; private set; }
        public VehicleCatalog Vehicles { get; private set; }
        public LocationCatalog Locations { get; private set; }
        public RoadNetwork Roads { get; private set; }
        public JobCatalog Jobs { get; private set; }
        public PropertyCatalog Properties { get; private set; }
        public TextTable Texts { get; private set; }

        /// <summary>Dateinamen (ohne Endung) in Assets/Data, müssen projektweit eindeutig sein.</summary>
        public static readonly string[] FileNames = { "difficulty", "balance", "items", "vehicles", "locations", "roads", "jobs", "properties", "de" };

        /// <summary>Lädt alle Daten. readFile bekommt einen Namen aus FileNames und liefert den JSON-Text.</summary>
        public static GameData Load(Func<string, string> readFile)
        {
            T Read<T>(string name)
            {
                try { return JsonConvert.DeserializeObject<T>(readFile(name), JsonConfig.DataSettings); }
                catch (Exception e) { throw new InvalidOperationException($"Datendatei '{name}.json' fehlerhaft: {e.Message}", e); }
            }
            var data = new GameData
            {
                Difficulty = Read<DifficultyTable>("difficulty"),
                Balance = Read<BalanceConfig>("balance"),
                Items = Read<ItemCatalog>("items"),
                Vehicles = Read<VehicleCatalog>("vehicles"),
                Locations = Read<LocationCatalog>("locations"),
                Roads = new RoadNetwork(Read<RoadCatalog>("roads")),
                Jobs = Read<JobCatalog>("jobs"),
                Properties = Read<PropertyCatalog>("properties"),
                Texts = Read<TextTable>("de"),
            };
            if (data.Difficulty?.Easy == null || data.Difficulty.Normal == null || data.Difficulty.Hard == null)
                throw new InvalidOperationException("difficulty.json unvollständig");
            if (data.Balance?.Clock == null || data.Balance.Needs == null || data.Balance.Fuel == null || data.Balance.Start == null)
                throw new InvalidOperationException("balance.json unvollständig");
            if (data.Vehicles.Find(data.Balance.Start.VehicleDefinitionId) == null)
                throw new InvalidOperationException("Startfahrzeug fehlt in vehicles.json");
            return data;
        }
    }
}
