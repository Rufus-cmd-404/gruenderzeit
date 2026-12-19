using System.Collections;
using System.Linq;
using Gruenderzeit.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace Gruenderzeit.Tests
{
    /// <summary>Halle kaufen und renovieren in der echten Szene; Schrift in UI und Welt.</summary>
    public class HallSmokeTests
    {
        Interactor interactor;
        GameManager Game => GameManager.Instance;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            SceneManager.LoadScene("TestGround");
            yield return null;
            yield return null;
            interactor = Object.FindFirstObjectByType<Interactor>();
        }

        static Pickup Tool(string id) => Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None).Single(p => p.ToolId == id);

        [UnityTest]
        public IEnumerator Hall_BuyAndRenovate_EverySpotWorks()
        {
            var hall = GameObject.Find("Hall").transform;
            var gate = hall.Find("Gate").gameObject;
            var bed = hall.Find("FieldBed").gameObject;
            Assert.IsTrue(gate.activeSelf);
            Assert.IsFalse(bed.activeSelf);

            Game.Sim.State.Finance.Earn(1000000, "reason.job", "test", Game.Sim.State.Clock);
            Object.FindFirstObjectByType<SaleSign>().Interact(interactor);
            Assert.IsTrue(Game.InputBlocked, "Kaufmenü nicht offen");
            Game.Menu.Choose(0);
            Assert.IsFalse(Game.InputBlocked);
            Assert.IsFalse(gate.activeSelf, "Tor bleibt zu");
            yield return null;

            var spots = hall.GetComponentsInChildren<WorkSpot>();
            foreach (var w in Game.Data.Properties.Find("hall_first").Work)
            {
                if (w.ToolId != null) Assert.IsTrue(interactor.TryHold(Tool(w.ToolId)), w.ToolId);
                var ofKind = spots.Where(s => s.Kind == w.Kind).OrderBy(s => s.Index).ToArray();
                CollectionAssert.AreEqual(Enumerable.Range(0, w.Count), ofKind.Select(s => s.Index), w.Kind);
                foreach (var s in ofKind)
                {
                    StringAssert.Contains("[E halten]", s.GetPrompt(interactor), w.Kind);
                    s.Work(interactor, (float)w.Seconds + 0.01f);
                }
                interactor.Drop();
                yield return null;
            }
            Assert.IsTrue(Game.Sim.IsPropertyFinished("hall_first"));
            Assert.IsTrue(bed.activeSelf, "Feldbett fehlt");
            Assert.IsTrue(hall.GetComponentsInChildren<Light>().All(l => l.enabled));

            Game.StartNewGame(Simulation.DifficultyLevel.Normal);
            yield return null;
            Assert.IsTrue(gate.activeSelf, "neues Spiel: Tor wieder zu");
            Assert.AreEqual(hall.position.z - 8.25f, Tool("mop").transform.position.z, 0.1f, "Werkzeug nicht zurück");
        }

        /// <summary>Aus normaler Standposition muss jede Stelle anvisierbar sein.</summary>
        [UnityTest]
        public IEnumerator Hall_EverySpot_CanBeAimedAt()
        {
            Game.Sim.State.Finance.Earn(1000000, "reason.job", "test", Game.Sim.State.Clock);
            Game.Sim.BuyProperty("hall_first");
            yield return null;
            foreach (var s in GameObject.Find("Hall").GetComponentsInChildren<WorkSpot>())
            {
                Vector3 p = s.transform.position;
                // Bodenplatten liegen teils unter Flecken: dort verschiedene Punkte der Platte probieren.
                float spread = s.Kind == "floor" ? 1.6f : 0f;
                bool hit = false;
                for (int a = 0; a < 32 && !hit; a++)
                {
                    Vector3 dir = Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward;
                    Vector3 aim = p + dir * spread * (a / 8) / 3f;
                    Vector3 stand = new Vector3(aim.x, 0.1f, aim.z) + dir * 1.6f;
                    if (Physics.CheckCapsule(stand + Vector3.up * 0.5f, stand + Vector3.up * 1.5f, 0.35f)) continue;
                    interactor.Player.Teleport(stand, 0f);
                    interactor.transform.LookAt(aim);
                    Physics.SyncTransforms();
                    hit = ReferenceEquals(interactor.FindTarget(), s);
                }
                Assert.IsTrue(hit, s.name + " ist nicht anvisierbar");
            }
        }

        [UnityTest]
        public IEnumerator AllUiText_UsesBakedFont_WithAllCharacters()
        {
            Object.FindFirstObjectByType<ShopItemDisplay>().Interact(interactor); // Menü bleibt gebaut, auch wenn das Handy aufgeht
            Game.SetPhoneOpen(true);
            yield return null;
            yield return null;
            int count = 0;
            foreach (var doc in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
                foreach (var e in doc.rootVisualElement.Query<UnityEngine.UIElements.TextElement>().ToList())
                {
                    count++;
                    var font = e.resolvedStyle.unityFontDefinition.fontAsset;
                    Assert.IsNotNull(font, "dynamische Schrift bei: " + e.text);
                    Assert.AreEqual(AtlasPopulationMode.Static, font.atlasPopulationMode);
                    foreach (char c in e.text)
                        if (c != '\n') Assert.IsTrue(font.HasCharacter(c), $"Zeichen fehlt in der Schrift: {c}");
                }
            Assert.Greater(count, 20);
            foreach (var t in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                Assert.AreEqual("Gruenderzeit/WorldText", t.GetComponent<MeshRenderer>().sharedMaterial.shader.name, t.text);
        }
    }
}
