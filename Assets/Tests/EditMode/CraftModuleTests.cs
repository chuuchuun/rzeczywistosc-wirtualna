#nullable enable
using System;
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
            var m = new CraftModule(legacy: new CraftStub { FiringSeconds = 1f, PaintingSeconds = 1f, DecorationSeconds = 1f });
            bool decorOk = false, fired = false, paintOk = false;
            m.DecorationsSatisfiedChanged += v => decorOk = v;
            m.FiringFinished += () => fired = true;
            m.PaintingSatisfiedChanged += v => paintOk = v;

            m.BeginPhase(StateId.S8);
            Run(m, 1.2f, Keys(1f));
            Assert.IsTrue(decorOk);
            Assert.IsTrue(m.DecorationsSatisfied);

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

        // ---------- S7: ksztaltowanie ----------

        private static CraftModule Shaping(TaskPattern? pattern = null)
        {
            var m = new CraftModule();
            m.SetTaskPattern(pattern ?? new TaskPattern { FreeMode = true });
            m.BeginPhase(StateId.S6);
            m.BeginPhase(StateId.S7);
            m.Wheel.SetSpeed(120f);
            m.SetToolConfig(new ToolConfig { Tool = ToolType.Waleczek, Size = 0.524f }); // glowica ~1.5 cm
            return m;
        }

        /// <summary>Prowadzi glowice od (d, y0) do (d, y1) w ciagu seconds z pelnym RT.</summary>
        private static void Sweep(CraftModule m, float d, float y0, float y1, float seconds, float rt = 1f)
        {
            const float dt = 1f / 60f;
            int n = Math.Max(1, (int)Math.Round(seconds / dt));
            for (int i = 0; i <= n; i++)
            {
                float y = y0 + (y1 - y0) * i / n;
                m.SetInput(Pose(rt, new Vector3(d, y, 0f)));
                m.Tick(dt, false);
            }
            m.SetInput(Pose(0f, new Vector3(0.3f, 0.05f, 0f))); // puszczenie = koniec pociagniecia
            m.Tick(dt, false);
        }

        /// <summary>
        /// "Garncarz ze skryptu": otwiera bryle od gory, poszerza wnetrze i ocienia scianke z zewnatrz,
        /// az warunek P12 (grubosc 6-12 mm na 90% powierzchni) zostanie spelniony. Dowod, ze S7 da sie przejsc
        /// samymi pozami kontrolera.
        /// </summary>
        private static int ThrowCylinderVase(CraftModule m, float innerR = 0.045f, float wall = 0.009f, int maxCycles = 12)
        {
            float r = m.Tool.Radius;
            float bottom = m.Settings.Physics.FloorThickness + 0.002f;
            Sweep(m, 0f, m.Profile.Height + r * 0.5f, bottom + r, 4f); // otwarcie wzdluz osi
            int cycles = 0;
            while (!m.ShapeAcceptable && cycles < maxCycles)
            {
                cycles++;
                Sweep(m, innerR - r, bottom, m.Profile.Height, 3f);        // wnetrze na zewnatrz
                Sweep(m, innerR + wall + r, m.Profile.Height, bottom, 3f); // scianka z zewnatrz do srodka
            }
            return cycles;
        }

        [Test]
        public void Shaping_WithoutPose_DoesNothing()
        {
            var m = Shaping();
            int rev = m.Profile.Revision;
            Run(m, 2f, Keys(1f));
            Assert.AreEqual(rev, m.Profile.Revision);
            Assert.IsFalse(m.InContact);
        }

        [Test]
        public void Shaping_ToolInAirOrWithoutTrigger_DoesNothing()
        {
            var m = Shaping();
            int rev = m.Profile.Revision;
            Run(m, 1f, Pose(1f, new Vector3(0.3f, 0.05f, 0f)));
            Run(m, 1f, Pose(0f, new Vector3(0.07f, 0.05f, 0f)));
            Assert.AreEqual(rev, m.Profile.Revision);
            Assert.AreEqual(0, m.Deformer.UndoCount);
        }

        [Test]
        public void Shaping_PressWithPose_ChangesClay_UndoRestores()
        {
            var m = Shaping();
            float r0 = m.Profile.Outer(12, 0);
            Sweep(m, 0.07f, 0.04f, 0.04f, 1f);
            int ring = (int)Math.Round(m.Profile.RingAt(0.04f));
            Assert.Less(m.Profile.MeanOuter(ring), r0 - 0.003f);
            Assert.AreEqual(1, m.Deformer.UndoCount, "jedno pociagniecie = jeden krok");
            Assert.Greater(m.Telemetry.WheelRpm!.Value, 100f);

            m.Undo();
            Assert.AreEqual(r0, m.Profile.Outer(12, 0), 1e-6f);
            Assert.AreEqual(0.10f, m.Profile.Height, 1e-6f);
        }

        [Test]
        public void Shaping_TelemetryShowsWallThicknessAtTool()
        {
            var m = Shaping();
            for (int r = 5; r < m.Profile.Rings; r++)
                for (int s = 0; s < m.Profile.Segments; s++) m.Profile.SetInner(r, s, 0.055f);
            m.SetInput(Pose(0f, new Vector3(0.07f, 0.06f, 0f)));
            m.Tick(1f / 60f, false);
            Assert.AreEqual(10f, m.Telemetry.WallThicknessMm!.Value, 0.1f);
        }

        [Test]
        public void Shaping_MagnetPullsToolToSurface()
        {
            var m = Shaping();
            m.SetInput(CraftInput.FromController(0f, 1f, 0f, 0f, true, new Vector3(0.09f, 0.05f, 0f), Quaternion.Identity));
            m.Tick(1f / 60f, false);
            Assert.IsTrue(m.ToolSnapped);
            Assert.IsTrue(m.InContact);
            Assert.AreEqual(m.Profile.RadiusAt(0.05f, 0f) + m.Tool.Radius, m.ToolCenter.X, 1e-4f);
        }

        [Test]
        public void Shaping_ToolSizeFromConfigAndRightStick()
        {
            var m = Shaping();
            float before = m.Tool.Radius;
            m.SetInput(CraftInput.FromController(0f, 0f, 0f, 1f, false, Vector3.Zero, Quaternion.Identity));
            for (int i = 0; i < 30; i++) m.Tick(1f / 60f, false);
            Assert.Greater(m.Tool.Radius, before);

            m.SetToolConfig(new ToolConfig { Tool = ToolType.Pedzel, Size = 0.1f });
            Assert.IsInstanceOf<RollerTool>(m.Tool, "pedzel nie zmienia narzedzia formujacego");
            m.SetToolConfig(new ToolConfig { Tool = ToolType.Petla, Size = 0.1f });
            Assert.IsInstanceOf<LoopTool>(m.Tool);
        }

        [Test]
        public void Shaping_ThinWall_CollapsesAndRaisesWallCollapsed()
        {
            var m = Shaping();
            int collapsed = 0;
            m.WallCollapsed += () => collapsed++;
            for (int r = 5; r < m.Profile.Rings; r++)
                for (int s = 0; s < m.Profile.Segments; s++) m.Profile.SetInner(r, s, 0.058f);
            // docisk scianki z zewnatrz do ~2 mm
            Sweep(m, 0.06f + m.Tool.Radius, 0.06f, 0.06f, 1f);
            Assert.AreEqual(1, collapsed);
            Assert.IsTrue(m.Physics.IsCollapsed);
            Assert.IsFalse(m.ShapeAcceptable);

            m.Undo();
            Assert.IsFalse(m.Physics.IsCollapsed, "X cofa zawalenie");
        }

        [Test]
        public void Shaping_ScriptedPotter_ReachesP12_InFreeMode()
        {
            var m = Shaping();
            int changes = 0;
            m.ShapeAcceptabilityChanged += v => { if (v) changes++; };
            Assert.IsFalse(m.ShapeAcceptable, "swieza bryla nie spelnia P12");

            int cycles = ThrowCylinderVase(m);
            TestContext.WriteLine("cykle=" + cycles + " pokrycie=" + m.ThicknessCoverage + " wysokosc=" + m.Profile.Height
                + " objetosc=" + m.Profile.Volume() + " zawalenie=" + m.Physics.IsCollapsed);

            Assert.IsFalse(m.Physics.IsCollapsed);
            Assert.GreaterOrEqual(m.ThicknessCoverage, 0.9f);
            Assert.IsTrue(m.ShapeAcceptable);
            Assert.AreEqual(1, changes);
            Assert.Greater(m.Profile.Height, 0.2f, "scianki wyciagniete w gore");
        }

        [Test]
        public void Shaping_ProfileMustMatchPattern_UnlessFreeMode()
        {
            var pattern = new TaskPattern { Profile = new[] { 0.55f, 0.62f, 0.70f, 0.78f, 0.86f, 0.94f, 1.00f, 0.97f, 0.90f, 0.80f, 0.70f, 0.64f } };
            var m = Shaping(pattern);
            ThrowCylinderVase(m, maxCycles: 6);
            Assert.GreaterOrEqual(m.ThicknessCoverage, 0.9f, "grubosc w normie");
            Assert.Greater(m.ProfileError, 0.08f, "walec to nie wazon z wzoru");
            Assert.IsFalse(m.ShapeAcceptable);

            m.SetTaskPattern(new TaskPattern { FreeMode = true, Profile = pattern.Profile });
            Assert.IsTrue(m.ShapeAcceptable, "tryb swobodny nie sprawdza profilu");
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
