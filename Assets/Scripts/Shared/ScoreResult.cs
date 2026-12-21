#nullable enable
using System;
using Newtonsoft.Json;

namespace Glinianka.Shared
{
    /// <summary>
    /// Wynik oceny wazonu (Etap III, rysunek 5): symmetry, thickness, patternMatch (0..1),
    /// stars (1..3).
    /// </summary>
    public sealed class ScoreResult
    {
        [JsonProperty("symmetry")] public float Symmetry { get; set; }
        [JsonProperty("thickness")] public float Thickness { get; set; }
        [JsonProperty("patternMatch")] public float PatternMatch { get; set; }
        [JsonProperty("stars")] public int Stars { get; set; } = 1;

        public float Average => (Symmetry + Thickness + PatternMatch) / 3f;

        /// <summary>Przeliczenie ocen na gwiazdki 1..3 (Etap III: ScoreResult.stars).</summary>
        public static int ComputeStars(float symmetry, float thickness, float patternMatch)
        {
            // double + tolerancja: (0.90 + 0.90 + 0.90) / 3 w float daje 0.89999998
            double avg = ((double)symmetry + thickness + patternMatch) / 3.0;
            if (avg >= 0.90 - 1e-4) return 3;
            if (avg >= 0.75 - 1e-4) return 2;
            return 1;
        }

        public static ScoreResult Create(float symmetry, float thickness, float patternMatch)
        {
            symmetry = Clamp01(symmetry);
            thickness = Clamp01(thickness);
            patternMatch = Clamp01(patternMatch);
            return new ScoreResult
            {
                Symmetry = symmetry,
                Thickness = thickness,
                PatternMatch = patternMatch,
                Stars = ComputeStars(symmetry, thickness, patternMatch)
            };
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);

        public override bool Equals(object? obj)
        {
            return obj is ScoreResult o && Math.Abs(Symmetry - o.Symmetry) < 1e-4f
                && Math.Abs(Thickness - o.Thickness) < 1e-4f
                && Math.Abs(PatternMatch - o.PatternMatch) < 1e-4f && Stars == o.Stars;
        }

        public override int GetHashCode() => HashCode.Combine(Symmetry, Thickness, PatternMatch, Stars);
    }
}
