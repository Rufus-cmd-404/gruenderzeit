using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace Gruenderzeit.Simulation
{
    /// <summary>Einheitliche JSON-Einstellungen: camelCase, Enums als String.</summary>
    public static class JsonConfig
    {
        static readonly DefaultContractResolver Resolver = new DefaultContractResolver
        {
            NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false }
        };

        /// <summary>Für Inhaltsdaten: unbekannte Felder sind ein Fehler (fängt Tippfehler).</summary>
        public static readonly JsonSerializerSettings DataSettings = Create(MissingMemberHandling.Error);

        /// <summary>Für Spielstände: tolerant, damit ältere Stände ladbar bleiben.</summary>
        public static readonly JsonSerializerSettings SaveSettings = Create(MissingMemberHandling.Ignore);

        static JsonSerializerSettings Create(MissingMemberHandling missing)
        {
            var settings = new JsonSerializerSettings
            {
                ContractResolver = Resolver,
                MissingMemberHandling = missing,
                Formatting = Formatting.Indented,
                ObjectCreationHandling = ObjectCreationHandling.Replace,
            };
            settings.Converters.Add(new StringEnumConverter(new CamelCaseNamingStrategy()));
            return settings;
        }
    }
}
