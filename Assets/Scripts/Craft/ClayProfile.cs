#nullable enable
using System;

namespace Glinianka.Craft
{
    /// <summary>
    /// Dane bryly gliny (ClayMesh z Etapu III, rysunek 4: outerR[], innerR[], rings = 32, segments = 32,
    /// height, dirty). Czysty C# - siatke Unity buduje z tych danych warstwa widoku (CraftView).
    /// <para>
    /// Uklad: srodek glowicy kola w (0, 0, 0), os Y w gore, jednostka metr. Pierscien <c>r</c> lezy na wysokosci
    /// <c>Height * r / (Rings - 1)</c>, segment <c>s</c> pod katem <c>2*pi*s / Segments</c> (x = cos, z = sin).
    /// Promien wewnetrzny 0 oznacza pelna glina (jeszcze nie otwarta).
    /// </para>
    /// </summary>
    public sealed class ClayProfile
    {
        public const int DefaultRings = 32;
        public const int DefaultSegments = 32;

        /// <summary>Limit wierzcholkow siatki gliny (Etap III, zalozenia techniczne).</summary>
        public const int MaxVertices = 4000;

        /// <summary>Najmniejszy promien zewnetrzny [m]; zapobiega zdegenerowanej siatce.</summary>
        public const float MinRadius = 0.002f;

        private readonly float[] _outer;
        private readonly float[] _inner;
        private readonly bool[] _dirtyRings;
        private float _height;

        /// <summary>Licznik zmian ksztaltu: rosnie przy kazdej zmianie promieni lub wysokosci.</summary>
        public int Revision { get; private set; }

        public int Rings { get; }
        public int Segments { get; }

        /// <summary>Wysokosc bryly [m].</summary>
        public float Height
        {
            get => _height;
            set
            {
                float v = value < MinRadius ? MinRadius : value;
                if (Math.Abs(v - _height) < 1e-7f) return;
                _height = v;
                MarkAllDirty();
            }
        }

        /// <summary>Liczba wierzcholkow siatki: powierzchnia zewnetrzna + wewnetrzna (szew segmentu zdublowany dla UV).</summary>
        public int VertexCount => 2 * Rings * (Segments + 1);

        public bool AnyDirty
        {
            get
            {
                for (int i = 0; i < _dirtyRings.Length; i++) if (_dirtyRings[i]) return true;
                return false;
            }
        }

        public ClayProfile(int rings = DefaultRings, int segments = DefaultSegments, float height = 0.1f)
        {
            if (rings < 2) throw new ArgumentOutOfRangeException(nameof(rings), "co najmniej 2 pierscienie");
            if (segments < 3) throw new ArgumentOutOfRangeException(nameof(segments), "co najmniej 3 segmenty");
            if (2 * rings * (segments + 1) > MaxVertices)
                throw new ArgumentOutOfRangeException(nameof(segments), "przekroczony limit " + MaxVertices + " wierzcholkow");
            Rings = rings;
            Segments = segments;
            _outer = new float[rings * segments];
            _inner = new float[rings * segments];
            _dirtyRings = new bool[rings];
            _height = height < MinRadius ? MinRadius : height;
            MarkAllDirty();
        }

        /// <summary>Swieza bryla gliny: walec o zadanym promieniu i wysokosci, lekko zaokraglony u gory.</summary>
        public static ClayProfile CreateLump(float radius, float height, int rings = DefaultRings, int segments = DefaultSegments)
        {
            var p = new ClayProfile(rings, segments, height);
            p.ResetToLump(radius, height);
            return p;
        }

        /// <summary>Przywraca ksztalt swiezej bryly (ResetClay).</summary>
        public void ResetToLump(float radius, float height)
        {
            _height = height < MinRadius ? MinRadius : height;
            for (int r = 0; r < Rings; r++)
            {
                // gorne 20% bryly zaokraglone (cwiartka elipsy), reszta walec
                float t = (float)r / (Rings - 1);
                float shoulder = t <= 0.8f ? 1f : (float)Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow((t - 0.8f) / 0.2f, 2.0)));
                float rr = Math.Max(MinRadius, radius * (0.55f + 0.45f * shoulder));
                for (int s = 0; s < Segments; s++)
                {
                    _outer[Index(r, s)] = rr;
                    _inner[Index(r, s)] = 0f;
                }
            }
            MarkAllDirty();
        }

        public float RingY(int ring) => _height * ring / (Rings - 1);

        /// <summary>Kat segmentu [rad].</summary>
        public float SegmentAngle(int segment) => (float)(2.0 * Math.PI * segment / Segments);

        public float Outer(int ring, int segment) => _outer[Index(ring, Wrap(segment))];

        public float Inner(int ring, int segment) => _inner[Index(ring, Wrap(segment))];

        /// <summary>Ustawia promien zewnetrzny; nie mniej niz promien wewnetrzny + <see cref="MinRadius"/>.</summary>
        public void SetOuter(int ring, int segment, float radius)
        {
            int i = Index(ring, Wrap(segment));
            float v = Math.Max(radius, _inner[i] + MinRadius);
            if (v < MinRadius || float.IsNaN(v)) v = MinRadius;
            if (Math.Abs(v - _outer[i]) < 1e-7f) return;
            _outer[i] = v;
            _dirtyRings[ring] = true;
            Revision++;
        }

        /// <summary>Ustawia promien wewnetrzny (0 = pelna glina); nie wiecej niz promien zewnetrzny - <see cref="MinRadius"/>.</summary>
        public void SetInner(int ring, int segment, float radius)
        {
            int i = Index(ring, Wrap(segment));
            float v = Math.Min(radius, _outer[i] - MinRadius);
            if (v < 0f || float.IsNaN(v)) v = 0f;
            if (Math.Abs(v - _inner[i]) < 1e-7f) return;
            _inner[i] = v;
            _dirtyRings[ring] = true;
            Revision++;
        }

        /// <summary>Grubosc scianki [m]; dla pelnej gliny (inner = 0) rowna promieniowi zewnetrznemu.</summary>
        public float WallThickness(int ring, int segment)
        {
            int i = Index(ring, Wrap(segment));
            return _outer[i] - _inner[i];
        }

        /// <summary>Promien zewnetrzny na wysokosci y [m] i pod katem [rad]; interpolacja dwuliniowa.</summary>
        public float RadiusAt(float y, float angle) => Sample(_outer, y, angle);

        /// <summary>Promien wewnetrzny na wysokosci y [m] i pod katem [rad]; 0 nad i pod bryla.</summary>
        public float InnerRadiusAt(float y, float angle) => Sample(_inner, y, angle);

        /// <summary>Wysokosc przeliczona na (ulamkowy) numer pierscienia, przycieta do [0, Rings-1].</summary>
        public float RingAt(float y)
        {
            float f = _height <= 0f ? 0f : y / _height * (Rings - 1);
            return f < 0f ? 0f : (f > Rings - 1 ? Rings - 1 : f);
        }

        /// <summary>Mapa grubosci scianek [m], pierscien po pierscieniu (Rings * Segments).</summary>
        public float[] ThicknessMap()
        {
            var map = new float[_outer.Length];
            for (int i = 0; i < map.Length; i++) map[i] = _outer[i] - _inner[i];
            return map;
        }

        /// <summary>
        /// Objetosc gliny [m^3]: pole przekroju pierscienia (wielokat zewnetrzny minus wewnetrzny)
        /// calkowane metoda trapezow po wysokosci.
        /// </summary>
        public float Volume()
        {
            if (Rings < 2) return 0f;
            double dy = _height / (Rings - 1);
            double dTheta = 2.0 * Math.PI / Segments;
            double prev = RingArea(0, dTheta);
            double volume = 0.0;
            for (int r = 1; r < Rings; r++)
            {
                double area = RingArea(r, dTheta);
                volume += 0.5 * (prev + area) * dy;
                prev = area;
            }
            return (float)volume;
        }

        /// <summary>Sredni promien zewnetrzny pierscienia [m].</summary>
        public float MeanOuter(int ring)
        {
            double sum = 0.0;
            for (int s = 0; s < Segments; s++) sum += _outer[Index(ring, s)];
            return (float)(sum / Segments);
        }

        /// <summary>Sredni promien wewnetrzny pierscienia [m].</summary>
        public float MeanInner(int ring)
        {
            double sum = 0.0;
            for (int s = 0; s < Segments; s++) sum += _inner[Index(ring, s)];
            return (float)(sum / Segments);
        }

        public bool IsRingDirty(int ring) => _dirtyRings[ring];

        public void MarkRingDirty(int ring) => _dirtyRings[ring] = true;

        public void MarkAllDirty()
        {
            Revision++;
            for (int i = 0; i < _dirtyRings.Length; i++) _dirtyRings[i] = true;
        }

        /// <summary>Wywoluje widok po przebudowie siatki (ClayMesh.Rebuild przebudowuje tylko zmienione pierscienie).</summary>
        public void ClearDirty()
        {
            for (int i = 0; i < _dirtyRings.Length; i++) _dirtyRings[i] = false;
        }

        public ClayProfile Clone()
        {
            var copy = new ClayProfile(Rings, Segments, _height);
            copy.CopyFrom(this);
            return copy;
        }

        /// <summary>Kopiuje ksztalt z innego profilu o tych samych wymiarach (stos cofania).</summary>
        public void CopyFrom(ClayProfile other)
        {
            if (other.Rings != Rings || other.Segments != Segments)
                throw new ArgumentException("Profil o innych wymiarach", nameof(other));
            Array.Copy(other._outer, _outer, _outer.Length);
            Array.Copy(other._inner, _inner, _inner.Length);
            _height = other._height;
            MarkAllDirty();
        }

        /// <summary>Migawka do zapisu (SessionData.claySnapshot): naglowek + wysokosc + promienie.</summary>
        public byte[] ToBytes()
        {
            int count = _outer.Length;
            var bytes = new byte[12 + 4 + count * 8];
            int o = 0;
            Write(bytes, ref o, Rings);
            Write(bytes, ref o, Segments);
            Write(bytes, ref o, 1); // wersja formatu
            Write(bytes, ref o, _height);
            for (int i = 0; i < count; i++) Write(bytes, ref o, _outer[i]);
            for (int i = 0; i < count; i++) Write(bytes, ref o, _inner[i]);
            return bytes;
        }

        /// <summary>Odczyt migawki; null, gdy dane sa uszkodzone.</summary>
        public static ClayProfile? FromBytes(byte[]? bytes)
        {
            if (bytes == null || bytes.Length < 16) return null;
            int o = 0;
            int rings = BitConverter.ToInt32(bytes, o); o += 4;
            int segments = BitConverter.ToInt32(bytes, o); o += 4;
            int version = BitConverter.ToInt32(bytes, o); o += 4;
            if (version != 1 || rings < 2 || segments < 3 || 2 * rings * (segments + 1) > MaxVertices) return null;
            int count = rings * segments;
            if (bytes.Length != 16 + count * 8) return null;
            float height = BitConverter.ToSingle(bytes, o); o += 4;
            var p = new ClayProfile(rings, segments, height);
            for (int i = 0; i < count; i++) { p._outer[i] = BitConverter.ToSingle(bytes, o); o += 4; }
            for (int i = 0; i < count; i++) { p._inner[i] = BitConverter.ToSingle(bytes, o); o += 4; }
            p.MarkAllDirty();
            return p;
        }

        private double RingArea(int ring, double dTheta)
        {
            double sum = 0.0;
            for (int s = 0; s < Segments; s++)
            {
                double ro = _outer[Index(ring, s)];
                double ri = _inner[Index(ring, s)];
                sum += ro * ro - ri * ri;
            }
            // pole wielokata gwiazdzistego ~ sum(0.5 * r^2 * dTheta) (dla malych katow)
            return 0.5 * sum * dTheta;
        }

        private float Sample(float[] data, float y, float angle)
        {
            if (y < 0f || y > _height) return 0f;
            float rf = RingAt(y);
            int r0 = (int)Math.Floor(rf);
            int r1 = Math.Min(r0 + 1, Rings - 1);
            float tr = rf - r0;

            double a = angle % (2.0 * Math.PI);
            if (a < 0) a += 2.0 * Math.PI;
            float sf = (float)(a / (2.0 * Math.PI) * Segments);
            int s0 = (int)Math.Floor(sf) % Segments;
            int s1 = (s0 + 1) % Segments;
            float ts = sf - (float)Math.Floor(sf);

            float v00 = data[Index(r0, s0)], v01 = data[Index(r0, s1)];
            float v10 = data[Index(r1, s0)], v11 = data[Index(r1, s1)];
            float a0 = v00 + (v01 - v00) * ts;
            float a1 = v10 + (v11 - v10) * ts;
            return a0 + (a1 - a0) * tr;
        }

        private int Index(int ring, int segment)
        {
            if ((uint)ring >= (uint)Rings) throw new ArgumentOutOfRangeException(nameof(ring));
            return ring * Segments + segment;
        }

        private int Wrap(int segment)
        {
            int s = segment % Segments;
            return s < 0 ? s + Segments : s;
        }

        private static void Write(byte[] b, ref int o, int v)
        {
            byte[] x = BitConverter.GetBytes(v);
            Buffer.BlockCopy(x, 0, b, o, 4);
            o += 4;
        }

        private static void Write(byte[] b, ref int o, float v)
        {
            byte[] x = BitConverter.GetBytes(v);
            Buffer.BlockCopy(x, 0, b, o, 4);
            o += 4;
        }
    }
}
