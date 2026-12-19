using System;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>Gemeinsame Bausteine für HUD, Handy und Menüs.</summary>
    public static class Ui
    {
        const float LowThreshold = 25f;
        static readonly Color LowColor = new Color(0.82f, 0.24f, 0.2f);
        static readonly Regex KeyPattern = new Regex(@"\[([^\]]+)\]");

        public static T Add<T>(VisualElement parent, T child, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) child.AddToClassList(c);
            parent.Add(child);
            return child;
        }

        /// <summary>Knopf ohne Tastaturfokus: Leertaste und WASD gehören der Spielfigur.</summary>
        public static Button AddButton(VisualElement parent, string text, Action click, params string[] classes) =>
            Add(parent, new Button(click) { text = text, focusable = false }, classes);

        /// <summary>Zeigt "[E] Schlafen" als Tastensymbol mit Text. Texte ohne Klammern bleiben einfacher Text.</summary>
        public static void SetKeyHints(VisualElement parent, string text)
        {
            parent.Clear();
            if (string.IsNullOrEmpty(text)) return;
            int pos = 0;
            foreach (Match m in KeyPattern.Matches(text))
            {
                AddHintText(parent, text.Substring(pos, m.Index - pos));
                Add(parent, new Label(m.Groups[1].Value), "key");
                pos = m.Index + m.Length;
            }
            AddHintText(parent, text.Substring(pos));
        }

        static void AddHintText(VisualElement parent, string text)
        {
            text = text.Trim();
            if (text.Length > 0) Add(parent, new Label(text), "key-text");
        }

        /// <summary>Beschrifteter Balken. Rückgabe: die Füllung für SetBar.</summary>
        public static VisualElement AddBar(VisualElement parent, string name, Color color)
        {
            var row = Add(parent, new VisualElement(), "need-row");
            Add(row, new Label(name), "need-name");
            var bar = Add(row, new VisualElement(), "need-bar");
            var fill = Add(bar, new VisualElement(), "need-fill");
            fill.userData = color;
            return fill;
        }

        /// <summary>Füllstand in Prozent. warnLow: unter 25 % rot.</summary>
        public static void SetBar(VisualElement fill, double percent, bool warnLow = true)
        {
            fill.style.width = Length.Percent(Mathf.Clamp((float)percent, 0f, 100f));
            fill.style.backgroundColor = warnLow && percent < LowThreshold ? LowColor : (Color)fill.userData;
        }
    }
}
