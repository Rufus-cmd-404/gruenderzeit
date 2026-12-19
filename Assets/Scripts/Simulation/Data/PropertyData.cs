using System.Collections.Generic;

namespace Gruenderzeit.Simulation
{
    /// <summary>Eine Arbeitsart in einem Gebäude, z. B. Flecken wischen. Jede hat Count einzelne Stellen.</summary>
    public sealed class WorkDefinition
    {
        public string Kind { get; set; }
        /// <summary>true = Putzen (später auslagerbar), false = Renovieren.</summary>
        public bool Cleaning { get; set; }
        public int Count { get; set; }
        /// <summary>Arbeitszeit je Stelle in Echtsekunden.</summary>
        public double Seconds { get; set; }
        /// <summary>Nötiges Werkzeug in der Hand, null = bloße Hände.</summary>
        public string ToolId { get; set; }
        /// <summary>Material je Stelle, wird beim Anfangen bezahlt.</summary>
        public long MaterialCents { get; set; }
        /// <summary>Energieverbrauch je Stelle.</summary>
        public double Energy { get; set; }
        /// <summary>Arbeitsarten, die vorher komplett fertig sein müssen.</summary>
        public List<string> Requires { get; set; } = new List<string>();
    }

    /// <summary>Kaufbares Gebäude (Assets/Data/properties.json).</summary>
    public sealed class PropertyDefinition
    {
        public string Id { get; set; }
        public long PriceCents { get; set; }
        public double X { get; set; }
        public double Z { get; set; }
        public List<WorkDefinition> Work { get; set; } = new List<WorkDefinition>();

        public WorkDefinition FindWork(string kind) => Work.Find(w => w.Kind == kind);
    }

    public sealed class PropertyCatalog
    {
        public int SchemaVersion { get; set; }
        public List<PropertyDefinition> Properties { get; set; } = new List<PropertyDefinition>();

        public PropertyDefinition Find(string id) => Properties.Find(p => p.Id == id);
    }
}
