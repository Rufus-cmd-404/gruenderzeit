using System;
using System.Collections.Generic;
using Gruenderzeit.Gameplay;
using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>Handy (Tab) mit Startbildschirm und Apps. Spielfigur und Fahrzeug bleiben dabei steuerbar.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class PhoneController : MonoBehaviour
    {
        public enum App { Home, Jobs, Bank, Vehicle, Property }

        const int LedgerRows = 30;

        [SerializeField] StyleSheet styleSheet;

        VisualElement phone;
        Label clockLabel, moneyLabel, titleLabel;
        Button backButton;
        ScrollView list;
        bool dirty = true;
        int shownTransactions = -1;
        GameSimulation bound;
        /// <summary>Anzeigen, die sich laufend ändern, ohne dass die Ansicht neu gebaut wird.</summary>
        readonly List<Action> live = new List<Action>();

        public App Current { get; private set; } = App.Home;
        GameManager Game => GameManager.Instance;

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.StretchToParentSize();
            root.styleSheets.Add(styleSheet);
            root.pickingMode = PickingMode.Ignore;

            phone = Ui.Add(root, new VisualElement(), "phone");
            var bar = Ui.Add(phone, new VisualElement(), "phone-bar");
            clockLabel = Ui.Add(bar, new Label(), "label-small");
            moneyLabel = Ui.Add(bar, new Label(), "label-small");
            var header = Ui.Add(phone, new VisualElement(), "phone-header");
            backButton = Ui.AddButton(header, "←", () => OpenApp(App.Home), "phone-back");
            titleLabel = Ui.Add(header, new Label(), "phone-title");
            list = Ui.Add(phone, new ScrollView { focusable = false }, "phone-list");
            Ui.Add(phone, new Label(Game.T("phone.look_hint")), "phone-hint");

            Game.PhoneChanged += OnPhoneChanged;
            Game.SimulationReplaced += Bind;
            Bind();
            OnPhoneChanged(Game.PhoneOpen);
        }

        void OnDestroy()
        {
            Unbind();
            if (Game == null) return;
            Game.PhoneChanged -= OnPhoneChanged;
            Game.SimulationReplaced -= Bind;
        }

        void Unbind()
        {
            if (bound == null) return;
            bound.JobsChanged -= MarkDirty;
            bound.PropertiesChanged -= MarkDirty;
        }

        void Bind()
        {
            Unbind();
            bound = Game.Sim;
            bound.JobsChanged += MarkDirty;
            bound.PropertiesChanged += MarkDirty;
            MarkDirty();
        }

        void MarkDirty() => dirty = true;

        void OnPhoneChanged(bool open) => phone.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;

        public void OpenApp(App app)
        {
            Current = app;
            list.scrollOffset = Vector2.zero;
            MarkDirty();
        }

        void Update()
        {
            if (!Game.PhoneOpen) return;
            var s = Game.Sim.State;
            if (Current == App.Bank && s.Finance.Ledger.Count != shownTransactions) dirty = true;
            if (dirty) Rebuild();
            clockLabel.text = Format.TimeOfDay(s.Clock.MinuteOfDay);
            moneyLabel.text = Money(s.Finance.BalanceCents);
            foreach (var refresh in live) refresh();
        }

        string Money(long cents) => Format.Money(cents) + " " + Game.T("currency");

        void Rebuild()
        {
            dirty = false;
            live.Clear();
            list.Clear();
            backButton.style.display = Current == App.Home ? DisplayStyle.None : DisplayStyle.Flex;
            titleLabel.text = Game.T("phone.app_" + Current.ToString().ToLowerInvariant());
            switch (Current)
            {
                case App.Jobs: BuildJobs(); break;
                case App.Bank: BuildBank(); break;
                case App.Vehicle: BuildVehicle(); break;
                case App.Property: BuildProperties(); break;
                default: BuildHome(); break;
            }
        }

        // ---------- Startbildschirm ----------

        void BuildHome()
        {
            var sim = Game.Sim;
            var grid = Ui.Add(list, new VisualElement(), "phone-grid");
            Tile(grid, App.Jobs, "tile-jobs", () => Game.T("phone.tile_jobs", sim.State.Jobs.Active.Count, sim.State.Jobs.Offers.Count));
            Tile(grid, App.Bank, "tile-bank", () => Money(sim.State.Finance.BalanceCents));
            Tile(grid, App.Vehicle, "tile-vehicle", () =>
            {
                var v = sim.State.Vehicles[0];
                return Game.T("phone.tile_vehicle", Math.Round(v.FuelLiters / sim.Definition(v).TankLiters * 100));
            });
            Tile(grid, App.Property, "tile-property", () => Game.T("phone.tile_property", sim.State.Properties.FindAll(p => p.Owned).Count));
        }

        void Tile(VisualElement grid, App app, string color, Func<string> info)
        {
            var tile = Ui.AddButton(grid, "", () => OpenApp(app), "phone-tile", color);
            Ui.Add(tile, new Label(Game.T("phone.app_" + app.ToString().ToLowerInvariant())), "label").pickingMode = PickingMode.Ignore;
            var detail = Ui.Add(tile, new Label(), "label-small");
            detail.pickingMode = PickingMode.Ignore;
            live.Add(() => detail.text = info());
        }

        // ---------- Aufträge ----------

        void BuildJobs()
        {
            var sim = Game.Sim;
            Ui.Add(list, new Label(Game.T("phone.reputation", Math.Round(sim.State.Reputation.Customers))), "label-small");
            Ui.Add(list, new Label(Game.T("phone.active")), "phone-section");
            if (sim.State.Jobs.Active.Count == 0) Ui.Add(list, new Label(Game.T("phone.none_active")), "label-small");
            foreach (var job in sim.State.Jobs.Active)
            {
                var card = JobCard(job);
                var remaining = Ui.Add(card, new Label(), "label-small");
                live.Add(() => remaining.text = RemainingText(job));
                string penalty = Format.Money(sim.Definition(job).PenaltyCents);
                Ui.AddButton(card, Game.T("phone.cancel", penalty, Game.T("currency")), () => Game.Show(Game.Sim.CancelJob(job.Id)), "phone-cancel");
            }

            Ui.Add(list, new Label(Game.T("phone.offers")), "phone-section");
            if (sim.State.Jobs.Offers.Count == 0) Ui.Add(list, new Label(Game.T("phone.none_offers")), "label-small");
            foreach (var job in sim.State.Jobs.Offers)
            {
                var card = JobCard(job);
                Ui.Add(card, new Label(Game.T("phone.duration", Format.TimeOfDay(job.DurationMinutes))), "label-small");
                Ui.AddButton(card, Game.T("phone.accept"), () => Game.Show(Game.Sim.AcceptJob(job.Id)));
            }
        }

        VisualElement JobCard(JobState job)
        {
            var sim = Game.Sim;
            var card = Ui.Add(list, new VisualElement(), "phone-card");
            Ui.Add(card, new Label(sim.JobTitle(job)), "label");
            Ui.Add(card, new Label(Game.T("phone.route", sim.LocationName(job.FromId), sim.LocationName(job.ToId))), "label-small");
            Ui.Add(card, new Label(Game.T("phone.details", job.ItemCount, Math.Round(sim.DistanceKm(job.FromId, job.ToId) * 1000),
                Format.Money(job.PayCents), Game.T("currency"))), "label-small");
            return card;
        }

        /// <summary>Restzeit als "noch 01:20" oder "zu spät!".</summary>
        public static string RemainingText(JobState job)
        {
            var game = GameManager.Instance;
            return game.Sim.IsLate(job)
                ? game.T("phone.late")
                : game.T("phone.remaining", Format.TimeOfDay(job.DueAt - game.Sim.Now));
        }

        // ---------- Bank ----------

        void BuildBank()
        {
            var finance = Game.Sim.State.Finance;
            shownTransactions = finance.Ledger.Count;
            var card = Ui.Add(list, new VisualElement(), "phone-card");
            Ui.Add(card, new Label(Game.T("phone.balance")), "label-small");
            var balance = Ui.Add(card, new Label(), "phone-balance");
            live.Add(() => balance.text = Money(finance.BalanceCents));

            Ui.Add(list, new Label(Game.T("phone.ledger")), "phone-section");
            if (finance.Ledger.Count == 0) Ui.Add(list, new Label(Game.T("phone.no_ledger")), "label-small");
            for (int i = finance.Ledger.Count - 1; i >= Math.Max(0, finance.Ledger.Count - LedgerRows); i--)
            {
                var t = finance.Ledger[i];
                var row = Ui.Add(list, new VisualElement(), "phone-row");
                var left = Ui.Add(row, new VisualElement());
                Ui.Add(left, new Label(Game.T(t.ReasonKey)), "label");
                Ui.Add(left, new Label(Game.T("phone.ledger_time", t.Day, Format.TimeOfDay(t.Minute))), "label-small");
                Ui.Add(row, new Label((t.AmountCents < 0 ? "-" : "+") + Money(Math.Abs(t.AmountCents))), "label", t.AmountCents < 0 ? "amount-out" : "amount-in");
            }
        }

        // ---------- Fahrzeug ----------

        void BuildVehicle()
        {
            var sim = Game.Sim;
            var world = FindObjectsByType<VehicleController>(FindObjectsSortMode.None);
            foreach (var state in sim.State.Vehicles)
            {
                var def = sim.Definition(state);
                var card = Ui.Add(list, new VisualElement(), "phone-card");
                Ui.Add(card, new Label(Game.T("vehicle." + state.DefinitionId)), "label");
                var fuel = Ui.AddBar(card, Game.T("hud.fuel"), new Color(0.95f, 0.8f, 0.3f));
                var condition = Ui.AddBar(card, Game.T("hud.condition"), new Color(0.6f, 0.75f, 0.85f));
                var details = Ui.Add(card, new Label(), "label-small");
                var controller = Array.Find(world, v => v.VehicleId == state.Id);
                var upright = controller == null ? null : Ui.AddButton(card, Game.T("phone.upright"), controller.SetUpright);
                live.Add(() =>
                {
                    Ui.SetBar(fuel, state.FuelLiters / def.TankLiters * 100);
                    Ui.SetBar(condition, state.Condition * 100);
                    float meters = controller == null ? 0f : Vector3.Distance(controller.transform.position, Camera.main.transform.position);
                    details.text = Game.T("phone.vehicle_details", Math.Round(state.FuelLiters), def.TankLiters, Math.Round(state.OdometerKm, 1),
                        sim.CargoCount(state.Id), def.CargoSlots, Mathf.RoundToInt(meters), Money(sim.RepairCost(state.Id)));
                    if (upright != null) upright.style.display = controller.Tipped ? DisplayStyle.Flex : DisplayStyle.None;
                });
            }
        }

        // ---------- Immobilien ----------

        void BuildProperties()
        {
            var sim = Game.Sim;
            foreach (var p in sim.State.Properties)
            {
                string id = p.Id;
                var card = Ui.Add(list, new VisualElement(), "phone-card");
                Ui.Add(card, new Label(Game.T("property." + id)), "label");
                if (!p.Owned)
                {
                    long price = Game.Data.Properties.Find(id).PriceCents;
                    Ui.Add(card, new Label(Game.T("property_info." + id)), "label-small");
                    var buy = Ui.AddButton(card, Game.T("phone.buy", Money(price)), () => Game.Show(Game.Sim.BuyProperty(id)));
                    live.Add(() => buy.SetEnabled(sim.State.Finance.CanAfford(price)));
                    continue;
                }
                if (sim.IsPropertyFinished(id)) { Ui.Add(card, new Label(Game.T("phone.property_finished")), "label-small"); continue; }
                var cleaning = Ui.AddBar(card, Game.T("work.cleaning"), new Color(0.3f, 0.6f, 0.95f));
                var renovating = Ui.AddBar(card, Game.T("work.renovating"), new Color(0.9f, 0.6f, 0.2f));
                live.Add(() =>
                {
                    Ui.SetBar(cleaning, sim.WorkProgress(id, true) * 100, false);
                    Ui.SetBar(renovating, sim.WorkProgress(id, false) * 100, false);
                });
                foreach (var w in Game.Data.Properties.Find(id).Work)
                {
                    int done = 0;
                    for (int i = 0; i < w.Count; i++) if (sim.SpotProgress(id, w.Kind, i) >= 1) done++;
                    Ui.Add(card, new Label(Game.T("phone.work_row", Game.T("work." + w.Kind), done, w.Count)), "label-small");
                }
            }
        }
    }
}
