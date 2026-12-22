#nullable enable
using System;

namespace Glinianka.Craft
{
    /// <summary>
    /// Miary ksztaltu wazonu: warunek P12 ("profil &lt;= 8%, grubosc 6-12 mm na &gt;= 90% powierzchni")
    /// i podstawa oceny (ScoringService: symetria, rownomiernosc scianek, zgodnosc ze wzorem).
    /// </summary>
    public static class ShapeAnalysis
    {
        /// <summary>
        /// Ulamek powierzchni scianki (pierscienie powyzej dna) o grubosci w [minWall, maxWall].
        /// Komorki wazone promieniem zewnetrznym (pole powierzchni bocznej). Niezotwarta glina = za gruba.
        /// </summary>
        public static float ThicknessCoverage(ClayProfile clay, float minWall, float maxWall, float floorThickness)
        {
            double inRange = 0.0, total = 0.0;
            for (int r = 0; r < clay.Rings; r++)
            {
                if (clay.RingY(r) < floorThickness) continue;
                for (int s = 0; s < clay.Segments; s++)
                {
                    float w = clay.Inner(r, s) > 0f ? clay.WallThickness(r, s) : float.MaxValue;
                    double area = clay.Outer(r, s);
                    total += area;
                    if (w >= minWall - 1e-6f && w <= maxWall + 1e-6f) inRange += area;
                }
            }
            return total <= 0.0 ? 0f : (float)(inRange / total);
        }

        /// <summary>
        /// Odchylenie profilu od wzoru (0 = identyczny): sredni bezwzgledny blad sredniego promienia zewnetrznego
        /// w punktach wzoru (od dolu do gory), oba profile znormalizowane do najwiekszego promienia.
        /// Pusty wzor = 0 (brak wymagan).
        /// </summary>
        public static float ProfileError(ClayProfile clay, float[]? target)
        {
            if (target == null || target.Length == 0) return 0f;
            int n = target.Length;
            var ours = new float[n];
            float oursMax = 0f, targetMax = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0f : (float)i / (n - 1);
                ours[i] = MeanOuterAt(clay, t * (clay.Rings - 1));
                if (ours[i] > oursMax) oursMax = ours[i];
                if (target[i] > targetMax) targetMax = target[i];
            }
            if (oursMax <= 0f || targetMax <= 0f) return 1f;
            double err = 0.0;
            for (int i = 0; i < n; i++) err += Math.Abs(ours[i] / oursMax - target[i] / targetMax);
            return (float)(err / n);
        }

        /// <summary>
        /// Symetria obrotowa 0..1: 1 - sredni wzgledny rozrzut promienia zewnetrznego w pierscieniu.
        /// </summary>
        public static float Symmetry(ClayProfile clay)
        {
            double sum = 0.0;
            for (int r = 0; r < clay.Rings; r++)
            {
                float mean = clay.MeanOuter(r);
                if (mean <= 0f) continue;
                double dev = 0.0;
                for (int s = 0; s < clay.Segments; s++) dev += Math.Abs(clay.Outer(r, s) - mean);
                sum += dev / clay.Segments / mean;
            }
            float asym = (float)(sum / clay.Rings);
            return Math.Max(0f, 1f - asym);
        }

        /// <summary>Srednia grubosc otwartej scianki pierscienia [m]; null, gdy pierscien nie jest otwarty.</summary>
        public static float? RingWall(ClayProfile clay, int ring)
        {
            double sum = 0.0;
            int n = 0;
            for (int s = 0; s < clay.Segments; s++)
            {
                if (clay.Inner(ring, s) <= 0f) continue;
                sum += clay.WallThickness(ring, s);
                n++;
            }
            return n == 0 ? (float?)null : (float)(sum / n);
        }

        private static float MeanOuterAt(ClayProfile clay, float ringF)
        {
            int r0 = (int)Math.Floor(ringF);
            int r1 = Math.Min(r0 + 1, clay.Rings - 1);
            float t = ringF - r0;
            return clay.MeanOuter(r0) * (1f - t) + clay.MeanOuter(r1) * t;
        }
    }
}
