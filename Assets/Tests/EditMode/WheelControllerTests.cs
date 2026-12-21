#nullable enable
using Glinianka.Craft;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class WheelControllerTests
    {
        private static void Run(WheelController w, float seconds, float stick, float pressure, bool contact = true)
        {
            const float dt = 1f / 60f;
            int n = (int)System.Math.Round(seconds / dt);
            for (int i = 0; i < n; i++) w.Tick(dt, stick, pressure, contact);
        }

        [Test]
        public void Stick_ChangesSpeedWithinLimits()
        {
            var w = new WheelController();
            Assert.AreEqual(0f, w.Rpm);
            Run(w, 1f, 1f, 0f);
            Assert.AreEqual(120f, w.Rpm, 1f);
            Run(w, 10f, 1f, 0f);
            Assert.AreEqual(240f, w.Rpm, 1e-3f, "MaxRpm");
            Run(w, 10f, -1f, 0f);
            Assert.AreEqual(0f, w.Rpm, 1e-3f);
        }

        [Test]
        public void SetSpeed_Clamps()
        {
            var w = new WheelController();
            w.SetSpeed(1000f);
            Assert.AreEqual(240f, w.Rpm);
            w.SetSpeed(-5f);
            Assert.AreEqual(0f, w.Rpm);
            w.SetSpeed(float.NaN);
            Assert.AreEqual(0f, w.Rpm);
        }

        [Test]
        public void Angle_AdvancesWithRpm()
        {
            var w = new WheelController();
            w.SetSpeed(60f); // 1 obrot na sekunde
            Run(w, 0.25f, 0f, 0f);
            Assert.AreEqual(System.Math.PI / 2, w.Angle, 0.02);
        }

        [Test]
        public void PressureOnStoppedWheel_DoesNotCenter()
        {
            var w = new WheelController();
            Run(w, 5f, 0f, 1f);
            Assert.AreEqual(12f, w.DeviationMm, 1e-4f);
            Assert.IsFalse(w.IsCentered);
        }

        [Test]
        public void SpinningWithoutPressure_DoesNotCenter()
        {
            var w = new WheelController();
            w.SetSpeed(120f);
            Run(w, 5f, 0f, 0f);
            Assert.AreEqual(12f, w.DeviationMm, 1e-4f);
        }

        [Test]
        public void NoContact_DoesNotCenter()
        {
            var w = new WheelController();
            w.SetSpeed(120f);
            Run(w, 5f, 0f, 1f, contact: false);
            Assert.AreEqual(12f, w.DeviationMm, 1e-4f);
        }

        [Test]
        public void Centering_RaisesOnceAfter2SecondsBelow5mm()
        {
            var w = new WheelController();
            int raised = 0;
            w.CenterStable += () => raised++;
            w.SetSpeed(120f);

            // 12 mm -> 5 mm przy 6 mm/s trwa ~1.17 s
            Run(w, 1f, 0f, 1f);
            Assert.Greater(w.DeviationMm, 5f);
            Assert.AreEqual(0, raised);

            Run(w, 1f, 0f, 1f); // ponizej progu od ~0.17 s
            Assert.Less(w.DeviationMm, 5f);
            Assert.AreEqual(0, raised, "P11 wymaga 2 s ponizej 5 mm");

            Run(w, 1.5f, 0f, 1f);
            Assert.AreEqual(1, raised);
            Assert.IsTrue(w.IsCentered);

            Run(w, 3f, 0f, 1f);
            Assert.AreEqual(1, raised, "tylko raz na bryle");
        }

        [Test]
        public void SlowingWheelBelowMinimum_ResetsStability()
        {
            var w = new WheelController();
            w.SetSpeed(120f);
            Run(w, 2.5f, 0f, 1f);
            Assert.Greater(w.StableSeconds, 0f);
            w.SetSpeed(30f);
            Run(w, 0.1f, 0f, 0f);
            Assert.AreEqual(0f, w.StableSeconds);
        }

        [Test]
        public void LighterPressure_CentersSlower()
        {
            var full = new WheelController();
            var light = new WheelController();
            full.SetSpeed(120f);
            light.SetSpeed(120f);
            Run(full, 1f, 0f, 1f);
            Run(light, 1f, 0f, 0.3f);
            Assert.Less(full.DeviationMm, light.DeviationMm);
        }

        [Test]
        public void ResetCentering_RestoresInitialState()
        {
            var w = new WheelController();
            w.SetSpeed(120f);
            Run(w, 4f, 0f, 1f);
            Assert.IsTrue(w.IsCentered);
            w.ResetCentering(seed: 3);
            Assert.IsFalse(w.IsCentered);
            Assert.AreEqual(12f, w.DeviationMm);
            Assert.AreEqual(0f, w.Rpm);
            Assert.AreEqual(12f, w.AxisOffsetMm.Length(), 1e-4f);
        }
    }
}
