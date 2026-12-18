using System;
using System.Collections.Generic;

namespace Gruenderzeit.Simulation
{
    /// <summary>Auftrags-Regeln: Angebote, Annahme, Pakete bewegen, Abrechnung, Fristen, Kundenruf.</summary>
    public sealed partial class GameSimulation
    {
        /// <summary>Angebote oder laufende Aufträge haben sich geändert.</summary>
        public event Action JobsChanged;
        /// <summary>Meldungen, die ohne Spieler-Aktion entstehen (z. B. Frist geplatzt).</summary>
        public event Action<ActionResult> Notice;

        JobBoard Board => State.Jobs;

        /// <summary>Fortlaufende Spielminuten seit Tag 1, 00:00. Die Nacht zählt mit.</summary>
        public double Now => (State.Clock.Day - 1) * 1440.0 + State.Clock.MinuteOfDay;

        public JobState ActiveJob(string jobId) => Board.Active.Find(j => j.Id == jobId);
        public JobDefinition Definition(JobState j) => Data.Jobs.Find(j.DefinitionId);
        public bool IsLate(JobState j) => Now > j.DueAt;
        public string JobTitle(JobState j) => Data.Texts.Get("job." + j.DefinitionId);
        public string LocationName(string id) => Data.Texts.Get("location." + id);

        /// <summary>Nächstes Ziel: erst alles abholen, dann abliefern.</summary>
        public LocationDefinition NextLocation(JobState j) => Data.Locations.Find(j.AtPickup > 0 ? j.FromId : j.ToId);

        /// <summary>Entfernung in km (Luftlinie, bis das Straßennetz da ist).</summary>
        public double DistanceKm(string fromId, string toId)
        {
            var a = Data.Locations.Find(fromId);
            var b = Data.Locations.Find(toId);
            double dx = a.X - b.X, dz = a.Z - b.Z;
            return Math.Sqrt(dx * dx + dz * dz) / 1000.0;
        }

        // ---------- Angebote ----------

        void FillOffers()
        {
            while (Board.Offers.Count < Data.Jobs.MaxOffers) Board.Offers.Add(CreateOffer());
            Board.NextOfferAt = Now + Data.Jobs.OfferIntervalMinutes;
        }

        JobState CreateOffer()
        {
            var possible = Data.Jobs.Jobs.FindAll(d => d.MinReputation <= State.Reputation.Customers);
            int total = 0;
            foreach (var d in possible) total += d.Weight;
            int roll = State.Random.Range(0, total);
            JobDefinition def = possible[0];
            foreach (var d in possible)
            {
                def = d;
                if ((roll -= d.Weight) < 0) break;
            }

            var from = PickLocation(def.FromKind, null);
            var to = PickLocation(def.ToKind, from.Id);
            int items = State.Random.Range(def.MinItems, def.MaxItems + 1);
            double km = DistanceKm(from.Id, to.Id);
            double low = Data.Jobs.PayFactorAtZeroReputation, high = Data.Jobs.PayFactorAtFullReputation;
            double reputationFactor = low + (high - low) * State.Reputation.Customers / Reputation.Max;
            double pay = (def.BasePayCents + def.PayPerItemCents * items + def.PayPerKmCents * km) * reputationFactor;
            return new JobState
            {
                Id = "job_" + Board.NextNumber++,
                DefinitionId = def.Id,
                FromId = from.Id,
                ToId = to.Id,
                ItemCount = items,
                AtPickup = items,
                PayCents = (long)Math.Round(pay / 100.0) * 100, // ganze Dollar
                DurationMinutes = Math.Round(def.BaseMinutes + def.MinutesPerItem * items + def.MinutesPerKm * km),
                ExpiresAt = Now + Data.Jobs.OfferLifetimeMinutes,
            };
        }

        LocationDefinition PickLocation(LocationKind kind, string exceptId)
        {
            var list = Data.Locations.Locations.FindAll(l => l.Kind == kind && l.Id != exceptId);
            return list[State.Random.Range(0, list.Count)];
        }

        /// <summary>Angebote erneuern, Fristen prüfen. Läuft mit der Uhr und nach dem Schlafen.</summary>
        void UpdateJobs(bool newDay = false)
        {
            bool changed = Board.Offers.RemoveAll(o => Now >= o.ExpiresAt) > 0;
            foreach (var job in Board.Active.FindAll(j => Now > j.DueAt + Data.Jobs.LateGraceMinutes))
            {
                long penalty = Fail(job);
                changed = true;
                Notice?.Invoke(ActionResult.Fail("msg.job_failed", JobTitle(job), Format.Money(penalty), Data.Texts.Get("currency")));
            }
            if (newDay) { FillOffers(); changed = true; }
            else if (Now >= Board.NextOfferAt)
            {
                if (Board.Offers.Count < Data.Jobs.MaxOffers) { Board.Offers.Add(CreateOffer()); changed = true; }
                Board.NextOfferAt = Now + Data.Jobs.OfferIntervalMinutes;
            }
            if (changed) JobsChanged?.Invoke();
        }

        // ---------- Aktionen ----------

        public ActionResult AcceptJob(string jobId)
        {
            var job = Board.Offers.Find(o => o.Id == jobId);
            if (job == null) return ActionResult.Fail("msg.job_gone");
            if (Board.Active.Count >= Data.Jobs.MaxActive) return ActionResult.Fail("msg.too_many_jobs", Data.Jobs.MaxActive);
            Board.Offers.Remove(job);
            job.DueAt = Now + job.DurationMinutes;
            Board.Active.Add(job);
            JobsChanged?.Invoke();
            return ActionResult.Ok("msg.job_accepted", LocationName(job.FromId));
        }

        public ActionResult CancelJob(string jobId)
        {
            var job = ActiveJob(jobId);
            if (job == null) return ActionResult.Fail("msg.job_gone");
            long penalty = Fail(job);
            JobsChanged?.Invoke();
            return ActionResult.Ok("msg.job_cancelled", Format.Money(penalty), Data.Texts.Get("currency"));
        }

        /// <summary>Laufender Auftrag, für den an diesem Ort noch etwas abzuholen ist.</summary>
        public JobState JobToPickUpAt(string locationId) => Board.Active.Find(j => j.FromId == locationId && j.AtPickup > 0);

        /// <summary>Ein Paket am Abholort in die Hand nehmen.</summary>
        public ActionResult TakeParcel(string jobId)
        {
            var job = ActiveJob(jobId);
            if (job == null || job.AtPickup <= 0) return ActionResult.Fail("msg.nothing_to_pick_up");
            job.AtPickup--;
            job.Carried++;
            JobsChanged?.Invoke();
            return ActionResult.Ok("msg.parcel_taken", job.AtPickup);
        }

        public int CargoCount(string vehicleId)
        {
            int n = 0;
            foreach (var j in Board.Active) if (j.VehicleId == vehicleId) n += j.InVehicle;
            return n;
        }

        public double CargoKg(string vehicleId)
        {
            double kg = 0;
            foreach (var j in Board.Active) if (j.VehicleId == vehicleId) kg += j.InVehicle * Definition(j).ItemWeightKg;
            return kg;
        }

        public ActionResult LoadParcel(string jobId, string vehicleId)
        {
            var job = ActiveJob(jobId);
            if (job == null || job.Carried <= 0) return ActionResult.Fail("msg.job_gone");
            if (job.InVehicle > 0 && job.VehicleId != vehicleId) return ActionResult.Fail("msg.other_vehicle");
            var def = Definition(Vehicle(vehicleId));
            if (CargoCount(vehicleId) >= def.CargoSlots || CargoKg(vehicleId) + Definition(job).ItemWeightKg > def.PayloadKg)
                return ActionResult.Fail("msg.cargo_full");
            job.VehicleId = vehicleId;
            job.Carried--;
            job.InVehicle++;
            JobsChanged?.Invoke();
            return ActionResult.Ok("msg.parcel_loaded", CargoCount(vehicleId), def.CargoSlots);
        }

        /// <summary>
        /// Nimmt ein Paket aus dem Fahrzeug, und zwar das mit dem nächstgelegenen Ziel (x, z = Fahrzeugposition).
        /// jobId ist null, wenn der Laderaum leer ist.
        /// </summary>
        public ActionResult UnloadParcel(string vehicleId, double x, double z, out string jobId)
        {
            jobId = null;
            JobState best = null;
            double bestDist = double.MaxValue;
            foreach (var j in Board.Active)
            {
                if (j.VehicleId != vehicleId || j.InVehicle <= 0) continue;
                var to = Data.Locations.Find(j.ToId);
                double d = (to.X - x) * (to.X - x) + (to.Z - z) * (to.Z - z);
                if (d < bestDist) { best = j; bestDist = d; }
            }
            if (best == null) return ActionResult.Fail("msg.cargo_empty");
            best.InVehicle--;
            best.Carried++;
            jobId = best.Id;
            JobsChanged?.Invoke();
            return ActionResult.Ok("msg.parcel_unloaded", LocationName(best.ToId));
        }

        /// <summary>Ein Paket abgeben. Mit dem letzten Paket wird der Auftrag abgerechnet.</summary>
        public ActionResult DeliverParcel(string jobId, string locationId)
        {
            var job = ActiveJob(jobId);
            if (job == null || job.Carried <= 0) return ActionResult.Fail("msg.job_gone");
            if (job.ToId != locationId) return ActionResult.Fail("msg.wrong_address", LocationName(job.ToId));
            job.Carried--;
            job.Delivered++;
            if (job.Delivered < job.ItemCount)
            {
                JobsChanged?.Invoke();
                return ActionResult.Ok("msg.parcel_delivered", job.Delivered, job.ItemCount);
            }

            bool late = IsLate(job);
            var def = Definition(job);
            long pay = late ? (long)Math.Round(job.PayCents * Data.Jobs.LatePayFactor) : job.PayCents;
            State.Finance.Earn(pay, "reason.job", job.DefinitionId, State.Clock);
            State.Reputation.ChangeCustomers(late ? -def.ReputationLoss / 2 : def.ReputationGain);
            Board.Active.Remove(job);
            Board.CompletedCount++;
            JobsChanged?.Invoke();
            return ActionResult.Ok(late ? "msg.job_done_late" : "msg.job_done", Format.Money(pay), Data.Texts.Get("currency"));
        }

        /// <summary>Geplatzter Auftrag: Strafe (höchstens der Kontostand, es gibt noch keinen Kredit) und Rufverlust.</summary>
        long Fail(JobState job)
        {
            var def = Definition(job);
            long penalty = Math.Min(def.PenaltyCents, Math.Max(0, State.Finance.BalanceCents));
            if (penalty > 0) State.Finance.TrySpend(penalty, "reason.job_penalty", job.DefinitionId, State.Clock);
            State.Reputation.ChangeCustomers(-def.ReputationLoss);
            Board.Active.Remove(job);
            Board.FailedCount++;
            return penalty;
        }

        /// <summary>Getragene Pakete haben keine gespeicherte Position: beim Laden zurück ins Fahrzeug bzw. an den Abholort.</summary>
        void ReturnCarriedParcels()
        {
            foreach (var job in Board.Active)
            {
                if (job.InVehicle > 0) job.InVehicle += job.Carried;
                else job.AtPickup += job.Carried;
                job.Carried = 0;
            }
        }
    }
}
