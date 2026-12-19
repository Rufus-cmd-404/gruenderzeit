using System;
using System.Collections.Generic;

namespace Gruenderzeit.Simulation
{
    /// <summary>Kompletter Spielstand. Alles, was gespeichert wird, steht hier.</summary>
    public sealed class GameState
    {
        public const int CurrentSaveVersion = 3; // 2: Fahrzeuge, Aufträge, Ruf; 3: Gebäude

        public int SaveVersion { get; set; } = CurrentSaveVersion;
        public DifficultyLevel Difficulty { get; set; } = DifficultyLevel.Normal;
        public SimRandom Random { get; set; } = new SimRandom();
        public GameClock Clock { get; set; } = new GameClock();
        public Finance Finance { get; set; } = new Finance();
        public PlayerNeeds Needs { get; set; } = new PlayerNeeds();
        public PlayerState Player { get; set; } = new PlayerState();
        public List<VehicleState> Vehicles { get; set; } = new List<VehicleState>();
        public Reputation Reputation { get; set; } = new Reputation();
        public JobBoard Jobs { get; set; } = new JobBoard();
        public List<PropertyState> Properties { get; set; } = new List<PropertyState>();
    }

    /// <summary>Ein Gebäude der Welt. Progress: Fortschritt 0–1 je Stelle, Schlüssel z. B. "dirt_3"; fehlend = unberührt.</summary>
    public sealed class PropertyState
    {
        public string Id { get; set; }
        public bool Owned { get; set; }
        public Dictionary<string, double> Progress { get; set; } = new Dictionary<string, double>();
    }

    /// <summary>Ruf 0–100. Mitarbeiter, Presse und Anleger folgen ab M3.</summary>
    public sealed class Reputation
    {
        public const double Max = 100;
        public double Customers { get; set; }
        public void ChangeCustomers(double delta) => Customers = Math.Min(Max, Math.Max(0, Customers + delta));
    }

    public sealed class JobBoard
    {
        public int NextNumber { get; set; } = 1;
        public double NextOfferAt { get; set; }
        public int CompletedCount { get; set; }
        public int FailedCount { get; set; }
        public List<JobState> Offers { get; set; } = new List<JobState>();
        public List<JobState> Active { get; set; } = new List<JobState>();
    }

    /// <summary>Ein Auftrag. Jedes Paket ist genau an einer Stelle: AtPickup + Carried + InVehicle + Delivered = ItemCount.</summary>
    public sealed class JobState
    {
        public string Id { get; set; }
        public string DefinitionId { get; set; }
        public string FromId { get; set; }
        public string ToId { get; set; }
        public int ItemCount { get; set; }
        public int AtPickup { get; set; }
        /// <summary>In der Hand oder lose in der Welt.</summary>
        public int Carried { get; set; }
        public int InVehicle { get; set; }
        public int Delivered { get; set; }
        public string VehicleId { get; set; }
        public long PayCents { get; set; }
        public double DurationMinutes { get; set; }
        /// <summary>Zeitpunkte in fortlaufenden Spielminuten (GameSimulation.Now).</summary>
        public double ExpiresAt { get; set; }
        public double DueAt { get; set; }
    }

    /// <summary>Position und Blickrichtung in der Welt (Meter, Grad um die Hochachse).</summary>
    public sealed class WorldPose
    {
        public bool Valid { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Z { get; set; }
        public double Yaw { get; set; }
    }

    public sealed class PlayerState
    {
        public WorldPose Pose { get; set; } = new WorldPose();
        /// <summary>Fahrzeug, in dem der Spieler sitzt, sonst null.</summary>
        public string InVehicleId { get; set; }
    }

    /// <summary>Ein konkretes Fahrzeug im Besitz des Spielers.</summary>
    public sealed class VehicleState
    {
        public string Id { get; set; }
        public string DefinitionId { get; set; }
        /// <summary>1 = neuwertig, 0 = Schrott.</summary>
        public double Condition { get; set; }
        public double FuelLiters { get; set; }
        public double OdometerKm { get; set; }
        public WorldPose Pose { get; set; } = new WorldPose();
    }

    /// <summary>Spieltag und Uhrzeit. Tag 1 beginnt 06:00; ab Tagesende steht die Zeit bis zum Schlafen.</summary>
    public sealed class GameClock
    {
        public int Day { get; set; } = 1;
        public double MinuteOfDay { get; set; }

        public bool IsDayOver(ClockConfig c) => MinuteOfDay >= c.DayEndMinute;

        /// <summary>Rückt die Uhr vor, höchstens bis Tagesende. Gibt die tatsächlich vergangenen Minuten zurück.</summary>
        public double Advance(double minutes, ClockConfig c)
        {
            if (minutes <= 0) return 0;
            double step = Math.Min(minutes, Math.Max(0, c.DayEndMinute - MinuteOfDay));
            MinuteOfDay += step;
            return step;
        }

        public void StartNextDay(ClockConfig c)
        {
            Day++;
            MinuteOfDay = c.DayStartMinute;
        }
    }

    public sealed class Transaction
    {
        public int Day { get; set; }
        public int Minute { get; set; }
        public long AmountCents { get; set; }
        public string ReasonKey { get; set; }
        public string RefId { get; set; }
    }

    /// <summary>Konto in Cent. Ohne Kredit kann der Kontostand nicht negativ werden.</summary>
    public sealed class Finance
    {
        public long BalanceCents { get; set; }
        public List<Transaction> Ledger { get; set; } = new List<Transaction>();

        public bool CanAfford(long cents) => cents >= 0 && BalanceCents >= cents;

        public bool TrySpend(long cents, string reasonKey, string refId, GameClock clock)
        {
            if (cents < 0) throw new ArgumentOutOfRangeException(nameof(cents));
            if (!CanAfford(cents)) return false;
            Book(-cents, reasonKey, refId, clock);
            return true;
        }

        public void Earn(long cents, string reasonKey, string refId, GameClock clock)
        {
            if (cents < 0) throw new ArgumentOutOfRangeException(nameof(cents));
            Book(cents, reasonKey, refId, clock);
        }

        void Book(long amount, string reasonKey, string refId, GameClock clock)
        {
            BalanceCents += amount;
            Ledger.Add(new Transaction { Day = clock.Day, Minute = (int)clock.MinuteOfDay, AmountCents = amount, ReasonKey = reasonKey, RefId = refId });
        }
    }

    /// <summary>Hunger, Durst, Energie: 100 = voll versorgt, 0 = leer.</summary>
    public sealed class PlayerNeeds
    {
        public const double Max = 100;

        public double Hunger { get; set; }
        public double Thirst { get; set; }
        public double Energy { get; set; }

        public void Decay(double minutes, NeedsConfig c, double factor)
        {
            double h = minutes / 60.0 * factor;
            Change(-c.HungerPerHour * h, -c.ThirstPerHour * h, -c.EnergyPerHour * h);
        }

        public void Change(double hunger, double thirst, double energy)
        {
            Hunger = Clamp(Hunger + hunger);
            Thirst = Clamp(Thirst + thirst);
            Energy = Clamp(Energy + energy);
        }

        static double Clamp(double v) => v < 0 ? 0 : v > Max ? Max : v;
    }

    /// <summary>Deterministischer Zufall (xorshift64*). Der Zustand wird mitgespeichert.</summary>
    public sealed class SimRandom
    {
        public ulong State { get; set; } = 0x9E3779B97F4A7C15UL;

        public SimRandom() { }
        public SimRandom(ulong seed) { State = seed == 0 ? 0x9E3779B97F4A7C15UL : seed; }

        public ulong NextULong()
        {
            ulong x = State;
            x ^= x >> 12; x ^= x << 25; x ^= x >> 27;
            State = x;
            return x * 0x2545F4914F6CDD1DUL;
        }

        /// <summary>Gleichverteilt in [0, 1).</summary>
        public double NextDouble() => (NextULong() >> 11) * (1.0 / (1UL << 53));

        /// <summary>Ganzzahl in [min, max).</summary>
        public int Range(int min, int max) => max <= min ? min : min + (int)(NextDouble() * (max - min));
    }
}
