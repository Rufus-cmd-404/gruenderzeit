using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

namespace Gruenderzeit.UI
{
    /// <summary>Gemeinsame Bausteine für HUD, Handy und Menüs. Regel: Symbol oder Zahl vor Text.</summary>
    public static class Ui
    {
        public const float LowThreshold = 25f;
        public static readonly Color LowColor = new Color(0.9f, 0.3f, 0.25f);
        public static readonly Color Food = new Color(0.96f, 0.65f, 0.26f);
        public static readonly Color Water = new Color(0.36f, 0.68f, 0.96f);
        public static readonly Color Energy = new Color(0.48f, 0.84f, 0.47f);
        public static readonly Color Fuel = new Color(0.96f, 0.8f, 0.36f);
        public static readonly Color Condition = new Color(0.64f, 0.78f, 0.88f);

        /// <summary>[E] = Taste, :food: = Symbol.</summary>
        static readonly Regex TokenPattern = new Regex(@"\[([^\]]+)\]|:([a-z]+):");

        public static T Add<T>(VisualElement parent, T child, params string[] classes) where T : VisualElement
        {
            foreach (var c in classes) child.AddToClassList(c);
            parent.Add(child);
            return child;
        }

        /// <summary>Knopf ohne Tastaturfokus: Leertaste und WASD gehören der Spielfigur.</summary>
        public static Button AddButton(VisualElement parent, string text, Action click, params string[] classes) =>
            Add(Add(parent, new Button(click) { text = text, focusable = false }, "btn"), classes);

        static Button Add(Button button, string[] classes)
        {
            foreach (var c in classes) button.AddToClassList(c);
            return button;
        }

        public static Button AddIconButton(VisualElement parent, string icon, Action click, params string[] classes)
        {
            var button = AddButton(parent, "", click, classes);
            button.AddToClassList("btn-icon");
            button.Add(new Icon(icon));
            return button;
        }

        /// <summary>Text mit Tasten und Symbolen, z. B. "[E] Schlafen" oder ":food: +35".</summary>
        public static void SetRich(VisualElement parent, string text)
        {
            parent.Clear();
            if (string.IsNullOrEmpty(text)) return;
            int pos = 0;
            foreach (Match m in TokenPattern.Matches(text))
            {
                if (m.Groups[2].Success && !Icon.Exists(m.Groups[2].Value)) continue;
                AddText(parent, text.Substring(pos, m.Index - pos));
                if (m.Groups[1].Success) Add(parent, new Label(m.Groups[1].Value), "key");
                else Add(parent, new Icon(m.Groups[2].Value), "icon-inline");
                pos = m.Index + m.Length;
            }
            AddText(parent, text.Substring(pos));
        }

        static void AddText(VisualElement parent, string text)
        {
            text = text.Trim();
            if (text.Length > 0) Add(parent, new Label(text), "rich-text");
        }

        /// <summary>Symbol mit kurzem Wert, z. B. Uhr und "02:34".</summary>
        public static Label AddChip(VisualElement parent, string icon, string text = "")
        {
            var chip = Add(parent, new VisualElement(), "chip");
            chip.pickingMode = PickingMode.Ignore;
            chip.Add(new Icon(icon));
            return Add(chip, new Label(text), "chip-text");
        }

        /// <summary>Balken mit Symbol davor. Rückgabe: die Füllung für SetBar.</summary>
        public static VisualElement AddBar(VisualElement parent, string icon, Color color)
        {
            var row = Add(parent, new VisualElement(), "bar-row");
            row.Add(new Icon(icon));
            var bar = Add(row, new VisualElement(), "bar");
            var fill = Add(bar, new VisualElement(), "bar-fill");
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

    /// <summary>Merkt sich, wie oft ein Bedienhinweis schon zu sehen war. Bekanntes wird nicht mehr angezeigt.</summary>
    public static class Hints
    {
        const int MaxShown = 5;
        static readonly Dictionary<string, int> Session = new Dictionary<string, int>();

        /// <summary>Beim Auftauchen eines Hinweises aufrufen. false = der Spieler kennt ihn.</summary>
        public static bool ShouldShow(string id)
        {
            int count = Session.TryGetValue(id, out int c) ? c : Load(id);
            if (count >= MaxShown) return false;
            Session[id] = count + 1;
            Save(id, count + 1);
            return true;
        }

#if UNITY_EDITOR
        // Tests und Editor-Läufe sollen den Spieler nichts "lernen" lassen
        static int Load(string id) => 0;
        static void Save(string id, int count) { }
#else
        static int Load(string id) => PlayerPrefs.GetInt("hint." + id, 0);
        static void Save(string id, int count) => PlayerPrefs.SetInt("hint." + id, count);
#endif
    }
}
