#nullable enable
using System;
using System.Numerics;

namespace Glinianka.Craft
{
    /// <summary>
    /// Geometria siatki gliny z <see cref="ClayProfile"/> (czysty C#, testowalny bez Unity): wierzcholki, normalne, UV
    /// i trojkaty dla trzech poziomow LOD. Widok Unity (ClayMeshView) tylko kopiuje tablice do Mesh.
    /// <para>
    /// Uklad wierzcholkow: powierzchnia zewnetrzna (Rings x (Segments + 1), szew zdublowany dla UV), potem wewnetrzna
    /// (tak samo). Pelna glina ma promien wewnetrzny 0, wiec wnetrze zapada sie do osi i tworzy gorna pokrywe / dno
    /// wnetrza. Brzeg (rim) laczy gorny pierscien zewnetrzny z wewnetrznym.
    /// </para>
    /// <para>
    /// Kolejnosc trojkatow zgodna z Unity: przod sciany = wierzcholki zgodnie z ruchem wskazowek zegara patrzac od
    /// przodu, czyli normalna sciany = cross(b - a, c - a) wskazuje na zewnatrz (do patrzacego).
    /// </para>
    /// </summary>
    public sealed class ClayMeshData
    {
        public const int LodCount = 3;

        private readonly ClayProfile _clay;
        private readonly int[][] _triangles = new int[LodCount][];
        private readonly bool[] _ringsToUpdate;

        public ClayMeshData(ClayProfile clay)
        {
            _clay = clay;
            int perSurface = clay.Rings * (clay.Segments + 1);
            Vertices = new Vector3[2 * perSurface];
            Normals = new Vector3[2 * perSurface];
            Uv = new Vector2[2 * perSurface];
            _ringsToUpdate = new bool[clay.Rings];
            BuildUv();
            for (int lod = 0; lod < LodCount; lod++) _triangles[lod] = BuildTriangles(SegmentStride(lod));
            clay.MarkAllDirty();
            Update();
        }

        public ClayProfile Clay => _clay;
        public Vector3[] Vertices { get; }
        public Vector3[] Normals { get; }
        public Vector2[] Uv { get; }
        public int VertexCount => Vertices.Length;

        /// <summary>Ile pierscieni przeliczylo ostatnie <see cref="Update"/> (do pomiaru: tylko zmienione + sasiedzi).</summary>
        public int LastUpdatedRings { get; private set; }

        /// <summary>Krok segmentow dla poziomu LOD: 1, 2, 4.</summary>
        public static int SegmentStride(int lod) => 1 << Math.Max(0, Math.Min(LodCount - 1, lod));

        /// <summary>Trojkaty poziomu LOD (0 = pelna siatka). Tablica wspoldzielona - nie modyfikowac.</summary>
        public int[] Triangles(int lod) => _triangles[Math.Max(0, Math.Min(LodCount - 1, lod))];

        public int OuterIndex(int ring, int segment) => ring * (_clay.Segments + 1) + segment;
        public int InnerIndex(int ring, int segment) => _clay.Rings * (_clay.Segments + 1) + ring * (_clay.Segments + 1) + segment;

        /// <summary>
        /// Przelicza pierscienie oznaczone w profilu jako zmienione (oraz ich sasiadow - normalne zaleza od nachylenia)
        /// i czysci flagi profilu. Zwraca true, gdy cokolwiek sie zmienilo.
        /// </summary>
        public bool Update()
        {
            int rings = _clay.Rings;
            Array.Clear(_ringsToUpdate, 0, rings);
            bool any = false;
            for (int r = 0; r < rings; r++)
            {
                if (!_clay.IsRingDirty(r)) continue;
                any = true;
                for (int k = Math.Max(0, r - 1); k <= Math.Min(rings - 1, r + 1); k++) _ringsToUpdate[k] = true;
            }
            LastUpdatedRings = 0;
            if (!any) return false;

            for (int r = 0; r < rings; r++)
            {
                if (!_ringsToUpdate[r]) continue;
                LastUpdatedRings++;
                UpdateRing(r);
            }
            _clay.ClearDirty();
            return true;
        }

        /// <summary>Promien najszerszego miejsca i wysokosc - do granic siatki.</summary>
        public (float maxRadius, float height) Extent()
        {
            float max = 0f;
            for (int r = 0; r < _clay.Rings; r++)
                for (int s = 0; s < _clay.Segments; s++) max = Math.Max(max, _clay.Outer(r, s));
            return (max, _clay.Height);
        }

        private void UpdateRing(int r)
        {
            int segs = _clay.Segments;
            float y = _clay.RingY(r);
            for (int s = 0; s <= segs; s++)
            {
                int sw = s == segs ? 0 : s; // szew: ta sama geometria co segment 0
                float angle = (float)(2.0 * Math.PI * s / segs);
                float cos = (float)Math.Cos(angle), sin = (float)Math.Sin(angle);

                float ro = _clay.Outer(r, sw);
                float ri = _clay.Inner(r, sw);
                Vertices[OuterIndex(r, s)] = new Vector3(ro * cos, y, ro * sin);
                Vertices[InnerIndex(r, s)] = new Vector3(ri * cos, y, ri * sin);

                Normals[OuterIndex(r, s)] = SurfaceNormal(r, sw, cos, sin, inner: false);
                Normals[InnerIndex(r, s)] = SurfaceNormal(r, sw, cos, sin, inner: true);
            }
        }

        /// <summary>
        /// Normalna powierzchni obrotowej P(theta, y) = (r cos, y, r sin): n = cross(dP/dy, dP/dtheta)
        /// (na zewnatrz dla powierzchni zewnetrznej; wnetrze - przeciwnie, do osi). Pochodne roznicami centralnymi.
        /// </summary>
        private Vector3 SurfaceNormal(int r, int s, float cos, float sin, bool inner)
        {
            int rings = _clay.Rings;
            float dy = _clay.Height / (rings - 1);
            int rd = Math.Max(0, r - 1), ru = Math.Min(rings - 1, r + 1);
            float dTheta = (float)(2.0 * Math.PI / _clay.Segments);

            float rad = inner ? _clay.Inner(r, s) : _clay.Outer(r, s);
            float radUp = inner ? _clay.Inner(ru, s) : _clay.Outer(ru, s);
            float radDown = inner ? _clay.Inner(rd, s) : _clay.Outer(rd, s);
            float radNext = inner ? _clay.Inner(r, s + 1) : _clay.Outer(r, s + 1);
            float radPrev = inner ? _clay.Inner(r, s - 1) : _clay.Outer(r, s - 1);

            float rY = ru == rd || dy <= 0f ? 0f : (radUp - radDown) / ((ru - rd) * dy);
            float rT = (radNext - radPrev) / (2f * dTheta);

            var dPdy = new Vector3(rY * cos, 1f, rY * sin);
            var dPdt = new Vector3(rT * cos - rad * sin, 0f, rT * sin + rad * cos);
            Vector3 n = Vector3.Cross(dPdy, dPdt);
            float len = n.Length();
            if (len < 1e-9f) return inner ? Vector3.UnitY : new Vector3(cos, 0f, sin); // wnetrze zapadniete do osi: dno patrzy w gore
            n /= len;
            return inner ? -n : n;
        }

        private void BuildUv()
        {
            int rings = _clay.Rings, segs = _clay.Segments;
            for (int r = 0; r < rings; r++)
            {
                float v = (float)r / (rings - 1);
                for (int s = 0; s <= segs; s++)
                {
                    float u = (float)s / segs;
                    Uv[OuterIndex(r, s)] = new Vector2(u, v);
                    Uv[InnerIndex(r, s)] = new Vector2(u, v);
                }
            }
        }

        private int[] BuildTriangles(int stride)
        {
            int rings = _clay.Rings, segs = _clay.Segments;
            int columns = (segs + stride - 1) / stride; // ostatni krok przyciety do szwu
            // 2 powierzchnie x (rings-1) x columns quadow + brzeg (columns quadow); 6 indeksow na quad
            var tri = new int[(2 * (rings - 1) + 1) * columns * 6];
            int t = 0;
            for (int r = 0; r < rings - 1; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int s0 = c * stride, s1 = Math.Min(segs, s0 + stride);
                    // zewnetrzna: a(r,s0) b(r,s1) c(r+1,s0) d(r+1,s1) -> (a, c, d), (a, d, b)
                    int a = OuterIndex(r, s0), b = OuterIndex(r, s1), cc = OuterIndex(r + 1, s0), d = OuterIndex(r + 1, s1);
                    tri[t++] = a; tri[t++] = cc; tri[t++] = d;
                    tri[t++] = a; tri[t++] = d; tri[t++] = b;
                    // wewnetrzna (ogladana od osi): odwrotna kolejnosc
                    a = InnerIndex(r, s0); b = InnerIndex(r, s1); cc = InnerIndex(r + 1, s0); d = InnerIndex(r + 1, s1);
                    tri[t++] = a; tri[t++] = d; tri[t++] = cc;
                    tri[t++] = a; tri[t++] = b; tri[t++] = d;
                }
            }
            int top = rings - 1;
            for (int c = 0; c < columns; c++)
            {
                int s0 = c * stride, s1 = Math.Min(segs, s0 + stride);
                // brzeg ogladany z gory: (o0, i0, i1), (o0, i1, o1)
                int o0 = OuterIndex(top, s0), o1 = OuterIndex(top, s1), i0 = InnerIndex(top, s0), i1 = InnerIndex(top, s1);
                tri[t++] = o0; tri[t++] = i0; tri[t++] = i1;
                tri[t++] = o0; tri[t++] = i1; tri[t++] = o1;
            }
            if (t != tri.Length) Array.Resize(ref tri, t);
            return tri;
        }
    }
}
