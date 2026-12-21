#nullable enable
using System.IO;
using System.Numerics;
using Glinianka.Core;
using Glinianka.Core.States;
using Glinianka.Craft;
using Glinianka.Link;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class CraftModuleTests
    {
        private static void Run(CraftModule m, float seconds, CraftInput input, bool frozen = false)
        {
            const float dt = 1f / 60f;
            m.SetInput(input);
            int n = (int)System.Math.Round(seconds / dt);
            for (int i = 0; i < n; i++) m.Tick(dt, frozen);
        }

        private static CraftInput Keys(float rt, float ls = 0f) =>
            CraftInput.FromController(rt, 0f, ls, 0f, false, Vector3.Zero, Quaternion.Identity);

        private static CraftInput Pose(float rt, Vector3 position) =>
            CraftInput.FromController(rt, 0f, 0f, 0f, true, position, Quaternion.Identity);

        [Test]
        public void Centering_WithKeyboard_SpinWheelThenPress()
        {
            var m = new CraftModule();
            int centered = 0;
            m.ClayCentered += () => centered++;
            m.BeginPhase(StateId.S6);

            Run(m, 3f, Keys(1f)); // RT bez obrotow kola - nic
            Assert.AreEqual(0, centered);

            Run(m, 1f, Keys(0f, ls: 1f)); // rozkrec kolo do ~120 obr/min
            Assert.AreEqual(120f, m.Wheel.Rpm, 1f);
            Assert.AreEqual(120f, m.Telemetry.WheelRpm!.Value, 1f);

            Run(m, 4f, Keys(1f));
            Assert.AreEqual(1, centered);
            Assert.AreEqual(1f, m.Telemetry.Pressure!.Value, 1e-5f);
            Assert.IsNull(m.Telemetry.WallThicknessMm, "w S6 nie ma jeszcze scianki");
        }

        [Test]
        public void Centering_WithPose_RequiresToolOnClay()
        {
            var m = new CraftModule();
            int centered = 0;
            m.ClayCentered += () => centered++;
            m.BeginPhase(StateId.S6);
            m.Wheel.SetSpeed(120f);

            Run(m, 4f, Pose(1f, new Vector3(0.3f, 0.05f, 0f))); // 30 cm od osi - w powietrzu
            Assert.IsFalse(m.InContact);
            Assert.AreEqual(0, centered);
            Assert.AreEqual(0f, m.Telemetry.Pressure!.Value);

            Run(m, 4f, Pose(1f, new Vector3(0.07f, 0.05f, 0f))); // tuz przy powierzchni (r = 6.5 cm)
            Assert.IsTrue(m.InContact);
            Assert.AreEqual(1, centered);
        }

        [Test]
        public void IsTouchingClay_UsesSurfaceAndTolerance()
        {
            var m = new CraftModule();
            Assert.IsTrue(m.IsTouchingClay(new Vector3(0f, 0.05f, 0.06f)), "wewnatrz bryly");
            Assert.IsTrue(m.IsTouchingClay(new Vector3(0.074f, 0.05f, 0f)), "w tolerancji 1 cm");
            Assert.IsFalse(m.IsTouchingClay(new Vector3(0.08f, 0.05f, 0f)));
            Assert.IsFalse(m.IsTouchingClay(new Vector3(0f, 0.2f, 0f)), "nad bryla");
        }

        [Test]
        public void Pause_FreezesWheelAndCentering()
        {
            var m = new CraftModule();
            m.BeginPhase(StateId.S6);
            m.Wheel.SetSpeed(120f);
            float angle = m.Wheel.Angle;
            Run(m, 3f, Keys(1f), frozen: true);
            Assert.AreEqual(12f, m.Wheel.DeviationMm);
            Assert.AreEqual(angle, m.Wheel.Angle);
        }

        [Test]
        public void ResetClay_RestoresLumpAndCentering()
        {
            var m = new CraftModule();
            m.BeginPhase(StateId.S6);
            m.Wheel.SetSpeed(120f);
            Run(m, 4f, Keys(1f));
            m.Profile.SetOuter(3, 3, 0.01f);
            Assert.IsTrue(m.Wheel.IsCentered);

            m.ResetClay();
            Assert.IsFalse(m.Wheel.IsCentered);
            Assert.AreEqual(m.Settings.LumpRadius, m.Profile.Outer(3, 3), 1e-6f);
        }

        [Test]
        public void LaterPhases_StillWorkThroughLegacyLogic()
        {
            var m = new CraftModule(legacy: new CraftStub { ShapeSeconds = 1f, FiringSeconds = 1f, PaintingSeconds = 1f, DecorationSeconds = 1f });
            bool shapeOk = false, fired = false, paintOk = false;
            m.ShapeAcceptabilityChanged += v => shapeOk = v;
            m.FiringFinished += () => fired = true;
            m.PaintingSatisfiedChanged += v => paintOk = v;

            m.BeginPhase(StateId.S7);
            Run(m, 1.2f, Keys(1f));
            Assert.IsTrue(shapeOk);
            Assert.IsTrue(m.ShapeAcceptable);

            m.BeginPhase(StateId.S10);
            m.StartFiring();
            Run(m, 1.2f, Keys(0f));
            Assert.IsTrue(fired);

            m.BeginPhase(StateId.S11);
            Run(m, 1.2f, Keys(1f));
            Assert.IsTrue(paintOk);

            var score = m.Evaluate(new TaskPattern());
            Assert.That(score.Stars, Is.InRange(1, 3));
        }

        [Test]
        public void Undo_InCentering_IsIgnored()
        {
            var m = new CraftModule();
            m.BeginPhase(StateId.S6);
            Assert.DoesNotThrow(() => m.Undo());
        }

        /// <summary>Integracja z prawdziwym automatem stanow Core: S6 konczy sie dopiero po prawdziwym wycentrowaniu.</summary>
        [Test]
        public void Core_S6ToS7_WithRealCentering()
        {
            var saveDir = Path.Combine(Path.GetTempPath(), "glinianka_craft_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveDir);
            try
            {
                var settings = CoreSettings.Default;
                var table = new TransitionTable();
                table.LoadFromJson(TestData.Read("transitions.json"));
                var loc = new LocalizationService();
                loc.LoadFromJson(TestData.Read("localization_pl.json"), "pl");
                var craft = new CraftModule();
                var link = new FakeLink();
                var xr = new FakeXr();
                var services = new CoreServices(settings, new SessionManager(settings), new SaveGameService(Path.Combine(saveDir, "save.json")),
                    new HudController(), new SceneFlow(new RecordingSceneLoader()), craft, link, xr, new TutorialController(),
                    TaskCatalog.FromJson(TestData.Read("patterns.json")), loc);
                var machine = new AppStateMachine(table, services, CoreStates.CreateAll());

                machine.Start();
                xr.Complete();
                link.RaiseDevicesConnected();
                machine.HandleAction(GameAction.Confirm); // S3 -> S5
                machine.HandleAction(GameAction.Confirm); // S5 -> S6
                Assert.AreEqual(StateId.S6, machine.CurrentId);
                Assert.AreEqual(StateId.S6, craft.Phase);

                machine.HandleAction(GameAction.Confirm);
                Assert.AreEqual(StateId.S6, machine.CurrentId, "bez wycentrowania A nie przechodzi dalej");

                craft.Wheel.SetSpeed(120f);
                const float dt = 1f / 60f;
                craft.SetInput(Keys(1f));
                for (int i = 0; i < 240; i++) { craft.Tick(dt, machine.IsPaused); machine.Update(dt); }
                Assert.IsTrue(craft.Wheel.IsCentered);

                machine.HandleAction(GameAction.Confirm); // P11
                Assert.AreEqual(StateId.S7, machine.CurrentId);
                Assert.AreEqual(StateId.S7, craft.Phase);
            }
            finally
            {
                try { Directory.Delete(saveDir, true); } catch (IOException) { }
            }
        }
    }
}
