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

    /// <summary>Balance-Startwerte (Assets/Data/balance.json).</summary>
    public sealed class BalanceConfig
    {
        public int SchemaVersion { get; set; }
        public ClockConfig Clock { get; set; }
        public NeedsConfig Needs { get; set; }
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
        public TextTable Texts { get; private set; }

        public static GameData FromJson(string difficultyJson, string balanceJson, string itemsJson, string textsJson)
        {
            var s = JsonConfig.DataSettings;
            var data = new GameData
            {
                Difficulty = JsonConvert.DeserializeObject<DifficultyTable>(difficultyJson, s),
                Balance = JsonConvert.DeserializeObject<BalanceConfig>(balanceJson, s),
                Items = JsonConvert.DeserializeObject<ItemCatalog>(itemsJson, s),
                Texts = JsonConvert.DeserializeObject<TextTable>(textsJson, s),
            };
            if (data.Difficulty?.Easy == null || data.Difficulty.Normal == null || data.Difficulty.Hard == null)
                throw new InvalidOperationException("difficulty.json unvollständig");
            if (data.Balance?.Clock == null || data.Balance.Needs == null)
                throw new InvalidOperationException("balance.json unvollständig");
            return data;
        }
    }
}
