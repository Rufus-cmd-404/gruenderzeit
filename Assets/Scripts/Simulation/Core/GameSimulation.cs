using System;
using Newtonsoft.Json;

namespace Gruenderzeit.Simulation
{
    /// <summary>Ergebnis einer Spieler-Aktion. MessageKey verweist auf texts/de.json.</summary>
    public readonly struct ActionResult
    {
        public bool Success { get; }
        public string MessageKey { get; }
        public object[] Args { get; }

        ActionResult(bool success, string key, object[] args) { Success = success; MessageKey = key; Args = args; }
        public static ActionResult Ok(string key, params object[] args) => new ActionResult(true, key, args);
        public static ActionResult Fail(string key, params object[] args) => new ActionResult(false, key, args);
    }

    /// <summary>
    /// Einziger Ort, an dem gerechnet wird. 3D-Welt und UI rufen nur Advance und die Aktionen auf
    /// und lesen State. Kein UnityEngine-Bezug.
    /// </summary>
    public sealed partial class GameSimulation
    {
        public GameData Data { get; }
        public GameState State { get; }

        /// <summary>Wird bei jedem Tageswechsel nach der Tagesrechnung ausgelöst.</summary>
        public event Action<int> DayStarted;

        public GameSimulation(GameData data, GameState state)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            State = state ?? throw new ArgumentNullException(nameof(state));
        }

        public static GameSimulation NewGame(GameData data, DifficultyLevel level, ulong seed)
        {
            var d = data.Difficulty.Get(level);
            var n = data.Balance.Needs;
            var state = new GameState
            {
                Difficulty = level,
                Random = new SimRandom(seed),
                Clock = new GameClock { Day = 1, MinuteOfDay = data.Balance.Clock.DayStartMinute },
                Finance = new Finance { BalanceCents = d.StartMoneyCents },
                Needs = new PlayerNeeds { Hunger = n.StartValue, Thirst = n.StartValue, Energy = n.StartValue },
            };
            state.Reputation.Customers = data.Jobs.StartReputation;
            AddStartVehicle(data, state);
            AddMissingProperties(data, state);
            var sim = new GameSimulation(data, state);
            sim.FillOffers();
            return sim;
        }

        static void AddStartVehicle(GameData data, GameState state)
        {
            var start = data.Balance.Start;
            var vehicle = data.Vehicles.Find(start.VehicleDefinitionId);
            state.Vehicles.Add(new VehicleState
            {
                Id = start.VehicleInstanceId,
                DefinitionId = vehicle.Id,
                Condition = data.Difficulty.Get(state.Difficulty).VanStartCondition,
                FuelLiters = vehicle.TankLiters * start.FuelRatio,
            });
        }

        public DifficultySettings Difficulty => Data.Difficulty.Get(State.Difficulty);
        public bool IsDayOver => State.Clock.IsDayOver(Data.Balance.Clock);

        public double RealSecondsToGameMinutes(double seconds) => seconds / Data.Balance.Clock.RealSecondsPerGameMinute;

        /// <summary>Echtzeit-Anteil: Uhr und Bedürfnisse. Steht am Tagesende still.</summary>
        public double Advance(double gameMinutes)
        {
            double passed = State.Clock.Advance(gameMinutes, Data.Balance.Clock);
            if (passed > 0) State.Needs.Decay(passed, Data.Balance.Needs, Difficulty.NeedsDecayFactor);
            if (passed > 0) UpdateJobs();
            return passed;
        }

        // ---------- Aktionen ----------

        public ActionResult BuyItem(string itemId)
        {
            var item = Data.Items.Find(itemId);
            if (item == null) return ActionResult.Fail("msg.unknown_item");
            if (!State.Finance.TrySpend(item.PriceCents, "reason.buy_item", item.Id, State.Clock))
                return ActionResult.Fail("msg.not_enough_money");
            return ActionResult.Ok("msg.bought", ItemName(item.Id));
        }

        public ActionResult ConsumeItem(string itemId)
        {
            var item = Data.Items.Find(itemId);
            if (item == null) return ActionResult.Fail("msg.unknown_item");
            State.Needs.Change(item.Hunger, item.Thirst, item.Energy);
            return ActionResult.Ok("msg.consumed", ItemName(item.Id));
        }

        public bool CanSleep()
        {
            var n = Data.Balance.Needs;
            return State.Clock.MinuteOfDay >= n.SleepAllowedFromMinute || State.Needs.Energy < n.SleepAllowedBelowEnergy;
        }

        /// <summary>Zeitsprung bis zum nächsten Morgen, inklusive Tagesrechnung.</summary>
        public ActionResult Sleep()
        {
            if (!CanSleep()) return ActionResult.Fail("msg.not_tired");
            var n = Data.Balance.Needs;
            double f = Difficulty.NeedsDecayFactor;
            State.Needs.Change(-n.NightHungerLoss * f, -n.NightThirstLoss * f, PlayerNeeds.Max);
            RunDayTick();
            State.Clock.StartNextDay(Data.Balance.Clock);
            UpdateJobs(newDay: true);
            DayStarted?.Invoke(State.Clock.Day);
            return ActionResult.Ok("msg.slept", State.Clock.Day);
        }

        /// <summary>Feste Tagesrechnung. Ab M1: Löhne, Raten, Markt, Ereignisse.</summary>
        void RunDayTick() { }

        public string ItemName(string itemId) => Data.Texts.Get("item." + itemId);
        public string Text(ActionResult r) => Data.Texts.Get(r.MessageKey, r.Args);

        // ---------- Speichern ----------

        public string SaveToJson() => JsonConvert.SerializeObject(State, JsonConfig.SaveSettings);

        public static GameSimulation LoadFromJson(GameData data, string json)
        {
            var state = JsonConvert.DeserializeObject<GameState>(json, JsonConfig.SaveSettings)
                        ?? throw new InvalidOperationException("Leerer Spielstand");
            if (state.SaveVersion > GameState.CurrentSaveVersion)
                throw new InvalidOperationException($"Spielstand-Version {state.SaveVersion} ist neuer als das Spiel ({GameState.CurrentSaveVersion}).");
            int version = state.SaveVersion;
            state.SaveVersion = GameState.CurrentSaveVersion;
            if (state.Vehicles.Count == 0) AddStartVehicle(data, state); // M0-Spielstände kennen noch keine Fahrzeuge
            AddMissingProperties(data, state);
            var sim = new GameSimulation(data, state);
            if (version < 2)
            {
                state.Reputation.Customers = data.Jobs.StartReputation;
                sim.FillOffers();
            }
            sim.ReturnCarriedParcels();
            return sim;
        }
    }
}
