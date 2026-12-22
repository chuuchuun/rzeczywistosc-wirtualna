#nullable enable
using System;
using System.Numerics;
using Glinianka.Craft;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class ClayShapingTests
    {
        private const float Dt = 1f / 60f;

        private static ClayProfile Lump() => ClayProfile.CreateLump(0.065f, 0.10f);

        private static (ClayProfile clay, ClayPhysics physics, ClayDeformer deformer) Setup()
        {
            var clay = Lump();
            var physics = new ClayPhysics();
            return (clay, physics, new ClayDeformer(clay, physics));
        }

        // ---------- ClayDeformer ----------

        [Test]
        public void Cut_FromOutside_OnSpinningWheel_ThinsWholeRingSymmetrically()
        {
            var (clay, _, d) = Setup();
            float before = clay.Volume();
            var contact = new ToolContact(new Vector3(0.07f, 0.05f, 0f), 0.01f, spinning: true); // krawedz glowicy na 6 cm
            for (int i = 0; i < 60; i++) d.Cut(contact, 0.2f);

            int ring = (int)Math.Round(clay.RingAt(0.05f));
            Assert.AreEqual(0.06f, clay.Outer(ring, 0), 0.001f);
            for (int s = 1; s < clay.Segments; s++) Assert.AreEqual(clay.Outer(ring, 0), clay.Outer(ring, s), 1e-6f, "caly obwod");
            Assert.AreEqual(0.065f, clay.Outer(2, 0), 1e-6f, "dol poza zasiegiem bez zmian");
            Assert.Less(clay.Volume(), before, "ciecie usuwa glina");
            Assert.AreEqual(0.10f, clay.Height, 1e-6f, "ciecie nie podnosi bryly");
        }

        [Test]
        public void Cut_OnStoppedWheel_IsLocal()
        {
            var (clay, _, d) = Setup();
            var contact = new ToolContact(new Vector3(0.07f, 0.05f, 0f), 0.01f, spinning: false);
            for (int i = 0; i < 60; i++) d.Cut(contact, 0.2f);
            int ring = (int)Math.Round(clay.RingAt(0.05f));
            Assert.Less(clay.Outer(ring, 0), 0.0605f, "segment pod narzedziem");
            Assert.AreEqual(0.065f, clay.Outer(ring, clay.Segments / 2), 1e-6f, "druga strona bryly nietknieta");
        }

        [Test]
        public void Press_ConservesVolumeByRaisingClay()
        {
            var (clay, _, d) = Setup();
            float before = clay.Volume();
            var contact = new ToolContact(new Vector3(0.075f, 0.05f, 0f), 0.02f, spinning: true);
            for (int i = 0; i < 60; i++) d.Press(contact, 0.2f);
            Assert.AreEqual(before, clay.Volume(), before * 0.002f);
            Assert.Greater(clay.Height, 0.10f, "wycisnieta glina idzie w gore");
        }

        [Test]
        public void Press_AtTopCenter_OpensClayFromTopDown_ButNotTheFloor()
        {
            var (clay, physics, d) = Setup();
            // narzedzie schodzi od gory do dna wzdluz osi
            for (int i = 0; i <= 240; i++)
            {
                float y = clay.Height - (clay.Height - 0.02f) * i / 240f;
                d.Press(new ToolContact(new Vector3(0f, y, 0f), 0.015f, spinning: true), 0.3f);
            }
            int top = clay.Rings - 1;
            Assert.Greater(clay.Inner(top, 0), 0.01f, "gora otwarta");
            Assert.Greater(clay.Inner(top / 2, 0), 0.01f, "srodek otwarty");
            for (int r = 0; r < clay.Rings; r++)
            {
                if (physics.IsFloorRing(clay, r)) Assert.AreEqual(0f, clay.Inner(r, 0), "dno pozostaje pelne (pierscien " + r + ")");
            }
        }

        [Test]
        public void Press_InsideSolidClayBelowUnopenedTop_DoesNotCarveCavity()
        {
            var (clay, _, d) = Setup();
            for (int i = 0; i < 60; i++) d.Press(new ToolContact(new Vector3(0f, 0.04f, 0f), 0.01f, spinning: true), 0.3f);
            for (int r = 0; r < clay.Rings; r++) Assert.AreEqual(0f, clay.Inner(r, 0), "bez otwarcia od gory nie ma wnetrza");
        }

        [Test]
        public void Smooth_ReducesBump()
        {
            var (clay, _, d) = Setup();
            int ring = 12;
            clay.SetOuter(ring, 5, 0.08f);
            float bump = clay.Outer(ring, 5) - clay.Outer(ring, 4);
            var contact = new ToolContact(new Vector3(0.07f, clay.RingY(ring), 0f), 0.02f, spinning: true);
            for (int i = 0; i < 30; i++) d.Smooth(contact, 0.3f);
            Assert.Less(clay.Outer(ring, 5) - clay.Outer(ring, 4), bump * 0.3f);
        }

        [Test]
        public void AddClay_GrowsOuterSurfaceNearTool()
        {
            var (clay, _, d) = Setup();
            float before = clay.Volume();
            var contact = new ToolContact(new Vector3(0.07f, 0.05f, 0f), 0.01f, spinning: true);
            for (int i = 0; i < 60; i++) d.AddClay(contact, Dt);
            int ring = (int)Math.Round(clay.RingAt(0.05f));
            Assert.Greater(clay.Outer(ring, 0), 0.065f + 0.005f);
            Assert.Greater(clay.Volume(), before);
        }

        [Test]
        public void Undo_RestoresStrokesInReverseOrder()
        {
            var (clay, _, d) = Setup();
            var c = new ToolContact(new Vector3(0.07f, 0.05f, 0f), 0.01f, spinning: true);
            int ring = (int)Math.Round(clay.RingAt(0.05f));

            d.BeginStroke();
            d.Cut(c, 0.5f);
            float afterFirst = clay.Outer(ring, 0);
            d.BeginStroke();
            d.Cut(c, 0.5f);
            Assert.Less(clay.Outer(ring, 0), afterFirst);

            Assert.IsTrue(d.Undo());
            Assert.AreEqual(afterFirst, clay.Outer(ring, 0), 1e-7f);
            Assert.IsTrue(d.Undo());
            Assert.AreEqual(0.065f, clay.Outer(ring, 0), 1e-7f);
            Assert.IsFalse(d.Undo());
        }

        [Test]
        public void Undo_KeepsOnlyLast20Strokes()
        {
            var (clay, _, d) = Setup();
            var c = new ToolContact(new Vector3(0.07f, 0.05f, 0f), 0.01f, spinning: true);
            int ring = (int)Math.Round(clay.RingAt(0.05f));
            float[] states = new float[26];
            for (int i = 0; i < 25; i++)
            {
                states[i] = clay.Outer(ring, 0);
                d.BeginStroke();
                d.Cut(c, 0.1f);
            }
            Assert.AreEqual(ClayDeformer.UndoCapacity, d.UndoCount);
            for (int i = 0; i < 20; i++) Assert.IsTrue(d.Undo());
            Assert.IsFalse(d.Undo(), "starsze kroki wypadly");
            Assert.AreEqual(states[5], clay.Outer(ring, 0), 1e-7f, "zostaje stan sprzed 20 ostatnich pociagniec");
        }

        // ---------- ClayPhysics ----------

        [Test]
        public void Resistance_HighWhenWheelStopped()
        {
            var p = new ClayPhysics();
            Assert.Greater(p.Resistance(0f, 1f), p.Resistance(120f, 1f));
            Assert.AreEqual(1f, p.Resistance(120f, 1f), 1e-5f, "optymalne obroty = najmniejszy opor");
            Assert.Greater(p.DeformAmount(Dt, 120f, 1f), p.DeformAmount(Dt, 120f, 0.3f), "mocniejszy docisk szybciej");
            Assert.AreEqual(0f, p.DeformAmount(Dt, 120f, 0f));
        }

        [Test]
        public void Collapse_WhenWallTooThin_RaisedOnceAndBlocksDeformation()
        {
            var (clay, physics, d) = Setup();
            int raised = 0, ringHit = -1;
            physics.Collapsed += r => { raised++; ringHit = r; };
            int ring = 20;
            for (int s = 0; s < clay.Segments; s++) clay.SetInner(ring, s, clay.Outer(ring, s) - 0.002f);
            float heightBefore = clay.Height;

            Assert.IsTrue(physics.Step(clay, Dt));
            Assert.AreEqual(1, raised);
            Assert.AreEqual(ring, ringHit);
            Assert.Less(clay.Height, heightBefore, "bryla opada");
            Assert.IsFalse(physics.Step(clay, Dt), "tylko raz");
            Assert.IsFalse(d.Cut(new ToolContact(new Vector3(0.07f, 0.05f, 0f), 0.01f, true), 0.5f), "zawalona glina sie nie formuje");
        }

        [Test]
        public void Undo_AfterCollapse_RestoresClayAndAllowsWork()
        {
            var (clay, physics, d) = Setup();
            d.BeginStroke();
            int ring = 20;
            for (int s = 0; s < clay.Segments; s++) clay.SetInner(ring, s, clay.Outer(ring, s) - 0.002f);
            physics.Step(clay, Dt);
            Assert.IsTrue(physics.IsCollapsed);

            Assert.IsTrue(d.Undo());
            Assert.IsFalse(physics.IsCollapsed);
            Assert.AreEqual(0f, clay.Inner(ring, 0));
            Assert.AreEqual(0.10f, clay.Height, 1e-6f);
        }

        [Test]
        public void Collapse_WhenThinWallLeansOutTooMuch()
        {
            var clay = new ClayProfile(16, 16, 0.2f);
            var physics = new ClayPhysics();
            for (int r = 0; r < clay.Rings; r++)
            {
                float outer = r < 10 ? 0.05f : 0.05f + (r - 9) * 0.03f; // gwaltowny wysieg na zewnatrz
                for (int s = 0; s < clay.Segments; s++) { clay.SetOuter(r, s, outer); clay.SetInner(r, s, outer - 0.006f); }
            }
            Assert.AreEqual(10, physics.FindWeakRing(clay));
        }

        [Test]
        public void HealthyVase_DoesNotCollapse()
        {
            var clay = new ClayProfile(32, 32, 0.26f);
            var physics = new ClayPhysics();
            for (int r = 1; r < clay.Rings; r++)
                for (int s = 0; s < clay.Segments; s++) { clay.SetOuter(r, s, 0.06f); clay.SetInner(r, s, 0.051f); }
            Assert.AreEqual(-1, physics.FindWeakRing(clay));
        }

        // ---------- narzedzia i magnes ----------

        [Test]
        public void Tools_FactoryAndRadius()
        {
            Assert.IsInstanceOf<LoopTool>(ToolBase.Create(ToolType.Petla));
            Assert.IsInstanceOf<StylusTool>(ToolBase.Create(ToolType.Rylec));
            Assert.IsInstanceOf<SmootherTool>(ToolBase.Create(ToolType.Gladzik));
            Assert.IsInstanceOf<RollerTool>(ToolBase.Create(ToolType.Waleczek));
            Assert.IsNull(ToolBase.Create(ToolType.Pedzel), "narzedzia malarskie nie formuja");

            var loop = new LoopTool { Size = 0f };
            Assert.AreEqual(ToolBase.MinRadius, loop.Radius, 1e-6f);
            loop.Size = 2f;
            Assert.AreEqual(ToolBase.MaxRadius, loop.Radius, 1e-6f);
            var stylus = new StylusTool { Size = 1f };
            Assert.Less(stylus.Radius, loop.Radius, "rylec jest waski");
        }

        [Test]
        public void Magnet_SnapsToOuterSurface_DepthFromTrigger()
        {
            var clay = Lump();
            var m = new MagnetSnap();
            Vector3 p = m.Snap(new Vector3(0.08f, 0.05f, 0f), 0.01f, clay, 0f, out bool snapped);
            Assert.IsTrue(snapped);
            Assert.AreEqual(0.075f, p.X, 1e-4f, "glowica stoi na powierzchni");
            Assert.AreEqual(0f, p.Z, 1e-6f);

            p = m.Snap(new Vector3(0.08f, 0.05f, 0f), 0.01f, clay, 1f, out _);
            Assert.AreEqual(0.075f - m.MaxDepth, p.X, 1e-4f, "pelny RT wciska o MaxDepth");
        }

        [Test]
        public void Magnet_IgnoresFarTool()
        {
            var clay = Lump();
            var m = new MagnetSnap();
            var far = new Vector3(0.3f, 0.05f, 0f);
            Vector3 p = m.Snap(far, 0.01f, clay, 1f, out bool snapped);
            Assert.IsFalse(snapped);
            Assert.AreEqual(far, p);
        }

        [Test]
        public void Magnet_InsideOpenVase_SnapsToInnerWall()
        {
            var clay = Lump();
            for (int r = 5; r < clay.Rings; r++)
                for (int s = 0; s < clay.Segments; s++) clay.SetInner(r, s, 0.05f);
            var m = new MagnetSnap();
            Vector3 p = m.Snap(new Vector3(0.03f, 0.06f, 0f), 0.01f, clay, 0.5f, out bool snapped);
            Assert.IsTrue(snapped);
            Assert.AreEqual(0.05f - 0.01f + 0.5f * m.MaxDepth, p.X, 1e-4f);
        }

        // ---------- ShapeAnalysis ----------

        [Test]
        public void ThicknessCoverage_CountsOnlyWallsInRange()
        {
            var clay = new ClayProfile(32, 32, 0.26f);
            for (int r = 0; r < clay.Rings; r++)
                for (int s = 0; s < clay.Segments; s++) clay.SetOuter(r, s, 0.06f);
            Assert.AreEqual(0f, ShapeAnalysis.ThicknessCoverage(clay, 0.006f, 0.012f, 0.01f), "pelna glina = za gruba");

            for (int r = 1; r < clay.Rings; r++)
                for (int s = 0; s < clay.Segments; s++) clay.SetInner(r, s, 0.051f);
            Assert.AreEqual(1f, ShapeAnalysis.ThicknessCoverage(clay, 0.006f, 0.012f, 0.01f), 1e-5f);

            for (int r = 1; r < 9; r++)
                for (int s = 0; s < clay.Segments; s++) clay.SetInner(r, s, 0.058f); // 2 mm: za cienko
            float cov = ShapeAnalysis.ThicknessCoverage(clay, 0.006f, 0.012f, 0.01f);
            Assert.That(cov, Is.InRange(0.7f, 0.8f));
        }

        [Test]
        public void ProfileError_ZeroForMatchingShape_IgnoresScale()
        {
            float[] target = { 0.5f, 0.75f, 1f, 0.75f };
            var clay = new ClayProfile(4, 16, 0.26f);
            for (int r = 0; r < 4; r++)
                for (int s = 0; s < 16; s++) clay.SetOuter(r, s, 0.08f * target[r]);
            Assert.AreEqual(0f, ShapeAnalysis.ProfileError(clay, target), 1e-5f);
            Assert.AreEqual(0f, ShapeAnalysis.ProfileError(clay, Array.Empty<float>()));

            for (int s = 0; s < 16; s++) clay.SetOuter(0, s, 0.08f); // dol za szeroki
            Assert.Greater(ShapeAnalysis.ProfileError(clay, target), 0.08f);
        }

        [Test]
        public void Symmetry_DropsForLopsidedClay()
        {
            var clay = Lump();
            Assert.AreEqual(1f, ShapeAnalysis.Symmetry(clay), 1e-5f);
            for (int r = 0; r < clay.Rings; r++) clay.SetOuter(r, 0, clay.Outer(r, 0) * 1.5f);
            Assert.Less(ShapeAnalysis.Symmetry(clay), 0.99f);
        }
    }
}
