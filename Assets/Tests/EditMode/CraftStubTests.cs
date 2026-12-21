#nullable enable
using Glinianka.Craft;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class CraftStubTests
    {
        private static void TickFor(CraftStub craft, float seconds, float rt, bool frozen = false)
        {
            craft.SetTrigger(rt);
            int steps = System.Math.Max(1, (int)System.Math.Ceiling(seconds / 0.05f));
            float dt = seconds / steps;
            for (int i = 0; i < steps; i++) craft.Tick(dt, frozen);
        }

        [Test]
        public void Centering_NeedsPressureAnd2SecondsBelow5mm()
        {
            var craft = new CraftStub();
            int centered = 0;
            craft.ClayCentered += () => centered++;
            craft.BeginPhase(StateId.S6);

            TickFor(craft, 1f, 0f); // bez docisku RT nic sie nie dzieje
            Assert.AreEqual(0, centered);

            TickFor(craft, 0.5f, 1f); // 12 mm -> 8 mm
            Assert.AreEqual(0, centered);
            Assert.Greater(craft.CenteringDeviationMm, 5f);

            TickFor(craft, 1f, 1f); // 8 mm -> 0 mm, stabilize < 1 s
            Assert.AreEqual(0, centered);
            Assert.Less(craft.CenteringDeviationMm, 5f);

            TickFor(craft, 1f, 1f); // stabilnie ~1.6 s
            Assert.AreEqual(0, centered, "P11 wymaga 2 s ponizej 5 mm");

            TickFor(craft, 1f, 1f); // > 2 s stabilnie
            Assert.AreEqual(1, centered);

            TickFor(craft, 2f, 1f);
            Assert.AreEqual(1, centered, "ClayCentered tylko raz");
        }

        [Test]
        public void Centering_ReleasingTriggerResetsStability()
        {
            var craft = new CraftStub();
            int centered = 0;
            craft.ClayCentered += () => centered++;
            craft.BeginPhase(StateId.S6);
            TickFor(craft, 1.2f, 1f); // deviation ~2.4 mm, stable ~0.5 s
            TickFor(craft, 1.0f, 0f); // puszczenie RT: dryf w gore
            Assert.Greater(craft.CenteringDeviationMm, 5f);
            Assert.AreEqual(0f, craft.CenteringStableSeconds);
            TickFor(craft, 1.5f, 1f);
            Assert.AreEqual(0, centered);
        }

        [Test]
        public void Shaping_BecomesAcceptableAfterHoldingRT_AndUndoRollsBack()
        {
            var craft = new CraftStub();
            int okEvents = 0;
            craft.ShapeAcceptabilityChanged += v => { if (v) okEvents++; };
            craft.BeginPhase(StateId.S7);

            TickFor(craft, 3.9f, 1f);
            Assert.IsFalse(craft.ShapeAcceptable);
            Assert.AreEqual(0, okEvents);

            TickFor(craft, 0.2f, 1f);
            Assert.IsTrue(craft.ShapeAcceptable);
            Assert.AreEqual(1, okEvents);
            Assert.That(craft.ShapeProgress, Is.EqualTo(1f).Within(0.01f));
            Assert.NotNull(craft.Telemetry.WallThicknessMm);
            Assert.That(craft.Telemetry.WallThicknessMm!.Value, Is.InRange(6f, 12f));

            craft.Undo();
            Assert.IsFalse(craft.ShapeAcceptable, "Cofniecie X zmniejsza postep");
        }

        [Test]
        public void Decorating_BecomesSatisfiedAfterCutting()
        {
            var craft = new CraftStub();
            int okEvents = 0;
            craft.DecorationsSatisfiedChanged += v => { if (v) okEvents++; };
            craft.BeginPhase(StateId.S8);
            TickFor(craft, 2.4f, 1f);
            Assert.IsFalse(craft.DecorationsSatisfied);
            TickFor(craft, 0.2f, 1f);
            Assert.IsTrue(craft.DecorationsSatisfied);
            Assert.AreEqual(1, okEvents);
        }

        [Test]
        public void Painting_BecomesSatisfiedAt50PercentCoverage()
        {
            var craft = new CraftStub();
            float lastCoverage = 0f;
            int coverageEvents = 0;
            craft.PaintCoverageChanged += c => { lastCoverage = c; coverageEvents++; };
            craft.BeginPhase(StateId.S11);

            TickFor(craft, 1.4f, 1f); // ~46.7%
            Assert.IsFalse(craft.PaintingSatisfied);
            Assert.Less(lastCoverage, 0.5f);
            Assert.Greater(coverageEvents, 0);

            TickFor(craft, 0.2f, 1f); // ~53.3%
            Assert.IsTrue(craft.PaintingSatisfied);
            Assert.GreaterOrEqual(lastCoverage, 0.5f);
            Assert.That(craft.Telemetry.PaintCoverage!.Value, Is.EqualTo(craft.PaintCoverage).Within(1e-4f));
        }

        [Test]
        public void Firing_Lasts60Seconds_AndFreezesInPause()
        {
            var craft = new CraftStub { FiringSeconds = 60f };
            int finished = 0;
            float lastProgress = 0f;
            craft.FiringFinished += () => finished++;
            craft.FiringProgressChanged += p => lastProgress = p;

            craft.BeginPhase(StateId.S10);
            TickFor(craft, 1f, 0f);
            Assert.IsFalse(craft.IsFiring, "Wypal startuje dopiero po StartFiring (A 2 s)");
            Assert.AreEqual(0, finished);

            craft.StartFiring();
            Assert.IsTrue(craft.IsFiring);
            TickFor(craft, 29.9f, 0f);
            Assert.AreEqual(0, finished);
            Assert.That(craft.FiringProgress, Is.EqualTo(29.9f / 60f).Within(0.01f));
            float progressBeforePause = craft.FiringProgress;

            TickFor(craft, 15f, 0f, frozen: true); // pauza (nakladka S13/S14)
            Assert.That(craft.FiringProgress, Is.EqualTo(progressBeforePause).Within(1e-5f));

            TickFor(craft, 31f, 0f);
            Assert.AreEqual(1, finished, "FiringFinished po 100%");
            Assert.That(craft.FiringProgress, Is.EqualTo(1f).Within(1e-4f));
            Assert.AreEqual(1f, lastProgress, 1e-4f);
            Assert.IsFalse(craft.IsFiring);
        }

        [Test]
        public void Undo_And_ResetClay_WorkForAllPhases()
        {
            var craft = new CraftStub();
            craft.BeginPhase(StateId.S7);
            TickFor(craft, 2f, 1f);
            float before = craft.ShapeProgress;
            craft.Undo();
            Assert.Less(craft.ShapeProgress, before);

            craft.BeginPhase(StateId.S11);
            TickFor(craft, 2f, 1f);
            float covBefore = craft.PaintCoverage;
            craft.Undo();
            Assert.Less(craft.PaintCoverage, covBefore);

            craft.ResetClay();
            Assert.AreEqual(0f, craft.PaintCoverage);
            Assert.IsFalse(craft.PaintingSatisfied);
            Assert.AreEqual(12f, craft.CenteringDeviationMm);
        }

        [Test]
        public void Evaluate_ReturnsStars_ForFullAndEmptyProgress()
        {
            var craft = new CraftStub();
            var pattern = TaskCatalog.Default().Get(1);

            craft.ResetClay();
            var empty = craft.Evaluate(pattern);
            Assert.That(empty.Stars, Is.InRange(1, 3));

            craft.BeginPhase(StateId.S7);
            TickFor(craft, 4.1f, 1f);
            craft.BeginPhase(StateId.S8);
            TickFor(craft, 2.6f, 1f);
            var full = craft.Evaluate(pattern);
            Assert.AreEqual(3, full.Stars);
            Assert.That(full.Symmetry, Is.InRange(0.9f, 1f));
            Assert.That(full.Thickness, Is.InRange(0.9f, 1f));
            Assert.That(full.PatternMatch, Is.InRange(0.9f, 1f));
            Assert.IsNull(craft.CaptureThumbnail());
        }

        [Test]
        public void WallCollapsed_RaisesEvent()
        {
            var craft = new CraftStub();
            int collapsed = 0;
            craft.WallCollapsed += () => collapsed++;
            craft.SimulateWallCollapse();
            Assert.AreEqual(1, collapsed);
        }
    }
}
