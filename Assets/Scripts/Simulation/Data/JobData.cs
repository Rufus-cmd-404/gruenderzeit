using System.Collections.Generic;

namespace Gruenderzeit.Simulation
{
    public enum LocationKind { Business, Home }
    public enum LocationBuilding { House, Shop, Warehouse, Cottage, Barn }

    /// <summary>Adresse in der Welt (Assets/Data/locations.json), Meter.</summary>
    public sealed class LocationDefinition
    {
        public string Id { get; set; }
        public LocationKind Kind { get; set; }
        public double X { get; set; }
        public double Z { get; set; }
        /// <summary>Richtung von der Straße ins Gebäude in Grad: 0 = Norden, 90 = Osten.</summary>
        public double Yaw { get; set; }
        public LocationBuilding Building { get; set; }
    }

    public sealed class LocationCatalog
    {
        public int SchemaVersion { get; set; }
        public List<LocationDefinition> Locations { get; set; } = new List<LocationDefinition>();

        public LocationDefinition Find(string id) => Locations.Find(l => l.Id == id);
    }

    /// <summary>Auftragsart: Bezahlung, Frist und Strafe werden daraus berechnet.</summary>
    public sealed class JobDefinition
    {
        public string Id { get; set; }
        /// <summary>Relative Häufigkeit in der Auftrags-App.</summary>
        public int Weight { get; set; }
        public LocationKind FromKind { get; set; }
        public LocationKind ToKind { get; set; }
        public int MinItems { get; set; }
        public int MaxItems { get; set; }
        public double ItemWeightKg { get; set; }
        public double MinReputation { get; set; }
        public long BasePayCents { get; set; }
        public long PayPerItemCents { get; set; }
        public long PayPerKmCents { get; set; }
        public double BaseMinutes { get; set; }
        public double MinutesPerItem { get; set; }
        public double MinutesPerKm { get; set; }
        public long PenaltyCents { get; set; }
        public double ReputationGain { get; set; }
        public double ReputationLoss { get; set; }
    }

    /// <summary>Auftragsregeln und -arten (Assets/Data/jobs.json).</summary>
    public sealed class JobCatalog
    {
        public int SchemaVersion { get; set; }
        public int MaxOffers { get; set; }
        public int MaxActive { get; set; }
        public double OfferIntervalMinutes { get; set; }
        public double OfferLifetimeMinutes { get; set; }
        /// <summary>So lange nach der Frist wird noch (mit Abzug) angenommen, danach ist der Auftrag geplatzt.</summary>
        public double LateGraceMinutes { get; set; }
        public double LatePayFactor { get; set; }
        public double StartReputation { get; set; }
        public double PayFactorAtZeroReputation { get; set; }
        public double PayFactorAtFullReputation { get; set; }
        public List<JobDefinition> Jobs { get; set; } = new List<JobDefinition>();

        public JobDefinition Find(string id) => Jobs.Find(j => j.Id == id);
    }
}
