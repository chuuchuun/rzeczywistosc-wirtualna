#nullable enable
using System;
using System.Numerics;
using Glinianka.Shared;
using Glinianka.Shared.Contracts;

namespace Glinianka.Craft
{
    /// <summary>Parametry modulu Craft (strojone w goglach; jednostki: metr, sekunda).</summary>
    public sealed class CraftSettings
    {
        public WheelSettings Wheel { get; set; } = new WheelSettings();

        /// <summary>Promien swiezej bryly gliny [m].</summary>
        public float LumpRadius { get; set; } = 0.065f;

        /// <summary>Wysokosc swiezej bryly gliny [m].</summary>
        public float LumpHeight { get; set; } = 0.10f;

        /// <summary>Jak daleko od powierzchni narzedzie jeszcze "dotyka" gliny [m].</summary>
        public float ContactTolerance { get; set; } = 0.01f;

        public int Rings { get; set; } = ClayProfile.DefaultRings;
        public int Segments { get; set; } = ClayProfile.DefaultSegments;
    }

    /// <summary>
    /// Modul Craft (Pavel) za interfejsem <see cref="ICraftModule"/>: glina, kolo, narzedzia, wypal, malowanie, ocena.
    /// <para>
    /// Etap budowy: centrowanie (S6) dziala na prawdziwym modelu (ClayProfile + WheelController).
    /// Fazy S7-S12 sa jeszcze obslugiwane przez logike zastepstwa (CraftStub) i beda zastepowane kolejno
    /// (formowanie, zdobienia, wypal, malowanie, ocena), tak by pelna sciezka S1-S12 dzialala przez caly czas.
    /// </para>
    /// </summary>
    public sealed class CraftModule : ICraftModule
    {
        private readonly CraftSettings _settings;
        private readonly CraftStub _legacy;
        private StateId _phase = StateId.None;
        private CraftInput _input = CraftInput.Empty;
        private TelemetryData _telemetry = TelemetryData.Empty;
        private int _clayCounter;

        public CraftModule(CraftSettings? settings = null, CraftStub? legacy = null)
        {
            _settings = settings ?? new CraftSettings();
            _legacy = legacy ?? new CraftStub();
            Profile = ClayProfile.CreateLump(_settings.LumpRadius, _settings.LumpHeight, _settings.Rings, _settings.Segments);
            Wheel = new WheelController(_settings.Wheel);
            Wheel.CenterStable += () => ClayCentered?.Invoke();

            _legacy.FiringFinished += () => FiringFinished?.Invoke();
            _legacy.WallCollapsed += () => WallCollapsed?.Invoke();
            _legacy.FiringProgressChanged += p => FiringProgressChanged?.Invoke(p);
            _legacy.PaintCoverageChanged += c => PaintCoverageChanged?.Invoke(c);
            _legacy.ShapeAcceptabilityChanged += v => ShapeAcceptabilityChanged?.Invoke(v);
            _legacy.DecorationsSatisfiedChanged += v => DecorationsSatisfiedChanged?.Invoke(v);
            _legacy.PaintingSatisfiedChanged += v => PaintingSatisfiedChanged?.Invoke(v);
        }

        public CraftSettings Settings => _settings;

        /// <summary>Ksztalt bryly gliny - zrodlo danych dla widoku (ClayMeshView).</summary>
        public ClayProfile Profile { get; }

        /// <summary>Kolo garncarskie i stan centrowania.</summary>
        public WheelController Wheel { get; }

        /// <summary>Zastepstwo faz, ktore nie maja jeszcze prawdziwej implementacji (S7-S12).</summary>
        public CraftStub Legacy => _legacy;

        public StateId Phase => _phase;
        public CraftInput LastInput => _input;

        /// <summary>Czy narzedzie dotyka gliny w tej klatce.</summary>
        public bool InContact { get; private set; }

        // ---- ICraftModule ----

        public event Action? ClayCentered;
        public event Action? FiringFinished;
        public event Action? WallCollapsed;
        public event Action<float>? FiringProgressChanged;
        public event Action<float>? PaintCoverageChanged;
        public event Action<bool>? ShapeAcceptabilityChanged;
        public event Action<bool>? DecorationsSatisfiedChanged;
        public event Action<bool>? PaintingSatisfiedChanged;

        public bool ShapeAcceptable => _legacy.ShapeAcceptable;
        public bool DecorationsSatisfied => _legacy.DecorationsSatisfied;
        public bool PaintingSatisfied => _legacy.PaintingSatisfied;
        public TelemetryData Telemetry => _phase == StateId.S6 ? _telemetry : _legacy.Telemetry;

        public void BeginPhase(StateId phase)
        {
            _phase = phase;
            switch (phase)
            {
                case StateId.S6:
                    // jak w zastepstwie: wejscie w centrowanie = nowa bryla
                    ResetClay();
                    _telemetry = new TelemetryData { WheelRpm = 0f, Pressure = 0f };
                    break;
                default:
                    _legacy.BeginPhase(phase);
                    break;
            }
        }

        public void ResetClay()
        {
            Profile.ResetToLump(_settings.LumpRadius, _settings.LumpHeight);
            Wheel.ResetCentering(_clayCounter++);
            InContact = false;
            _telemetry = TelemetryData.Empty;
            _legacy.ResetClay();
        }

        public void Undo()
        {
            if (_phase == StateId.S6) return; // centrowanie nie ma krokow do cofniecia
            _legacy.Undo();
        }

        public void StartFiring() => _legacy.StartFiring();

        public ScoreResult Evaluate(TaskPattern pattern) => _legacy.Evaluate(pattern);

        public byte[]? CaptureThumbnail() => _legacy.CaptureThumbnail();

        // ---- petla klatki (wolana przez warstwe Unity) ----

        /// <summary>Wejscie z kontrolerow w tej klatce.</summary>
        public void SetInput(CraftInput input)
        {
            _input = input.Normalized();
            _legacy.SetInput(_input);
        }

        /// <summary>Zgodnosc z CraftStub.SetTrigger (smoke test).</summary>
        public void SetTrigger(float rightTrigger) => SetInput(CraftInput.FromTrigger(rightTrigger));

        /// <summary>Krok symulacji; frozen = pauza/nakladka S13/S14 (kolo i timery stoja).</summary>
        public void Tick(float dt, bool frozen)
        {
            if (frozen || dt <= 0f || float.IsNaN(dt)) return;

            if (_phase == StateId.S6)
            {
                TickCentering(dt);
                return;
            }
            _legacy.Tick(dt, frozen);
        }

        private void TickCentering(float dt)
        {
            // Bez pozy kontrolera (klawiatura w edytorze) docisk RT dziala zawsze, jak dlonie na glinie.
            InContact = !_input.HasPose || IsTouchingClay(_input.ToolPosition);
            Wheel.Tick(dt, _input.WheelStick, _input.Pressure, InContact);
            _telemetry = new TelemetryData
            {
                WheelRpm = Wheel.Rpm,
                Pressure = InContact ? _input.Pressure : 0f
            };
        }

        /// <summary>Czy punkt (uklad gliny) lezy na powierzchni bryly lub blizej niz ContactTolerance.</summary>
        public bool IsTouchingClay(Vector3 point)
        {
            float tol = _settings.ContactTolerance;
            if (point.Y < -tol || point.Y > Profile.Height + tol) return false;
            float radial = (float)Math.Sqrt(point.X * point.X + point.Z * point.Z);
            float angle = (float)Math.Atan2(point.Z, point.X);
            float y = Math.Max(0f, Math.Min(Profile.Height, point.Y));
            float surface = Profile.RadiusAt(y, angle);
            return radial <= surface + tol;
        }
    }
}
