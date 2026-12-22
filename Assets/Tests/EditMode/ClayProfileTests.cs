#nullable enable
using System;
using Glinianka.Craft;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class ClayProfileTests
    {
        [Test]
        public void DefaultProfile_FitsVertexBudget()
        {
            var p = ClayProfile.CreateLump(0.065f, 0.1f);
            Assert.AreEqual(32, p.Rings);
            Assert.AreEqual(32, p.Segments);
            Assert.LessOrEqual(p.VertexCount, ClayProfile.MaxVertices);
            Assert.Greater(p.VertexCount, 1500, "okolo 2 tys. wierzcholkow (Etap III)");
        }

        [Test]
        public void Constructor_RejectsOverBudgetMesh()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClayProfile(64, 64));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClayProfile(1, 32));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ClayProfile(32, 2));
        }

        [Test]
        public void Lump_IsSolidRotationalCylinderWithRoundedTop()
        {
            var p = ClayProfile.CreateLump(0.065f, 0.1f);
            Assert.AreEqual(0.065f, p.Outer(0, 0), 1e-6f);
            Assert.AreEqual(0f, p.Inner(0, 0));
            for (int s = 1; s < p.Segments; s++) Assert.AreEqual(p.Outer(10, 0), p.Outer(10, s), 1e-6f);
            Assert.Less(p.Outer(p.Rings - 1, 0), p.Outer(0, 0), "gora zaokraglona");
            Assert.AreEqual(0.1f, p.RingY(p.Rings - 1), 1e-6f);
        }

        [Test]
        public void Volume_OfCylinderMatchesFormula()
        {
            var p = new ClayProfile(16, 32, 0.2f);
            for (int r = 0; r < p.Rings; r++)
                for (int s = 0; s < p.Segments; s++) p.SetOuter(r, s, 0.05f);
            double expected = Math.PI * 0.05 * 0.05 * 0.2;
            // wielokat 32-katny ma ~0.6% mniejsze pole niz okrag
            Assert.AreEqual(expected, p.Volume(), expected * 0.01);
        }

        [Test]
        public void Volume_HollowSubtractsInside()
        {
            var p = new ClayProfile(8, 32, 0.1f);
            for (int r = 0; r < p.Rings; r++)
                for (int s = 0; s < p.Segments; s++) { p.SetOuter(r, s, 0.05f); p.SetInner(r, s, 0.04f); }
            double expected = Math.PI * (0.05 * 0.05 - 0.04 * 0.04) * 0.1;
            Assert.AreEqual(expected, p.Volume(), expected * 0.01);
        }

        [Test]
        public void SetInnerAndOuter_KeepWallAtLeastMinRadius()
        {
            var p = ClayProfile.CreateLump(0.05f, 0.1f);
            p.SetInner(3, 0, 0.08f);
            Assert.AreEqual(0.05f - ClayProfile.MinRadius, p.Inner(3, 0), 1e-6f);
            p.SetOuter(3, 0, 0.0f);
            Assert.AreEqual(p.Inner(3, 0) + ClayProfile.MinRadius, p.Outer(3, 0), 1e-6f);
            p.SetInner(4, 0, -1f);
            Assert.AreEqual(0f, p.Inner(4, 0));
            p.SetOuter(4, 0, float.NaN);
            Assert.AreEqual(ClayProfile.MinRadius, p.Outer(4, 0), 1e-6f);
        }

        [Test]
        public void Segments_WrapAround()
        {
            var p = ClayProfile.CreateLump(0.05f, 0.1f);
            p.SetOuter(2, -1, 0.03f);
            Assert.AreEqual(0.03f, p.Outer(2, p.Segments - 1), 1e-6f);
            Assert.AreEqual(0.03f, p.Outer(2, 2 * p.Segments - 1), 1e-6f);
        }

        [Test]
        public void RadiusAt_InterpolatesBetweenRingsAndSegments()
        {
            var p = new ClayProfile(2, 4, 1f);
            for (int s = 0; s < 4; s++) { p.SetOuter(0, s, 0.1f); p.SetOuter(1, s, 0.3f); }
            Assert.AreEqual(0.2f, p.RadiusAt(0.5f, 0f), 1e-5f);

            p.SetOuter(0, 1, 0.5f); // segment 1 pod katem pi/2
            Assert.AreEqual(0.3f, p.RadiusAt(0f, (float)(Math.PI / 4)), 1e-5f);
            Assert.AreEqual(0f, p.RadiusAt(1.5f, 0f), "nad bryla nie ma gliny");
            Assert.AreEqual(0f, p.RadiusAt(-0.1f, 0f));
        }

        [Test]
        public void DirtyRings_TrackOnlyChangedRings()
        {
            var p = ClayProfile.CreateLump(0.05f, 0.1f);
            Assert.IsTrue(p.AnyDirty, "nowa bryla wymaga pelnej przebudowy");
            p.ClearDirty();
            Assert.IsFalse(p.AnyDirty);

            p.SetOuter(5, 3, 0.04f);
            Assert.IsTrue(p.IsRingDirty(5));
            Assert.IsFalse(p.IsRingDirty(4));
            Assert.IsFalse(p.IsRingDirty(6));

            p.ClearDirty();
            p.SetOuter(5, 3, 0.04f); // ta sama wartosc
            Assert.IsFalse(p.AnyDirty);

            p.Height = 0.2f; // zmiana wysokosci przesuwa wszystkie pierscienie
            for (int r = 0; r < p.Rings; r++) Assert.IsTrue(p.IsRingDirty(r));
        }

        [Test]
        public void ThicknessMap_IsOuterMinusInner()
        {
            var p = ClayProfile.CreateLump(0.05f, 0.1f);
            p.SetInner(7, 2, 0.04f);
            float[] map = p.ThicknessMap();
            Assert.AreEqual(p.Rings * p.Segments, map.Length);
            Assert.AreEqual(0.01f, map[7 * p.Segments + 2], 1e-6f);
            Assert.AreEqual(p.WallThickness(7, 2), map[7 * p.Segments + 2], 1e-7f);
        }

        [Test]
        public void CloneAndCopyFrom_AreIndependent()
        {
            var p = ClayProfile.CreateLump(0.05f, 0.1f);
            var c = p.Clone();
            p.SetOuter(1, 1, 0.02f);
            Assert.AreEqual(0.05f, c.Outer(1, 1), 1e-6f);
            c.CopyFrom(p);
            Assert.AreEqual(0.02f, c.Outer(1, 1), 1e-6f);
            Assert.Throws<ArgumentException>(() => c.CopyFrom(new ClayProfile(8, 8)));
        }

        [Test]
        public void Bytes_RoundTrip()
        {
            var p = ClayProfile.CreateLump(0.06f, 0.12f);
            p.SetInner(10, 4, 0.03f);
            p.SetOuter(20, 9, 0.045f);
            var back = ClayProfile.FromBytes(p.ToBytes());
            Assert.IsNotNull(back);
            Assert.AreEqual(p.Height, back!.Height, 1e-7f);
            Assert.AreEqual(p.Inner(10, 4), back.Inner(10, 4), 1e-7f);
            Assert.AreEqual(p.Outer(20, 9), back.Outer(20, 9), 1e-7f);
            Assert.AreEqual(p.Volume(), back.Volume(), 1e-9f);
        }

        [Test]
        public void FromBytes_RejectsCorruptData()
        {
            Assert.IsNull(ClayProfile.FromBytes(null));
            Assert.IsNull(ClayProfile.FromBytes(new byte[3]));
            byte[] good = ClayProfile.CreateLump(0.05f, 0.1f).ToBytes();
            var truncated = new byte[good.Length - 4];
            Array.Copy(good, truncated, truncated.Length);
            Assert.IsNull(ClayProfile.FromBytes(truncated), "uciete dane");
            byte[] badVersion = (byte[])good.Clone();
            badVersion[8] = 9;
            Assert.IsNull(ClayProfile.FromBytes(badVersion));
        }
    }
}
