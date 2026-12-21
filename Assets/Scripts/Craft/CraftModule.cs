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
        public ClayPhysicsSettings Physics { get; set; } = new ClayPhysicsSettings();

        /// <summary>Promien swiezej bryly gliny [m].</summary>
        public float LumpRadius { get; set; } = 0.065f;

        /// <summary>Wysokosc swiezej bryly gliny [m].</summary>
        public float LumpHeight { get; set; } = 0.10f;

        /// <summary>Jak daleko od powierzchni narzedzie jeszcze "dotyka" gliny [m] (poza promieniem glowicy).</summary>
        public float ContactTolerance { get; set; } = 0.01f;

        /// <summary>Warunek P12: najwieksze dopuszczalne odchylenie profilu od wzoru (8%).</summary>
        public float MaxProfileError { get; set; } = 0.08f;

        /// <summary>Warunek P12: wymagany ulamek powierzchni o grubosci 6-12 mm (90%).</summary>
        public float RequiredThicknessCoverage { get; set; } = 0.9f;

        /// <summary>Zmiana rozmiaru narzedzia przy pelnym wychyleniu prawej galki [1/s].</summary>
        public float SizeStickRate { get; set; } = 0.5f;

        public int Rings { get; set; } = ClayProfile.DefaultRings;
        public int Segments { get; set; } = ClayProfile.DefaultSegments;
    }

    /// <summary>
    /// Modul Craft (Pavel) za interfejsem <see cref="ICraftModule"/>: glina, kolo, narzedzia, wypal, malowanie, ocena.
    /// <para>
    /// Etap budowy: centrowanie (S6) i ksztaltowanie (S7) dzialaja na prawdziwym modelu (ClayProfile, WheelController,
    /// ClayDeformer, ClayPhysics, narzedzia, MagnetSnap). Fazy S8-S12 sa jeszcze obslugiwane przez logike zastepstwa
    /// (CraftStub) i beda zastepowane kolejno, tak by pelna sciezka S1-S12 dzialala przez caly czas.
    /// </para>
    /// </summary>
    public sealed class CraftModule : ICraftDriver
    {
        private readonly CraftSettings _settings;
        private readonly CraftStub _legacy;
        private readonly MagnetSnap _magnet = new MagnetSnap();
        private StateId _phase = StateId.None;
        private CraftInput _input = CraftInput.Empty;
        private TelemetryData _telemetry = TelemetryData.Empty;
        private TaskPattern _pattern = new TaskPattern();
        private ToolBase _tool = new RollerTool();
        private int _clayCounter;
        private bool _engaged;
        private bool _shapeOk;
        private int _evaluatedRevision = -1;

        public CraftModule(CraftSettings? settings = null, CraftStub? legacy = null)
        {
            _settings = settings ?? new CraftSettings();
            _legacy = legacy ?? new CraftStub();
            Profile = ClayProfile.CreateLump(_settings.LumpRadius, _settings.LumpHeight, _settings.Rings, _settings.Segments);
            Wheel = new WheelController(_settings.Wheel);
            Physics = new ClayPhysics(_settings.Physics, _settings.Wheel);
            Deformer = new ClayDeformer(Profile, Physics);

            Wheel.CenterStable += () => ClayCentered?.Invoke();
            Physics.Collapsed += _ => WallCollapsed?.Invoke();

            _legacy.FiringFinished += () => FiringFinished?.Invoke();
            _legacy.WallCollapsed += () => WallCollapsed?.Invoke();
            _legacy.FiringProgressChanged += p => FiringProgressChanged?.Invoke(p);
            _legacy.PaintCoverageChanged += c => PaintCoverageChanged?.Invoke(c);
            _legacy.DecorationsSatisfiedChanged += v => DecorationsSatisfiedChanged?.Invoke(v);
            _legacy.PaintingSatisfiedChanged += v => PaintingSatisfiedChanged?.Invoke(v);
        }

        public CraftSettings Settings => _settings;

        /// <summary>Ksztalt bryly gliny - zrodlo danych dla widoku (ClayMeshView).</summary>
        public ClayProfile Profile { get; }

        /// <summary>Kolo garncarskie i stan centrowania.</summary>
        public WheelController Wheel { get; }

        public ClayPhysics Physics { get; }
        public ClayDeformer Deformer { get; }
        public MagnetSnap Magnet => _magnet;

        /// <summary>Biezace narzedzie formujace.</summary>
        public ToolBase Tool => _tool;

        /// <summary>Wzor biezacego zadania (warunek P12).</summary>
        public TaskPattern Pattern => _pattern;

        /// <summary>Zastepstwo faz, ktore nie maja jeszcze prawdziwej implementacji (S8-S12).</summary>
        public CraftStub Legacy => _legacy;

        public StateId Phase => _phase;
        public CraftInput LastInput => _input;

        /// <summary>Czy narzedzie dotyka gliny w tej klatce.</summary>
        public bool InContact { get; private set; }

        /// <summary>
        /// Polozenie glowicy narzedzia po magnesie w ukladzie glowicy kola (nieobracajacym sie) - do widoku.
        /// Uwaga: CraftInput.ToolPosition tez jest w tym ukladzie; profil gliny obraca sie razem z kolem
        /// o <see cref="WheelController.Angle"/>, wiec modul przelicza pozycje (<see cref="ToClayFrame"/>).
        /// </summary>
        public Vector3 ToolCenter { get; private set; }

        /// <summary>Czy magnes przyciagnal narzedzie w tej klatce.</summary>
        public bool ToolSnapped { get; private set; }

        /// <summary>Ostatnie miary warunku P12.</summary>
        public float ThicknessCoverage { get; private set; }
        public float ProfileError { get; private set; }

        // ---- ICraftModule ----

        public event Action? ClayCentered;
        public event Action? FiringFinished;
        public event Action? WallCollapsed;
        public event Action<float>? FiringProgressChanged;
        public event Action<float>? PaintCoverageChanged;
        public event Action<bool>? ShapeAcceptabilityChanged;
        public event Action<bool>? DecorationsSatisfiedChanged;
        public event Action<bool>? PaintingSatisfiedChanged;

        public bool ShapeAcceptable => _shapeOk;
        public bool DecorationsSatisfied => _legacy.DecorationsSatisfied;
        public bool PaintingSatisfied => _legacy.PaintingSatisfied;
        public TelemetryData Telemetry => IsRealPhase ? _telemetry : _legacy.Telemetry;

        private bool IsRealPhase => _phase == StateId.S6 || _phase == StateId.S7;

        public void BeginPhase(StateId phase)
        {
            _phase = phase;
            _engaged = false;
            switch (phase)
            {
                case StateId.S6:
                    // jak w zastepstwie: wejscie w centrowanie = nowa bryla
                    ResetClay();
                    _telemetry = new TelemetryData { WheelRpm = 0f, Pressure = 0f };
                    break;
                case StateId.S7:
                    Deformer.ClearUndo();
                    _evaluatedRevision = -1;
                    UpdateShapeAcceptability();
                    _telemetry = new TelemetryData { WheelRpm = Wheel.Rpm, Pressure = 0f, WallThicknessMm = null };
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
            Physics.ClearCollapse();
            Deformer.ClearUndo();
            InContact = false;
            _engaged = false;
            _telemetry = TelemetryData.Empty;
            _evaluatedRevision = -1;
            SetShapeOk(false);
            _legacy.ResetClay();
        }

        public void Undo()
        {
            switch (_phase)
            {
                case StateId.S6:
                    return; // centrowanie nie ma krokow do cofniecia
                case StateId.S7:
                    if (Deformer.Undo()) UpdateShapeAcceptability();
                    return;
                default:
                    _legacy.Undo();
                    return;
            }
        }

        public void StartFiring() => _legacy.StartFiring();

        public ScoreResult Evaluate(TaskPattern pattern) => _legacy.Evaluate(pattern);

        public byte[]? CaptureThumbnail() => _legacy.CaptureThumbnail();

        // ---- konfiguracja z warstwy Unity ----

        /// <summary>Wzor zadania (z SessionManager / TaskCatalog) - kryteria P12.</summary>
        public void SetTaskPattern(TaskPattern? pattern)
        {
            _pattern = pattern ?? new TaskPattern();
            _evaluatedRevision = -1;
            if (_phase == StateId.S7) UpdateShapeAcceptability();
        }

        /// <summary>Konfiguracja z telefonu (CONFIG): narzedzie i rozmiar. Narzedzie malarskie nie zmienia narzedzia formujacego.</summary>
        public void SetToolConfig(ToolConfig? config)
        {
            if (config == null) return;
            ToolBase? tool = ToolBase.Create(config.Tool);
            if (tool != null && tool.Type != _tool.Type) _tool = tool;
            _tool.Size = config.Size;
        }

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

            switch (_phase)
            {
                case StateId.S6:
                    TickCentering(dt);
                    break;
                case StateId.S7:
                    TickShaping(dt);
                    break;
                default:
                    _legacy.Tick(dt, frozen);
                    break;
            }
        }

        private void TickCentering(float dt)
        {
            // Bez pozy kontrolera (klawiatura w edytorze) docisk RT dziala zawsze, jak dlonie na glinie.
            ToolCenter = _input.ToolPosition;
            InContact = !_input.HasPose || IsTouchingClay(ToClayFrame(_input.ToolPosition));
            Wheel.Tick(dt, _input.WheelStick, _input.Pressure, InContact);
            _telemetry = new TelemetryData
            {
                WheelRpm = Wheel.Rpm,
                Pressure = InContact ? _input.Pressure : 0f
            };
        }

        /// <summary>Petla formowania (Etap III, 5.1): narzedzie -> magnes -> opor -> deformacja -> fizyka -> telemetria.</summary>
        private void TickShaping(float dt)
        {
            Wheel.Tick(dt, _input.WheelStick, 0f, false);
            if (_input.SizeStick != 0f) _tool.Size += _input.SizeStick * _settings.SizeStickRate * dt;

            float radius = _tool.Radius;
            Vector3 center = ToClayFrame(_input.ToolPosition);
            ToolSnapped = false;
            if (_input.HasPose && _input.Magnet)
            {
                center = _magnet.Snap(center, radius, Profile, _input.Pressure, out bool snapped);
                ToolSnapped = snapped;
            }
            ToolCenter = FromClayFrame(center);

            InContact = _input.HasPose && IsTouchingClay(center, radius);
            bool pressing = InContact && _input.Pressure >= _settings.Wheel.MinPressure;
            bool adding = InContact && _input.AddClay;
            bool engaged = (pressing || adding) && !Physics.IsCollapsed;

            // jedno pociagniecie = jeden krok cofania
            if (engaged && !_engaged) Deformer.BeginStroke();
            _engaged = engaged;

            if (engaged)
            {
                var contact = new ToolContact(center, radius, Wheel.IsSpinningEnough);
                if (pressing)
                {
                    float amount = Physics.DeformAmount(dt, Wheel.Rpm, _input.Pressure, _tool.Speed);
                    _tool.Apply(Deformer, contact, amount);
                }
                if (adding) Deformer.AddClay(contact, dt);
                Physics.Step(Profile, dt);
            }

            if (Profile.Revision != _evaluatedRevision) UpdateShapeAcceptability();

            float? wall = null;
            if (InContact)
            {
                int ring = (int)Math.Round(Profile.RingAt(center.Y));
                float? w = ShapeAnalysis.RingWall(Profile, ring);
                if (w.HasValue) wall = w.Value * 1000f;
            }
            _telemetry = new TelemetryData
            {
                WheelRpm = Wheel.Rpm,
                Pressure = pressing ? _input.Pressure : 0f,
                WallThicknessMm = wall
            };
        }

        /// <summary>Warunek P12: profil &lt;= 8% od wzoru (poza trybem swobodnym), grubosc 6-12 mm na &gt;= 90% powierzchni.</summary>
        private void UpdateShapeAcceptability()
        {
            _evaluatedRevision = Profile.Revision;
            ThicknessCoverage = ShapeAnalysis.ThicknessCoverage(Profile,
                _pattern.MinWallMm / 1000f, _pattern.MaxWallMm / 1000f, _settings.Physics.FloorThickness);
            ProfileError = _pattern.FreeMode ? 0f : ShapeAnalysis.ProfileError(Profile, _pattern.Profile);
            bool ok = !Physics.IsCollapsed
                && ThicknessCoverage >= _settings.RequiredThicknessCoverage
                && ProfileError <= _settings.MaxProfileError;
            SetShapeOk(ok);
        }

        private void SetShapeOk(bool value)
        {
            if (_shapeOk == value) return;
            _shapeOk = value;
            ShapeAcceptabilityChanged?.Invoke(value);
        }

        /// <summary>Punkt z ukladu glowicy kola do ukladu obracajacej sie gliny (obrot o -Angle wokol Y).</summary>
        public Vector3 ToClayFrame(Vector3 wheelPoint) => RotateY(wheelPoint, -Wheel.Angle);

        /// <summary>Punkt z ukladu gliny do ukladu glowicy kola (obrot o +Angle wokol Y).</summary>
        public Vector3 FromClayFrame(Vector3 clayPoint) => RotateY(clayPoint, Wheel.Angle);

        /// <summary>Obrot w konwencji profilu: kat rosnie od +X do +Z (theta -> theta + angle).</summary>
        private static Vector3 RotateY(Vector3 p, float angle)
        {
            if (angle == 0f) return p;
            float c = (float)Math.Cos(angle), s = (float)Math.Sin(angle);
            return new Vector3(p.X * c - p.Z * s, p.Y, p.X * s + p.Z * c);
        }

        /// <summary>Czy kula (srodek w ukladzie gliny, promien extra) dotyka bryly z tolerancja ContactTolerance.</summary>
        public bool IsTouchingClay(Vector3 point, float extra = 0f)
        {
            float tol = _settings.ContactTolerance + extra;
            if (point.Y < -tol || point.Y > Profile.Height + tol) return false;
            float radial = (float)Math.Sqrt(point.X * point.X + point.Z * point.Z);
            float angle = (float)Math.Atan2(point.Z, point.X);
            float y = Math.Max(0f, Math.Min(Profile.Height, point.Y));
            float surface = Profile.RadiusAt(y, angle);
            return radial <= surface + tol;
        }
    }
}
