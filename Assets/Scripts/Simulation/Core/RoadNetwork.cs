using System;
using System.Collections.Generic;

namespace Gruenderzeit.Simulation
{
    /// <summary>Weg vom Start zum Ziel: Punkte samt Anfahrt neben der Straße, Länge in Metern.</summary>
    public sealed class RoadRoute
    {
        public readonly List<MapPoint> Points = new List<MapPoint>();
        public double Length { get; private set; }

        internal void Add(MapPoint p)
        {
            if (Points.Count > 0) Length += Points[Points.Count - 1].DistanceTo(p);
            Points.Add(p);
        }
    }

    /// <summary>Kürzeste Wege im Straßennetz (Dijkstra). Für Bezahlung, Minimap und später KI-Fahrer.</summary>
    public sealed class RoadNetwork
    {
        /// <summary>So nah am Ziel lohnt der Weg über die Straße nicht mehr.</summary>
        const double DirectMeters = 30;

        public readonly struct Segment
        {
            public readonly int A, B;
            public readonly RoadEdge Edge;
            public Segment(int a, int b, RoadEdge edge) { A = a; B = b; Edge = edge; }
        }

        readonly MapPoint[] nodes;
        readonly Segment[] segments;
        readonly List<int>[] touching; // Straßenstücke je Knoten

        public IReadOnlyList<MapPoint> Nodes => nodes;
        public IReadOnlyList<Segment> Segments => segments;
        public int Degree(int node) => touching[node].Count;

        public RoadNetwork(RoadCatalog catalog)
        {
            var index = new Dictionary<string, int>();
            nodes = new MapPoint[catalog.Nodes.Count];
            touching = new List<int>[nodes.Length];
            for (int i = 0; i < nodes.Length; i++)
            {
                var n = catalog.Nodes[i];
                if (index.ContainsKey(n.Id)) throw new InvalidOperationException("roads.json: Knoten doppelt: " + n.Id);
                index[n.Id] = i;
                nodes[i] = new MapPoint(n.X, n.Z);
                touching[i] = new List<int>();
            }
            if (catalog.Edges.Count == 0) throw new InvalidOperationException("roads.json: keine Straßen");
            segments = new Segment[catalog.Edges.Count];
            for (int i = 0; i < segments.Length; i++)
            {
                var e = catalog.Edges[i];
                if (!index.TryGetValue(e.A, out int a) || !index.TryGetValue(e.B, out int b) || a == b)
                    throw new InvalidOperationException($"roads.json: ungültige Straße {e.A} - {e.B}");
                segments[i] = new Segment(a, b, e);
                touching[a].Add(i);
                touching[b].Add(i);
            }
        }

        /// <summary>Nächster Punkt auf einer Straße.</summary>
        public MapPoint Snap(MapPoint p, out int segment)
        {
            segment = -1;
            MapPoint best = default;
            double bestDist = double.MaxValue;
            for (int i = 0; i < segments.Length; i++)
            {
                MapPoint a = nodes[segments[i].A], b = nodes[segments[i].B];
                double dx = b.X - a.X, dz = b.Z - a.Z;
                double t = ((p.X - a.X) * dx + (p.Z - a.Z) * dz) / (dx * dx + dz * dz);
                t = Math.Max(0, Math.Min(1, t));
                var q = new MapPoint(a.X + dx * t, a.Z + dz * t);
                double d = p.DistanceTo(q);
                if (d < bestDist) { best = q; bestDist = d; segment = i; }
            }
            return best;
        }

        public RoadRoute Route(MapPoint from, MapPoint to)
        {
            var route = new RoadRoute();
            route.Add(from);
            if (from.DistanceTo(to) > DirectMeters)
            {
                MapPoint start = Snap(from, out int first), end = Snap(to, out int last);
                route.Add(start);
                if (first != last) foreach (int n in NodesBetween(start, first, end, last)) route.Add(nodes[n]);
                route.Add(end);
            }
            route.Add(to);
            return route;
        }

        List<int> NodesBetween(MapPoint start, int first, MapPoint end, int last)
        {
            var cost = new double[nodes.Length];
            var previous = new int[nodes.Length];
            var done = new bool[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) { cost[i] = double.MaxValue; previous[i] = -1; }
            cost[segments[first].A] = start.DistanceTo(nodes[segments[first].A]);
            cost[segments[first].B] = start.DistanceTo(nodes[segments[first].B]);

            while (true)
            {
                int current = -1;
                for (int i = 0; i < nodes.Length; i++)
                    if (!done[i] && cost[i] < double.MaxValue && (current < 0 || cost[i] < cost[current])) current = i;
                if (current < 0) break;
                done[current] = true;
                foreach (int s in touching[current])
                {
                    int other = segments[s].A == current ? segments[s].B : segments[s].A;
                    double c = cost[current] + nodes[current].DistanceTo(nodes[other]);
                    if (c < cost[other]) { cost[other] = c; previous[other] = current; }
                }
            }

            int a = segments[last].A, b = segments[last].B;
            int n = cost[a] + nodes[a].DistanceTo(end) <= cost[b] + nodes[b].DistanceTo(end) ? a : b;
            if (cost[n] == double.MaxValue) throw new InvalidOperationException("roads.json: Straßennetz hängt nicht zusammen");
            var path = new List<int>();
            for (; n >= 0; n = previous[n]) path.Insert(0, n);
            return path;
        }
    }
}
