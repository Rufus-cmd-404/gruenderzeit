using Gruenderzeit.Simulation;
using NUnit.Framework;

namespace Gruenderzeit.Tests
{
    public class VehicleTests
    {
        const string Van = "van_1";

        [Test]
        public void NewGame_HasUsedVan_HalfTank_ConditionByDifficulty()
        {
            var normal = TestData.NewGame();
            var v = normal.Vehicle(Van);
            Assert.AreEqual("transporter_used", v.DefinitionId);
            Assert.AreEqual(35, v.FuelLiters, 1e-9);
            Assert.AreEqual(0.7, v.Condition, 1e-9);
            Assert.AreEqual(0.4, TestData.NewGame(DifficultyLevel.Hard).Vehicle(Van).Condition, 1e-9);
        }

        [Test]
        public void Drive_ConsumesFuel_AndCountsKilometers()
        {
            var sim = TestData.NewGame();
            sim.Drive(Van, 100);
            Assert.AreEqual(35 - 11, sim.Vehicle(Van).FuelLiters, 1e-9);
            Assert.AreEqual(100, sim.Vehicle(Van).OdometerKm, 1e-9);
        }

        [Test]
        public void Drive_EmptyTank_StopsAtZero()
        {
            var sim = TestData.NewGame();
            sim.Drive(Van, 10000);
            Assert.AreEqual(0, sim.Vehicle(Van).FuelLiters, 1e-9);
            Assert.IsFalse(sim.HasFuel(Van));
        }

        [Test]
        public void Collision_BelowThreshold_NoDamage_AboveThreshold_Damage()
        {
            var sim = TestData.NewGame();
            Assert.AreEqual(0, sim.ApplyCollision(Van, 8), 1e-9);
            double dmg = sim.ApplyCollision(Van, 38);
            Assert.AreEqual(30 * 0.006, dmg, 1e-9);
            Assert.AreEqual(0.7 - 0.18, sim.Vehicle(Van).Condition, 1e-9);
        }

        [Test]
        public void Collision_NeverBelowZero()
        {
            var sim = TestData.NewGame();
            sim.ApplyCollision(Van, 500);
            Assert.AreEqual(0, sim.Vehicle(Van).Condition, 1e-9);
            Assert.AreEqual(0.5, sim.PerformanceFactor(Van), 1e-9);
        }

        [Test]
        public void Refuel_FillsTank_AndCharges()
        {
            var sim = TestData.NewGame();
            Assert.IsTrue(sim.Refuel(Van).Success);
            Assert.AreEqual(70, sim.Vehicle(Van).FuelLiters, 1e-9);
            Assert.AreEqual(50000 - 35 * 130, sim.State.Finance.BalanceCents);
            Assert.AreEqual("msg.tank_full", sim.Refuel(Van).MessageKey);
        }

        [Test]
        public void Refuel_WithLimit_FillsOnlyThatMuch()
        {
            var sim = TestData.NewGame();
            Assert.IsTrue(sim.Refuel(Van, 10).Success);
            Assert.AreEqual(45, sim.Vehicle(Van).FuelLiters, 1e-9);
            Assert.AreEqual(50000 - 10 * 130, sim.State.Finance.BalanceCents);
        }

        [Test]
        public void Refuel_LowMoney_FillsPartially()
        {
            var sim = TestData.NewGame();
            sim.State.Finance.BalanceCents = 1300; // reicht für 10 Liter
            Assert.IsTrue(sim.Refuel(Van).Success);
            Assert.AreEqual(45, sim.Vehicle(Van).FuelLiters, 1e-9);
            Assert.AreEqual(0, sim.State.Finance.BalanceCents);
        }

        [Test]
        public void Repair_RestoresCondition_CostScalesWithDamage()
        {
            var sim = TestData.NewGame();
            Assert.AreEqual(36000, sim.RepairCost(Van));
            Assert.IsTrue(sim.Repair(Van).Success);
            Assert.AreEqual(1, sim.Vehicle(Van).Condition, 1e-9);
            Assert.AreEqual(50000 - 36000, sim.State.Finance.BalanceCents);
            Assert.AreEqual("msg.no_repair_needed", sim.Repair(Van).MessageKey);
        }

        [Test]
        public void Repair_WithoutMoney_Fails()
        {
            var sim = TestData.NewGame(DifficultyLevel.Hard); // 0,4 Zustand → 720 USD, nur 500 da
            Assert.IsFalse(sim.Repair(Van).Success);
            Assert.AreEqual(0.4, sim.Vehicle(Van).Condition, 1e-9);
        }

        [Test]
        public void SaveLoad_KeepsVehiclesAndPoses()
        {
            var sim = TestData.NewGame();
            sim.Drive(Van, 12.5);
            sim.Vehicle(Van).Pose = new WorldPose { Valid = true, X = 1, Y = 2, Z = 3, Yaw = 90 };
            sim.State.Player.InVehicleId = Van;
            var loaded = GameSimulation.LoadFromJson(TestData.Load(), sim.SaveToJson());
            Assert.AreEqual(12.5, loaded.Vehicle(Van).OdometerKm, 1e-9);
            Assert.AreEqual(90, loaded.Vehicle(Van).Pose.Yaw, 1e-9);
            Assert.AreEqual(Van, loaded.State.Player.InVehicleId);
        }
    }
}
