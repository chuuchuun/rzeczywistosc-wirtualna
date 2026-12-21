#nullable enable
using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Glinianka.Shared
{
    /// <summary>
    /// Paleta telefonu (ekran P6): 12 kolorow i 4 narzedzia (Etap III, rysunek 5: Palette { colors[12], tools[4] }).
    /// Kolory zapisane jako 0xRRGGBB.
    /// </summary>
    public sealed class Palette
    {
        public const int ColorCount = 12;
        public const int ToolCount = 4;
        public const int PaintToolCount = 3;

        [JsonProperty("colors")] public int[] Colors { get; set; } = Array.Empty<int>();
        [JsonProperty("tools")] public ToolType[] Tools { get; set; } = Array.Empty<ToolType>();
        [JsonProperty("paintTools")] public ToolType[] PaintTools { get; set; } = Array.Empty<ToolType>();

        public int ColorAt(int index)
        {
            if (Colors.Length == 0) throw new InvalidOperationException("Palette has no colors");
            return Colors[((index % Colors.Length) + Colors.Length) % Colors.Length];
        }

        public static Palette Default()
        {
            return new Palette
            {
                Colors = new[]
                {
                    0xB5651D, 0x8B4513, 0xD2B48C, 0xE8DCC8, 0xC0392B, 0xE67E22,
                    0xF1C40F, 0x27AE60, 0x2E86C1, 0x5B2C6F, 0x2C3E50, 0xFFFFFF
                },
                Tools = new[] { ToolType.Petla, ToolType.Rylec, ToolType.Gladzik, ToolType.Waleczek },
                PaintTools = new[] { ToolType.Pedzel, ToolType.Gabka, ToolType.Walek }
            };
        }

        public static Palette FromJson(string json)
        {
            var p = JsonConvert.DeserializeObject<Palette>(json);
            if (p == null) throw new FormatException("palette.json is invalid");
            if (p.Colors.Length != ColorCount) throw new FormatException("palette.json: expected 12 colors");
            if (p.Tools.Length != ToolCount) throw new FormatException("palette.json: expected 4 tools");
            if (p.PaintTools.Length == 0) p.PaintTools = new[] { ToolType.Pedzel, ToolType.Gabka, ToolType.Walek };
            return p;
        }

        public string ToJson() => JsonConvert.SerializeObject(this);
    }
}
