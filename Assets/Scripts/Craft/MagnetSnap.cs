#nullable enable
using System;
using System.Numerics;

namespace Glinianka.Craft
{
    /// <summary>
    /// Magnes (LT): przyciaga narzedzie do najblizszej powierzchni gliny, a glebokosc wcisniecia ustala RT.
    /// Daje precyzje bez sledzenia dloni (Etap III: MagnetSnap - radius, enabled; Snap(toolPos, clay)).
    /// </summary>
    public sealed class MagnetSnap
    {
        /// <summary>Zasieg magnesu: dalej od powierzchni narzedzie nie jest przyciagane [m].</summary>
        public float Radius { get; set; } = 0.03f;

        /// <summary>Glebokosc wcisniecia przy pelnym RT [m].</summary>
        public float MaxDepth { get; set; } = 0.012f;

        /// <summary>
        /// Zwraca polozenie srodka glowicy narzedzia przyciagniete do powierzchni (zewnetrznej albo wewnetrznej,
        /// zaleznie od tego, po ktorej stronie scianki jest narzedzie). <paramref name="snapped"/> = false,
        /// gdy narzedzie jest poza zasiegiem; wtedy pozycja sie nie zmienia.
        /// </summary>
        public Vector3 Snap(Vector3 toolPos, float toolRadius, ClayProfile clay, float pressure, out bool snapped)
        {
            snapped = false;
            if (toolPos.Y < -Radius || toolPos.Y > clay.Height + Radius) return toolPos;

            float y = Math.Max(0f, Math.Min(clay.Height, toolPos.Y));
            float d = (float)Math.Sqrt(toolPos.X * toolPos.X + toolPos.Z * toolPos.Z);
            float angle = (float)Math.Atan2(toolPos.Z, toolPos.X);
            float outer = clay.RadiusAt(y, angle);
            float inner = clay.InnerRadiusAt(y, angle);
            float depth = MaxDepth * (pressure < 0f ? 0f : (pressure > 1f ? 1f : pressure));

            float target;
            bool inside = inner > 0f && d < 0.5f * (inner + outer);
            if (inside)
            {
                if (inner - d > Radius + toolRadius) return toolPos;
                target = Math.Max(0f, inner - toolRadius + depth); // glowica od srodka, wciskana na zewnatrz
            }
            else
            {
                if (d - outer > Radius + toolRadius) return toolPos;
                target = outer + toolRadius - depth;               // glowica z zewnatrz, wciskana do srodka
            }

            snapped = true;
            Vector2 dir = d > 1e-6f ? new Vector2(toolPos.X / d, toolPos.Z / d) : new Vector2(1f, 0f);
            return new Vector3(dir.X * target, y, dir.Y * target);
        }
    }
}
