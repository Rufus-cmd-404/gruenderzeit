using Gruenderzeit.Gameplay;
using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>HUD am Bildschirmrand: Uhr, Bedürfnisse, Aufträge, Geldbörse, Tacho. Dazu das Pausemenü.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        const float ToastSeconds = 2.5f;
        const float JobsRefreshSeconds = 0.25f;
        const float MinimapPixelsPerMeter = 1.05f, MinimapPixelsDriving = 0.7f;

        [SerializeField] StyleSheet styleSheet;
        [SerializeField] Interactor interactor;

        Label dayLabel, timeLabel, moneyLabel, moneyDelta, toastLabel, speedLabel;
        Gauge hunger, thirst, energy, fuel, condition;
        MapView minimap;
        Label mapDistance;
        VisualElement minimapBox, mapHint, menuOverlay, vehiclePanel, vehicleHint, promptRow, jobsPanel, phoneHint, night;
        string shownPrompt = "";
        bool promptVisible = true, wasDriving, showPhoneHint, wasNavigating;
        float minimapScale = MinimapPixelsPerMeter;
        float toastUntil, deltaUntil, nextJobsRefresh;
        long lastBalance, delta;

        GameManager Game => GameManager.Instance;

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.styleSheets.Add(styleSheet);
            root.AddToClassList("hud-root");
            root.pickingMode = PickingMode.Ignore;

            var status = Ui.Add(root, new VisualElement(), "status");
            var clock = Ui.Add(status, new VisualElement(), "clock");
            timeLabel = Ui.Add(clock, new Label(), "clock-time");
            dayLabel = Ui.Add(clock, new Label(), "clock-day");
            var needs = Ui.Add(status, new VisualElement(), "gauges");
            hunger = Ui.Add(needs, new Gauge("food", Ui.Food));
            thirst = Ui.Add(needs, new Gauge("water", Ui.Water));
            energy = Ui.Add(needs, new Gauge("energy", Ui.Energy));

            // Unten links: Minimap (nur mit Ziel), daneben der Tacho
            var corner = Ui.Add(root, new VisualElement(), "corner");
            minimapBox = Ui.Add(corner, new VisualElement(), "minimap");
            minimap = Ui.Add(minimapBox, new MapView(), "minimap-view");
            var below = Ui.Add(minimapBox, new VisualElement(), "minimap-below");
            mapDistance = Ui.Add(below, new Label(), "minimap-distance");
            mapHint = Ui.Add(below, new VisualElement(), "rich");
            Ui.SetRich(mapHint, Game.T("hud.map_hint"));

            vehiclePanel = Ui.Add(corner, new VisualElement(), "vehicle");
            var speed = Ui.Add(vehiclePanel, new VisualElement(), "speed-row");
            speedLabel = Ui.Add(speed, new Label(), "speed");
            Ui.Add(speed, new Label(Game.T("hud.kmh")), "speed-unit");
            var car = Ui.Add(vehiclePanel, new VisualElement(), "gauges");
            fuel = Ui.Add(car, new Gauge("fuel", Ui.Fuel));
            condition = Ui.Add(car, new Gauge("wrench", Ui.Condition));
            vehicleHint = Ui.Add(vehiclePanel, new VisualElement(), "rich");
            Ui.SetRich(vehicleHint, Game.T("hud.exit_hint"));

            jobsPanel = Ui.Add(root, new VisualElement(), "jobs");
            phoneHint = Ui.Add(root, new VisualElement(), "rich", "phone-tip");
            Ui.SetRich(phoneHint, Game.T("hud.phone_hint"));
            showPhoneHint = Hints.ShouldShow("phone");

            Ui.Add(root, new VisualElement(), "crosshair");
            promptRow = Ui.Add(root, new VisualElement(), "rich", "prompt");
            var toastRow = Ui.Add(root, new VisualElement(), "toast-row");
            toastLabel = Ui.Add(toastRow, new Label(), "toast");
            night = Ui.Add(root, new VisualElement(), "rich", "night");
            Ui.SetRich(night, Game.T("hud.night"));

            // Geldbörse unten rechts: der Geldschein zeigt den Kontostand
            var wallet = Ui.Add(root, new VisualElement(), "wallet");
            var note = Ui.Add(wallet, new VisualElement(), "note");
            var noteFrame = Ui.Add(note, new VisualElement(), "note-frame");
            Ui.Add(noteFrame, new Label(Game.T("currency")), "note-currency");
            moneyLabel = Ui.Add(noteFrame, new Label(), "note-value");
            var leather = Ui.Add(wallet, new VisualElement(), "leather");
            Ui.Add(leather, new VisualElement(), "leather-seam");
            moneyDelta = Ui.Add(root, new Label(), "money-delta");

            BuildMenu(root);

            Game.Message += OnMessage;
            Game.PausedChanged += OnPausedChanged;
            Game.SimulationReplaced += ResetBalance;
            ResetBalance();
        }

        void OnDestroy()
        {
            if (Game == null) return;
            Game.Message -= OnMessage;
            Game.PausedChanged -= OnPausedChanged;
            Game.SimulationReplaced -= ResetBalance;
        }

        void BuildMenu(VisualElement root)
        {
            menuOverlay = Ui.Add(root, new VisualElement(), "overlay", "overlay-dark");
            var menu = Ui.Add(menuOverlay, new VisualElement(), "dialog", "menu");
            Ui.AddButton(menu, Game.T("menu.resume"), () => Game.SetPaused(false), "btn-main");
            Ui.AddButton(menu, Game.T("menu.save"), Game.SaveGame);
            Ui.AddButton(menu, Game.T("menu.load"), () => { Game.LoadGame(); Game.SetPaused(false); });
            Ui.Add(menu, new Label(Game.T("menu.new_game")), "section");
            var row = Ui.Add(menu, new VisualElement(), "menu-row");
            foreach (DifficultyLevel level in System.Enum.GetValues(typeof(DifficultyLevel)))
            {
                var l = level;
                Ui.AddButton(row, Game.T("difficulty." + l.ToString().ToLowerInvariant()), () => { Game.StartNewGame(l); Game.SetPaused(false); });
            }
            Ui.AddButton(menu, Game.T("menu.quit"), Quit, "menu-quit");
            menuOverlay.style.display = DisplayStyle.None;
        }

        static void Visible(VisualElement e, bool on) => e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        void Update()
        {
            var s = Game.Sim.State;
            dayLabel.text = Game.T("hud.day", s.Clock.Day);
            timeLabel.text = Format.TimeOfDay(s.Clock.MinuteOfDay);
            hunger.Set(s.Needs.Hunger);
            thirst.Set(s.Needs.Thirst);
            energy.Set(s.Needs.Energy);
            UpdateMoney(s.Finance.BalanceCents);

            var vehicle = VehicleController.Driven;
            Visible(vehiclePanel, vehicle != null);
            if (vehicle != null)
            {
                if (!wasDriving) Visible(vehicleHint, Hints.ShouldShow("vehicle"));
                var v = Game.Sim.Vehicle(vehicle.VehicleId);
                speedLabel.text = Mathf.RoundToInt(Mathf.Abs(vehicle.SpeedKmh)).ToString();
                fuel.Set(v.FuelLiters / Game.Sim.Definition(v).TankLiters * 100.0);
                condition.Set(v.Condition * 100.0);
            }
            wasDriving = vehicle != null;

            UpdateMinimap();
            if (Game.PhoneOpen) showPhoneHint = false;
            Visible(phoneHint, showPhoneHint);
            if (Time.unscaledTime >= nextJobsRefresh) { nextJobsRefresh = Time.unscaledTime + JobsRefreshSeconds; RefreshJobs(); }
            UpdatePrompt();
            Visible(night, Game.Sim.IsDayOver);
            Visible(toastLabel, Time.unscaledTime <= toastUntil);
        }

        void UpdateMinimap()
        {
            var nav = Navigator.Instance;
            bool show = nav.HasTarget && !Game.MapOpen;
            Visible(minimapBox, show);
            if (show)
            {
                if (!wasNavigating) Visible(mapHint, Hints.ShouldShow("map"));
                // Im Fahrzeug weiter herauszoomen
                minimapScale = Mathf.Lerp(minimapScale, VehicleController.Driven != null ? MinimapPixelsDriving : MinimapPixelsPerMeter, Time.unscaledDeltaTime * 3f);
                minimap.Show(nav.Position, minimapScale, nav.Heading);
                mapDistance.text = Game.T("unit.meters", Mathf.RoundToInt(nav.Distance));
            }
            wasNavigating = show;
        }

        void UpdatePrompt()
        {
            string prompt = interactor.Prompt ?? "";
            if (prompt == shownPrompt) return;
            shownPrompt = prompt;
            Ui.SetRich(promptRow, prompt);
            // Ohne Ziel ist es nur der Hinweis zum Gegenstand in der Hand, den man irgendwann kennt
            promptVisible = prompt.Length > 0 && (interactor.Target != null || Hints.ShouldShow("held"));
            Visible(promptRow, promptVisible);
        }

        // ---------- Geld ----------

        void ResetBalance()
        {
            lastBalance = Game.Sim.State.Finance.BalanceCents;
            delta = 0;
            deltaUntil = 0f;
        }

        /// <summary>Einnahmen und Ausgaben erscheinen kurz über der Geldbörse statt als Satz.</summary>
        void UpdateMoney(long balance)
        {
            moneyLabel.text = Format.Money(balance);
            if (balance != lastBalance)
            {
                delta = (Time.unscaledTime <= deltaUntil ? delta : 0) + balance - lastBalance;
                lastBalance = balance;
                deltaUntil = Time.unscaledTime + ToastSeconds;
                moneyDelta.text = (delta < 0 ? "-" : "+") + Format.Money(System.Math.Abs(delta));
                moneyDelta.EnableInClassList("amount-in", delta >= 0);
                moneyDelta.EnableInClassList("amount-out", delta < 0);
            }
            Visible(moneyDelta, Time.unscaledTime <= deltaUntil && delta != 0);
        }

        // ---------- Aufträge ----------

        /// <summary>Oben rechts: je Auftrag Symbol, Ziel, Entfernung und Restzeit, dazu die laufende Renovierung.</summary>
        void RefreshJobs()
        {
            var sim = Game.Sim;
            jobsPanel.Clear();
            foreach (var job in sim.State.Jobs.Active)
            {
                var target = sim.NextLocation(job);
                bool pickup = job.AtPickup > 0;
                float meters = Navigator.Instance.DistanceTo(Navigator.PositionOf(target));
                var card = Ui.Add(jobsPanel, new VisualElement(), "job");
                Ui.Add(card, new Icon(pickup ? "pickup" : "deliver"), "job-icon");
                var texts = Ui.Add(card, new VisualElement());
                Ui.Add(texts, new Label(sim.LocationName(target.Id)), "job-name");
                var chips = Ui.Add(texts, new VisualElement(), "chips");
                Ui.Add(chips, new Label(Game.T("unit.meters", Mathf.RoundToInt(meters))), "job-distance");
                Ui.AddChip(chips, "jobs", (pickup ? job.ItemCount - job.AtPickup : job.Delivered) + "/" + job.ItemCount);
                var time = Ui.AddChip(chips, "clock", PhoneController.RemainingText(job));
                if (sim.IsLate(job)) time.AddToClassList("amount-out");
            }
            foreach (var p in sim.State.Properties)
            {
                if (!p.Owned || sim.IsPropertyFinished(p.Id)) continue;
                var card = Ui.Add(jobsPanel, new VisualElement(), "job");
                Ui.Add(card, new Icon("property"), "job-icon");
                var bars = Ui.Add(card, new VisualElement(), "job-bars");
                Ui.SetBar(Ui.AddBar(bars, "cleaning", Ui.Water), sim.WorkProgress(p.Id, true) * 100, false);
                Ui.SetBar(Ui.AddBar(bars, "renovating", Ui.Food), sim.WorkProgress(p.Id, false) * 100, false);
            }
        }

        void OnMessage(string text)
        {
            toastLabel.text = text;
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        void OnPausedChanged(bool paused) => Visible(menuOverlay, paused);

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
