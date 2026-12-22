#nullable enable
using System;
using System.Numerics;
using Glinianka.Craft;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class ClayMeshDataTests
    {
        private static ClayProfile OpenVase()
        {
            var p = new ClayProfile(32, 32, 0.26f);
            for (int r = 0; r < p.Rings; r++)
            {
                float outer = 0.05f + 0.015f * (float)Math.Sin(Math.PI * r / (p.Rings - 1)); // brzuscowaty profil
                for (int s = 0; s < p.Segments; s++)
                {
                    p.SetOuter(r, s, outer);
                    if (r >= 2) p.SetInner(r, s, outer - 0.009f);
                }
            }
            return p;
        }

        private static Vector3 FaceNormal(ClayMeshData m, int[] tri, int t) =>
            Vector3.Cross(m.Vertices[tri[t + 1]] - m.Vertices[tri[t]], m.Vertices[tri[t + 2]] - m.Vertices[tri[t]]);

        [Test]
        public void VertexCount_MatchesProfileAndBudget()
        {
            var m = new ClayMeshData(ClayProfile.CreateLump(0.065f, 0.1f));
            Assert.AreEqual(2 * 32 * 33, m.VertexCount);
            Assert.LessOrEqual(m.VertexCount, ClayProfile.MaxVertices);
            Assert.AreEqual(m.VertexCount, m.Normals.Length);
            Assert.AreEqual(m.VertexCount, m.Uv.Length);
        }

        [Test]
        public void Vertices_FollowProfileRadii()
        {
            var p = OpenVase();
            var m = new ClayMeshData(p);
            Vector3 v = m.Vertices[m.OuterIndex(10, 8)]; // segment 8 z 32 = 90 stopni -> +Z
            Assert.AreEqual(0f, v.X, 1e-5f);
            Assert.AreEqual(p.Outer(10, 8), v.Z, 1e-6f);
            Assert.AreEqual(p.RingY(10), v.Y, 1e-6f);
            Assert.AreEqual(p.Inner(10, 8), m.Vertices[m.InnerIndex(10, 8)].Z, 1e-6f);
            Assert.AreEqual(m.Vertices[m.OuterIndex(10, 0)].X, m.Vertices[m.OuterIndex(10, 32)].X, 1e-6f, "szew = segment 0");
        }

        [Test]
        public void TriangleIndices_AreInRange()
        {
            var m = new ClayMeshData(OpenVase());
            for (int lod = 0; lod < ClayMeshData.LodCount; lod++)
            {
                int[] tri = m.Triangles(lod);
                Assert.AreEqual(0, tri.Length % 3);
                foreach (int i in tri) Assert.That(i, Is.InRange(0, m.VertexCount - 1));
            }
        }

        [Test]
        public void Lod_ReducesTriangles()
        {
            var m = new ClayMeshData(OpenVase());
            int t0 = m.Triangles(0).Length, t1 = m.Triangles(1).Length, t2 = m.Triangles(2).Length;
            Assert.AreEqual(t0 / 2, t1);
            Assert.AreEqual(t0 / 4, t2);
            Assert.AreSame(m.Triangles(2), m.Triangles(7), "poziom przyciety do 2");
        }

        /// <summary>
        /// Najwazniejszy test widoku: przednie sciany (kolejnosc Unity) patrza tam, gdzie normalne wierzcholkow -
        /// na zewnatrz po stronie zewnetrznej, do osi po stronie wewnetrznej, w gore na brzegu.
        /// Inaczej glina bylaby "wywrocona na lewa strone".
        /// </summary>
        [Test]
        public void Winding_FrontFacesAgreeWithNormals()
        {
            var p = OpenVase();
            var m = new ClayMeshData(p);
            int[] tri = m.Triangles(0);
            int perSurface = p.Rings * (p.Segments + 1);
            int checkedOuter = 0, checkedInner = 0, checkedRim = 0;
            for (int t = 0; t < tri.Length; t += 3)
            {
                Vector3 face = FaceNormal(m, tri, t);
                if (face.LengthSquared() < 1e-14f) continue; // zdegenerowane (wnetrze zapadniete do osi)

                bool allOuter = tri[t] < perSurface && tri[t + 1] < perSurface && tri[t + 2] < perSurface;
                bool allInner = tri[t] >= perSurface && tri[t + 1] >= perSurface && tri[t + 2] >= perSurface;
                if (allOuter || allInner)
                {
                    Vector3 vn = m.Normals[tri[t]] + m.Normals[tri[t + 1]] + m.Normals[tri[t + 2]];
                    Assert.Greater(Vector3.Dot(face, vn), 0f, "trojkat " + t / 3 + (allOuter ? " (zewn.)" : " (wewn.)"));
                    if (allOuter) checkedOuter++; else checkedInner++;
                }
                else
                {
                    Assert.Greater(face.Y, 0f, "brzeg patrzy w gore");
                    checkedRim++;
                }
            }
            Assert.Greater(checkedOuter, 1000);
            Assert.Greater(checkedInner, 1000);
            Assert.AreEqual(2 * p.Segments, checkedRim);
        }

        [Test]
        public void Normals_OutsidePointAwayFromAxis_InsideTowardAxis()
        {
            var m = new ClayMeshData(OpenVase());
            Vector3 o = m.Normals[m.OuterIndex(15, 0)];
            Vector3 i = m.Normals[m.InnerIndex(15, 0)];
            Assert.Greater(o.X, 0.9f);
            Assert.Less(i.X, -0.9f);
            Assert.AreEqual(1f, o.Length(), 1e-4f);
        }

        [Test]
        public void SolidLump_TopIsClosedAndFacesUp()
        {
            var m = new ClayMeshData(ClayProfile.CreateLump(0.065f, 0.1f));
            // wnetrze pelnej gliny zapada sie do osi: brzeg tworzy pokrywe od gornego pierscienia do srodka
            Vector3 inner = m.Vertices[m.InnerIndex(31, 5)];
            Assert.AreEqual(0f, inner.X, 1e-7f);
            Assert.AreEqual(0f, inner.Z, 1e-7f);
            Assert.AreEqual(Vector3.UnitY, m.Normals[m.InnerIndex(31, 5)]);
        }

        [Test]
        public void Update_RebuildsOnlyChangedRingsAndNeighbours()
        {
            var p = OpenVase();
            var m = new ClayMeshData(p);
            Assert.IsFalse(p.AnyDirty, "konstruktor przelicza i czysci flagi");
            Assert.IsFalse(m.Update());

            p.SetOuter(10, 3, 0.07f);
            Assert.IsTrue(m.Update());
            Assert.AreEqual(3, m.LastUpdatedRings, "pierscien 10 i sasiedzi 9, 11");
            Vector3 v = m.Vertices[m.OuterIndex(10, 3)];
            Assert.AreEqual(0.07f, new Vector2(v.X, v.Z).Length(), 1e-5f, "nowy promien w siatce");
            Assert.IsFalse(p.AnyDirty);
        }

        [Test]
        public void Update_IsFastEnoughForQuest()
        {
            var p = OpenVase();
            var m = new ClayMeshData(p);
            // najlepsza z kilku serii: odporne na JIT, GC i obciazony runner CI
            const int frames = 50;
            double ms = double.MaxValue;
            for (int batch = 0; batch < 5; batch++)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < frames; i++)
                {
                    p.MarkAllDirty(); // najgorszy przypadek: cala siatka
                    m.Update();
                }
                ms = System.Math.Min(ms, sw.Elapsed.TotalMilliseconds / frames);
            }
            TestContext.WriteLine("pelna przebudowa: " + ms.ToString("0.000") + " ms");
            Assert.Less(ms, 2.0, "budzet 2 ms na pelna przebudowe (lokalnie ~0.4 ms; zwykle zmienia sie tylko kilka pierscieni)");
        }
    }

    public sealed class CraftFrameTests
    {
        [Test]
        public void ClayFrame_RoundTrip()
        {
            var m = new CraftModule();
            m.BeginPhase(StateId.S6);
            m.Wheel.SetSpeed(60f);
            for (int i = 0; i < 10; i++) m.Tick(1f / 60f, false); // kolo obrocone o ~60 stopni
            var p = new Vector3(0.05f, 0.03f, 0.02f);
            Vector3 back = m.FromClayFrame(m.ToClayFrame(p));
            Assert.AreEqual(p.X, back.X, 1e-5f);
            Assert.AreEqual(p.Z, back.Z, 1e-5f);
            Assert.AreNotEqual(p.X, m.ToClayFrame(p).X, "kolo jest obrocone");
        }

        /// <summary>
        /// Na stojacym kole obroconym o 90 stopni ciecie narzedziem w kierunku +X trafia w segment profilu,
        /// ktory widok (obracajacy siatke o kat kola) pokazuje wlasnie w +X.
        /// </summary>
        [Test]
        public void StoppedWheel_CutLandsWhereToolIsInWorld()
        {
            var m = new CraftModule();
            m.SetTaskPattern(new TaskPattern { FreeMode = true });
            m.BeginPhase(StateId.S6);
            m.BeginPhase(StateId.S7);
            m.Wheel.SetSpeed(60f);
            for (int i = 0; i < 15; i++) m.Tick(1f / 60f, false); // 1 obr/s * 0.25 s = 90 stopni
            m.Wheel.SetSpeed(0f);
            float angle = m.Wheel.Angle;
            Assert.AreEqual(Math.PI / 2, angle, 0.05);

            m.SetToolConfig(new ToolConfig { Tool = ToolType.Petla, Size = 0.3f });
            for (int i = 0; i < 60; i++)
            {
                m.SetInput(CraftInput.FromController(1f, 0f, 0f, 0f, true, new Vector3(0.068f, 0.05f, 0f), Quaternion.Identity));
                m.Tick(1f / 60f, false);
            }
            // segment w ukladzie gliny pod katem -90 stopni (= 3/4 obwodu) jest teraz w +X swiata
            int ring = (int)Math.Round(m.Profile.RingAt(0.05f));
            int cutSeg = (int)Math.Round((2 * Math.PI - angle) / (2 * Math.PI) * m.Profile.Segments) % m.Profile.Segments;
            Assert.Less(m.Profile.Outer(ring, cutSeg), 0.064f, "wyciete tam, gdzie jest narzedzie");
            Assert.AreEqual(0.065f, m.Profile.Outer(ring, 0), 1e-6f, "segment 0 (teraz w +Z swiata) nietkniety");
        }
    }
}
