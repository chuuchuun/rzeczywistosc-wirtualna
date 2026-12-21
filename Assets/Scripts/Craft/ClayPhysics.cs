#nullable enable
using System;

namespace Glinianka.Craft
{
    /// <summary>Parametry fizyki gliny (progi parametryzowane - Etap III, opis ClayPhysics).</summary>
    public sealed class ClayPhysicsSettings
    {
        /// <summary>Scianka ciensza niz to sie zawala [m].</summary>
        public float MinWall { get; set; } = 0.003f;

        /// <summary>Grubosc dna: pierscieni ponizej tej wysokosci nie da sie otworzyc [m].</summary>
        public float FloorThickness { get; set; } = 0.01f;

        /// <summary>Najwyzsza mozliwa bryla [m] (glina nie rosnie w nieskonczonosc).</summary>
        public float MaxHeight { get; set; } = 0.34f;

        /// <summary>
        /// Najwiekszy bezpieczny wysieg scianki na zewnatrz (przyrost promienia na metr wysokosci).
        /// Wiekszy wysieg przy cienkiej sciance konczy sie zawaleniem.
        /// </summary>
        public float MaxOverhangSlope { get; set; } = 1.2f;

        /// <summary>Wysieg jest grozny tylko dla scianki cienszej niz ta [m].</summary>
        public float OverhangWallLimit { get; set; } = 0.008f;

        /// <summary>Szybkosc odksztalcania przy pelnym docisku i dobrych obrotach [1/s].</summary>
        public float DeformRate { get; set; } = 6f;

        /// <summary>Ulamek szybkosci przy stojacym kole (glina stawia wiekszy opor).</summary>
        public float StoppedEase { get; set; } = 0.25f;
    }

    /// <summary>
    /// Fizyka gliny (Etap III: ClayPhysics - wheelSpeed, resistance, minWall; Step(dt), Resistance(speed, force),
    /// event Collapsed). Opor zalezy od predkosci kola i docisku; sciskanie scianki podnosi bryle
    /// (zachowanie objetosci); zbyt cienka lub zbyt wychylona scianka sie zawala.
    /// </summary>
    public sealed class ClayPhysics
    {
        private readonly ClayPhysicsSettings _settings;
        private readonly WheelSettings _wheel;

        public ClayPhysics(ClayPhysicsSettings? settings = null, WheelSettings? wheel = null)
        {
            _settings = settings ?? new ClayPhysicsSettings();
            _wheel = wheel ?? new WheelSettings();
        }

        public ClayPhysicsSettings Settings => _settings;

        /// <summary>Czy bryla jest zawalona (odksztalcanie zablokowane do cofniecia lub nowej bryly).</summary>
        public bool IsCollapsed { get; private set; }

        /// <summary>Pierscien, na ktorym nastapilo zawalenie (-1 gdy brak).</summary>
        public int CollapsedRing { get; private set; } = -1;

        /// <summary>Zawalenie scianki; argument: numer pierscienia.</summary>
        public event Action<int>? Collapsed;

        /// <summary>
        /// Opor gliny (&gt;= 1): stojace kolo = duzy opor; obroty blisko optymalnych = najmniejszy.
        /// Silniejszy docisk nie zmienia oporu, ale zwieksza szybkosc odksztalcania (patrz <see cref="DeformAmount"/>).
        /// </summary>
        public float Resistance(float rpm, float pressure)
        {
            return 1f / Ease(rpm);
        }

        /// <summary>
        /// Ulamek drogi do celu, jaki powierzchnia pokonuje w tej klatce (0..1, niezalezny od liczby klatek).
        /// </summary>
        public float DeformAmount(float dt, float rpm, float pressure, float toolFactor = 1f)
        {
            if (dt <= 0f || pressure <= 0f) return 0f;
            float rate = _settings.DeformRate * pressure * toolFactor / Resistance(rpm, pressure);
            return (float)(1.0 - Math.Exp(-rate * dt));
        }

        /// <summary>Czy pierscien lezy w dnie (nie mozna go otworzyc).</summary>
        public bool IsFloorRing(ClayProfile clay, int ring) => clay.RingY(ring) < _settings.FloorThickness;

        /// <summary>
        /// Zachowanie objetosci po docisku: glina wycisnieta ze scianki podnosi bryle.
        /// Wysokosc skalowana tak, by objetosc wrocila do <paramref name="targetVolume"/> (maks. MaxHeight).
        /// </summary>
        public void ConserveVolume(ClayProfile clay, float targetVolume)
        {
            float v = clay.Volume();
            if (v <= 1e-9f || targetVolume <= 0f) return;
            float h = clay.Height * targetVolume / v;
            if (h > _settings.MaxHeight) h = _settings.MaxHeight;
            clay.Height = h;
        }

        /// <summary>
        /// Krok fizyki: sprawdza zawalenie. Zwraca true, gdy w tym kroku nastapilo zawalenie
        /// (bryla zostaje zdeformowana, a zdarzenie <see cref="Collapsed"/> pada raz).
        /// </summary>
        public bool Step(ClayProfile clay, float dt)
        {
            if (IsCollapsed) return false;
            int ring = FindWeakRing(clay);
            if (ring < 0) return false;

            IsCollapsed = true;
            CollapsedRing = ring;
            ApplyCollapse(clay, ring);
            Collapsed?.Invoke(ring);
            return true;
        }

        /// <summary>Po cofnieciu lub nowej bryle odksztalcanie znow jest mozliwe.</summary>
        public void ClearCollapse()
        {
            IsCollapsed = false;
            CollapsedRing = -1;
        }

        /// <summary>Pierwszy (od dolu) pierscien ze zbyt cienka lub zbyt wychylona scianka; -1 gdy bryla jest bezpieczna.</summary>
        public int FindWeakRing(ClayProfile clay)
        {
            float dy = clay.Height / (clay.Rings - 1);
            for (int r = 0; r < clay.Rings; r++)
            {
                if (IsFloorRing(clay, r)) continue;
                bool open = false;
                float minWall = float.MaxValue;
                for (int s = 0; s < clay.Segments; s++)
                {
                    if (clay.Inner(r, s) <= 0f) continue;
                    open = true;
                    float w = clay.WallThickness(r, s);
                    if (w < minWall) minWall = w;
                }
                if (!open) continue;
                if (minWall < _settings.MinWall) return r;

                if (r > 0 && dy > 0f)
                {
                    float slope = (clay.MeanOuter(r) - clay.MeanOuter(r - 1)) / dy;
                    float wall = clay.MeanOuter(r) - clay.MeanInner(r);
                    if (slope > _settings.MaxOverhangSlope && wall < _settings.OverhangWallLimit) return r;
                }
            }
            return -1;
        }

        /// <summary>
        /// Widoczny skutek zawalenia: czesc nad slabym pierscieniem opada i rozjezdza sie nierowno na boki.
        /// </summary>
        public void ApplyCollapse(ClayProfile clay, int ring)
        {
            int top = clay.Rings - 1;
            if (ring >= top) ring = top - 1;
            for (int r = ring + 1; r <= top; r++)
            {
                float t = (float)(r - ring) / (top - ring);
                for (int s = 0; s < clay.Segments; s++)
                {
                    float wobble = 1f + 0.25f * t * (1f + (float)Math.Sin(3.0 * clay.SegmentAngle(s)));
                    float outer = clay.Outer(r, s) * wobble;
                    float inner = clay.Inner(r, s) * wobble;
                    clay.SetOuter(r, s, outer);
                    clay.SetInner(r, s, inner);
                }
            }
            clay.Height *= 0.85f;
        }

        private float Ease(float rpm)
        {
            if (rpm < _wheel.MinCenteringRpm) return _settings.StoppedEase;
            float opt = Math.Max(_wheel.OptimalRpm, 1f);
            float t = Math.Min(1f, rpm / opt);
            float ease = 0.5f + 0.5f * t;
            if (rpm > opt)
            {
                float over = (rpm - opt) / Math.Max(1f, _wheel.MaxRpm - opt);
                ease = Math.Max(0.6f, 1f - 0.4f * over);
            }
            return ease;
        }
    }
}
