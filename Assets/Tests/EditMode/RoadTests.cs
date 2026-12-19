using System.Linq;
using Gruenderzeit.Simulation;
using NUnit.Framework;

namespace Gruenderzeit.Tests
{
    public class RoadTests
    {
        static MapPoint At(LocationDefinition l) => new MapPoint(l.X, l.Z);

        static RoadNetwork Square()
        {
            // a - b - c in einer Reihe, d über a: a-d, d-c als Umweg
            var c = new RoadCatalog();
            c.Nodes.Add(new RoadNode { Id = "a", X = 0, Z = 0 });
            c.Nodes.Add(new RoadNode { Id = "b", X = 100, Z = 0 });
            c.Nodes.Add(new RoadNode { Id = "c", X = 200, Z = 0 });
            c.Nodes.Add(new RoadNode { Id = "d", X = 0, Z = 300 });
            c.Edges.Add(new RoadEdge { A = "a", B = "b" });
            c.Edges.Add(new RoadEdge { A = "b", B = "c" });
            c.Edges.Add(new RoadEdge { A = "a", B = "d" });
            c.Edges.Add(new RoadEdge { A = "d", B = "c" });
            return new RoadNetwork(c);
        }

        [Test]
        public void Route_TakesShortestWay_IncludingTheWayToTheRoad()
        {
            var route = Square().Route(new MapPoint(10, 5), new MapPoint(190, -5));
            Assert.AreEqual(5 + 180 + 5, route.Length, 1e-6);
            Assert.AreEqual(5, route.Points.Count, "Start, Straße, Knoten b, Straße, Ziel");
        }

        [Test]
        public void Route_OnSameRoad_OrCloseBy_IsDirect()
        {
            var net = Square();
            Assert.AreEqual(60, net.Route(new MapPoint(20, 0), new MapPoint(80, 0)).Length, 1e-6);
            Assert.AreEqual(20, net.Route(new MapPoint(50, 40), new MapPoint(50, 60)).Length, 1e-6);
        }

        [Test]
        public void Data_AllLocationsLieBesideARoad_AndReachEachOther()
        {
            var d = TestData.Load();
            var all = d.Locations.Locations;
            foreach (var l in all)
            {
                double toRoad = At(l).DistanceTo(d.Roads.Snap(At(l), out _));
                Assert.That(toRoad, Is.InRange(8.5, 9.5), l.Id);
                foreach (var other in all.Where(o => o != l))
                {
                    var route = d.Roads.Route(At(l), At(other));
                    Assert.GreaterOrEqual(route.Length + 1e-6, At(l).DistanceTo(At(other)), l.Id + " - " + other.Id);
                    Assert.AreEqual(route.Length, d.Roads.Route(At(other), At(l)).Length, 1e-6);
                }
            }
        }

        [Test]
        public void Data_EveryNodeIsReachable()
        {
            var d = TestData.Load();
            for (int i = 1; i < d.Roads.Nodes.Count; i++)
                Assert.Greater(d.Roads.Route(d.Roads.Nodes[0], d.Roads.Nodes[i]).Length, 0, d.Roads.Nodes[i].X + "/" + d.Roads.Nodes[i].Z);
        }

        [Test]
        public void JobDistance_UsesRoads()
        {
            var sim = TestData.NewGame();
            var offer = sim.State.Jobs.Offers[0];
            var d = sim.Data;
            double expected = d.Roads.Route(At(d.Locations.Find(offer.FromId)), At(d.Locations.Find(offer.ToId))).Length / 1000.0;
            Assert.AreEqual(expected, sim.DistanceKm(offer.FromId, offer.ToId), 1e-9);
        }
    }
}
