using System.Linq;
using Gruenderzeit.Simulation;
using NUnit.Framework;

namespace Gruenderzeit.Tests
{
    public class JobTests
    {
        const string Van = "van_1";

        static JobState Accept(GameSimulation sim)
        {
            var offer = sim.State.Jobs.Offers[0];
            Assert.IsTrue(sim.AcceptJob(offer.Id).Success);
            return offer;
        }

        static ActionResult FinishJob(GameSimulation sim, JobState job)
        {
            ActionResult last = default;
            while (job.AtPickup > 0)
            {
                Assert.IsTrue(sim.TakeParcel(job.Id).Success);
                Assert.IsTrue(sim.LoadParcel(job.Id, Van).Success);
            }
            while (job.InVehicle > 0)
            {
                Assert.IsTrue(sim.UnloadParcel(Van, 0, 0, out var id).Success);
                Assert.AreEqual(job.Id, id);
                last = sim.DeliverParcel(job.Id, job.ToId);
                Assert.IsTrue(last.Success);
            }
            return last;
        }

        [Test]
        public void Data_TextsExist_AndEveryJobFitsIntoTheVan()
        {
            var d = TestData.Load();
            var van = d.Vehicles.Find("transporter_used");
            foreach (var l in d.Locations.Locations) Assert.IsTrue(d.Texts.Has("location." + l.Id), l.Id);
            foreach (var j in d.Jobs.Jobs)
            {
                Assert.IsTrue(d.Texts.Has("job." + j.Id), j.Id);
                Assert.IsTrue(d.Locations.Locations.Any(l => l.Kind == j.FromKind), j.Id);
                Assert.Greater(d.Locations.Locations.Count(l => l.Kind == j.ToKind), j.FromKind == j.ToKind ? 1 : 0, j.Id);
                Assert.LessOrEqual(j.MaxItems, van.CargoSlots, j.Id);
                Assert.LessOrEqual(j.MaxItems * j.ItemWeightKg, van.PayloadKg, j.Id);
            }
            Assert.IsTrue(d.Jobs.Jobs.Any(j => j.MinReputation <= 0), "ohne Ruf gäbe es keine Aufträge mehr");
        }

        [Test]
        public void NewGame_HasOffers_SameSeedSameOffers()
        {
            string Key(JobState o) => o.DefinitionId + o.FromId + o.ToId + o.PayCents;
            var a = TestData.NewGame().State.Jobs.Offers;
            var b = TestData.NewGame().State.Jobs.Offers;
            Assert.AreEqual(5, a.Count);
            CollectionAssert.AreEqual(a.Select(Key), b.Select(Key));
            foreach (var o in a)
            {
                Assert.AreNotEqual(o.FromId, o.ToId);
                Assert.Greater(o.PayCents, 0);
            }
        }

        [Test]
        public void FullJob_PaysOut_AndRaisesReputation()
        {
            var sim = TestData.NewGame();
            var job = Accept(sim);
            Assert.AreEqual("msg.job_done", FinishJob(sim, job).MessageKey);
            Assert.AreEqual(50000 + job.PayCents, sim.State.Finance.BalanceCents);
            Assert.AreEqual(50 + sim.Definition(job).ReputationGain, sim.State.Reputation.Customers, 1e-9);
            Assert.IsEmpty(sim.State.Jobs.Active);
            Assert.AreEqual(1, sim.State.Jobs.CompletedCount);
        }

        [Test]
        public void LateDelivery_PaysLess_AndCostsReputation()
        {
            var sim = TestData.NewGame();
            var job = Accept(sim);
            sim.Advance(job.DurationMinutes + 10);
            Assert.IsTrue(sim.IsLate(job));
            Assert.AreEqual("msg.job_done_late", FinishJob(sim, job).MessageKey);
            Assert.AreEqual(50000 + job.PayCents / 2, sim.State.Finance.BalanceCents);
            Assert.Less(sim.State.Reputation.Customers, 50);
        }

        [Test]
        public void MissedDeadline_FailsWithPenalty_AndNotice()
        {
            var sim = TestData.NewGame();
            var job = Accept(sim);
            string notice = null;
            sim.Notice += r => notice = r.MessageKey;
            sim.Advance(job.DurationMinutes + sim.Data.Jobs.LateGraceMinutes + 1);
            Assert.AreEqual("msg.job_failed", notice);
            Assert.IsNull(sim.ActiveJob(job.Id));
            Assert.AreEqual(50000 - sim.Definition(job).PenaltyCents, sim.State.Finance.BalanceCents);
            Assert.AreEqual(50 - sim.Definition(job).ReputationLoss, sim.State.Reputation.Customers, 1e-9);
        }

        [Test]
        public void Cancel_PenaltyNeverMakesBalanceNegative()
        {
            var sim = TestData.NewGame();
            sim.State.Finance.BalanceCents = 100;
            Assert.IsTrue(sim.CancelJob(Accept(sim).Id).Success);
            Assert.AreEqual(0, sim.State.Finance.BalanceCents);
            Assert.AreEqual(1, sim.State.Jobs.FailedCount);
        }

        [Test]
        public void Accept_LimitedToThree_AndOnlyOnce()
        {
            var sim = TestData.NewGame();
            var first = Accept(sim);
            Assert.AreEqual("msg.job_gone", sim.AcceptJob(first.Id).MessageKey);
            Accept(sim);
            Accept(sim);
            Assert.AreEqual("msg.too_many_jobs", sim.AcceptJob(sim.State.Jobs.Offers[0].Id).MessageKey);
        }

        [Test]
        public void Deliver_WrongAddress_IsRefused()
        {
            var sim = TestData.NewGame();
            var job = Accept(sim);
            sim.TakeParcel(job.Id);
            Assert.AreEqual("msg.wrong_address", sim.DeliverParcel(job.Id, job.FromId).MessageKey);
            Assert.AreEqual(1, job.Carried);
        }

        [Test]
        public void Cargo_CountsWeight_AndRefusesWhenFull()
        {
            var sim = TestData.NewGame();
            var job = Accept(sim);
            sim.TakeParcel(job.Id);
            sim.LoadParcel(job.Id, Van);
            Assert.AreEqual(sim.Definition(job).ItemWeightKg, sim.CargoKg(Van), 1e-9);
            job.InVehicle = 14;
            job.Carried = 1;
            Assert.AreEqual("msg.cargo_full", sim.LoadParcel(job.Id, Van).MessageKey);
        }

        [Test]
        public void Offers_ExpireAndRefill_DuringDay_AndOvernight()
        {
            var sim = TestData.NewGame();
            var old = sim.State.Jobs.Offers.Select(o => o.Id).ToList();
            for (int i = 0; i < 300; i++) sim.Advance(1);
            Assert.IsFalse(sim.State.Jobs.Offers.Any(o => old.Contains(o.Id)), "alte Angebote noch da");
            Assert.IsNotEmpty(sim.State.Jobs.Offers);
            sim.Advance(960);
            sim.Sleep();
            Assert.AreEqual(5, sim.State.Jobs.Offers.Count);
        }

        [Test]
        public void LowReputation_OnlySimpleJobs()
        {
            var sim = TestData.NewGame();
            sim.State.Reputation.Customers = 10;
            sim.State.Jobs.Offers.Clear();
            sim.Advance(960);
            sim.Sleep();
            foreach (var o in sim.State.Jobs.Offers) Assert.LessOrEqual(sim.Definition(o).MinReputation, 10);
        }

        [Test]
        public void SaveLoad_KeepsJobs_AndPutsCarriedParcelsBack()
        {
            var sim = TestData.NewGame();
            var job = Accept(sim);
            sim.TakeParcel(job.Id);
            var copy = GameSimulation.LoadFromJson(TestData.Load(), sim.SaveToJson()).ActiveJob(job.Id);
            Assert.AreEqual(0, copy.Carried);
            Assert.AreEqual(job.ItemCount, copy.AtPickup + copy.InVehicle + copy.Delivered);
            Assert.AreEqual(job.DueAt, copy.DueAt, 1e-9);
        }

        [Test]
        public void Load_M0Save_GetsVehicleOffersAndReputation()
        {
            const string m0 = "{\"saveVersion\":1,\"difficulty\":\"hard\",\"clock\":{\"day\":3,\"minuteOfDay\":500}," +
                "\"finance\":{\"balanceCents\":1234,\"ledger\":[]},\"needs\":{\"hunger\":50,\"thirst\":50,\"energy\":50}}";
            var sim = GameSimulation.LoadFromJson(TestData.Load(), m0);
            Assert.AreEqual(0.4, sim.Vehicle(Van).Condition, 1e-9);
            Assert.AreEqual(5, sim.State.Jobs.Offers.Count);
            Assert.AreEqual(50, sim.State.Reputation.Customers, 1e-9);
            Assert.AreEqual(1234, sim.State.Finance.BalanceCents);
        }
    }
}
