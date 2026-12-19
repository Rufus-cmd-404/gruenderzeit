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

        VisualElement overlay, panel, info;
        string shownInfo;
        readonly List<(Button button, Func<bool> enabled)> buttons = new List<(Button, Func<bool>)>();

        GameManager Game => GameManager.Instance;

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.StretchToParentSize();
            root.styleSheets.Add(styleSheet);
            root.pickingMode = PickingMode.Ignore;
            overlay = Ui.Add(root, new VisualElement(), "overlay");
            panel = Ui.Add(overlay, new VisualElement(), "dialog");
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
            shownInfo = null;
            if (menu == null) return;

            var header = Ui.Add(panel, new VisualElement(), "dialog-header");
            Ui.Add(header, new Label(menu.Title), "title");
            Ui.AddIconButton(header, "close", Game.CloseMenu);
            info = Ui.Add(panel, new VisualElement(), "rich", "dialog-info");
            for (int n = 0; n < menu.Options.Count; n++)
            {
                int index = n;
                var option = menu.Options[n];
                var button = Ui.AddButton(panel, "", () => menu.Choose(index), "option");
                Ui.Add(button, new Label(option.Text), "option-name").pickingMode = PickingMode.Ignore;
                var detail = Ui.Add(button, new VisualElement(), "rich", "option-detail");
                detail.pickingMode = PickingMode.Ignore;
                Ui.SetRich(detail, option.Detail);
                Ui.Add(button, new Label(option.Price), "option-price").pickingMode = PickingMode.Ignore;
                buttons.Add((button, option.Enabled));
            }
            Update();
        }

        void Update()
        {
            var menu = Game.Menu;
            if (menu == null || buttons.Count == 0) return;
            string text = menu.Info();
            if (text != shownInfo)
            {
                Ui.SetRich(info, shownInfo = text);
                info.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            foreach (var (button, enabled) in buttons) button.SetEnabled(enabled());
        }
    }
}
