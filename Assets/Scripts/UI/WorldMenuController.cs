using System;
using System.Collections.Generic;
using Gruenderzeit.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>Zeigt das gerade offene WorldMenu in der Bildmitte. Die Spielzeit läuft weiter.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class WorldMenuController : MonoBehaviour
    {
        [SerializeField] StyleSheet styleSheet;

        VisualElement overlay, panel;
        Label info;
        readonly List<(Button button, Func<bool> enabled)> buttons = new List<(Button, Func<bool>)>();

        GameManager Game => GameManager.Instance;

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.StretchToParentSize();
            root.styleSheets.Add(styleSheet);
            root.pickingMode = PickingMode.Ignore;
            overlay = Ui.Add(root, new VisualElement(), "world-menu-overlay");
            panel = Ui.Add(overlay, new VisualElement(), "world-menu");
            Game.MenuChanged += Show;
            Show(Game.Menu);
        }

        void OnDestroy()
        {
            if (Game != null) Game.MenuChanged -= Show;
        }

        void Show(WorldMenu menu)
        {
            overlay.style.display = menu != null ? DisplayStyle.Flex : DisplayStyle.None;
            panel.Clear();
            buttons.Clear();
            if (menu == null) return;

            Ui.Add(panel, new Label(menu.Title), "menu-title");
            info = Ui.Add(panel, new Label(), "world-menu-info");
            for (int n = 0; n < menu.Options.Count; n++)
            {
                int index = n;
                var option = menu.Options[n];
                var button = Ui.AddButton(panel, "", () => menu.Choose(index), "world-menu-option");
                var texts = Ui.Add(button, new VisualElement(), "world-menu-texts");
                texts.pickingMode = PickingMode.Ignore;
                Ui.Add(texts, new Label(option.Text), "label").pickingMode = PickingMode.Ignore;
                if (!string.IsNullOrEmpty(option.Detail)) Ui.Add(texts, new Label(option.Detail), "label-small").pickingMode = PickingMode.Ignore;
                if (!string.IsNullOrEmpty(option.Price)) Ui.Add(button, new Label(option.Price), "world-menu-price").pickingMode = PickingMode.Ignore;
                buttons.Add((button, option.Enabled));
            }
            Ui.AddButton(panel, Game.T("menu.close"), Game.CloseMenu, "world-menu-close");
            Update();
        }

        void Update()
        {
            var menu = Game.Menu;
            if (menu == null || buttons.Count == 0) return;
            info.text = menu.Info();
            info.style.display = info.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (var (button, enabled) in buttons) button.SetEnabled(enabled());
        }
    }
}
