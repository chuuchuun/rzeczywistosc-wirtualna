#nullable enable
using System;
using System.Numerics;

namespace Glinianka.Craft
{
    /// <summary>
    /// Kontakt narzedzia z glina: srodek glowicy narzedzia (kula) w ukladzie gliny i jej promien.
    /// Na obracajacym sie kole narzedzie dziala na caly obwod (zakreslony pierscien), na stojacym - tylko lokalnie.
    /// </summary>
    public struct ToolContact
    {
        public Vector3 Center;
        public float Radius;
        public bool Spinning;

        public ToolContact(Vector3 center, float radius, bool spinning)
        {
            Center = center;
            Radius = radius;
            Spinning = spinning;
        }
    }

    /// <summary>
    /// Przeklada kontakt narzedzia na zmiane profilu (Etap III: ClayDeformer - Press, Cut, AddClay, Smooth, Undo;
    /// stos cofania 20 krokow). Jeden krok cofania = jedno pociagniecie (od wcisniecia do puszczenia RT/RG).
    /// </summary>
    public sealed class ClayDeformer
    {
        public const int UndoCapacity = 20;

        private readonly ClayProfile _clay;
        private readonly ClayPhysics _physics;
        private readonly ClayProfile[] _undo;
        private int _undoStart;
        private int _undoCount;
        private readonly float[] _tmpOuter;
        private readonly float[] _tmpInner;
        private readonly bool[] _touched;

        public ClayDeformer(ClayProfile clay, ClayPhysics physics)
        {
            _clay = clay;
            _physics = physics;
            _undo = new ClayProfile[UndoCapacity];
            _tmpOuter = new float[clay.Rings * clay.Segments];
            _tmpInner = new float[clay.Rings * clay.Segments];
            _touched = new bool[clay.Rings * clay.Segments];
        }

        public ClayProfile Clay => _clay;

        /// <summary>Liczba krokow, ktore mozna cofnac (0..20).</summary>
        public int UndoCount => _undoCount;

        /// <summary>Szybkosc doklejania gliny przy RG [m promienia na sekunde].</summary>
        public float AddClayRate { get; set; } = 0.01f;

        /// <summary>Poczatek pociagniecia: zapamietuje ksztalt do cofniecia (najstarszy krok wypada po 20).</summary>
        public void BeginStroke()
        {
            int slot;
            if (_undoCount < UndoCapacity)
            {
                slot = (_undoStart + _undoCount) % UndoCapacity;
                _undoCount++;
            }
            else
            {
                slot = _undoStart;
                _undoStart = (_undoStart + 1) % UndoCapacity;
            }
            if (_undo[slot] == null) _undo[slot] = _clay.Clone();
            else _undo[slot].CopyFrom(_clay);
        }

        /// <summary>Cofa ostatnie pociagniecie; false, gdy nie ma czego cofnac.</summary>
        public bool Undo()
        {
            if (_undoCount == 0) return false;
            _undoCount--;
            int slot = (_undoStart + _undoCount) % UndoCapacity;
            _clay.CopyFrom(_undo[slot]);
            _physics.ClearCollapse();
            return true;
        }

        public void ClearUndo()
        {
            _undoStart = 0;
            _undoCount = 0;
        }

        /// <summary>
        /// Docisk (walek, dlonie): przesuwa powierzchnie gliny do krawedzi narzedzia, a wycisnieta glina
        /// podnosi bryle (zachowanie objetosci). Narzedzie w srodku bryly otwiera ja od gory.
        /// </summary>
        /// <returns>czy ksztalt sie zmienil</returns>
        public bool Press(ToolContact contact, float amount)
        {
            if (_physics.IsCollapsed || amount <= 0f) return false;
            float volume = _clay.Volume();
            bool changed = Push(contact, amount);
            if (changed) _physics.ConserveVolume(_clay, volume);
            return changed;
        }

        /// <summary>Ciecie (petla, rylec): usuwa glina w zasiegu narzedzia; objetosc maleje.</summary>
        public bool Cut(ToolContact contact, float amount)
        {
            if (_physics.IsCollapsed || amount <= 0f) return false;
            return Push(contact, amount);
        }

        /// <summary>Doklejanie gliny (RG) na zewnetrznej powierzchni w zasiegu narzedzia.</summary>
        public bool AddClay(ToolContact contact, float dt)
        {
            if (_physics.IsCollapsed || dt <= 0f) return false;
            return Run(Op.AddClay, contact, AddClayRate * dt, topDown: false);
        }

        /// <summary>Wygladzanie (gladzik): promienie w zasiegu narzedzia zblizaja sie do sredniej sasiadow.</summary>
        public bool Smooth(ToolContact contact, float amount)
        {
            if (_physics.IsCollapsed || amount <= 0f) return false;
            Array.Clear(_touched, 0, _touched.Length);
            if (!Run(Op.SmoothCollect, contact, amount, topDown: false)) return false;

            // zapis po obliczeniu wszystkich srednich (bez wplywu kolejnosci)
            int segs = _clay.Segments;
            for (int i = 0; i < _touched.Length; i++)
            {
                if (!_touched[i]) continue;
                _clay.SetOuter(i / segs, i % segs, _tmpOuter[i]);
                _clay.SetInner(i / segs, i % segs, _tmpInner[i]);
            }
            return true;
        }

        /// <summary>
        /// Wspolna czesc docisku i ciecia: powierzchnia (zewnetrzna lub wewnetrzna - ta, przy ktorej jest
        /// narzedzie) przesuwa sie o ulamek <paramref name="amount"/> drogi do krawedzi narzedzia.
        /// Od gory w dol: otwarcie pierscienia wyzej odblokowuje otwarcie nastepnego w tej samej klatce.
        /// </summary>
        private bool Push(ToolContact contact, float amount) => Run(Op.Push, contact, amount, topDown: true);

        private enum Op { Push, AddClay, SmoothCollect }

        /// <summary>Jedna komorka (pierscien, segment) z odcinkiem [lo, hi] zajetym przez narzedzie.</summary>
        private bool ApplyCell(Op op, int r, int s, float lo, float hi, float c, float falloff, float radius, float amount)
        {
            float outer = _clay.Outer(r, s);
            float inner = _clay.Inner(r, s);
            switch (op)
            {
                case Op.Push:
                {
                    if (hi <= inner || lo >= outer) return false; // narzedzie w pustym wnetrzu albo obok bryly
                    float k = amount * falloff;
                    bool open = inner > 0f;
                    bool fromOutside = open ? c >= 0.5f * (inner + outer) : c >= 0.5f * outer;
                    if (fromOutside)
                    {
                        if (lo >= outer) return false;
                        _clay.SetOuter(r, s, outer + (lo - outer) * k);
                        return true;
                    }
                    // od srodka: poszerzanie wnetrza; pelna bryle mozna otworzyc tylko od gory i nie w dnie
                    if (!open)
                    {
                        if (_physics.IsFloorRing(_clay, r)) return false;
                        bool reachable = r == _clay.Rings - 1 || _clay.Inner(r + 1, s) > 0f;
                        if (!reachable) return false;
                    }
                    if (hi <= inner) return false;
                    _clay.SetInner(r, s, inner + (hi - inner) * k);
                    return true;
                }
                case Op.AddClay:
                {
                    // tylko gdy narzedzie jest przy zewnetrznej powierzchni
                    if (hi < outer - radius || lo > outer + radius) return false;
                    _clay.SetOuter(r, s, outer + amount * falloff);
                    return true;
                }
                default: // Op.SmoothCollect
                {
                    int rings = _clay.Rings;
                    int i = r * _clay.Segments + s;
                    int rd = Math.Max(0, r - 1), ru = Math.Min(rings - 1, r + 1);
                    float avgO = (_clay.Outer(rd, s) + _clay.Outer(ru, s) + _clay.Outer(r, s - 1) + _clay.Outer(r, s + 1)) * 0.25f;
                    float avgI = (_clay.Inner(rd, s) + _clay.Inner(ru, s) + _clay.Inner(r, s - 1) + _clay.Inner(r, s + 1)) * 0.25f;
                    float k = amount * falloff;
                    _tmpOuter[i] = outer + (avgO - outer) * k;
                    // wnetrze wygladzamy tylko tam, gdzie juz jest otwarte (gladzik nie otwiera bryly)
                    _tmpInner[i] = inner > 0f ? inner + (avgI - inner) * k : 0f;
                    _touched[i] = true;
                    return true;
                }
            }
        }

        /// <summary>
        /// Dla kazdego pierscienia w zasiegu kuli narzedzia i kazdego segmentu wyznacza odcinek [lo, hi] promienia,
        /// ktory narzedzie zajmuje. Na obracajacym sie kole jest to zakreslony pierscien [d - r, d + r] (caly obwod),
        /// na stojacym - przeciecie kuli z promieniem segmentu. Bez alokacji (wolane co klatke).
        /// </summary>
        private bool Run(Op op, ToolContact contact, float amount, bool topDown)
        {
            float radius = contact.Radius;
            if (radius <= 0f) return false;
            Vector3 p = contact.Center;
            float d = (float)Math.Sqrt(p.X * p.X + p.Z * p.Z);
            int rings = _clay.Rings, segs = _clay.Segments;
            bool changed = false;

            int first = topDown ? rings - 1 : 0;
            int step = topDown ? -1 : 1;
            for (int n = 0; n < rings; n++)
            {
                int r = first + n * step;
                float dy = _clay.RingY(r) - p.Y;
                if (Math.Abs(dy) >= radius) continue;
                float slice = (float)Math.Sqrt(radius * radius - dy * dy); // promien przekroju kuli na tej wysokosci
                float falloff = slice / radius;                             // 1 w srodku, 0 na brzegu kuli

                if (contact.Spinning)
                {
                    float lo = Math.Max(0f, d - slice), hi = d + slice;
                    for (int s = 0; s < segs; s++) changed |= ApplyCell(op, r, s, lo, hi, d, falloff, radius, amount);
                    continue;
                }

                for (int s = 0; s < segs; s++)
                {
                    float a = _clay.SegmentAngle(s);
                    float c = p.X * (float)Math.Cos(a) + p.Z * (float)Math.Sin(a); // rzut srodka na promien segmentu
                    float perp2 = d * d - c * c;                                   // kwadrat odleglosci srodka od promienia
                    float h2 = slice * slice - perp2;
                    if (h2 <= 0f) continue;
                    float h = (float)Math.Sqrt(h2);
                    float hi = c + h;
                    if (hi <= 0f) continue;                                        // narzedzie po drugiej stronie osi
                    changed |= ApplyCell(op, r, s, Math.Max(0f, c - h), hi, c, falloff * h / slice, radius, amount);
                }
            }
            return changed;
        }
    }
}
