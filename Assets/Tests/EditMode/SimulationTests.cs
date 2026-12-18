using System;
using System.IO;
using Gruenderzeit.Simulation;
using NUnit.Framework;

namespace Gruenderzeit.Tests
{
    /// <summary>Lädt die echten Dateien aus Assets/Data, damit Datenfehler ebenfalls auffallen.</summary>
    static class TestData
    {
        static GameData cached;

        public static GameData Load() => cached ??= GameData.Load(Read);

        /// <summary>Sucht name.json irgendwo unter Assets/Data (Namen sind eindeutig).</summary>
        public static string Read(string name)
        {
            var files = Directory.GetFiles("Assets/Data", name + ".json", SearchOption.AllDirectories);
            Assert.AreEqual(1, files.Length, "Datei nicht eindeutig: " + name);
            return File.ReadAllText(files[0]);
        }

        public static GameSimulation NewGame(DifficultyLevel level = DifficultyLevel.Normal) =>
            GameSimulation.NewGame(Load(), level, 12345);
    }

    public class DataTests
    {
        [Test]
        public void Difficulty_StartMoney_MatchesConcept()
        {
            var d = TestData.Load().Difficulty;
            Assert.AreEqual(150000, d.Easy.StartMoneyCents);
            Assert.AreEqual(50000, d.Normal.StartMoneyCents);
            Assert.AreEqual(50000, d.Hard.StartMoneyCents);
            Assert.AreEqual(0.18, d.Normal.StartInterestRate, 1e-9);
            Assert.AreEqual(InsolvencyRule.DeleteSave, d.Hard.InsolvencyRule);
        }

        [Test]
        public void EveryItem_HasText_AndPositivePrice()
        {
            var data = TestData.Load();
            Assert.IsNotEmpty(data.Items.Items);
            foreach (var item in data.Items.Items)
            {
                Assert.IsTrue(data.Texts.Has("item." + item.Id), "Text fehlt: item." + item.Id);
                Assert.Greater(item.PriceCents, 0, item.Id);
            }
        }

        [Test]
        public void UnknownJsonField_IsRejected()
        {
            Assert.Throws<Newtonsoft.Json.JsonSerializationException>(() =>
                Newtonsoft.Json.JsonConvert.DeserializeObject<ItemDefinition>("{\"id\":\"x\",\"prise\":1}", JsonConfig.DataSettings));
        }
    }

    public class ClockTests
    {
        [Test]
        public void NewGame_StartsDayOneAtSix()
        {
            var sim = TestData.NewGame();
            Assert.AreEqual(1, sim.State.Clock.Day);
            Assert.AreEqual("06:00", Format.TimeOfDay(sim.State.Clock.MinuteOfDay));
        }

        [Test]
        public void RealTime_TwentyMinutes_IsOneFullDay()
        {
            var sim = TestData.NewGame();
            double minutes = sim.RealSecondsToGameMinutes(20 * 60);
            Assert.AreEqual(960, minutes, 1e-9);
            sim.Advance(minutes);
            Assert.AreEqual("22:00", Format.TimeOfDay(sim.State.Clock.MinuteOfDay));
            Assert.IsTrue(sim.IsDayOver);
        }

        [Test]
        public void Clock_StopsAtDayEnd()
        {
            var sim = TestData.NewGame();
            double passed = sim.Advance(5000);
            Assert.AreEqual(960, passed, 1e-9);
            Assert.AreEqual(0, sim.Advance(10), 1e-9);
            Assert.AreEqual(1, sim.State.Clock.Day);
        }

        [Test]
        public void Sleep_JumpsToNextMorning()
        {
            var sim = TestData.NewGame();
            sim.Advance(960);
            int started = 0;
            sim.DayStarted += d => started = d;
            Assert.IsTrue(sim.Sleep().Success);
            Assert.AreEqual(2, sim.State.Clock.Day);
            Assert.AreEqual(2, started);
            Assert.AreEqual("06:00", Format.TimeOfDay(sim.State.Clock.MinuteOfDay));
        }

        [Test]
        public void Sleep_InTheMorning_WhenRested_IsRefused()
        {
            var sim = TestData.NewGame();
            var r = sim.Sleep();
            Assert.IsFalse(r.Success);
            Assert.AreEqual("msg.not_tired", r.MessageKey);
            Assert.AreEqual(1, sim.State.Clock.Day);
        }
    }

    public class FinanceTests
    {
        [Test]
        public void Buy_DeductsPrice_AndBooksTransaction()
        {
            var sim = TestData.NewGame();
            Assert.IsTrue(sim.BuyItem("sandwich").Success);
            Assert.AreEqual(50000 - 450, sim.State.Finance.BalanceCents);
            Assert.AreEqual(1, sim.State.Finance.Ledger.Count);
            Assert.AreEqual(-450, sim.State.Finance.Ledger[0].AmountCents);
        }

        [Test]
        public void Buy_WithoutMoney_FailsAndKeepsBalance()
        {
            var sim = TestData.NewGame();
            sim.State.Finance.BalanceCents = 100;
            var r = sim.BuyItem("sandwich");
            Assert.IsFalse(r.Success);
            Assert.AreEqual("msg.not_enough_money", r.MessageKey);
            Assert.AreEqual(100, sim.State.Finance.BalanceCents);
            Assert.IsEmpty(sim.State.Finance.Ledger);
        }

        [Test]
        public void Buy_UnknownItem_Fails()
        {
            Assert.IsFalse(TestData.NewGame().BuyItem("caviar").Success);
        }

        [Test]
        public void NegativeAmounts_AreRejected()
        {
            var f = new Finance { BalanceCents = 1000 };
            Assert.Throws<ArgumentOutOfRangeException>(() => f.TrySpend(-1, "x", null, new GameClock()));
            Assert.Throws<ArgumentOutOfRangeException>(() => f.Earn(-1, "x", null, new GameClock()));
        }

        [TestCase(0, "0,00")]
        [TestCase(50000, "500,00")]
        [TestCase(123456789, "1.234.567,89")]
        [TestCase(-150, "-1,50")]
        public void Money_IsFormattedGerman(long cents, string expected)
        {
            Assert.AreEqual(expected, Format.Money(cents));
        }
    }

    public class NeedsTests
    {
        [Test]
        public void Needs_DecayPerHour_Normal()
        {
            var sim = TestData.NewGame();
            sim.Advance(60);
            var n = sim.State.Needs;
            Assert.AreEqual(80 - 6, n.Hunger, 1e-9);
            Assert.AreEqual(80 - 9, n.Thirst, 1e-9);
            Assert.AreEqual(80 - 5, n.Energy, 1e-9);
        }

        [Test]
        public void Needs_DecayFaster_OnHard_SlowerOnEasy()
        {
            var easy = TestData.NewGame(DifficultyLevel.Easy);
            var hard = TestData.NewGame(DifficultyLevel.Hard);
            easy.Advance(120);
            hard.Advance(120);
            Assert.Greater(easy.State.Needs.Hunger, hard.State.Needs.Hunger);
            Assert.AreEqual(80 - 12 * 1.4, hard.State.Needs.Hunger, 1e-9);
        }

        [Test]
        public void Needs_AreClampedBetweenZeroAndHundred()
        {
            var sim = TestData.NewGame();
            sim.Advance(960);
            Assert.AreEqual(0, sim.State.Needs.Thirst, 1e-9);
            for (int i = 0; i < 10; i++) sim.ConsumeItem("water");
            Assert.AreEqual(100, sim.State.Needs.Thirst, 1e-9);
        }

        [Test]
        public void Consume_AppliesItemEffects()
        {
            var sim = TestData.NewGame();
            sim.ConsumeItem("coffee");
            Assert.AreEqual(90, sim.State.Needs.Thirst, 1e-9);
            Assert.AreEqual(95, sim.State.Needs.Energy, 1e-9);
        }

        [Test]
        public void Sleep_RestoresEnergy_ButCostsHungerAndThirst()
        {
            var sim = TestData.NewGame();
            sim.Advance(960);
            var before = sim.State.Needs.Hunger;
            sim.Sleep();
            Assert.AreEqual(100, sim.State.Needs.Energy, 1e-9);
            Assert.AreEqual(Math.Max(0, before - 10), sim.State.Needs.Hunger, 1e-9);
        }
    }

    public class SaveAndRandomTests
    {
        [Test]
        public void SaveLoad_RoundTrip_KeepsEverything()
        {
            var sim = TestData.NewGame(DifficultyLevel.Hard);
            sim.Advance(300);
            sim.BuyItem("water");
            sim.ConsumeItem("water");
            sim.State.Random.NextULong();

            string json = sim.SaveToJson();
            var loaded = GameSimulation.LoadFromJson(TestData.Load(), json);

            Assert.AreEqual(json, loaded.SaveToJson());
            Assert.AreEqual(DifficultyLevel.Hard, loaded.State.Difficulty);
            Assert.AreEqual(sim.State.Finance.BalanceCents, loaded.State.Finance.BalanceCents);
            Assert.AreEqual(sim.State.Random.NextULong(), loaded.State.Random.NextULong());
            StringAssert.Contains("\"difficulty\": \"hard\"", json);
        }

        [Test]
        public void Load_NewerSaveVersion_Throws()
        {
            string json = TestData.NewGame().SaveToJson().Replace("\"saveVersion\": " + GameState.CurrentSaveVersion, "\"saveVersion\": 99");
            Assert.Throws<InvalidOperationException>(() => GameSimulation.LoadFromJson(TestData.Load(), json));
        }

        [Test]
        public void Random_SameSeed_SameSequence()
        {
            var a = new SimRandom(42);
            var b = new SimRandom(42);
            for (int i = 0; i < 100; i++) Assert.AreEqual(a.NextULong(), b.NextULong());
            var c = new SimRandom(7);
            for (int i = 0; i < 1000; i++)
            {
                double d = c.NextDouble();
                Assert.That(d, Is.GreaterThanOrEqualTo(0).And.LessThan(1));
            }
        }
    }
}
