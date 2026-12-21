#nullable enable
using System;
using Newtonsoft.Json;

namespace Glinianka.Shared
{
    /// <summary>Typy narzedzi (Etap III, modul Craft: narzedzia formujace i malarskie).</summary>
    public enum ToolType
    {
        Petla = 0,     // LoopTool - formowanie
        Rylec = 1,     // StylusTool - formowanie
        Gladzik = 2,   // SmootherTool - formowanie
        Waleczek = 3,  // RollerTool - formowanie
        Pedzel = 4,    // BrushTool - malowanie
        Gabka = 5,     // SpongeTool - malowanie
        Walek = 6      // PaintRollerTool - malowanie
    }

    /// <summary>
    /// Konfiguracja narzedzia przysylana z telefonu (komunikat CONFIG, ekrany P4/P6).
    /// Etap III, rysunek 5: ToolConfig { tool, size, color (0..11), pattern }.
    /// </summary>
    public sealed class ToolConfig
    {
        [JsonProperty("tool")] public ToolType Tool { get; set; } = ToolType.Petla;
        [JsonProperty("size")] public float Size { get; set; } = 0.5f;
        [JsonProperty("color")] public int Color { get; set; } = 0;
        [JsonProperty("pattern")] public int Pattern { get; set; } = 0;

        public static ToolConfig Default => new ToolConfig();

        public string ToJson() => JsonConvert.SerializeObject(this);

        public static ToolConfig FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new ArgumentException("Empty ToolConfig json", nameof(json));
            return JsonConvert.DeserializeObject<ToolConfig>(json) ?? new ToolConfig();
        }

        public ToolConfig Clone() => new ToolConfig { Tool = Tool, Size = Size, Color = Color, Pattern = Pattern };

        /// <summary>Kolor jest indeksem 0..11 w palecie (Shared.Palette).</summary>
        public ToolConfig Clamped()
        {
            var c = Clone();
            if (c.Color < 0) c.Color = 0;
            if (c.Color > 11) c.Color = 11;
            if (c.Size < 0f) c.Size = 0f;
            if (c.Size > 1f) c.Size = 1f;
            return c;
        }

        public override bool Equals(object? obj)
        {
            return obj is ToolConfig o && Tool == o.Tool && Math.Abs(Size - o.Size) < 1e-4f
                && Color == o.Color && Pattern == o.Pattern;
        }

        public override int GetHashCode() => HashCode.Combine(Tool, Size, Color, Pattern);
    }
}
