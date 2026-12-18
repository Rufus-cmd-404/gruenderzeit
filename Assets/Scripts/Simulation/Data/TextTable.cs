using System.Collections.Generic;
using System.Globalization;

namespace Gruenderzeit.Simulation
{
    /// <summary>Spieltexte aus Assets/Data/texts/de.json. Fehlende Schlüssel werden sichtbar als [key] angezeigt.</summary>
    public sealed class TextTable
    {
        public int SchemaVersion { get; set; }
        public Dictionary<string, string> Entries { get; set; } = new Dictionary<string, string>();

        public bool Has(string key) => Entries.ContainsKey(key);

        public string Get(string key, params object[] args)
        {
            if (!Entries.TryGetValue(key, out var text)) return "[" + key + "]";
            return args == null || args.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, args);
        }
    }

    public static class Format
    {
        /// <summary>Cent-Betrag als "1.234,56" (ohne Währung).</summary>
        public static string Money(long cents)
        {
            bool negative = cents < 0;
            ulong abs = negative ? (ulong)(-(cents + 1)) + 1 : (ulong)cents;
            ulong whole = abs / 100, frac = abs % 100;
            string digits = whole.ToString(CultureInfo.InvariantCulture);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0) sb.Append('.');
                sb.Append(digits[i]);
            }
            sb.Append(',').Append(frac.ToString("00", CultureInfo.InvariantCulture));
            return (negative ? "-" : "") + sb;
        }

        /// <summary>Minute des Tages als "HH:MM".</summary>
        public static string TimeOfDay(double minuteOfDay)
        {
            int m = (int)minuteOfDay;
            return (m / 60 % 24).ToString("00", CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
