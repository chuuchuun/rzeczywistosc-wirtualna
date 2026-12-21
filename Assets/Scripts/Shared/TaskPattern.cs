#nullable enable
using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Glinianka.Shared
{
    /// <summary>
    /// Wzorzec zadania (Etap III, rysunek 5): wysokosc 24-28 cm, scianka 6-12 mm,
    /// min. symetria 85%, profil (float[]).
    /// </summary>
    public sealed class TaskPattern
    {
        public const float DefaultMinHeightCm = 24f;
        public const float DefaultMaxHeightCm = 28f;
        public const float DefaultMinWallMm = 6f;
        public const float DefaultMaxWallMm = 12f;
        public const float DefaultMinSymmetryPercent = 85f;

        [JsonProperty("id")] public string Id { get; set; } = "task-1";
        [JsonProperty("number")] public int Number { get; set; } = 1;
        [JsonProperty("name")] public string Name { get; set; } = "Wazon klasyczny";
        [JsonProperty("minHeightCm")] public float MinHeightCm { get; set; } = DefaultMinHeightCm;
        [JsonProperty("maxHeightCm")] public float MaxHeightCm { get; set; } = DefaultMaxHeightCm;
        [JsonProperty("minWallMm")] public float MinWallMm { get; set; } = DefaultMinWallMm;
        [JsonProperty("maxWallMm")] public float MaxWallMm { get; set; } = DefaultMaxWallMm;
        [JsonProperty("minSymmetryPercent")] public float MinSymmetryPercent { get; set; } = DefaultMinSymmetryPercent;
        [JsonProperty("profile")] public float[] Profile { get; set; } = Array.Empty<float>();

        /// <summary>Tryb swobodny: bez wymaganego wzoru (P13: 1 zdobienie, P19: >= 20 s).</summary>
        [JsonProperty("freeMode")] public bool FreeMode { get; set; }

        /// <summary>Liczba wymaganych zdobien w trybie wzoru (P13).</summary>
        [JsonProperty("requiredDecorations")] public int RequiredDecorations { get; set; } = 2;
    }

    /// <summary>Katalog 4 zadan sesji (Etap I/II: cztery zadania, briefing "Zadanie n/4").</summary>
    public sealed class TaskCatalog
    {
        public const int TaskCount = 4;
        private readonly List<TaskPattern> _patterns;

        public TaskCatalog(IEnumerable<TaskPattern> patterns)
        {
            _patterns = new List<TaskPattern>(patterns);
            if (_patterns.Count == 0) throw new ArgumentException("TaskCatalog requires at least one pattern");
        }

        public IReadOnlyList<TaskPattern> Patterns => _patterns;

        /// <summary>Zwraca wzorzec dla numeru zadania 1..4 (poza zakresem - modulo).</summary>
        public TaskPattern Get(int taskIndex)
        {
            int idx = ((taskIndex - 1) % _patterns.Count + _patterns.Count) % _patterns.Count;
            return _patterns[idx];
        }

        public static TaskCatalog FromJson(string json)
        {
            var list = JsonConvert.DeserializeObject<List<TaskPattern>>(json);
            if (list == null || list.Count == 0) throw new FormatException("patterns.json is empty or invalid");
            return new TaskCatalog(list);
        }

        public static TaskCatalog Default()
        {
            return new TaskCatalog(new[]
            {
                new TaskPattern { Id = "task-1", Number = 1, Name = "Wazon klasyczny", Profile = new[] { 0.55f, 0.70f, 0.85f, 1.00f, 0.92f, 0.70f }, RequiredDecorations = 2 },
                new TaskPattern { Id = "task-2", Number = 2, Name = "Wazon z uchwytami", Profile = new[] { 0.50f, 0.62f, 0.80f, 0.96f, 0.90f, 0.66f }, RequiredDecorations = 3 },
                new TaskPattern { Id = "task-3", Number = 3, Name = "Wazon smukly", Profile = new[] { 0.46f, 0.54f, 0.64f, 0.78f, 0.92f, 0.60f }, RequiredDecorations = 2 },
                new TaskPattern { Id = "task-4", Number = 4, Name = "Tryb swobodny", Profile = new[] { 0.55f, 0.70f, 0.85f, 1.00f, 0.90f, 0.70f }, FreeMode = true, RequiredDecorations = 1 }
            });
        }
    }
}
