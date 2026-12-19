using Gruenderzeit.Gameplay;
using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>HUD am Bildschirmrand (Uhr, Geld, Bedürfnisse, Fadenkreuz, Hinweise) und Pausemenü.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        const float ToastSeconds = 3f;
        const float JobsRefreshSeconds = 0.25f;

        [SerializeField] StyleSheet styleSheet;
        [SerializeField] Interactor interactor;

        Label dayLabel, timeLabel, moneyLabel, toastLabel, nightLabel, speedLabel;
        VisualElement hungerFill, thirstFill, energyFill, menuOverlay, vehiclePanel, fuelFill, conditionFill, promptRow, jobsPanel;
        string shownPrompt = "";
        float toastUntil, nextJobsRefresh;

        GameManager Game => GameManager.Instance;

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.styleSheets.Add(styleSheet);
            root.AddToClassList("hud-root");
            root.pickingMode = PickingMode.Ignore;

            var status = Add(root, new VisualElement(), "panel", "status");
            dayLabel = Add(status, new Label(), "label");
            timeLabel = Add(status, new Label(), "label");
            hungerFill = NeedRow(status, "hud.hunger", new Color(0.9f, 0.6f, 0.2f));
            thirstFill = NeedRow(status, "hud.thirst", new Color(0.3f, 0.6f, 0.95f));
            energyFill = NeedRow(status, "hud.energy", new Color(0.4f, 0.85f, 0.4f));

            vehiclePanel = Add(root, new VisualElement(), "panel", "vehicle");
            speedLabel = Add(vehiclePanel, new Label(), "label", "speed");
            fuelFill = NeedRow(vehiclePanel, "hud.fuel", new Color(0.95f, 0.8f, 0.3f));
            conditionFill = NeedRow(vehiclePanel, "hud.condition", new Color(0.6f, 0.75f, 0.85f));
            Ui.SetKeyHints(Add(vehiclePanel, new VisualElement(), "key-row"), Game.T("hud.exit_hint"));

            jobsPanel = Add(root, new VisualElement(), "jobs");

            Add(root, new VisualElement(), "crosshair");
            promptRow = Add(root, new VisualElement(), "prompt");
            toastLabel = Add(root, new Label(), "toast");
            nightLabel = Add(root, new Label(Game.T("hud.night")), "night");

            // Geldbörse unten rechts: der Geldschein zeigt den Kontostand
            var wallet = Add(root, new VisualElement(), "wallet");
            var note = Add(wallet, new VisualElement(), "note");
            var noteFrame = Add(note, new VisualElement(), "note-frame");
            Add(noteFrame, new Label(Game.T("currency")), "note-currency");
            moneyLabel = Add(noteFrame, new Label(), "note-value");
            var leather = Add(wallet, new VisualElement(), "leather");
            Add(leather, new VisualElement(), "leather-seam");

            BuildMenu(root);

            Game.Message += OnMessage;
            Game.PausedChanged += OnPausedChanged;
        }

        void OnDestroy()
        {
            if (Game == null) return;
            Game.Message -= OnMessage;
            Game.PausedChanged -= OnPausedChanged;
        }

        void BuildMenu(VisualElement root)
        {
            menuOverlay = Add(root, new VisualElement(), "menu-overlay");
            var menu = Add(menuOverlay, new VisualElement(), "menu");
            Add(menu, new Label(Game.T("menu.title")), "menu-title");
            Add(menu, new Button(() => Game.SetPaused(false)) { text = Game.T("menu.resume") });
            Add(menu, new Button(Game.SaveGame) { text = Game.T("menu.save") });
            Add(menu, new Button(() => { Game.LoadGame(); Game.SetPaused(false); }) { text = Game.T("menu.load") });
            Add(menu, new Label(Game.T("menu.new_game")), "label-small");
            var row = Add(menu, new VisualElement(), "menu-row");
            foreach (DifficultyLevel level in System.Enum.GetValues(typeof(DifficultyLevel)))
            {
                var l = level;
                Add(row, new Button(() => { Game.StartNewGame(l); Game.SetPaused(false); })
                    { text = Game.T("difficulty." + l.ToString().ToLowerInvariant()) });
            }
            Add(menu, new Button(Quit) { text = Game.T("menu.quit") });
            menuOverlay.style.display = DisplayStyle.None;
        }

        void Update()
        {
            var s = Game.Sim.State;
            dayLabel.text = Game.T("hud.day", s.Clock.Day);
            timeLabel.text = Format.TimeOfDay(s.Clock.MinuteOfDay);
            moneyLabel.text = Format.Money(s.Finance.BalanceCents);
            SetNeed(hungerFill, s.Needs.Hunger);
            SetNeed(thirstFill, s.Needs.Thirst);
            SetNeed(energyFill, s.Needs.Energy);

            var vehicle = VehicleController.Driven;
            vehiclePanel.style.display = vehicle != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (vehicle != null)
            {
                var v = Game.Sim.Vehicle(vehicle.VehicleId);
                speedLabel.text = Game.T("hud.speed", Mathf.RoundToInt(Mathf.Abs(vehicle.SpeedKmh)));
                SetNeed(fuelFill, v.FuelLiters / Game.Sim.Definition(v).TankLiters * 100.0);
                SetNeed(conditionFill, v.Condition * 100.0);
            }

            if (Time.unscaledTime >= nextJobsRefresh) { nextJobsRefresh = Time.unscaledTime + JobsRefreshSeconds; RefreshJobs(); }
            string prompt = interactor.Prompt ?? "";
            if (prompt != shownPrompt) Ui.SetKeyHints(promptRow, shownPrompt = prompt);
            nightLabel.style.display = Game.Sim.IsDayOver ? DisplayStyle.Flex : DisplayStyle.None;
            if (Time.unscaledTime > toastUntil) toastLabel.text = "";
        }

        /// <summary>Oben rechts: je Auftrag eine Karte mit Ziel, Entfernung und Restzeit, dazu die laufende Renovierung.</summary>
        void RefreshJobs()
        {
            var sim = Game.Sim;
            jobsPanel.Clear();
            if (sim.State.Jobs.Active.Count == 0)
                Ui.SetKeyHints(Add(jobsPanel, new VisualElement(), "job-card", "key-row"), Game.T("hud.phone_hint"));
            foreach (var job in sim.State.Jobs.Active)
            {
                var target = sim.NextLocation(job);
                var p = interactor.transform.position;
                float meters = Vector2.Distance(new Vector2(p.x, p.z), new Vector2((float)target.X, (float)target.Z));
                var card = Add(jobsPanel, new VisualElement(), "job-card");
                Add(card, new Label(job.AtPickup > 0
                    ? Game.T("hud.job_pickup_short", job.AtPickup)
                    : Game.T("hud.job_deliver_short", job.Delivered, job.ItemCount)), "job-step");
                Add(card, new Label(sim.LocationName(target.Id)), "label");
                var late = Add(card, new Label(Game.T("hud.job_target", Mathf.RoundToInt(meters), PhoneController.RemainingText(job))), "label-small");
                if (sim.IsLate(job)) late.AddToClassList("amount-out");
            }
            foreach (var p in sim.State.Properties)
            {
                if (!p.Owned || sim.IsPropertyFinished(p.Id)) continue;
                var card = Add(jobsPanel, new VisualElement(), "job-card");
                Add(card, new Label(Game.T("property." + p.Id)), "label");
                Ui.SetBar(Ui.AddBar(card, Game.T("work.cleaning"), new Color(0.3f, 0.6f, 0.95f)), sim.WorkProgress(p.Id, true) * 100, false);
                Ui.SetBar(Ui.AddBar(card, Game.T("work.renovating"), new Color(0.9f, 0.6f, 0.2f)), sim.WorkProgress(p.Id, false) * 100, false);
            }
        }

        void OnMessage(string text)
        {
            toastLabel.text = text;
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        void OnPausedChanged(bool paused) => menuOverlay.style.display = paused ? DisplayStyle.Flex : DisplayStyle.None;

        VisualElement NeedRow(VisualElement parent, string key, Color color) => Ui.AddBar(parent, Game.T(key), color);

        static void SetNeed(VisualElement fill, double value) => Ui.SetBar(fill, value);

        static T Add<T>(VisualElement parent, T child, params string[] classes) where T : VisualElement => Ui.Add(parent, child, classes);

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
