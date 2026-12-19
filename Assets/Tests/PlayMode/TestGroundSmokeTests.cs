using System.Collections;
using Gruenderzeit.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Gruenderzeit.Tests
{
    /// <summary>Lädt die echte Testszene und prüft HUD, Blickstrahl und Kauf am Kiosk.</summary>
    public class TestGroundSmokeTests
    {
        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            SceneManager.LoadScene("TestGround");
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_IsBuilt()
        {
            var doc = Object.FindFirstObjectByType<Gruenderzeit.UI.HudController>().GetComponent<UIDocument>();
            Assert.IsNotNull(doc.panelSettings, "UIDocument ohne PanelSettings");
            Assert.Greater(doc.rootVisualElement.childCount, 3, "HUD-Elemente fehlen");
            yield break;
        }

        static Interactor AimFrom(Vector3 eye, Vector3 lookAt)
        {
            var interactor = Object.FindFirstObjectByType<Interactor>();
            var cc = interactor.GetComponentInParent<CharacterController>();
            cc.enabled = false;
            cc.transform.position = eye - new Vector3(0f, 1.65f, 0f);
            cc.enabled = true;
            interactor.transform.LookAt(lookAt);
            Physics.SyncTransforms();
            return interactor;
        }

        [UnityTest]
        public IEnumerator Aiming_HitsWholeObjects_EdgesAndSmallItems()
        {
            yield return new WaitForSeconds(0.5f); // Kartons zur Ruhe kommen lassen
            // knapp neben dem Sandwich (12 cm neben der Mitte)
            Assert.IsInstanceOf<ShopItemDisplay>(AimFrom(new Vector3(10.7f, 1.65f, 7.6f), new Vector3(10.82f, 1.08f, 8.6f)).FindTarget());
            // Bettkante aus 2 m
            Assert.IsInstanceOf<Bed>(AimFrom(new Vector3(-15.5f, 1.65f, 12f), new Vector3(-17.1f, 0.55f, 12.7f)).FindTarget());
            // Seitenwand des Transporters, hinterer Bereich, aus 2,6 m
            Assert.IsInstanceOf<VehicleController>(AimFrom(new Vector3(3.2f, 1.65f, -7.6f), new Vector3(1f, 1f, -8.8f)).FindTarget());
            // Kartonkante am Boden
            Assert.IsInstanceOf<Pickup>(AimFrom(new Vector3(3f, 1.65f, -2.6f), new Vector3(3.2f, 0.45f, -3.85f)).FindTarget());
            // eigener Körper blockiert nie (Blick steil nach unten auf den Karton)
            Assert.IsInstanceOf<Pickup>(AimFrom(new Vector3(3f, 1.65f, -3.4f), new Vector3(3f, 0.3f, -4f)).FindTarget());
            // durch die Hauswand: nichts
            Assert.IsNull(AimFrom(new Vector3(-17.6f, 1.65f, 15.8f), new Vector3(-17.6f, 0.6f, 13.6f)).FindTarget());
        }

        [UnityTest]
        public IEnumerator Transporter_FacesForward_WithFourWheels()
        {
            var van = GameObject.Find("Van").transform;
            Transform Wheel(string n) => System.Array.Find(van.GetComponentsInChildren<Transform>(), t => t.name == n);
            var fl = Wheel("Wheel_FL"); var fr = Wheel("Wheel_FR"); var rl = Wheel("Wheel_RL"); var rr = Wheel("Wheel_RR");
            Assert.IsNotNull(fl); Assert.IsNotNull(fr); Assert.IsNotNull(rl); Assert.IsNotNull(rr);
            Assert.Greater(van.InverseTransformPoint(fl.position).z, van.InverseTransformPoint(rl.position).z, "Front zeigt nicht nach +Z");
            Assert.Less(van.InverseTransformPoint(fl.position).x, van.InverseTransformPoint(fr.position).x, "links/rechts vertauscht");
            var size = van.GetComponent<BoxCollider>().size;
            Assert.That(size.z, Is.InRange(4.5f, 5f), "Länge");
            Assert.That(size.y, Is.InRange(1.3f, 1.7f), "Karosserie-Kollision (über den Rädern)");
            yield break;
        }

        [UnityTest]
        public IEnumerator StreetLamps_OnlyAtNight()
        {
            var clock = GameManager.Instance.Sim.State.Clock;
            var lamp = GameObject.Find("LampLight").GetComponent<Light>();
            foreach (var (minute, on) in new[] { (360, false), (720, false), (1080, false), (1290, true), (360, false) })
            {
                clock.MinuteOfDay = minute;
                yield return null;
                yield return null;
                Assert.AreEqual(on, lamp.enabled, "Laterne um Minute " + minute);
                Assert.AreEqual(on, DayCycle.IsDark);
            }
        }

        [UnityTest]
        public IEnumerator Kiosk_AimShowsPrompt_AndBuyPutsItemInHand()
        {
            var interactor = Object.FindFirstObjectByType<Interactor>();
            var display = GameObject.Find("Display_sandwich");
            var player = interactor.GetComponentInParent<CharacterController>();
            player.enabled = false;
            player.transform.position = display.transform.position + new Vector3(0f, -1.65f + 0.4f, -1.2f);
            player.enabled = true;
            interactor.transform.LookAt(display.transform.position);
            yield return null;

            StringAssert.Contains("Kiosk", interactor.Prompt);
            long before = GameManager.Instance.Sim.State.Finance.BalanceCents;
            var game = GameManager.Instance;
            display.GetComponent<ShopItemDisplay>().Interact(interactor);
            Assert.AreEqual(4, game.Menu.Options.Count);
            Assert.AreEqual(before, game.Sim.State.Finance.BalanceCents, "Menü öffnen kostet nichts");
            game.Menu.Choose(game.Menu.Options.FindIndex(o => o.Text == "Sandwich"));
            Assert.IsNull(game.Menu);
            Assert.IsNotNull(interactor.Held);
            Assert.AreEqual(before - 450, GameManager.Instance.Sim.State.Finance.BalanceCents);
        }
    }
}
