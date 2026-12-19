using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>
    /// Liniensymbol, selbst gezeichnet auf einem Raster von 24 x 24. Farbe = Textfarbe, Größe = Elementgröße.
    /// Befehle: M x y (ansetzen), L x y (Linie), C x1 y1 x2 y2 x y (Kurve), Z (schließen), O x y r (Kreis).
    /// </summary>
    public sealed class Icon : VisualElement
    {
        const float Grid = 24f;

        static readonly Dictionary<string, string> Shapes = new Dictionary<string, string>
        {
            ["food"] = "M 7 3 L 7 21 M 4 3 L 4 8 C 4 10.5 10 10.5 10 8 L 10 3 M 17 21 L 17 3 C 14 5 13.5 9 14 13 L 17 13",
            ["water"] = "M 12 3 C 8 8 5.5 11 5.5 14.5 C 5.5 18.5 8.5 21 12 21 C 15.5 21 18.5 18.5 18.5 14.5 C 18.5 11 16 8 12 3 Z",
            ["energy"] = "M 13 2 L 5 13.5 L 11 13.5 L 10 22 L 19 10 L 13 10 Z",
            ["jobs"] = "M 12 2.5 L 20.5 7 L 20.5 17 L 12 21.5 L 3.5 17 L 3.5 7 Z M 3.5 7 L 12 11.5 L 20.5 7 M 12 11.5 L 12 21.5",
            ["bank"] = "M 3 6 L 21 6 L 21 18 L 3 18 Z M 3 10 L 21 10 M 6 14.5 L 10 14.5",
            ["vehicle"] = "M 4.5 17 L 2 17 L 2 6 L 14 6 L 14 17 M 14 9 L 18.5 9 L 22 13 L 22 17 L 20 17 M 15 17 L 9.5 17 O 7 17.5 2.2 O 17.5 17.5 2.2",
            ["property"] = "M 3 11 L 12 3.5 L 21 11 M 5.5 9 L 5.5 20.5 L 18.5 20.5 L 18.5 9 M 10 20.5 L 10 14 L 14 14 L 14 20.5",
            ["fuel"] = "M 4 21 L 4 4 L 13 4 L 13 21 M 2.5 21 L 14.5 21 M 6.5 7 L 10.5 7 L 10.5 11 L 6.5 11 Z M 13 12 L 16 12 L 16 17 C 16 19 19.5 19 19.5 17 L 19.5 8.5 L 16.5 5.5",
            ["wrench"] = "M 20 6.5 L 16.8 9.7 L 14.3 7.2 L 17.5 4 C 14.5 2.8 11 5 11.3 8.8 L 3.5 16.6 C 2.3 17.8 2.3 19.5 3.5 20.5 C 4.5 21.7 6.2 21.7 7.4 20.5 L 15.2 12.7 C 19 13 21.2 9.5 20 6.5 Z",
            ["clock"] = "O 12 12 9 M 12 7 L 12 12 L 15.5 14",
            ["pickup"] = "M 12 15 L 12 4 M 7.5 8.5 L 12 4 L 16.5 8.5 M 4 15 L 4 20 L 20 20 L 20 15",
            ["deliver"] = "M 12 21.5 C 7 16 5 13 5 9.8 C 5 6 8 3 12 3 C 16 3 19 6 19 9.8 C 19 13 17 16 12 21.5 Z O 12 10 2.5",
            ["cleaning"] = "M 20 3 L 12.5 10.5 M 9 9 L 15 15 M 9 9 C 8 13 5.5 15.5 3 16.5 L 7.5 21 C 8.5 18.5 11 16 15 15",
            ["renovating"] = "M 4 4 L 17 4 L 17 9 L 4 9 Z M 17 6.5 L 20.5 6.5 L 20.5 12.5 L 11 12.5 L 11 15 M 9.5 15 L 12.5 15 L 12.5 21.5 L 9.5 21.5 Z",
            ["road"] = "M 8 3 L 4 21 M 16 3 L 20 21 M 12 4 L 12 7 M 12 11 L 12 14 M 12 18 L 12 21",
            ["star"] = "M 12 3 L 14.7 9 L 21 9.6 L 16.2 13.9 L 17.7 20.3 L 12 16.9 L 6.3 20.3 L 7.8 13.9 L 3 9.6 L 9.3 9 Z",
            ["moon"] = "M 20 14.5 C 13 17 7 11 9.5 4 C 5.5 5.5 3 9 3.5 13 C 4 17.5 8 21 12.5 20.5 C 16 20.2 19 18 20 14.5 Z",
            ["map"] = "M 3 6 L 9 3.5 L 15 6 L 21 3.5 L 21 18 L 15 20.5 L 9 18 L 3 20.5 Z M 9 3.5 L 9 18 M 15 6 L 15 20.5",
            ["flag"] = "M 6 21 L 6 4 L 18 8 L 6 12",
            ["back"] = "M 15 5 L 8 12 L 15 19",
            ["close"] = "M 6 6 L 18 18 M 18 6 L 6 18",
        };

        static readonly Dictionary<string, (char op, float[] v)[]> Parsed = new Dictionary<string, (char, float[])[]>();

        readonly (char op, float[] v)[] commands;

        public static bool Exists(string name) => Shapes.ContainsKey(name);
        public static IEnumerable<string> Names => Shapes.Keys;

        public Icon(string name)
        {
            commands = Parse(name);
            pickingMode = PickingMode.Ignore;
            AddToClassList("icon");
            generateVisualContent += Draw;
        }

        static (char, float[])[] Parse(string name)
        {
            if (Parsed.TryGetValue(name, out var done)) return done;
            var parts = Shapes[name].Split(' ');
            var list = new List<(char, float[])>();
            for (int i = 0; i < parts.Length;)
            {
                char op = parts[i++][0];
                var values = new float[op == 'C' ? 6 : op == 'O' ? 3 : op == 'Z' ? 0 : 2];
                for (int k = 0; k < values.Length; k++) values[k] = float.Parse(parts[i++], CultureInfo.InvariantCulture);
                list.Add((op, values));
            }
            return Parsed[name] = list.ToArray();
        }

        void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            float scale = Mathf.Min(rect.width, rect.height) / Grid;
            if (!(scale > 0f)) return;
            Vector2 origin = rect.center - Vector2.one * Grid * 0.5f * scale;
            Vector2 P(float x, float y) => origin + new Vector2(x, y) * scale;

            var p = context.painter2D;
            p.strokeColor = resolvedStyle.color;
            p.lineWidth = 2f * scale;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.BeginPath();
            foreach (var (op, v) in commands)
                switch (op)
                {
                    case 'M': p.MoveTo(P(v[0], v[1])); break;
                    case 'L': p.LineTo(P(v[0], v[1])); break;
                    case 'C': p.BezierCurveTo(P(v[0], v[1]), P(v[2], v[3]), P(v[4], v[5])); break;
                    case 'Z': p.ClosePath(); break;
                    case 'O':
                        p.MoveTo(P(v[0] + v[2], v[1]));
                        p.Arc(P(v[0], v[1]), v[2] * scale, 0f, 360f);
                        break;
                }
            p.Stroke();
        }
    }

    /// <summary>Runde Anzeige mit Symbol in der Mitte. Unter 25 % wird sie rot.</summary>
    public sealed class Gauge : VisualElement
    {
        const float Thickness = 5f;
        static readonly Color Track = new Color(0f, 0f, 0f, 0.45f);

        readonly Color color;
        float value = -1f;

        public Gauge(string icon, Color color)
        {
            this.color = color;
            pickingMode = PickingMode.Ignore;
            AddToClassList("gauge");
            Add(new Icon(icon));
            generateVisualContent += Draw;
        }

        /// <summary>Füllstand 0–100.</summary>
        public void Set(double percent)
        {
            float v = Mathf.Round(Mathf.Clamp((float)percent, 0f, 100f) * 2f) / 200f;
            if (Mathf.Approximately(v, value)) return;
            value = v;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var rect = contentRect;
            float radius = Mathf.Min(rect.width, rect.height) * 0.5f - Thickness * 0.5f;
            if (!(radius > 0f)) return;
            var p = context.painter2D;
            p.fillColor = Track;
            p.BeginPath();
            p.Arc(rect.center, radius + Thickness * 0.5f, 0f, 360f);
            p.Fill();
            if (value <= 0f) return;
            p.strokeColor = value < Ui.LowThreshold / 100f ? Ui.LowColor : color;
            p.lineWidth = Thickness;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(rect.center, radius, -90f, -90f + 360f * Mathf.Min(value, 0.9999f));
            p.Stroke();
        }
    }
}
