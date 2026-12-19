using System.Linq;
using Gruenderzeit.Simulation;
using NUnit.Framework;

namespace Gruenderzeit.Tests
{
    public class PropertyTests
    {
        const string Hall = "hall_first";

        static GameSimulation Owned(long extraCents = 1000000)
        {
            var sim = TestData.NewGame();
            sim.State.Finance.Earn(extraCents, "reason.job", "test", sim.State.Clock);
            Assert.IsTrue(sim.BuyProperty(Hall).Success);
            return sim;
        }

        static void Finish(GameSimulation sim, string kind)
        {
            var w = sim.Data.Properties.Find(Hall).FindWork(kind);
            for (int i = 0; i < w.Count; i++)
                Assert.IsTrue(sim.Work(Hall, kind, i, w.ToolId, w.Seconds).Success, kind + i);
        }

        [Test]
        public void Data_TextsExist_AndRequirementsAreSolvable()
        {
            var d = TestData.Load();
            foreach (var p in d.Properties.Properties)
            {
                Assert.IsTrue(d.Texts.Has("property." + p.Id));
                var order = p.Work.Select(w => w.Kind).ToList();
                foreach (var w in p.Work)
                {
                    Assert.IsTrue(d.Texts.Has("work." + w.Kind), w.Kind);
                    Assert.IsTrue(d.Texts.Has("prompt.work_" + w.Kind), w.Kind);
                    if (w.ToolId != null) Assert.IsTrue(d.Texts.Has("tool." + w.ToolId), w.ToolId);
                    Assert.Greater(w.Seconds, 0);
                    foreach (var r in w.Requires)
                        Assert.That(order.IndexOf(r), Is.InRange(0, order.IndexOf(w.Kind) - 1), "Reihenfolge: " + w.Kind);
                }
            }
        }

        [Test]
        public void Buy_NeedsMoney_AndWorksOnce()
        {
            var sim = TestData.NewGame();
            Assert.AreEqual("msg.not_enough_money", sim.BuyProperty(Hall).MessageKey);
            Assert.IsFalse(sim.Property(Hall).Owned);
            Assert.AreEqual("msg.not_owned", sim.Work(Hall, "trash", 0, null, 1).MessageKey);

            sim = Owned();
            Assert.AreEqual(50000 + 1000000 - 120000, sim.State.Finance.BalanceCents);
            Assert.AreEqual("msg.already_owned", sim.BuyProperty(Hall).MessageKey);
        }

        [Test]
        public void Work_NeedsTool_AndOrder()
        {
            var sim = Owned();
            Assert.AreEqual("msg.tool_needed", sim.Work(Hall, "dirt", 0, "roller", 1).MessageKey);
            Assert.AreEqual("msg.work_first", sim.Work(Hall, "paint", 0, "roller", 1).MessageKey);
            Finish(sim, "crack");
            Assert.IsTrue(sim.Work(Hall, "paint", 0, "roller", 1).Success);
        }

        [Test]
        public void Work_PaysMaterialOnce_AndUsesEnergy()
        {
            var sim = Owned();
            long money = sim.State.Finance.BalanceCents;
            double energy = sim.State.Needs.Energy;
            for (int i = 0; i < 50; i++) sim.Work(Hall, "crack", 0, "spatula", 0.1);
            Assert.AreEqual(1, sim.SpotProgress(Hall, "crack", 0));
            Assert.AreEqual(money - 600, sim.State.Finance.BalanceCents);
            Assert.AreEqual(energy - 0.5, sim.State.Needs.Energy, 1e-6);
            Assert.AreEqual("msg.spot_done", sim.Work(Hall, "crack", 0, "spatula", 1).MessageKey);
            Assert.AreEqual(money - 600, sim.State.Finance.BalanceCents);
        }

        [Test]
        public void Work_WithoutMoney_CannotStart_ButCanFinish()
        {
            var sim = Owned(120000 - 50000 + 600); // reicht nach dem Kauf für genau eine Stelle
            Assert.IsTrue(sim.Work(Hall, "crack", 0, "spatula", 1).Success);
            Assert.AreEqual(0, sim.State.Finance.BalanceCents);
            Assert.IsTrue(sim.Work(Hall, "crack", 0, "spatula", 10).Success);
            Assert.AreEqual("msg.not_enough_money", sim.Work(Hall, "crack", 1, "spatula", 1).MessageKey);
        }

        [Test]
        public void Everything_Done_FinishesHall_WithOneNotice()
        {
            var sim = Owned();
            int notices = 0;
            sim.Notice += r => { if (r.MessageKey == "msg.property_finished") notices++; };
            var work = sim.Data.Properties.Find(Hall).Work;
            foreach (var w in work.Where(w => w.Cleaning)) Finish(sim, w.Kind);
            Assert.AreEqual(1, sim.WorkProgress(Hall, true), 1e-9);
            Assert.AreEqual(0, sim.WorkProgress(Hall, false), 1e-9);
            Assert.IsFalse(sim.IsPropertyFinished(Hall));
            foreach (var w in work.Where(w => !w.Cleaning)) Finish(sim, w.Kind);
            Assert.IsTrue(sim.IsPropertyFinished(Hall));
            Assert.AreEqual(1, notices);
        }

        [Test]
        public void SaveLoad_KeepsHall_AndOldSavesGetOne()
        {
            var sim = Owned();
            sim.Work(Hall, "dirt", 3, "mop", 2);
            var loaded = GameSimulation.LoadFromJson(sim.Data, sim.SaveToJson());
            Assert.IsTrue(loaded.Property(Hall).Owned);
            Assert.AreEqual(0.5, loaded.SpotProgress(Hall, "dirt", 3), 1e-9);

            sim.State.Properties.Clear();
            sim.State.SaveVersion = 2;
            loaded = GameSimulation.LoadFromJson(sim.Data, sim.SaveToJson());
            Assert.IsFalse(loaded.Property(Hall).Owned);
        }
    }
}
