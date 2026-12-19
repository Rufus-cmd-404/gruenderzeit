using System;

namespace Gruenderzeit.Simulation
{
    /// <summary>Gebäude-Regeln: Kauf, Putzen und Renovieren Stelle für Stelle.</summary>
    public sealed partial class GameSimulation
    {
        /// <summary>Gebäude gekauft oder an einer Stelle gearbeitet.</summary>
        public event Action PropertiesChanged;

        public PropertyState Property(string id) =>
            State.Properties.Find(p => p.Id == id) ?? throw new ArgumentException("Unbekanntes Gebäude: " + id);

        static string SpotKey(string kind, int index) => kind + "_" + index;

        /// <summary>Fehlende Gebäude ergänzen (neues Spiel oder älterer Spielstand).</summary>
        static void AddMissingProperties(GameData data, GameState state)
        {
            foreach (var def in data.Properties.Properties)
                if (!state.Properties.Exists(p => p.Id == def.Id)) state.Properties.Add(new PropertyState { Id = def.Id });
        }

        public ActionResult BuyProperty(string id)
        {
            var p = Property(id);
            if (p.Owned) return ActionResult.Fail("msg.already_owned");
            if (!State.Finance.TrySpend(Data.Properties.Find(id).PriceCents, "reason.property", id, State.Clock))
                return ActionResult.Fail("msg.not_enough_money");
            p.Owned = true;
            PropertiesChanged?.Invoke();
            return ActionResult.Ok("msg.property_bought", Data.Texts.Get("property." + id));
        }

        /// <summary>Fortschritt einer Stelle, 0–1.</summary>
        public double SpotProgress(string propertyId, string kind, int index) =>
            Property(propertyId).Progress.TryGetValue(SpotKey(kind, index), out var v) ? v : 0;

        public bool IsWorkDone(string propertyId, string kind)
        {
            int count = Data.Properties.Find(propertyId).FindWork(kind).Count;
            for (int i = 0; i < count; i++) if (SpotProgress(propertyId, kind, i) < 1) return false;
            return true;
        }

        /// <summary>Anteil der geleisteten Arbeitszeit, getrennt nach Putzen und Renovieren (0–1).</summary>
        public double WorkProgress(string propertyId, bool cleaning)
        {
            double done = 0, total = 0;
            foreach (var w in Data.Properties.Find(propertyId).Work)
            {
                if (w.Cleaning != cleaning) continue;
                total += w.Seconds * w.Count;
                for (int i = 0; i < w.Count; i++) done += w.Seconds * SpotProgress(propertyId, w.Kind, i);
            }
            return total <= 0 ? 1 : done / total;
        }

        public bool IsPropertyFinished(string propertyId) =>
            Data.Properties.Find(propertyId).Work.TrueForAll(w => IsWorkDone(propertyId, w.Kind));

        /// <summary>Prüft, ob an dieser Stelle gearbeitet werden kann. Ein Fehlschlag nennt den Grund.</summary>
        public ActionResult CanWork(string propertyId, string kind, int index, string toolId)
        {
            var work = Data.Properties.Find(propertyId).FindWork(kind);
            if (work == null || index < 0 || index >= work.Count) throw new ArgumentException($"Unbekannte Stelle: {kind} {index}");
            if (!Property(propertyId).Owned) return ActionResult.Fail("msg.not_owned");
            double progress = SpotProgress(propertyId, kind, index);
            if (progress >= 1) return ActionResult.Fail("msg.spot_done");
            foreach (var r in work.Requires)
                if (!IsWorkDone(propertyId, r)) return ActionResult.Fail("msg.work_first", Data.Texts.Get("work." + r));
            if (work.ToolId != null && work.ToolId != toolId) return ActionResult.Fail("msg.tool_needed", Data.Texts.Get("tool." + work.ToolId));
            if (progress <= 0 && !State.Finance.CanAfford(work.MaterialCents)) return ActionResult.Fail("msg.not_enough_money");
            return ActionResult.Ok("prompt.work_" + kind);
        }

        /// <summary>Arbeitet seconds lang an einer Stelle. Material wird beim ersten Handgriff bezahlt.</summary>
        public ActionResult Work(string propertyId, string kind, int index, string toolId, double seconds)
        {
            var check = CanWork(propertyId, kind, index, toolId);
            if (!check.Success || seconds <= 0) return check;
            var work = Data.Properties.Find(propertyId).FindWork(kind);
            double before = SpotProgress(propertyId, kind, index);
            if (before <= 0 && work.MaterialCents > 0)
                State.Finance.TrySpend(work.MaterialCents, "reason.material", propertyId + "/" + kind, State.Clock);
            double after = before + seconds / work.Seconds;
            if (after > 1 - 1e-9) after = 1;
            State.Needs.Change(0, 0, -work.Energy * (after - before));
            Property(propertyId).Progress[SpotKey(kind, index)] = after;
            PropertiesChanged?.Invoke();
            if (after >= 1 && IsPropertyFinished(propertyId))
                Notice?.Invoke(ActionResult.Ok("msg.property_finished", Data.Texts.Get("property." + propertyId)));
            return check;
        }
    }
}
