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

            yield return WaitForEngine();
            van.SetTestInput(1f, 0f);
            yield return new WaitForSeconds(4f);
            Assert.That(van.SpeedKmh, Is.InRange(15f, 35f), "beschleunigt zu schwach oder zu stark");
            Vector3 moved = van.transform.position - start;
            Assert.Greater(Vector3.Dot(moved, van.transform.forward), 8f, "fährt nicht vorwärts");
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

        /// <summary>Träger Transporter: gemächlich auf 50, bei 80 ist Schluss.</summary>
        [UnityTest]
        public IEnumerator FullThrottle_IsSlow_AndStopsAtTopSpeed()
        {
            var body = van.GetComponent<Rigidbody>();
            body.position = new Vector3(40f, 0.1f, -13.8f); // Hauptstraße Richtung Osten
            body.rotation = Quaternion.Euler(0f, 90f, 0f);
            yield return new WaitForSeconds(0.5f);
            van.SetTestInput(1f, 0f);
            float to50 = 0f, to78 = 0f, top = 0f;
            for (float t = 0f; t < 30f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                if (to50 == 0f && van.SpeedKmh >= 50f) to50 = t;
                if (to78 == 0f && van.SpeedKmh >= 78f) to78 = t;
                top = Mathf.Max(top, van.SpeedKmh);
            }
            Debug.Log($"[Tempotest] 0-50 in {to50:F1} s, 0-78 in {to78:F1} s, höchstens {top:F1} km/h");
            Assert.That(to50, Is.InRange(7f, 13f));
            Assert.That(top, Is.InRange(78f, 81f));
        }

        [UnityTest]
        public IEnumerator UseKey_DoesNotEnterVan()
        {
            van.Interact(Object.FindFirstObjectByType<Interactor>());
            yield return null;
            Assert.IsFalse(player.InVehicle, "Einsteigen nur mit F");
        }

        IEnumerator WaitForEngine()
        {
            for (float t = 0f; !van.EngineRunning && t < 3f; t += Time.deltaTime) yield return null;
            Assert.IsTrue(van.EngineRunning, "Motor springt nicht an");
        }

        [UnityTest]
        public IEnumerator Starting_BlocksDriving_AndSoundsDoNotOverlap()
        {
            var audio = van.GetComponent<VehicleAudio>();
            van.Enter(player);
            van.SetTestInput(1f, 0f); // Vollgas ab dem Einsteigen
            float t = 0f, fastest = 0f;
            while (!van.EngineRunning && t < 3f) { t += Time.deltaTime; fastest = Mathf.Max(fastest, Mathf.Abs(van.SpeedKmh)); yield return null; }
            Debug.Log($"[Tontest] Motor läuft nach {t:F2} s, bis dahin höchstens {fastest:F2} km/h");
            Assert.That(t, Is.InRange(0.8f, 1.5f));
            Assert.Less(fastest, 1f, "fährt schon vor dem Motorstart");
            yield return new WaitForSeconds(0.35f);
            Assert.IsFalse(audio.EffectPlaying, "Tür oder Anlasser läuft neben dem Motor weiter");
            yield return new WaitForSeconds(1.5f);
            Assert.Greater(van.SpeedKmh, 8f, "fährt nach dem Motorstart nicht los");
            Assert.Greater(audio.Rpm, 900f);
            Assert.Greater(van.GetComponentInChildren<VehicleCockpit>().SpeedAngle, -VehicleCockpit.Sweep + 8f, "Tachonadel steht");
            van.SetTestInput(0f, 0f);
            van.Exit();
            yield return null;
            yield return null;
            Assert.IsFalse(van.EngineRunning);
        }

        [UnityTest]
        public IEnumerator EmptyTank_EngineDoesNotStart()
        {
            Game.Sim.Vehicle("van_1").FuelLiters = 0;
            van.Enter(player);
            yield return new WaitForSeconds(1.5f);
            Assert.IsFalse(van.EngineRunning);
        }

        [UnityTest]
        public IEnumerator Steering_TurnsTheVan()
        {
            float yaw = van.transform.eulerAngles.y;
            van.Enter(player);
            yield return WaitForEngine();
            van.SetTestInput(0.6f, 1f);
            yield return new WaitForSeconds(3f);
            Assert.Greater(Mathf.DeltaAngle(yaw, van.transform.eulerAngles.y), 20f, "lenkt nicht nach rechts");
        }

        /// <summary>Voller Lenkeinschlag und Lenkrichtungswechsel bei Tempo: kein Kippen, wenig Wanken, aber echte Kurven.</summary>
        [UnityTest]
        public IEnumerator HardSteering_AtSpeed_StaysUpright([Values(40f, 60f, 80f)] float kmh, [Values(false, true)] bool loaded)
        {
            var body = van.GetComponent<Rigidbody>();
            if (loaded) Game.Data.Vehicles.Find("transporter_used").MassKg = 2800; // Laderaum voll
            van.SetTestInput(0f, 0f);
            body.position = new Vector3(0f, 0.1f, 380f); // freie Wiese
            body.rotation = Quaternion.identity;
            yield return new WaitForSeconds(0.5f);
            body.linearVelocity = van.transform.forward * kmh / 3.6f;
            float minUp = 1f, yawRate = 0f;
            foreach (float steer in new[] { 1f, -1f, 1f })
            {
                van.SetTestInput(0.5f, steer);
                for (float t = 0f; t < 1.2f; t += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    minUp = Mathf.Min(minUp, van.transform.up.y);
                    yawRate = Mathf.Max(yawRate, Mathf.Abs(body.angularVelocity.y) * Mathf.Rad2Deg);
                }
            }
            float lean = Mathf.Acos(Mathf.Clamp(minUp, -1f, 1f)) * Mathf.Rad2Deg;
            Debug.Log($"[Fahrtest] {kmh} km/h, beladen {loaded}: Wanken {lean:F1} Grad, Gierrate {yawRate:F0} Grad/s, danach {van.SpeedKmh:F0} km/h");
            Assert.Less(lean, 8f, "wankt zu stark oder kippt");
            Assert.Greater(yawRate, 10f, "lenkt kaum");
        }

        [UnityTest]
        public IEnumerator SteeringWheel_TurnsWithTheWheels()
        {
            var wheel = System.Array.Find(van.GetComponentsInChildren<Transform>(), t => t.name == "SteeringWheel");
            Assert.IsNotNull(wheel);
            Assert.Less(van.transform.InverseTransformPoint(wheel.position).x, 0f, "Lenkrad nicht links");
            Quaternion rest = wheel.localRotation;
            van.SetTestInput(0f, 1f);
            yield return new WaitForSeconds(0.2f);
            float z = Mathf.DeltaAngle(0f, (Quaternion.Inverse(rest) * wheel.localRotation).eulerAngles.z);
            Assert.AreNotEqual(0f, z);
            Assert.Greater(van.SteerAngle, 5f);
            // oberer Kranzpunkt wandert bei kleiner Rechtsdrehung nach rechts
            Vector3 top = wheel.parent.TransformDirection(rest * Quaternion.Euler(0f, 0f, 20f) * Vector3.up);
            Vector3 topRest = wheel.parent.TransformDirection(rest * Vector3.up);
            float sign = Mathf.Sign(topRest.y);
            Assert.Greater(Vector3.Dot((top - topRest) * sign, van.transform.right), 0f, "dreht falsch herum");
        }

        [UnityTest]
        public IEnumerator TippedVan_CanBeSetUpright()
        {
            var body = van.GetComponent<Rigidbody>();
            body.position += Vector3.up * 1.5f;
            body.rotation = Quaternion.Euler(0f, 0f, 180f);
            yield return new WaitForSeconds(0.1f);
            Assert.IsTrue(van.Tipped);
            van.SetUpright();
            yield return new WaitForSeconds(1f);
            Assert.Greater(van.transform.up.y, 0.99f);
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
            Assert.AreEqual(3, Game.Menu.Options.Count);
            Game.Menu.Choose(0);
            Assert.AreEqual(45, Game.Sim.Vehicle("van_1").FuelLiters, 1e-6, "10 Liter");
            Game.Menu.Choose(2);
            Assert.AreEqual(70, Game.Sim.Vehicle("van_1").FuelLiters, 1e-6);
        }
    }
}
