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
        const float LowNeedThreshold = 25f;
        const float ToastSeconds = 3f;

        [SerializeField] StyleSheet styleSheet;
        [SerializeField] Interactor interactor;

        Label dayLabel, timeLabel, moneyLabel, promptLabel, toastLabel, nightLabel;
        VisualElement hungerFill, thirstFill, energyFill, menuOverlay;
        float toastUntil;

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
            moneyLabel = Add(status, new Label(), "label");
            hungerFill = NeedRow(status, "hud.hunger", new Color(0.9f, 0.6f, 0.2f));
            thirstFill = NeedRow(status, "hud.thirst", new Color(0.3f, 0.6f, 0.95f));
            energyFill = NeedRow(status, "hud.energy", new Color(0.4f, 0.85f, 0.4f));

            Add(root, new VisualElement(), "crosshair");
            promptLabel = Add(root, new Label(), "prompt");
            toastLabel = Add(root, new Label(), "toast");
            nightLabel = Add(root, new Label(Game.T("hud.night")), "night");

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
            moneyLabel.text = Format.Money(s.Finance.BalanceCents) + " " + Game.T("currency");
            SetNeed(hungerFill, s.Needs.Hunger);
            SetNeed(thirstFill, s.Needs.Thirst);
            SetNeed(energyFill, s.Needs.Energy);

            promptLabel.text = interactor.Prompt ?? "";
            nightLabel.style.display = Game.Sim.IsDayOver ? DisplayStyle.Flex : DisplayStyle.None;
            if (Time.unscaledTime > toastUntil) toastLabel.text = "";
        }

        void OnMessage(string text)
        {
            toastLabel.text = text;
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        void OnPausedChanged(bool paused) => menuOverlay.style.display = paused ? DisplayStyle.Flex : DisplayStyle.None;

        VisualElement NeedRow(VisualElement parent, string key, Color color)
        {
            var row = Add(parent, new VisualElement(), "need-row");
            Add(row, new Label(Game.T(key)), "need-name");
            var bar = Add(row, new VisualElement(), "need-bar");
            var fill = Add(bar, new VisualElement(), "need-fill");
            fill.userData = color;
            return fill;
        }

        static void SetNeed(VisualElement fill, double value)
        {
            fill.style.width = Length.Percent((float)value);
            fill.style.backgroundColor = value < LowNeedThreshold ? new Color(0.82f, 0.24f, 0.2f) : (Color)fill.userData;
        }

        static T Add<T>(VisualElement parent, T child, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) child.AddToClassList(c);
            parent.Add(child);
            return child;
        }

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
