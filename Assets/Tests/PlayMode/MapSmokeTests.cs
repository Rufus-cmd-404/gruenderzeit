using System.Collections;
using System.Linq;
using Gruenderzeit.Gameplay;
using Gruenderzeit.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Gruenderzeit.Tests
{
    /// <summary>Karte, Minimap und Route in der echten Szene; freie Straßen.</summary>
    public class MapSmokeTests
    {
        GameManager Game => GameManager.Instance;
        Navigator Nav => Navigator.Instance;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            SceneManager.LoadScene("TestGround");
            yield return null;
            yield return null;
        }

        static VisualElement Root<T>() where T : MonoBehaviour => Object.FindFirstObjectByType<T>().GetComponent<UIDocument>().rootVisualElement;

        [UnityTest]
        public IEnumerator Minimap_AppearsWithJob_AndShowsRoute()
        {
            var minimap = Root<HudController>().Q(className: "minimap");
            Assert.IsFalse(Nav.HasTarget);
            Assert.AreEqual(DisplayStyle.None, minimap.resolvedStyle.display);

            var job = Game.Sim.State.Jobs.Offers[0];
            Game.Sim.AcceptJob(job.Id);
            yield return null;
            yield return null;
            Assert.IsTrue(Nav.HasTarget);
            Assert.AreEqual(Navigator.PositionOf(Game.Data.Locations.Find(job.FromId)), Nav.Target);
            Assert.AreEqual(DisplayStyle.Flex, minimap.resolvedStyle.display);
            Assert.GreaterOrEqual(Nav.Distance + 0.1f, Vector2.Distance(Nav.Position, Nav.Target));

            Game.Sim.CancelJob(job.Id);
            yield return null;
            Assert.IsFalse(Nav.HasTarget);
        }

        [UnityTest]
        public IEnumerator BigMap_SetsAndClearsTarget_WithoutStoppingTheGame()
        {
            Game.SetPhoneOpen(true);
            Game.SetMapOpen(true);
            Assert.IsFalse(Game.PhoneOpen, "Karte schließt das Handy");
            Assert.IsFalse(Game.InputBlocked);
            Assert.IsTrue(Game.CursorFree);
            yield return null;
            yield return null;
            var root = Root<MapController>();
            Assert.Greater(root.Q(className: "map-big").worldBound.width, 800f);
            Assert.AreEqual(5, root.Query(className: "marker-place").ToList().Count);

            var controller = Object.FindFirstObjectByType<MapController>();
            var target = new Vector2(200f, 95f);
            controller.Pick(target);
            yield return null;
            yield return null;
            Assert.IsTrue(Nav.Manual);
            Assert.Greater(Nav.Route.Count, 3);
            Assert.AreEqual(1, root.Query(className: "marker-flag").ToList().Count);
            controller.Pick(target);
            Assert.IsFalse(Nav.HasTarget);
            Game.SetMapOpen(false);
            Assert.IsFalse(Game.CursorFree);
        }

        [UnityTest]
        public IEnumerator ManualTarget_IsClearedOnArrival()
        {
            Nav.SetTarget(new Vector2(100f, -12f));
            Object.FindFirstObjectByType<PlayerController>().Teleport(new Vector3(98f, 0.1f, -12f), 0f);
            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(Nav.HasTarget);
        }

        /// <summary>Auf jeder Fahrspur ist Platz für den Transporter.</summary>
        [UnityTest]
        public IEnumerator EveryRoad_IsFreeOfObstacles()
        {
            var roads = Game.Data.Roads;
            foreach (var s in roads.Segments)
            {
                var a = new Vector3((float)roads.Nodes[s.A].X, 1.5f, (float)roads.Nodes[s.A].Z);
                var b = new Vector3((float)roads.Nodes[s.B].X, 1.5f, (float)roads.Nodes[s.B].Z);
                var half = new Vector3(3.3f, 1.2f, Vector3.Distance(a, b) / 2f);
                var hits = Physics.OverlapBox((a + b) / 2f, half, Quaternion.LookRotation(b - a))
                    .Where(h => h.GetComponentInParent<VehicleController>() == null).ToArray(); // der Transporter parkt am Straßenrand
                Assert.IsEmpty(hits, $"{s.Edge.A}-{s.Edge.B}: {(hits.Length > 0 ? hits[0].name : "")}");
            }
            yield break;
        }
    }
}
