#nullable enable
using System;
using System.Collections.Generic;
using Glinianka.Shared.Contracts;
using Newtonsoft.Json.Linq;

namespace Glinianka.Link
{
    /// <summary>
    /// Modul Link: LocalizationService. Teksty w JSON (PL, opcjonalnie EN); napisy i lektor.
    /// + Get(key): tekst dla aktywnego jezyka (albo sam klucz, gdy brak tlumaczenia).
    /// </summary>
    public sealed class LocalizationService : ILocalization
    {
        private readonly Dictionary<string, string> _strings = new Dictionary<string, string>(StringComparer.Ordinal);

        public string Language { get; private set; } = "pl";
        public int Count => _strings.Count;

        /// <summary>Wczytuje slownik z JSON: { "pl": { "klucz": "tekst", ... }, "en": { ... } }.</summary>
        public void LoadFromJson(string json, string language = "pl")
        {
            if (string.IsNullOrWhiteSpace(json)) throw new FormatException("localization json is empty");
            JObject root = JObject.Parse(json);
            if (!(root[language] is JObject lang))
                throw new FormatException("localization json has no language '" + language + "'");
            _strings.Clear();
            foreach (var property in lang.Properties())
            {
                _strings[property.Name] = property.Value.ToString();
            }
            Language = language;
        }

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return "";
            return _strings.TryGetValue(key, out string? value) ? value : key;
        }

        public bool Has(string key) => _strings.ContainsKey(key);

        public static LocalizationService FromJson(string json, string language = "pl")
        {
            var service = new LocalizationService();
            service.LoadFromJson(json, language);
            return service;
        }
    }
}
