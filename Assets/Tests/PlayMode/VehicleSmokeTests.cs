using System.Collections;
using Gruenderzeit.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Gruenderzeit.Tests
{
    /// <summary>Fahrphysik und Fahrzeug-Abläufe in der echten Testszene.</summary>
    public class VehicleSmokeTests
    {
        VehicleController van;
        PlayerController player;
        GameManager Game => GameManager.Instance;

        [UnitySetUp]
        public IEnumerator LoadScene()
        {
            SceneManager.LoadScene("TestGround");
            yield return null;
            yield return null;
            van = Object.FindFirstObjectByType<VehicleController>();
            player = Object.FindFirstObjectByType<PlayerController>();
            yield return new WaitForSeconds(1f); // Federung setzt sich
        }

        [UnityTest]
        public IEnumerator Van_StandsOnWheels_Upright()
        {
            Assert.Greater(Vector3.Dot(van.transform.up, Vector3.up), 0.99f, "Fahrzeug kippt");
            Assert.That(van.transform.position.y, Is.InRange(-0.1f, 0.3f), "Fahrzeug sinkt ein oder schwebt");
            yield break;
        }

        [UnityTest]
        public IEnumerator EnterDriveExit_MovesForward_UsesFuel()
        {
            float fuelBefore = (float)Game.Sim.Vehicle("van_1").FuelLiters;
            Vector3 start = van.transform.position;
            van.Enter(player);
            Assert.IsTrue(player.InVehicle);
            Assert.AreEqual(van, VehicleController.Driven);

            van.SetTestInput(1f, 0f);
            yield return new WaitForSeconds(4f);
            Assert.Greater(van.SpeedKmh, 25f, "beschleunigt zu schwach");
            Assert.Less(van.SpeedKmh, 121f);
            Vector3 moved = van.transform.position - start;
            Assert.Greater(Vector3.Dot(moved, van.transform.forward), 15f, "fährt nicht vorwärts");
            Assert.Less(Mathf.Abs(Vector3.Dot(moved, van.transform.right)), 2f, "zieht zur Seite");
            Assert.Less((float)Game.Sim.Vehicle("van_1").FuelLiters, fuelBefore, "kein Spritverbrauch");

            van.SetTestInput(-1f, 0f); // bremsen (S gehalten: erst bremsen, nach dem Stillstand rückwärts)
            float t = 0f;
            while (van.SpeedKmh > 1f && t < 3f) { t += Time.deltaTime; yield return null; }
            Assert.Less(t, 3f, "bremst nicht innerhalb von 3 s");
            yield return new WaitForSeconds(1.5f);
            Assert.That(van.SpeedKmh, Is.InRange(-21f, -1f), "fährt nach dem Stillstand nicht rückwärts");

            van.SetTestInput(0f, 0f);
            yield return new WaitForSeconds(0.1f);
            van.Exit();
            Assert.IsFalse(player.InVehicle);
            Assert.Less(Vector3.Distance(player.transform.position, van.transform.position), 4f);
        }

        [UnityTest]
        public IEnumerator Steering_TurnsTheVan()
        {
            float yaw = van.transform.eulerAngles.y;
            van.Enter(player);
            van.SetTestInput(0.6f, 1f);
            yield return new WaitForSeconds(3f);
            Assert.Greater(Mathf.DeltaAngle(yaw, van.transform.eulerAngles.y), 20f, "lenkt nicht nach rechts");
        }

        [UnityTest]
        public IEnumerator CrashIntoConcrete_DamagesVan()
        {
            var body = van.GetComponent<Rigidbody>();
            body.position = new Vector3(-37.8f, 0.1f, -40f);
            body.rotation = Quaternion.identity;
            yield return new WaitForFixedUpdate();
            van.SetTestInput(1f, 0f); // nicht geparkt (sonst Feststellbremse)
            body.linearVelocity = Vector3.forward * 14f; // ~50 km/h auf die Betonblöcke bei z = -30
            double before = Game.Sim.Vehicle("van_1").Condition;
            yield return new WaitForSeconds(2f);
            Assert.Less(Game.Sim.Vehicle("van_1").Condition, before - 0.05, "kein Unfallschaden");
        }

        [UnityTest]
        public IEnumerator GasStation_RefuelsNearbyVan()
        {
            var pump = GameObject.Find("FuelPump").GetComponent<ServicePoint>();
            var body = van.GetComponent<Rigidbody>();
            body.position = pump.transform.position + new Vector3(3f, 0.1f, 0f);
            yield return new WaitForFixedUpdate();
            pump.Interact(Object.FindFirstObjectByType<Interactor>());
            Assert.AreEqual(70, Game.Sim.Vehicle("van_1").FuelLiters, 1e-6);
        }
    }
}
