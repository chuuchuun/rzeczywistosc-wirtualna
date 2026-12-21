#nullable enable
using Glinianka.Core;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class StateMachineOverlayTests
    {
        [Test]
        public void P15_P23_PauseFreezesTimer_ResumeCountsDown3_2_1()
        {
            using var h = new TestHarness();
            h.ReachShaping(); // S7
            float timerBeforePause = h.Session.Timer;

            h.Menu(); // P15
            Assert.AreEqual(StateId.S13, h.Machine.OverlayId);
            Assert.IsTrue(h.Machine.IsPaused);
            Assert.IsTrue(h.Session.IsPaused);
            Assert.AreEqual(StateId.S7, ((OverlayState)h.Machine.Overlay!).ReturnTo);
            Assert.AreEqual(h.Loc.Get("s13.title"), h.Hud.Panel.Title);

            h.Step(2f);
            Assert.AreEqual(timerBeforePause, h.Session.Timer, "Timer stoi w pauzie");

            h.Confirm(); // A: Wznow -> P23
            Assert.IsNull(h.Machine.OverlayId);
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
            Assert.IsTrue(h.Machine.IsResumeCountingDown);
            Assert.AreEqual("3", h.Hud.CaptionText);

            h.Step(1.01f);
            Assert.IsTrue(h.Machine.IsResumeCountingDown);
            Assert.AreEqual("2", h.Hud.CaptionText);
            Assert.AreEqual(timerBeforePause, h.Session.Timer, "Timer stoi w odliczaniu");

            h.Step(1.0f);
            Assert.AreEqual("1", h.Hud.CaptionText);

            h.Step(1.0f); // koniec odliczania
            Assert.IsFalse(h.Machine.IsResumeCountingDown);
            Assert.IsFalse(h.Session.IsPaused);
            Assert.AreEqual(h.Loc.Get("hud.resumed"), h.Hud.CaptionText);
            Assert.AreEqual(timerBeforePause, h.Session.Timer, "Timer rusza dopiero po odliczaniu");

            h.Step(1f);
            Assert.That(h.Session.Timer, Is.EqualTo(timerBeforePause + 1f).Within(0.06f));
        }

        [Test]
        public void P23_PauseResume_WithBackButtonAlsoResumes()
        {
            using var h = new TestHarness();
            h.ReachShaping();
            h.Menu(); // S13
            h.Back(); // B/Menu wznow
            Assert.IsNull(h.Machine.OverlayId);
            Assert.IsTrue(h.Machine.IsResumeCountingDown);
            h.Step(h.Settings.ResumeCountdownSeconds + 0.1f);
            Assert.IsFalse(h.Session.IsPaused);
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
        }

        [Test]
        public void P24_SaveAndExit_FromPause_SavesCheckpointAndReturnsToMenu()
        {
            using var h = new TestHarness();
            h.ReachShaping(); // S7
            h.Menu(); // S13
            h.NavDown();
            h.NavDown();
            h.NavDown(); // Zapisz i wyjdz
            Assert.AreEqual(3, h.Hud.Panel.SelectedIndex);
            h.Confirm(); // P24
            Assert.IsNull(h.Machine.OverlayId);
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.AreEqual(StateId.S7, h.Save.CheckpointState);
            Assert.IsFalse(h.Session.IsRunning);
            Assert.IsTrue(h.Save.LoadCheckpoint());
            Assert.AreEqual(h.Loc.Get("s3.opt.continue"), h.Hud.Panel.Options[0]);
        }

        [Test]
        public void P18_Firing_Pause_ResumesToFiring()
        {
            using var h = new TestHarness();
            h.ReachFiring(); // S10
            h.Act(GameAction.HoldConfirm);
            Assert.AreEqual(1, h.Craft.StartFiringCalls);
            float t0 = h.Session.Timer;
            h.Menu(); // P18: S10 -> S13
            Assert.AreEqual(StateId.S13, h.Machine.OverlayId);
            Assert.AreEqual(StateId.S10, ((OverlayState)h.Machine.Overlay!).ReturnTo);
            h.Step(2f);
            Assert.AreEqual(t0, h.Session.Timer);
            h.Confirm(); // Wznow
            h.Step(h.Settings.ResumeCountdownSeconds + 0.1f);
            Assert.AreEqual(StateId.S10, h.Machine.CurrentId);
            Assert.IsFalse(h.Machine.IsPaused);
            h.Step(1f);
            Assert.Greater(h.Session.Timer, t0 + 0.9f);
        }

        [Test]
        public void P23_OverlayIgnoresGameplayActions()
        {
            using var h = new TestHarness();
            h.ReachShaping();
            h.Menu();
            h.Act(GameAction.Undo);
            Assert.AreEqual(0, h.Craft.UndoCalls);
            Assert.AreEqual(StateId.S13, h.Machine.OverlayId);
        }

        [Test]
        public void P23_Resume_RestoresPromptTelemetryAndHintsOfUnderlyingState()
        {
            using var h = new TestHarness();
            h.ReachShaping(); // S7
            h.Craft.Telemetry = new Glinianka.Shared.TelemetryData { WheelRpm = 80f, Pressure = 0.5f, WallThicknessMm = 9f };
            h.Step(0.1f); // Tick S7 ustawia telemetrie w HUD
            h.Craft.SetShapeAcceptable(true); // ksztalt gotowy -> prompt A
            Assert.AreEqual("A", h.Hud.ActionPrompt!.Button);
            Assert.AreEqual(2, h.Hud.Hints.Count);
            var telemetryBefore = h.Hud.Telemetry;

            h.Menu(); // P15 -> S13: nakladka ma wlasny HUD
            Assert.IsNull(h.Hud.ActionPrompt);
            Assert.AreEqual(h.Loc.Get("s13.hint1"), h.Hud.Hints[0]);

            h.Confirm(); // P23: Wznow -> powrot do S7
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
            Assert.AreEqual("A", h.Hud.ActionPrompt!.Button, "Prompt stanu S7 wraca po zdjeciu nakladki");
            Assert.AreEqual(h.Loc.Get("s7.hint1"), h.Hud.Hints[0]);
            Assert.AreEqual(h.Loc.Get("s7.hint2"), h.Hud.Hints[1]);
            Assert.AreEqual(h.Loc.Get("s7.title"), h.Hud.Panel.Title);
            Assert.AreEqual(telemetryBefore, h.Hud.Telemetry, "Telemetria przywrocona z migawki");

            h.Step(h.Settings.ResumeCountdownSeconds + 0.1f);
            Assert.IsFalse(h.Machine.IsResumeCountingDown);
            Assert.AreEqual("A", h.Hud.ActionPrompt!.Button, "Prompt zostaje po odliczaniu 3-2-1");
            Assert.AreEqual(h.Loc.Get("s7.hint1"), h.Hud.Hints[0]);
        }

        [Test]
        public void P26_ConnectionRestored_RestoresPromptAndHintsOfUnderlyingState()
        {
            using var h = new TestHarness();
            h.ReachDecorating(); // S8
            h.Craft.SetDecorationsSatisfied(true); // zdobienia gotowe -> prompt A
            Assert.AreEqual("A", h.Hud.ActionPrompt!.Button);

            h.Link.RaiseConnectionLost(); // P25 -> S14
            Assert.IsNull(h.Hud.ActionPrompt);
            h.Link.RaiseConnectionRestored(); // P26 -> S8
            Assert.AreEqual(StateId.S8, h.Machine.CurrentId);
            Assert.AreEqual("A", h.Hud.ActionPrompt!.Button, "Prompt stanu S8 wraca po utracie polaczenia");
            Assert.AreEqual(h.Loc.Get("s8.hint1"), h.Hud.Hints[0]);
            Assert.AreEqual(h.Loc.Get("s8.title"), h.Hud.Panel.Title);
        }

        [Test]
        public void P24_SaveAndExit_DoesNotRestoreOldHudInMainMenu()
        {
            using var h = new TestHarness();
            h.ReachShaping();
            h.Menu(); // S13
            h.NavDown();
            h.NavDown();
            h.NavDown();
            h.Confirm(); // P24 -> S3
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.AreEqual(h.Loc.Get("s3.title"), h.Hud.Panel.Title);
            Assert.AreEqual(h.Loc.Get("s3.hint1"), h.Hud.Hints[0]);
            Assert.IsNull(h.Hud.ActionPrompt, "Menu glowne nie dziedziczy promptu formowania");
        }

        [Test]
        public void P25_P26_ConnectionLostFreezesAndRestores()
        {
            using var h = new TestHarness();
            h.ReachShaping(); // S7
            float t0 = h.Session.Timer;
            h.Link.RaiseConnectionLost(); // P25
            Assert.AreEqual(StateId.S14, h.Machine.OverlayId);
            Assert.AreEqual(StateId.S7, ((OverlayState)h.Machine.Overlay!).ReturnTo);
            Assert.IsTrue(h.Machine.IsPaused);
            Assert.AreEqual(h.Loc.Get("s14.title"), h.Hud.Panel.Title);
            h.Step(1.5f);
            Assert.AreEqual(t0, h.Session.Timer);

            h.Link.RaiseConnectionRestored(); // P26
            Assert.IsNull(h.Machine.OverlayId);
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
            Assert.IsFalse(h.Session.IsPaused);
            h.Step(1f);
            Assert.Greater(h.Session.Timer, t0 + 0.9f);
        }

        [Test]
        public void P25_P27_ControllersLost30s_SwitchesToPause_ThenReturnsToGameplay()
        {
            using var h = new TestHarness();
            h.ReachShaping(); // S7
            h.Link.RaiseConnectionLost(); // P25 -> S14
            Assert.AreEqual(StateId.S14, h.Machine.OverlayId);
            h.Link.RaiseControllersLostTimeout(); // P27 -> S13
            Assert.AreEqual(StateId.S13, h.Machine.OverlayId);
            Assert.AreEqual(StateId.S7, ((OverlayState)h.Machine.Overlay!).ReturnTo);
            Assert.AreEqual(StateId.S7, h.Save.CheckpointState);
            Assert.IsTrue(h.Save.LoadCheckpoint());

            h.Confirm(); // A: Wznow
            h.Step(h.Settings.ResumeCountdownSeconds + 0.1f);
            Assert.IsNull(h.Machine.OverlayId);
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
            Assert.IsFalse(h.Machine.IsPaused);
        }

        [Test]
        public void P26_A_ContinueOffline_ResumesImmediately()
        {
            using var h = new TestHarness();
            h.ReachDecorating(); // S8
            h.Link.RaiseConnectionLost(); // S14
            h.Confirm(); // A: ponow / kontynuuj offline -> P26
            Assert.IsNull(h.Machine.OverlayId);
            Assert.AreEqual(StateId.S8, h.Machine.CurrentId);
            Assert.IsFalse(h.Session.IsPaused);
            Assert.IsFalse(h.Machine.IsResumeCountingDown, "P26 wznawia bez odliczania");
        }

        [Test]
        public void P25_FromAllGameplayStates_ExceptNonGameplay()
        {
            using (var h = new TestHarness())
            {
                h.ReachMainMenu();
                h.Link.RaiseConnectionLost();
                Assert.IsNull(h.Machine.OverlayId, "S3 nie ma przejscia P25");
                Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            }
            using (var h = new TestHarness())
            {
                h.ReachTransfer(); // S9
                h.Link.RaiseConnectionLost();
                Assert.AreEqual(StateId.S14, h.Machine.OverlayId);
                Assert.AreEqual(StateId.S9, ((OverlayState)h.Machine.Overlay!).ReturnTo);
            }
            using (var h = new TestHarness())
            {
                h.ReachPainting(); // S11
                h.Link.RaiseConnectionLost();
                Assert.AreEqual(StateId.S14, h.Machine.OverlayId);
                Assert.AreEqual(StateId.S11, ((OverlayState)h.Machine.Overlay!).ReturnTo);
            }
        }

        [Test]
        public void S14_Menu_SaveAndExit_SavesCheckpointAndReturnsToMenu()
        {
            using var h = new TestHarness();
            h.ReachTransfer(); // S9
            h.Link.RaiseConnectionLost(); // S14
            h.Menu(); // Menu: zapisz i wyjdz (tabela 3)
            Assert.IsNull(h.Machine.OverlayId);
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.AreEqual(StateId.S9, h.Save.CheckpointState);
            Assert.IsFalse(h.Session.IsRunning);
        }

        [Test]
        public void S14_CancelPendingRestore_AndBackButton_ShowsMinimizedCaption()
        {
            using var h = new TestHarness();
            h.ReachCentering(); // S6
            h.Link.RaiseConnectionLost();
            h.Back(); // B: minimalizuj (tylko telefon)
            Assert.AreEqual(StateId.S14, h.Machine.OverlayId);
            Assert.AreEqual(h.Loc.Get("s14.caption.minimized"), h.Hud.CaptionText);
        }

        [Test]
        public void S13_SettingsAndControls_ShowInfoLines()
        {
            using var h = new TestHarness();
            h.ReachShaping();
            h.Menu(); // S13
            int lines = h.Hud.Panel.Lines.Count;
            h.NavDown(); // Ustawienia
            h.Confirm();
            Assert.AreEqual(lines + 1, h.Hud.Panel.Lines.Count);
            Assert.AreEqual(StateId.S13, h.Machine.OverlayId);
            h.NavDown(); // Sterowanie
            h.Confirm();
            Assert.AreEqual(h.Loc.Get("s13.caption.controls"), h.Hud.Panel.Lines[lines]);
        }
    }
}
