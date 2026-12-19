using System.Collections.Generic;

namespace Gruenderzeit.Simulation
{
    /// <summary>Bebauung entlang einer Straße. None = Landstraße ohne Gehweg und Laternen.</summary>
    public enum RoadZone { None, Suburb, Town, Center, Industry, Village }

    /// <summary>Punkt auf der Karte in Metern (x = Osten, z = Norden).</summary>
    public readonly struct MapPoint
    {
        public readonly double X, Z;
        public MapPoint(double x, double z) { X = x; Z = z; }
        public double DistanceTo(MapPoint o) => System.Math.Sqrt((X - o.X) * (X - o.X) + (Z - o.Z) * (Z - o.Z));
    }

    public sealed class RoadNode
    {
        public string Id { get; set; }
        public double X { get; set; }
        public double Z { get; set; }
    }

    /// <summary>Gerades Straßenstück zwischen zwei Knoten, in beide Richtungen befahrbar.</summary>
    public sealed class RoadEdge
    {
        public string A { get; set; }
        public string B { get; set; }
        public double Kmh { get; set; }
        public RoadZone Zone { get; set; }
    }

    /// <summary>Straßennetz (Assets/Data/roads.json). Daraus entstehen Wege, Karte und die 3D-Straßen.</summary>
    public sealed class RoadCatalog
    {
        public int SchemaVersion { get; set; }
        public List<RoadNode> Nodes { get; set; } = new List<RoadNode>();
        public List<RoadEdge> Edges { get; set; } = new List<RoadEdge>();
    }
}
