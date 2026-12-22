#nullable enable
using System.Numerics;
using Glinianka.Core;
using Glinianka.Craft;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    /// <summary>
    /// Uzupelnienie pokrycia modulu Craft: galezie, ktorych nie dotykaja testy scenariuszowe
    /// (szybkie kolo, rylec i gladzik przez klasy narzedzi, delegacja faz S8-S12 do CraftStub).
    /// </summary>
    public sealed class CraftCoverageTests
    {
        private static CraftInput Keys(float rt) =>
            CraftInput.FromController(rt, 0f, 0f, 0f, false, Vector3.Zero, Quaternion.Identity);

        private static void Run(CraftModule m, float seconds, CraftInput input)
        {
            const float dt = 1f / 60f;
            m.SetInput(input);
            int n = (int)System.Math.Round(seconds / dt);
            for (int i = 0; i < n; i++) m.Tick(dt, false);
        }

        // ---------- ClayPhysics: opor ----------

        [Test]
        public void Resistance_LowestAtOptimalRpm_HigherWhenStoppedOrTooFast()
        {
            var physics = new ClayPhysics();
            var wheel = new WheelSettings();
            float stopped = physics.Resistance(0f, 1f);
            float slow = physics.Resistance(wheel.MinCenteringRpm, 1f);
            float optimal = physics.Resistance(wheel.OptimalRpm, 1f);
            float max = physics.Resistance(wheel.MaxRpm, 1f);

            Assert.AreEqual(1f / new ClayPhysicsSettings().StoppedEase, stopped, 1e-4f, "kolo stoi: glina prawie sie nie poddaje");
            Assert.Less(optimal, slow, "optymalne obroty sa lepsze niz minimalne");
            Assert.Greater(max, optimal, "za szybkie kolo znow stawia opor");
            Assert.LessOrEqual(max, 1f / 0.6f + 1e-4f, "ale nie wiecej niz przy 60% latwosci");
            Assert.Greater(physics.DeformAmount(1f / 60f, wheel.OptimalRpm, 1f), physics.DeformAmount(1f / 60f, wheel.MaxRpm, 1f));
        }

        // ---------- narzedzia przez klasy ToolBase ----------

        [Test]
        public void StylusTool_CutsThroughDeformer()
        {
            var clay = ClayProfile.CreateLump(0.065f, 0.10f);
            var deformer = new ClayDeformer(clay, new ClayPhysics());
            ToolBase stylus = new StylusTool { Size = 1f };
            Assert.AreEqual(ToolType.Rylec, stylus.Type);

            var contact = new ToolContact(new Vector3(0.065f, 0.05f, 0f), stylus.Radius, spinning: true);
            bool changed = false;
            for (int i = 0; i < 30; i++) changed |= stylus.Apply(deformer, contact, 0.3f);

            int ring = (int)System.Math.Round(clay.RingAt(0.05f));
            Assert.IsTrue(changed);
            Assert.Less(clay.Outer(ring, 0), 0.065f, "rylec wycina rowek");
            Assert.AreSame(clay, deformer.Clay);
        }

        [Test]
        public void SmootherTool_SmoothsThroughDeformer_SlowerThanOtherTools()
        {
            var clay = ClayProfile.CreateLump(0.065f, 0.10f);
            var deformer = new ClayDeformer(clay, new ClayPhysics());
            ToolBase smoother = new SmootherTool { Size = 1f };
            Assert.AreEqual(ToolType.Gladzik, smoother.Type);
            Assert.Less(smoother.Speed, new LoopTool().Speed);

            const int ring = 12;
            clay.SetOuter(ring, 5, 0.08f);
            float bump = clay.Outer(ring, 5) - clay.Outer(ring, 4);
            var contact = new ToolContact(new Vector3(0.07f, clay.RingY(ring), 0f), smoother.Radius, spinning: true);
            for (int i = 0; i < 30; i++) smoother.Apply(deformer, contact, 0.3f);
            Assert.Less(clay.Outer(ring, 5) - clay.Outer(ring, 4), bump * 0.5f);
        }

        // ---------- ClayMeshData / ClayProfile ----------

        [Test]
        public void MeshExtent_IsWidestRadiusAndHeight()
        {
            var clay = ClayProfile.CreateLump(0.065f, 0.10f);
            var mesh = new ClayMeshData(clay);
            Assert.AreSame(clay, mesh.Clay);
            clay.SetOuter(10, 3, 0.09f);
            var (maxRadius, height) = mesh.Extent();
            Assert.AreEqual(0.09f, maxRadius, 1e-6f);
            Assert.AreEqual(clay.Height, height, 1e-6f);
        }

        [Test]
        public void MarkRingDirty_RebuildsOnlyThatRingAndNeighbours()
        {
            var clay = ClayProfile.CreateLump(0.065f, 0.10f);
            var mesh = new ClayMeshData(clay);
            mesh.Update();
            Assert.IsFalse(mesh.Update(), "nic sie nie zmienilo");

            clay.MarkRingDirty(10);
            Assert.IsTrue(clay.IsRingDirty(10));
            Assert.IsTrue(mesh.Update());
            Assert.LessOrEqual(mesh.LastUpdatedRings, 3);
            Assert.IsFalse(clay.IsRingDirty(10));
        }

        // ---------- CraftModule: delegacja i drobne API ----------

        [Test]
        public void Module_ExposesCollaborators_AndLastInput()
        {
            var legacy = new CraftStub();
            var m = new CraftModule(legacy: legacy);
            var pattern = new TaskPattern { FreeMode = true };
            m.SetTaskPattern(pattern);

            Assert.AreSame(legacy, m.Legacy);
            Assert.AreSame(pattern, m.Pattern);
            Assert.IsNotNull(m.Magnet);
            Assert.IsNotNull(m.Wheel.Settings);
            Assert.IsNotNull(m.Physics.Settings);

            m.SetTrigger(0.7f);
            Assert.AreEqual(0.7f, m.LastInput.Pressure, 1e-6f, "SetTrigger = RT bez pozy");
            Assert.IsFalse(m.LastInput.HasPose);
            Assert.IsNull(m.CaptureThumbnail(), "miniatura jeszcze ze stuba (Etap V)");
        }

        [Test]
        public void Undo_InS6_DoesNothing_InLegacyPhase_DelegatesToStub()
        {
            var legacy = new CraftStub { DecorationSeconds = 2f };
            var m = new CraftModule(legacy: legacy);

            m.BeginPhase(StateId.S6);
            Assert.DoesNotThrow(m.Undo);

            m.BeginPhase(StateId.S8);
            Run(m, 1f, Keys(1f));
            float before = legacy.DecorationProgress;
            Assert.Greater(before, 0f);
            m.Undo();
            Assert.Less(legacy.DecorationProgress, before, "X w S8 cofa krok dekoracji (stub)");
        }

        [Test]
        public void PaintingSatisfied_ForwardedFromStub()
        {
            var m = new CraftModule(legacy: new CraftStub { PaintingSeconds = 0.5f });
            m.BeginPhase(StateId.S11);
            Assert.IsFalse(m.PaintingSatisfied);
            Run(m, 0.7f, Keys(1f));
            Assert.IsTrue(m.PaintingSatisfied);
        }

        // ---------- CraftStub ----------

        [Test]
        public void Stub_TakesTimingsFromCoreSettings_NullKeepsDefaults()
        {
            var timings = new CoreTimings { ShapeSeconds = 1f, DecorationSeconds = 2f, PaintingSeconds = 3f, FiringSeconds = 4f };
            var stub = new CraftStub(timings);
            Assert.AreEqual(1f, stub.ShapeSeconds);
            Assert.AreEqual(2f, stub.DecorationSeconds);
            Assert.AreEqual(3f, stub.PaintingSeconds);
            Assert.AreEqual(4f, stub.FiringSeconds);

            var defaults = new CraftStub(null!);
            Assert.AreEqual(new CraftStub().ShapeSeconds, defaults.ShapeSeconds);
        }

        [Test]
        public void Stub_PhaseChange_ResetsTelemetry()
        {
            var stub = new CraftStub { DecorationSeconds = 1f };
            stub.BeginPhase(StateId.S8);
            stub.SetTrigger(1f);
            stub.Tick(0.5f, false);
            Assert.AreEqual(StateId.S8, stub.Phase);

            stub.BeginPhase(StateId.S12);
            Assert.AreEqual(TelemetryData.Empty, stub.Telemetry);
            stub.BeginPhase(StateId.S3);
            Assert.AreEqual(TelemetryData.Empty, stub.Telemetry);

            stub.BeginPhase(StateId.S8);
            stub.Tick(0.6f, false);
            float before = stub.DecorationProgress;
            stub.Undo();
            Assert.Less(stub.DecorationProgress, before);
        }
    }
}
