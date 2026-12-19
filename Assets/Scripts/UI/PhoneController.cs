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

        VisualElement phone, header, lookHint;
        Label clockLabel, moneyLabel, titleLabel, reputationLabel;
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
            clockLabel = Ui.Add(bar, new Label(), "phone-bar-text");
            moneyLabel = Ui.Add(bar, new Label(), "phone-bar-text");
            header = Ui.Add(phone, new VisualElement(), "phone-header");
            Ui.AddIconButton(header, "back", () => OpenApp(App.Home));
            titleLabel = Ui.Add(header, new Label(), "title");
            reputationLabel = Ui.AddChip(header, "star");
            list = Ui.Add(phone, new ScrollView { focusable = false }, "phone-list");
            lookHint = Ui.Add(phone, new VisualElement(), "rich", "phone-hint");
            Ui.SetRich(lookHint, Game.T("phone.look_hint"));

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

        static void Visible(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        void OnPhoneChanged(bool open)
        {
            Visible(phone, open);
            if (open) Visible(lookHint, Hints.ShouldShow("phone_look"));
        }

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
            Visible(header, Current != App.Home);
            Visible(reputationLabel.parent, Current == App.Jobs);
            titleLabel.text = Current == App.Home ? "" : AppName(Current);
            switch (Current)
            {
                case App.Jobs: BuildJobs(); break;
                case App.Bank: BuildBank(); break;
                case App.Vehicle: BuildVehicle(); break;
                case App.Property: BuildProperties(); break;
                default: BuildHome(); break;
            }
        }

        string AppName(App app) => Game.T("phone.app_" + app.ToString().ToLowerInvariant());

        // ---------- Startbildschirm ----------

        void BuildHome()
        {
            var sim = Game.Sim;
            var grid = Ui.Add(list, new VisualElement(), "phone-grid");
            foreach (var app in new[] { App.Jobs, App.Bank, App.Vehicle, App.Property })
            {
                var target = app;
                var tile = Tile(grid, app.ToString().ToLowerInvariant(), AppName(app), () => OpenApp(target));
                if (app != App.Jobs) continue;
                var badge = Ui.Add(tile, new Label(), "badge");
                badge.pickingMode = PickingMode.Ignore;
                live.Add(() =>
                {
                    badge.text = sim.State.Jobs.Active.Count.ToString();
                    Visible(badge, sim.State.Jobs.Active.Count > 0);
                });
            }
            Tile(grid, "map", Game.T("map.title"), () => Game.SetMapOpen(true));
        }

        static Button Tile(VisualElement grid, string id, string name, Action open)
        {
            var cell = Ui.Add(grid, new VisualElement(), "phone-cell");
            var tile = Ui.AddIconButton(cell, id, open, "phone-tile", "tile-" + id);
            Ui.Add(cell, new Label(name), "phone-tile-name");
            return tile;
        }

        // ---------- Aufträge ----------

        void BuildJobs()
        {
            var sim = Game.Sim;
            reputationLabel.text = Math.Round(sim.State.Reputation.Customers).ToString();
            foreach (var job in sim.State.Jobs.Active)
            {
                var chips = JobCard(job, out var card);
                card.AddToClassList("card-active");
                var remaining = Ui.AddChip(chips, "clock");
                live.Add(() => remaining.text = RemainingText(job));
                Ui.AddButton(card, Game.T("phone.cancel", Format.Money(sim.Definition(job).PenaltyCents)), () => Game.Show(Game.Sim.CancelJob(job.Id)), "phone-cancel");
            }
            if (sim.State.Jobs.Offers.Count == 0) Ui.Add(list, new Label(Game.T("phone.none_offers")), "muted");
            foreach (var job in sim.State.Jobs.Offers)
            {
                var chips = JobCard(job, out var card);
                Ui.AddChip(chips, "clock", Format.TimeOfDay(job.DurationMinutes));
                Ui.AddButton(card, Game.T("phone.accept"), () => Game.Show(Game.Sim.AcceptJob(job.Id)), "btn-main");
            }
        }

        /// <summary>Start, Ziel und Lohn; darunter Anzahl, Strecke und Zeit als Symbole.</summary>
        VisualElement JobCard(JobState job, out VisualElement card)
        {
            var sim = Game.Sim;
            card = Ui.Add(list, new VisualElement(), "card", "phone-card");
            var top = Ui.Add(card, new VisualElement(), "card-top");
            var route = Ui.Add(top, new VisualElement());
            Ui.AddChip(route, "pickup", sim.LocationName(job.FromId)).AddToClassList("route-name");
            Ui.AddChip(route, "deliver", sim.LocationName(job.ToId)).AddToClassList("route-name");
            Ui.Add(top, new Label(Format.Money(job.PayCents)), "pay");
            var chips = Ui.Add(card, new VisualElement(), "chips");
            Ui.AddChip(chips, "jobs", job.ItemCount.ToString());
            Ui.AddChip(chips, "road", Game.T("unit.meters", Math.Round(sim.DistanceKm(job.FromId, job.ToId) * 1000)));
            return chips;
        }

        /// <summary>Restzeit als "01:20" oder "zu spät".</summary>
        public static string RemainingText(JobState job)
        {
            var game = GameManager.Instance;
            return game.Sim.IsLate(job) ? game.T("phone.late") : Format.TimeOfDay(job.DueAt - game.Sim.Now);
        }

        // ---------- Bank ----------

        void BuildBank()
        {
            var finance = Game.Sim.State.Finance;
            shownTransactions = finance.Ledger.Count;
            var balance = Ui.Add(list, new Label(), "balance");
            live.Add(() => balance.text = Money(finance.BalanceCents));
            for (int i = finance.Ledger.Count - 1; i >= Math.Max(0, finance.Ledger.Count - LedgerRows); i--)
            {
                var t = finance.Ledger[i];
                var row = Ui.Add(list, new VisualElement(), "row");
                Ui.Add(row, new Label(Game.T(t.ReasonKey)), "row-name");
                Ui.Add(row, new Label((t.AmountCents < 0 ? "-" : "+") + Format.Money(Math.Abs(t.AmountCents))), "row-value", t.AmountCents < 0 ? "amount-out" : "amount-in");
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
                var card = Ui.Add(list, new VisualElement(), "card", "phone-card");
                Ui.Add(card, new Label(Game.T("vehicle." + state.DefinitionId)), "card-name");
                var fuel = Ui.AddBar(card, "fuel", Ui.Fuel);
                var condition = Ui.AddBar(card, "wrench", Ui.Condition);
                var chips = Ui.Add(card, new VisualElement(), "chips");
                var cargo = Ui.AddChip(chips, "jobs");
                var odometer = Ui.AddChip(chips, "road");
                var distance = Ui.AddChip(chips, "deliver");
                var controller = Array.Find(world, v => v.VehicleId == state.Id);
                var upright = controller == null ? null : Ui.AddButton(card, Game.T("phone.upright"), controller.SetUpright, "btn-main");
                live.Add(() =>
                {
                    Ui.SetBar(fuel, state.FuelLiters / def.TankLiters * 100);
                    Ui.SetBar(condition, state.Condition * 100);
                    cargo.text = sim.CargoCount(state.Id) + "/" + def.CargoSlots;
                    odometer.text = Game.T("unit.km", Math.Round(state.OdometerKm));
                    float meters = controller == null ? 0f : Vector3.Distance(controller.transform.position, Camera.main.transform.position);
                    distance.text = Game.T("unit.meters", Mathf.RoundToInt(meters));
                    if (upright != null) Visible(upright, controller.Tipped);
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
                var card = Ui.Add(list, new VisualElement(), "card", "phone-card");
                var top = Ui.Add(card, new VisualElement(), "card-top");
                Ui.Add(top, new Label(Game.T("property." + id)), "card-name");
                if (!p.Owned)
                {
                    long price = Game.Data.Properties.Find(id).PriceCents;
                    Ui.Add(top, new Label(Format.Money(price)), "pay");
                    var buy = Ui.AddButton(card, Game.T("shop.property"), () => Game.Show(Game.Sim.BuyProperty(id)), "btn-main");
                    live.Add(() => buy.SetEnabled(sim.State.Finance.CanAfford(price)));
                    continue;
                }
                var cleaning = Ui.AddBar(card, "cleaning", Ui.Water);
                var renovating = Ui.AddBar(card, "renovating", Ui.Food);
                live.Add(() =>
                {
                    Ui.SetBar(cleaning, sim.WorkProgress(id, true) * 100, false);
                    Ui.SetBar(renovating, sim.WorkProgress(id, false) * 100, false);
                });
            }
        }
    }
}
