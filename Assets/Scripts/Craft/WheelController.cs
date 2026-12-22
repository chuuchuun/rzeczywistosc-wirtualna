#nullable enable
using System;
using System.Numerics;

namespace Glinianka.Craft
{
    /// <summary>Parametry kola garncarskiego i centrowania (strojone w goglach).</summary>
    public sealed class WheelSettings
    {
        /// <summary>Maksymalne obroty kola [obr/min].</summary>
        public float MaxRpm { get; set; } = 240f;

        /// <summary>Zmiana obrotow przy pelnym wychyleniu lewej galki [obr/min na sekunde].</summary>
        public float StickRpmPerSecond { get; set; } = 120f;

        /// <summary>Ponizej tych obrotow glina sie nie centruje, a licznik stabilnosci stoi.</summary>
        public float MinCenteringRpm { get; set; } = 60f;

        /// <summary>Obroty, przy ktorych centrowanie idzie najszybciej.</summary>
        public float OptimalRpm { get; set; } = 120f;

        /// <summary>Szybkosc centrowania przy pelnym docisku i optymalnych obrotach [mm/s].</summary>
        public float CenteringRateMmPerSecond { get; set; } = 6f;

        /// <summary>Odchylenie srodka swiezej bryly [mm].</summary>
        public float InitialDeviationMm { get; set; } = 12f;

        /// <summary>Prog P11: odchylenie ponizej 5 mm...</summary>
        public float CenterLimitMm { get; set; } = 5f;

        /// <summary>...utrzymane przez 2 s.</summary>
        public float CenterStableSeconds { get; set; } = 2f;

        /// <summary>Docisk RT ponizej tego progu nie dziala na gline.</summary>
        public float MinPressure { get; set; } = 0.05f;
    }

    /// <summary>
    /// Kolo garncarskie (Etap III: WheelController - speed z LS, SetSpeed(v), event CenterStable).
    /// Liczy tez odchylenie srodka bryly: docisk na obracajacym sie kole zmniejsza je; zdarzenie
    /// <see cref="CenterStable"/> pada raz, gdy odchylenie jest ponizej progu przez wymagany czas
    /// (warunek przejscia P11).
    /// </summary>
    public sealed class WheelController
    {
        private readonly WheelSettings _settings;
        private float _directionAngle;

        public WheelController(WheelSettings? settings = null)
        {
            _settings = settings ?? new WheelSettings();
            ResetCentering();
        }

        public WheelSettings Settings => _settings;

        /// <summary>Obroty kola [obr/min].</summary>
        public float Rpm { get; private set; }

        /// <summary>Kat obrotu glowicy kola [rad, 0..2pi] - do animacji widoku.</summary>
        public float Angle { get; private set; }

        /// <summary>Odchylenie srodka bryly od osi kola [mm].</summary>
        public float DeviationMm { get; private set; }

        /// <summary>Jak dlugo odchylenie jest ponizej progu przy obracajacym sie kole [s].</summary>
        public float StableSeconds { get; private set; }

        /// <summary>Czy <see cref="CenterStable"/> juz padlo dla tej bryly.</summary>
        public bool IsCentered { get; private set; }

        /// <summary>Czy kolo kreci sie dosc szybko, by centrowac gline.</summary>
        public bool IsSpinningEnough => Rpm >= _settings.MinCenteringRpm;

        /// <summary>Odchylenie srodka bryly glowicy w poziomie [mm] (x, z), obracajace sie razem z kolem - do widoku "bicia".</summary>
        public Vector2 AxisOffsetMm
        {
            get
            {
                double a = _directionAngle + Angle;
                return new Vector2((float)(Math.Cos(a) * DeviationMm), (float)(Math.Sin(a) * DeviationMm));
            }
        }

        /// <summary>Warunek P11 spelniony (odchylenie &lt; 5 mm przez 2 s).</summary>
        public event Action? CenterStable;

        /// <summary>Ustawia obroty [obr/min], przyciete do 0..MaxRpm.</summary>
        public void SetSpeed(float rpm)
        {
            if (float.IsNaN(rpm)) rpm = 0f;
            Rpm = rpm < 0f ? 0f : (rpm > _settings.MaxRpm ? _settings.MaxRpm : rpm);
        }

        /// <summary>Nowa bryla: poczatkowe odchylenie, kolo stoi.</summary>
        public void ResetCentering(int seed = 0)
        {
            DeviationMm = _settings.InitialDeviationMm;
            StableSeconds = 0f;
            IsCentered = false;
            Rpm = 0f;
            Angle = 0f;
            // stala (deterministyczna) strona, w ktora bryla "bije" - widoczna jako mimosrod
            _directionAngle = (float)(new Random(seed).NextDouble() * 2.0 * Math.PI);
        }

        /// <summary>
        /// Krok kola: galka zmienia obroty, a docisk na obracajacym sie kole centruje bryle.
        /// </summary>
        /// <param name="dt">czas klatki [s]</param>
        /// <param name="wheelStick">lewa galka, os Y, -1..1</param>
        /// <param name="pressure">docisk RT, 0..1</param>
        /// <param name="inContact">czy narzedzie/dlonie dotykaja gliny (bez pozy kontrolera: zawsze true)</param>
        public void Tick(float dt, float wheelStick, float pressure, bool inContact)
        {
            if (dt <= 0f || float.IsNaN(dt)) return;

            SetSpeed(Rpm + wheelStick * _settings.StickRpmPerSecond * dt);
            Angle = (float)((Angle + Rpm / 60.0 * 2.0 * Math.PI * dt) % (2.0 * Math.PI));

            float speedFactor = SpeedFactor();
            if (inContact && pressure >= _settings.MinPressure && speedFactor > 0f)
            {
                DeviationMm = Math.Max(0f, DeviationMm - _settings.CenteringRateMmPerSecond * pressure * speedFactor * dt);
            }

            if (DeviationMm < _settings.CenterLimitMm && IsSpinningEnough) StableSeconds += dt;
            else StableSeconds = 0f;

            if (!IsCentered && StableSeconds >= _settings.CenterStableSeconds)
            {
                IsCentered = true;
                CenterStable?.Invoke();
            }
        }

        /// <summary>
        /// 0 ponizej MinCenteringRpm; rosnie liniowo do 1 przy OptimalRpm; powyzej optimum lekko spada
        /// (za szybkie kolo trudniej opanowac), ale nie ponizej 0.5.
        /// </summary>
        private float SpeedFactor()
        {
            float min = _settings.MinCenteringRpm, opt = Math.Max(_settings.OptimalRpm, min + 1f);
            if (Rpm < min) return 0f;
            if (Rpm <= opt) return 0.3f + 0.7f * (Rpm - min) / (opt - min);
            float over = (Rpm - opt) / Math.Max(1f, _settings.MaxRpm - opt);
            return Math.Max(0.5f, 1f - 0.5f * over);
        }
    }
}
