using Gruenderzeit.Gameplay;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>Große Karte (M). Klick setzt das Ziel, Klick auf das eigene Ziel löscht es. Die Spielzeit läuft weiter.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MapController : MonoBehaviour
    {
        const float SameTargetMeters = 10f;

        [SerializeField] StyleSheet styleSheet;

        VisualElement overlay;
        MapView map;
        Label info;
        string hovered;

        GameManager Game => GameManager.Instance;
        Navigator Nav => Navigator.Instance;

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.Clear();
            root.StretchToParentSize();
            root.styleSheets.Add(styleSheet);
            root.pickingMode = PickingMode.Ignore;
            overlay = Ui.Add(root, new VisualElement(), "overlay", "overlay-dark");
            var panel = Ui.Add(overlay, new VisualElement(), "map-panel");
            var header = Ui.Add(panel, new VisualElement(), "dialog-header");
            info = Ui.Add(header, new Label(), "title");
            Ui.AddIconButton(header, "close", () => Game.SetMapOpen(false));
            map = Ui.Add(panel, new MapView(Pick, name => hovered = name), "map-big");
            Game.MapChanged += OnMapChanged;
            OnMapChanged(Game.MapOpen);
        }

        void OnDestroy()
        {
            if (Game != null) Game.MapChanged -= OnMapChanged;
        }

        void OnMapChanged(bool open)
        {
            overlay.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            hovered = null;
        }

        public void Pick(Vector2 position)
        {
            if (Nav.Manual && Vector2.Distance(position, Nav.Target) < SameTargetMeters) Nav.ClearTarget();
            else Nav.SetTarget(position);
        }

        void Update()
        {
            if (!Game.MapOpen) return;
            var bounds = WorldMap.Instance.Bounds;
            var size = map.contentRect.size;
            if (!(size.x > 0f)) return;
            map.Show(bounds.center, Mathf.Min(size.x / bounds.width, size.y / bounds.height), 0f);
            info.text = !string.IsNullOrEmpty(hovered) ? hovered
                : Nav.HasTarget ? Game.T("unit.meters", Mathf.RoundToInt(Nav.Distance)) : Game.T("map.title");
        }
    }
}
