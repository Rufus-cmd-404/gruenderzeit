using System;
using System.Collections.Generic;

namespace Gruenderzeit.Gameplay
{
    /// <summary>Auswahlmenü an einem Ort der Welt (Kiosk, Tankstelle, Werkstatt, Verkaufsschild). Angezeigt von WorldMenuController.</summary>
    public sealed class WorldMenu
    {
        public sealed class Option
        {
            public string Text;
            /// <summary>Darf Symbole enthalten, z. B. ":food: +35".</summary>
            public string Detail;
            public string Price;
            public Func<bool> Enabled = () => true;
            public Action Run;
            public bool CloseAfter = true;
        }

        public string Title;
        /// <summary>Wird laufend neu gelesen, z. B. für den Tankinhalt.</summary>
        public Func<string> Info = () => "";
        public readonly List<Option> Options = new List<Option>();

        /// <summary>Führt eine Auswahl aus, wenn sie gerade erlaubt ist.</summary>
        public void Choose(int index)
        {
            var o = Options[index];
            if (!o.Enabled()) return;
            if (o.CloseAfter) GameManager.Instance.CloseMenu();
            o.Run();
        }
    }
}
