#nullable enable
using System.Numerics;
using Glinianka.Craft;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class CraftInputTests
    {
        [Test]
        public void Empty_HasNoPoseAndIdentityRotation()
        {
            var input = CraftInput.Empty;
            Assert.IsFalse(input.HasPose);
            Assert.AreEqual(Quaternion.Identity, input.ToolRotation);
            Assert.AreEqual(0f, input.Pressure);
            Assert.IsFalse(input.Magnet);
        }

        [Test]
        public void FromController_ClampsTriggersAndSticks()
        {
            var input = CraftInput.FromController(1.7f, 0.2f, -3f, 2f, true, new Vector3(0.1f, 0.2f, 0f), Quaternion.Identity);
            Assert.AreEqual(1f, input.Pressure);
            Assert.AreEqual(-1f, input.WheelStick);
            Assert.AreEqual(1f, input.SizeStick);
            Assert.IsFalse(input.Magnet, "LT 0.2 jest ponizej progu magnesu");
            Assert.IsTrue(input.HasPose);
            Assert.AreEqual(new Vector3(0.1f, 0.2f, 0f), input.ToolPosition);
        }

        [Test]
        public void FromController_MagnetFromThreshold()
        {
            var on = CraftInput.FromController(0f, CraftInput.MagnetThreshold, 0f, 0f, false, Vector3.Zero, Quaternion.Identity);
            var off = CraftInput.FromController(0f, CraftInput.MagnetThreshold - 0.01f, 0f, 0f, false, Vector3.Zero, Quaternion.Identity);
            Assert.IsTrue(on.Magnet);
            Assert.IsFalse(off.Magnet);
        }

        [Test]
        public void Sticks_HaveDeadZone()
        {
            var input = CraftInput.FromController(0f, 0f, 0.05f, -0.09f, false, Vector3.Zero, Quaternion.Identity);
            Assert.AreEqual(0f, input.WheelStick);
            Assert.AreEqual(0f, input.SizeStick);

            input = CraftInput.FromController(0f, 0f, 0.5f, -0.5f, false, Vector3.Zero, Quaternion.Identity);
            Assert.AreEqual(0.5f, input.WheelStick);
            Assert.AreEqual(-0.5f, input.SizeStick);
        }

        [Test]
        public void Normalized_RejectsNaNPositionAndZeroRotation()
        {
            var input = CraftInput.FromController(float.NaN, 0f, float.NaN, 0f, true,
                new Vector3(float.NaN, 0f, 0f), new Quaternion(0f, 0f, 0f, 0f));
            Assert.AreEqual(0f, input.Pressure);
            Assert.AreEqual(0f, input.WheelStick);
            Assert.IsFalse(input.HasPose, "pozycja NaN = brak pozy");
            Assert.AreEqual(Vector3.Zero, input.ToolPosition);
            Assert.AreEqual(Quaternion.Identity, input.ToolRotation);
        }

        [Test]
        public void Normalized_NormalizesRotation()
        {
            var input = CraftInput.FromController(0f, 0f, 0f, 0f, true, Vector3.Zero, new Quaternion(0f, 0f, 0f, 2f));
            Assert.AreEqual(1f, input.ToolRotation.Length(), 1e-5f);
        }

        [Test]
        public void CraftStub_SetInput_DrivesCenteringLikeTrigger()
        {
            var viaInput = new CraftStub();
            var viaTrigger = new CraftStub();
            viaInput.BeginPhase(StateId.S6);
            viaTrigger.BeginPhase(StateId.S6);

            viaInput.SetInput(CraftInput.FromController(1f, 0f, 0f, 0f, false, Vector3.Zero, Quaternion.Identity));
            viaTrigger.SetTrigger(1f);
            for (int i = 0; i < 20; i++)
            {
                viaInput.Tick(0.05f, false);
                viaTrigger.Tick(0.05f, false);
            }

            Assert.Less(viaInput.CenteringDeviationMm, 12f);
            Assert.AreEqual(viaTrigger.CenteringDeviationMm, viaInput.CenteringDeviationMm, 1e-5f);
            Assert.AreEqual(1f, viaInput.LastInput.Pressure);
        }

        [Test]
        public void CraftStub_SetTrigger_StoresInputWithoutPose()
        {
            var craft = new CraftStub();
            craft.SetTrigger(0.4f);
            Assert.AreEqual(0.4f, craft.LastInput.Pressure, 1e-6f);
            Assert.IsFalse(craft.LastInput.HasPose);
        }
    }
}
