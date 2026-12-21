#nullable enable
using System;
using Glinianka.Shared;
using Glinianka.Shared.Contracts;

namespace Glinianka.Craft
{
    /// <summary>
    /// Zastepstwo modulu Craft (Pavel) na czas integracji Core. Symuluje warunki przejsc
    /// P11 (centrowanie: &lt; 5 mm przez 2 s), P12 (profil/grubosc), P13 (zdobienia),
    /// P17 (wypal 60 s) i P19 (pokrycie farba) oraz telemetrie HUD.
    /// W docelowej wersji zastepuje go modul Craft (ClayMesh, ClayDeformer, ClayPhysics,
    /// narzedzia, KilnController, PaintSurface, ScoringService) implementujacy ICraftModule.
    /// </summary>
    public sealed class CraftStub : ICraftModule
    {
        // Czasy symulacji (demonstracja w edytorze).
        public float CenterRateMmPerSecond { get; set; } = 8f;
        public float CenterDriftMmPerSecond { get; set; } = 4f;
        public float CenterStableSeconds { get; set; } = 2f;
        public float CenterDeviationLimitMm { get; set; } = 5f;
        public float ShapeSeconds { get; set; } = 4f;
        public float DecorationSeconds { get; set; } = 2.5f;
        public float PaintingSeconds { get; set; } = 3f;
        public float FiringSeconds { get; set; } = 60f;

        private StateId _phase = StateId.None;
        private float _rt;
        private float _centerDeviationMm = 12f;
        private float _stableTime;
        private bool _centeredRaised;
        private float _shapeTime;
        private bool _shapeOk;
        private float _decorTime;
        private bool _decorOk;
        private float _paintTime;
        private float _paintCoverage;
        private bool _paintOk;
        private bool _firing;
        private float _firingProgress;
        private TelemetryData _telemetry = TelemetryData.Empty;

        public event Action? ClayCentered;
        public event Action? FiringFinished;
        public event Action? WallCollapsed;
        public event Action<float>? FiringProgressChanged;
        public event Action<float>? PaintCoverageChanged;
        public event Action<bool>? ShapeAcceptabilityChanged;
        public event Action<bool>? DecorationsSatisfiedChanged;
        public event Action<bool>? PaintingSatisfiedChanged;

        public bool ShapeAcceptable => _shapeOk;
        public bool DecorationsSatisfied => _decorOk;
        public bool PaintingSatisfied => _paintOk;
        public TelemetryData Telemetry => _telemetry;

        public StateId Phase => _phase;
        public float CenteringDeviationMm => _centerDeviationMm;
        public float CenteringStableSeconds => _stableTime;
        public float ShapeProgress => Clamp01(_shapeTime / ShapeSeconds);
        public float DecorationProgress => Clamp01(_decorTime / DecorationSeconds);
        public float PaintCoverage => _paintCoverage;
        public float FiringProgress => _firingProgress;
        public bool IsFiring => _firing;

        public CraftStub() { }

        public CraftStub(CoreTimings timings)
        {
            if (timings == null) return;
            ShapeSeconds = timings.ShapeSeconds;
            DecorationSeconds = timings.DecorationSeconds;
            PaintingSeconds = timings.PaintingSeconds;
            FiringSeconds = timings.FiringSeconds;
        }

        /// <summary>Ostatnie wejscie przekazane przez <see cref="SetInput"/>.</summary>
        public CraftInput LastInput { get; private set; } = CraftInput.Empty;

        /// <summary>Nacisk spustu RT (0..1) z biezacej klatki InputRouter.Poll.</summary>
        public void SetTrigger(float rightTrigger)
        {
            SetInput(CraftInput.FromTrigger(rightTrigger));
        }

        /// <summary>Pelne wejscie klatki; zastepstwo korzysta tylko z docisku RT.</summary>
        public void SetInput(CraftInput input)
        {
            LastInput = input.Normalized();
            _rt = LastInput.Pressure;
        }

        public void BeginPhase(StateId phase)
        {
            _phase = phase;
            switch (phase)
            {
                case StateId.S6:
                    ResetClay();
                    break;
                case StateId.S7:
                    _shapeTime = 0f;
                    SetShapeOk(false);
                    _telemetry = new TelemetryData { WheelRpm = 0f, Pressure = 0f, WallThicknessMm = 6f };
                    break;
                case StateId.S8:
                    _decorTime = 0f;
                    SetDecorOk(false);
                    _telemetry = new TelemetryData { WheelRpm = 0f, Pressure = 0f, WallThicknessMm = 10f };
                    break;
                case StateId.S10:
                    _firingProgress = 0f;
                    _firing = false;
                    _telemetry = TelemetryData.Empty;
                    break;
                case StateId.S11:
                    _paintTime = 0f;
                    _paintCoverage = 0f;
                    SetPaintOk(false);
                    _telemetry = new TelemetryData { PaintCoverage = 0f };
                    break;
                case StateId.S12:
                    _telemetry = TelemetryData.Empty;
                    break;
                default:
                    _telemetry = TelemetryData.Empty;
                    break;
            }
        }

        public void ResetClay()
        {
            _centerDeviationMm = 12f;
            _stableTime = 0f;
            _centeredRaised = false;
            _shapeTime = 0f;
            _shapeOk = false;
            _decorTime = 0f;
            _decorOk = false;
            _paintTime = 0f;
            _paintCoverage = 0f;
            _paintOk = false;
            _firing = false;
            _firingProgress = 0f;
            _telemetry = TelemetryData.Empty;
        }

        public void Undo()
        {
            switch (_phase)
            {
                case StateId.S7:
                    _shapeTime = Math.Max(0f, _shapeTime - 0.5f);
                    SetShapeOk(ShapeProgress >= 1f);
                    break;
                case StateId.S8:
                    _decorTime = Math.Max(0f, _decorTime - 0.5f);
                    SetDecorOk(DecorationProgress >= 1f);
                    break;
                case StateId.S11:
                    _paintTime = Math.Max(0f, _paintTime - 0.5f);
                    _paintCoverage = Clamp01(_paintTime / PaintingSeconds);
                    PaintCoverageChanged?.Invoke(_paintCoverage);
                    SetPaintOk(_paintCoverage >= 0.5f);
                    break;
            }
        }

        public void StartFiring()
        {
            if (_phase != StateId.S10 || _firing || _firingProgress >= 1f) return;
            _firing = true;
        }

        /// <summary>Krok symulacji; frozen = pauza/nakladka (timer wypalu i formowania stoi).</summary>
        public void Tick(float dt, bool frozen)
        {
            if (frozen || dt <= 0f) return;

            switch (_phase)
            {
                case StateId.S6:
                    TickCentering(dt);
                    break;
                case StateId.S7:
                    TickShaping(dt);
                    break;
                case StateId.S8:
                    TickDecorating(dt);
                    break;
                case StateId.S10:
                    TickFiring(dt);
                    break;
                case StateId.S11:
                    TickPainting(dt);
                    break;
            }
        }

        private void TickCentering(float dt)
        {
            if (_rt > 0.2f) _centerDeviationMm = Math.Max(0f, _centerDeviationMm - CenterRateMmPerSecond * _rt * dt);
            else _centerDeviationMm = Math.Min(12f, _centerDeviationMm + CenterDriftMmPerSecond * dt);

            if (_centerDeviationMm < CenterDeviationLimitMm) _stableTime += dt;
            else _stableTime = 0f;

            if (!_centeredRaised && _stableTime >= CenterStableSeconds)
            {
                _centeredRaised = true;
                ClayCentered?.Invoke();
            }
            _telemetry = new TelemetryData { WheelRpm = 40f + 120f * _rt, Pressure = _rt, WallThicknessMm = 0f };
        }

        private void TickShaping(float dt)
        {
            if (_rt > 0.2f) _shapeTime += dt;
            float progress = ShapeProgress;
            SetShapeOk(progress >= 1f);
            _telemetry = new TelemetryData
            {
                WheelRpm = 80f,
                Pressure = _rt,
                WallThicknessMm = 6f + 4f * progress
            };
        }

        private void TickDecorating(float dt)
        {
            if (_rt > 0.2f) _decorTime += dt;
            float progress = DecorationProgress;
            SetDecorOk(progress >= 1f);
            _telemetry = new TelemetryData { WheelRpm = 60f, Pressure = _rt, WallThicknessMm = 10f };
        }

        private void TickFiring(float dt)
        {
            if (!_firing || _firingProgress >= 1f) return;
            _firingProgress += dt / Math.Max(0.01f, FiringSeconds);
            if (_firingProgress >= 1f) _firingProgress = 1f;
            FiringProgressChanged?.Invoke(_firingProgress);
            if (_firingProgress >= 1f)
            {
                _firing = false;
                FiringFinished?.Invoke();
            }
        }

        private void TickPainting(float dt)
        {
            if (_rt > 0.2f)
            {
                _paintTime += dt;
                float coverage = Clamp01(_paintTime / PaintingSeconds);
                if (Math.Abs(coverage - _paintCoverage) > 1e-5f)
                {
                    _paintCoverage = coverage;
                    PaintCoverageChanged?.Invoke(coverage);
                    SetPaintOk(coverage >= 0.5f);
                }
            }
            _telemetry = new TelemetryData { PaintCoverage = _paintCoverage };
        }

        /// <summary>Symulacja zawalenia cienkiej scianki (ostrzezenie w S6-S8).</summary>
        public void SimulateWallCollapse()
        {
            WallCollapsed?.Invoke();
        }

        public ScoreResult Evaluate(TaskPattern pattern)
        {
            float shape = ShapeProgress;
            float decor = DecorationProgress;
            float symmetry = Clamp01(0.86f + 0.10f * shape);
            float thickness = Clamp01(0.85f + 0.10f * shape);
            float match = Clamp01(pattern != null && pattern.FreeMode ? 0.80f + 0.15f * decor : 0.75f + 0.20f * decor);
            return ScoreResult.Create(symmetry, thickness, match);
        }

        public byte[]? CaptureThumbnail()
        {
            // Zastepstwo: prawdziwy modul Craft zwraca PNG miniatury wazonu.
            return null;
        }

        private void SetShapeOk(bool value)
        {
            if (_shapeOk == value) return;
            _shapeOk = value;
            ShapeAcceptabilityChanged?.Invoke(value);
        }

        private void SetDecorOk(bool value)
        {
            if (_decorOk == value) return;
            _decorOk = value;
            DecorationsSatisfiedChanged?.Invoke(value);
        }

        private void SetPaintOk(bool value)
        {
            if (_paintOk == value) return;
            _paintOk = value;
            PaintingSatisfiedChanged?.Invoke(value);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }

    /// <summary>Czasy symulacji CraftStub (do testow z krotkimi czasami).</summary>
    public sealed class CoreTimings
    {
        public float ShapeSeconds { get; set; } = 4f;
        public float DecorationSeconds { get; set; } = 2.5f;
        public float PaintingSeconds { get; set; } = 3f;
        public float FiringSeconds { get; set; } = 60f;
    }
}
