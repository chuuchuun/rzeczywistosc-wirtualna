#nullable enable
using System.Numerics;

namespace Glinianka.Craft
{
    /// <summary>
    /// Wejscie modulu Craft w jednej klatce (Etap III, rozdz. 5.1 "Petla formowania"):
    /// poza prawego kontrolera (6DoF), docisk RT, magnes LT, predkosc kola z lewej galki,
    /// rozmiar narzedzia z prawej galki.
    /// <para>
    /// Craft nie zna modulu Input (asmdef zalezy tylko od Shared), dlatego ma wlasna strukture.
    /// Warstwa Unity (GameBootstrap) przepisuje do niej InputFrame z InputRouter.Poll.
    /// </para>
    /// <para>
    /// Pozycja i orientacja narzedzia sa w ukladzie gliny: srodek glowicy kola w (0, 0, 0), os Y w gore,
    /// jednostka: metr. Przeliczenie z ukladu sledzenia gogli robi warstwa Unity, ktora zna polozenie kola.
    /// </para>
    /// </summary>
    public struct CraftInput
    {
        /// <summary>Prog wcisniecia LT, od ktorego magnes jest wlaczony (jak InputFrame.IsPressed).</summary>
        public const float MagnetThreshold = 0.5f;

        /// <summary>Strefa martwa galek: mniejsze wychylenia traktujemy jako 0.</summary>
        public const float StickDeadZone = 0.1f;

        /// <summary>Czy poza narzedzia jest znana (kontroler sledzony i przeliczony do ukladu gliny).</summary>
        public bool HasPose;

        /// <summary>Pozycja koncowki narzedzia w ukladzie gliny [m].</summary>
        public Vector3 ToolPosition;

        /// <summary>Orientacja narzedzia w ukladzie gliny.</summary>
        public Quaternion ToolRotation;

        /// <summary>Docisk z RT, 0..1.</summary>
        public float Pressure;

        /// <summary>Magnes (LT): przyciaganie narzedzia do powierzchni gliny.</summary>
        public bool Magnet;

        /// <summary>Lewa galka, os Y, -1..1: zmiana predkosci kola.</summary>
        public float WheelStick;

        /// <summary>Prawa galka, os Y, -1..1: zmiana rozmiaru narzedzia.</summary>
        public float SizeStick;

        /// <summary>RG: doklejanie gliny w miejscu narzedzia (S7: "RG - doklej gline").</summary>
        public bool AddClay;

        public static CraftInput Empty => new CraftInput { ToolRotation = Quaternion.Identity };

        /// <summary>Wejscie bez pozy, tylko z dociskiem RT (zgodnosc z CraftStub.SetTrigger i smoke testem).</summary>
        public static CraftInput FromTrigger(float rightTrigger)
        {
            var input = Empty;
            input.Pressure = rightTrigger;
            return input.Normalized();
        }

        /// <summary>
        /// Wejscie z surowych wartosci kontrolera: docisk i LT przycinane do 0..1, galki do -1..1 ze strefa martwa,
        /// magnes wlaczony od progu <see cref="MagnetThreshold"/>.
        /// </summary>
        public static CraftInput FromController(
            float rightTrigger,
            float leftTrigger,
            float leftStickY,
            float rightStickY,
            bool hasPose,
            Vector3 toolPosition,
            Quaternion toolRotation,
            bool addClay = false)
        {
            var input = new CraftInput
            {
                HasPose = hasPose,
                ToolPosition = toolPosition,
                ToolRotation = toolRotation,
                Pressure = rightTrigger,
                Magnet = Clamp01(leftTrigger) >= MagnetThreshold,
                WheelStick = leftStickY,
                SizeStick = rightStickY,
                AddClay = addClay
            };
            return input.Normalized();
        }

        /// <summary>Kopia z wartosciami w dozwolonych zakresach (odporna na NaN i brak orientacji).</summary>
        public CraftInput Normalized()
        {
            var r = this;
            r.Pressure = Clamp01(Pressure);
            r.WheelStick = Stick(WheelStick);
            r.SizeStick = Stick(SizeStick);
            if (!IsFinite(ToolPosition))
            {
                r.ToolPosition = Vector3.Zero;
                r.HasPose = false;
            }
            float lengthSq = ToolRotation.LengthSquared();
            r.ToolRotation = lengthSq > 1e-6f && !float.IsNaN(lengthSq) ? Quaternion.Normalize(ToolRotation) : Quaternion.Identity;
            return r;
        }

        private static float Clamp01(float v) => float.IsNaN(v) ? 0f : (v < 0f ? 0f : (v > 1f ? 1f : v));

        private static float Stick(float v)
        {
            if (float.IsNaN(v)) return 0f;
            if (v > 1f) v = 1f;
            else if (v < -1f) v = -1f;
            return v > -StickDeadZone && v < StickDeadZone ? 0f : v;
        }

        private static bool IsFinite(Vector3 v) =>
            !(float.IsNaN(v.X) || float.IsNaN(v.Y) || float.IsNaN(v.Z) ||
              float.IsInfinity(v.X) || float.IsInfinity(v.Y) || float.IsInfinity(v.Z));
    }
}
