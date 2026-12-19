using System;
using System.Collections.Generic;
using Gruenderzeit.Gameplay;
using Gruenderzeit.Simulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>Gezeichnete Karte mit Straßen, Häusern, Route, Markierungen und Spielerpfeil. Für Minimap und große Karte.</summary>
    public sealed class MapView : VisualElement
    {
        static readonly Color Street = new Color(0.46f, 0.49f, 0.55f), House = new Color(0.22f, 0.245f, 0.29f), Park = new Color(0.17f, 0.29f, 0.2f), Field = new Color(0.36f, 0.32f, 0.19f);
        static readonly Color RouteColor = new Color(0.96f, 0.72f, 0.26f), Arrow = Color.white;
        const float StreetMeters = 8f, MinStreetPixels = 3f;

        sealed class Marker
        {
            public VisualElement Element;
            public Vector2 Position;
            public bool KeepVisible;
        }

        readonly VisualElement canvas, layer;
        readonly List<Marker> markers = new List<Marker>();
        readonly Action<Vector2> onPick;
        readonly Action<string> onHover;
        int shownVersion = -1;
        Vector2 center;
        float scale = 1f, sin, cos = 1f;

        Navigator Nav => Navigator.Instance;
        GameManager Game => GameManager.Instance;

        /// <summary>onPick: Klick auf Karte oder Markierung (null = nur Anzeige). onHover: Name unter der Maus oder null.</summary>
        public MapView(Action<Vector2> onPick = null, Action<string> onHover = null)
        {
            this.onPick = onPick;
            this.onHover = onHover;
            AddToClassList("map");
            canvas = Ui.Add(this, new VisualElement(), "map-layer");
            layer = Ui.Add(this, new VisualElement(), "map-layer");
            canvas.pickingMode = layer.pickingMode = PickingMode.Ignore;
            canvas.generateVisualContent += Draw;
            if (onPick == null) pickingMode = PickingMode.Ignore;
            else RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button == 0) onPick(ToWorld(this.WorldToLocal(e.position)));
            });
        }

        /// <summary>Ausschnitt setzen und neu zeichnen. heading: Richtung, die oben liegt.</summary>
        public void Show(Vector2 middle, float pixelsPerMeter, float heading)
        {
            center = middle;
            scale = pixelsPerMeter;
            sin = Mathf.Sin(heading * Mathf.Deg2Rad);
            cos = Mathf.Cos(heading * Mathf.Deg2Rad);
            if (shownVersion != Nav.Version) BuildMarkers();
            var size = contentRect.size;
            if (!(size.x > 0f)) return;
            foreach (var m in markers)
            {
                Vector2 p = ToLocal(m.Position);
                Vector2 offset = p - size / 2f;
                float limit = Mathf.Min(size.x, size.y) / 2f - 16f;
                bool outside = offset.magnitude > limit && onPick == null;
                if (outside && m.KeepVisible) p = size / 2f + offset.normalized * limit;
                m.Element.style.display = outside && !m.KeepVisible ? DisplayStyle.None : DisplayStyle.Flex;
                m.Element.style.left = p.x;
                m.Element.style.top = p.y;
            }
            canvas.MarkDirtyRepaint();
        }

        public Vector2 ToLocal(Vector2 world)
        {
            Vector2 d = world - center;
            return contentRect.size / 2f + new Vector2(d.x * cos - d.y * sin, -(d.x * sin + d.y * cos)) * scale;
        }

        Vector2 ToWorld(Vector2 local)
        {
            Vector2 d = (local - contentRect.size / 2f) / scale;
            return center + new Vector2(d.x * cos - d.y * sin, -d.x * sin - d.y * cos);
        }

        // ---------- Markierungen ----------

        void BuildMarkers()
        {
            shownVersion = Nav.Version;
            layer.Clear();
            markers.Clear();
            foreach (var place in WorldMap.Instance.Places) AddMarker(place.icon, place.position, Game.T(place.textKey), "marker-place", false);
            var sim = Game.Sim;
            var seen = new HashSet<string>();
            foreach (var job in sim.State.Jobs.Active)
            {
                var l = sim.NextLocation(job);
                if (!seen.Add(l.Id)) continue;
                var p = Navigator.PositionOf(l);
                AddMarker(job.AtPickup > 0 ? "pickup" : "deliver", p, sim.LocationName(l.Id), "marker-job", Nav.HasTarget && Nav.Target == p);
            }
            if (Nav.Manual && !markers.Exists(m => m.Position == Nav.Target)) AddMarker("flag", Nav.Target, "", "marker-flag", true);
        }

        void AddMarker(string icon, Vector2 position, string name, string style, bool keepVisible)
        {
            var e = Ui.Add(layer, new VisualElement(), "marker", style);
            e.Add(new Icon(icon));
            markers.Add(new Marker { Element = e, Position = position, KeepVisible = keepVisible });
            if (onPick == null) { e.pickingMode = PickingMode.Ignore; return; }
            e.RegisterCallback<PointerDownEvent>(ev =>
            {
                ev.StopPropagation();
                if (ev.button == 0) onPick(position);
            });
            e.RegisterCallback<PointerEnterEvent>(_ => onHover?.Invoke(name));
            e.RegisterCallback<PointerLeaveEvent>(_ => onHover?.Invoke(null));
        }

        // ---------- Zeichnen ----------

        void Draw(MeshGenerationContext context)
        {
            if (Nav == null || WorldMap.Instance == null) return;
            var p = context.painter2D;
            float reach = contentRect.size.magnitude / 2f / scale;

            Fill(p, WorldMap.Instance.Fields, Field, reach);
            Fill(p, WorldMap.Instance.Parks, Park, reach);
            Fill(p, WorldMap.Instance.Buildings, House, reach);

            var roads = Game.Data.Roads;
            p.strokeColor = Street;
            p.lineWidth = Mathf.Max(MinStreetPixels, StreetMeters * scale);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            foreach (var s in roads.Segments)
            {
                Vector2 a = ToVector(roads.Nodes[s.A]), b = ToVector(roads.Nodes[s.B]);
                if (Distance(center, a, b) > reach + StreetMeters) continue;
                p.BeginPath();
                p.MoveTo(ToLocal(a));
                p.LineTo(ToLocal(b));
                p.Stroke();
            }

            if (Nav.HasTarget && Nav.Route.Count > 1)
            {
                p.strokeColor = RouteColor;
                p.lineWidth = Mathf.Max(4f, 5f * scale);
                p.BeginPath();
                p.MoveTo(ToLocal(Nav.Position));
                for (int i = 1; i < Nav.Route.Count; i++)
                    if (Vector2.Distance(Nav.Route[i], Nav.Route[i - 1]) > 0.5f) p.LineTo(ToLocal(Nav.Route[i]));
                p.Stroke();
            }

            // Pfeil zeigt in Blickrichtung
            float h = Nav.Heading * Mathf.Deg2Rad;
            Vector2 world = new Vector2(Mathf.Sin(h), Mathf.Cos(h));
            Vector2 up = new Vector2(world.x * cos - world.y * sin, -(world.x * sin + world.y * cos)), right = new Vector2(-up.y, up.x);
            Vector2 at = ToLocal(Nav.Position);
            p.fillColor = Arrow;
            p.strokeColor = new Color(0f, 0f, 0f, 0.7f);
            p.lineWidth = 2f;
            p.BeginPath();
            p.MoveTo(at + up * 12f);
            p.LineTo(at + right * 8f - up * 9f);
            p.LineTo(at - up * 5f);
            p.LineTo(at - right * 8f - up * 9f);
            p.ClosePath();
            p.Fill();
            p.Stroke();
        }

        void Fill(Painter2D p, WorldMap.Area[] areas, Color color, float reach)
        {
            p.fillColor = color;
            foreach (var area in areas)
            {
                if (Vector2.Distance(area.center, center) > reach + area.half.magnitude) continue;
                p.BeginPath();
                p.MoveTo(ToLocal(area.Corner(0)));
                for (int i = 1; i < 4; i++) p.LineTo(ToLocal(area.Corner(i)));
                p.ClosePath();
                p.Fill();
            }
        }

        static Vector2 ToVector(MapPoint m) => new Vector2((float)m.X, (float)m.Z);

        static float Distance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            return Vector2.Distance(p, a + d * Mathf.Clamp01(Vector2.Dot(p - a, d) / d.sqrMagnitude));
        }
    }
}
