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
    /// <summary>Ein kompletter Auftrag in der echten Testszene: annehmen, einladen, ausladen, abgeben.</summary>
    public class JobSmokeTests
    {
        Interactor interactor;
        VehicleController van;
        GameManager Game => GameManager.Instance;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            SceneManager.LoadScene("TestGround");
            yield return null;
            yield return null;
            interactor = Object.FindFirstObjectByType<Interactor>();
            van = Object.FindFirstObjectByType<VehicleController>();
        }

        static JobPoint Point(string id) =>
            Object.FindObjectsByType<JobPoint>(FindObjectsSortMode.None).Single(p => p.LocationId == id);

        static bool BeaconOn(JobPoint p) => p.transform.Find("Beacon").gameObject.activeSelf;

        void StandBehindVan() =>
            interactor.Player.Teleport(van.transform.TransformPoint(new Vector3(0f, 0f, -3.5f)), van.transform.eulerAngles.y);

        [UnityTest]
        public IEnumerator EveryLocation_HasOnePoint_FreeOfObstacles()
        {
            foreach (var l in Game.Data.Locations.Locations)
            {
                var p = Point(l.Id);
                Assert.AreEqual(l.X, p.transform.position.x, 0.01, l.Id);
                // Platz zum Stehen auf der Straßenseite
                Vector3 stand = p.transform.position + new Vector3(0f, 0f, -l.BuildingSide * 1.5f);
                Assert.IsFalse(Physics.CheckCapsule(stand + Vector3.up * 0.5f, stand + Vector3.up * 1.5f, 0.35f), "verbaut: " + l.Id);
            }
            yield break;
        }

        [UnityTest]
        public IEnumerator FullJob_ThroughTheWorld_PaysOut()
        {
            var job = Game.Sim.State.Jobs.Offers.OrderByDescending(o => o.ItemCount).First();
            long before = Game.Sim.State.Finance.BalanceCents;
            Assert.IsTrue(Game.Sim.AcceptJob(job.Id).Success);
            var from = Point(job.FromId);
            var to = Point(job.ToId);
            Assert.IsTrue(BeaconOn(from));
            Assert.IsFalse(BeaconOn(to));

            StandBehindVan();
            for (int n = 0; n < job.ItemCount; n++)
            {
                from.Interact(interactor);
                Assert.IsNotNull(JobParcel.HeldBy(interactor), "kein Paket in der Hand");
                StringAssert.Contains("Einladen", van.GetPrompt(interactor));
                van.Interact(interactor);
                yield return null;
                Assert.IsTrue(interactor.Held == null, "Paket nicht eingeladen");
            }
            Assert.AreEqual(job.ItemCount, Game.Sim.CargoCount("van_1"));
            Assert.IsFalse(interactor.Player.InVehicle);
            Assert.IsTrue(BeaconOn(to));

            for (int n = 0; n < job.ItemCount; n++)
            {
                StringAssert.Contains("Ausladen", van.GetPrompt(interactor));
                van.Interact(interactor);
                Assert.IsNotNull(JobParcel.HeldBy(interactor), "nicht ausgeladen");
                to.Interact(interactor);
                yield return null;
            }
            Assert.AreEqual(before + job.PayCents, Game.Sim.State.Finance.BalanceCents);
            Assert.IsFalse(BeaconOn(to));
        }

        [UnityTest]
        public IEnumerator CancelledJob_RemovesParcelFromHand()
        {
            var job = Game.Sim.State.Jobs.Offers[0];
            Game.Sim.AcceptJob(job.Id);
            Point(job.FromId).Interact(interactor);
            Assert.IsNotNull(JobParcel.HeldBy(interactor));
            Game.Sim.CancelJob(job.Id);
            yield return null;
            yield return null;
            Assert.IsTrue(interactor.Held == null);
            Assert.IsEmpty(Object.FindObjectsByType<JobParcel>(FindObjectsSortMode.None));
        }

        [UnityTest]
        public IEnumerator Phone_ShowsOffers_WithoutBlockingInput()
        {
            var root = Object.FindFirstObjectByType<PhoneController>().GetComponent<UIDocument>().rootVisualElement;
            var phone = root.Q(className: "phone");
            Assert.AreEqual(DisplayStyle.None, phone.style.display.value);

            Game.SetPhoneOpen(true);
            Object.FindFirstObjectByType<PhoneController>().OpenApp(PhoneController.App.Jobs);
            yield return null;
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex, phone.style.display.value);
            Assert.IsFalse(Game.InputBlocked, "Handy darf Figur und Fahrzeug nicht anhalten");
            Assert.IsTrue(Game.CursorFree);
            double minute = Game.Sim.State.Clock.MinuteOfDay;
            yield return new WaitForSeconds(0.3f);
            Assert.Greater(Game.Sim.State.Clock.MinuteOfDay, minute, "Zeit steht bei offenem Handy");
            Assert.AreEqual(5, root.Query(className: "phone-card").ToList().Count);
            Assert.Greater(phone.worldBound.height, 300f, "Handy wird nicht dargestellt");

            Game.Sim.AcceptJob(Game.Sim.State.Jobs.Offers[0].Id);
            yield return null;
            Assert.AreEqual(1, root.Query(className: "phone-cancel").ToList().Count);

            Game.SetPaused(true);
            Assert.IsFalse(Game.PhoneOpen, "Pausemenü schließt das Handy");
            Game.SetPaused(false);
            Assert.IsFalse(Game.InputBlocked);
        }

        [UnityTest]
        public IEnumerator Phone_EveryApp_ShowsContent()
        {
            Game.Sim.State.Finance.Earn(100, "reason.job", "test", Game.Sim.State.Clock);
            var phone = Object.FindFirstObjectByType<PhoneController>();
            var root = phone.GetComponent<UIDocument>().rootVisualElement;
            Game.SetPhoneOpen(true);
            yield return null;
            Assert.AreEqual(4, root.Query(className: "phone-tile").ToList().Count);
            foreach (PhoneController.App app in System.Enum.GetValues(typeof(PhoneController.App)))
            {
                phone.OpenApp(app);
                yield return null;
                yield return null;
                Assert.Greater(root.Q(className: "phone-list").Query<Label>().ToList().Count, 0, app.ToString());
            }
        }
    }
}
