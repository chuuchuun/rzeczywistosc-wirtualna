#nullable enable
using System;

namespace Glinianka.Shared
{
    /// <summary>
    /// Telemetria HUD (Etap II, 3.1): obroty kola, nacisk, grubosc scianki lub pokrycie farba.
    /// Wartosc null oznacza, ze dana pozycja nie jest pokazywana w biezacym stanie.
    /// </summary>
    public sealed class TelemetryData
    {
        public float? WheelRpm { get; set; }      // obroty kola [obr/min]
        public float? Pressure { get; set; }      // nacisk [0..1]
        public float? WallThicknessMm { get; set; }
        public float? PaintCoverage { get; set; } // pokrycie farba [0..1]

        public static TelemetryData Empty => new TelemetryData();

        public override bool Equals(object? obj)
        {
            return obj is TelemetryData o
                && Nullable.Equals(WheelRpm, o.WheelRpm)
                && Nullable.Equals(Pressure, o.Pressure)
                && Nullable.Equals(WallThicknessMm, o.WallThicknessMm)
                && Nullable.Equals(PaintCoverage, o.PaintCoverage);
        }

        public override int GetHashCode() => HashCode.Combine(WheelRpm, Pressure, WallThicknessMm, PaintCoverage);
    }
}
