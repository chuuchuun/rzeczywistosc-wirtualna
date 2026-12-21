#nullable enable
using System.IO;
using System.Linq;
using Glinianka.Core;
using Glinianka.Link;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class StateMachineFlowTests
    {
        [Test]
        public void FullHappyPath_S1_To_S12()
        {
            using var h = new TestHarness();
            h.Start();
            Assert.AreEqual(StateId.S1, h.Machine.CurrentId);
            Assert.AreEqual(Location.Pracownia, h.SceneFlow.Current);
            Assert.AreEqual("Pracownia", h.Loader.Loaded[0]);
            Assert.IsFalse(h.Hud.ConnStatus.Goggles);

            h.Xr.Complete(); // P01
            Assert.AreEqual(StateId.S2, h.Machine.CurrentId);
            Assert.AreEqual(1, h.Link.StartPairingCalls);
            Assert.AreEqual(h.Loc.Get("s2.title"), h.Hud.Panel.Title);

            h.Link.RaiseDevicesConnected(); // P03
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);

            h.Confirm(); // P06: Nowa sesja
            Assert.AreEqual(StateId.S5, h.Machine.CurrentId);
            Assert.AreEqual(1, h.Session.TaskIndex);
            Assert.IsFalse(h.Session.IsRunning);

            h.Confirm(); // P10: Start
            Assert.AreEqual(StateId.S6, h.Machine.CurrentId);
            Assert.IsTrue(h.Session.IsRunning);
            Assert.AreEqual(StateId.S6, h.Save.CheckpointState);
            Assert.AreEqual(1, h.Craft.ResetClayCount);
            h.Step(1f);
            Assert.That(h.Session.Timer, Is.EqualTo(1f).Within(0.05f));

            h.Craft.RaiseClayCentered(); // warunek P11
            Assert.AreEqual(StateId.S6, h.Machine.CurrentId, "P11 wymaga dodatkowo A");
            Assert.AreEqual("A", h.Hud.ActionPrompt!.Button);
            h.Confirm(); // P11
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
            Assert.AreEqual(StateId.S7, h.Save.CheckpointState);
            Assert.AreEqual(StateId.S6, h.Save.PreviousCheckpointState);

            h.Craft.SetShapeAcceptable(true); // warunek P12
            h.Confirm(); // P12
            Assert.AreEqual(StateId.S8, h.Machine.CurrentId);
            Assert.AreEqual(StateId.S8, h.Save.CheckpointState);
            Assert.AreEqual(StateId.S7, h.Save.PreviousCheckpointState);

            h.Craft.SetDecorationsSatisfied(true); // warunek P13
            h.Confirm(); // P13
            Assert.AreEqual(StateId.S9, h.Machine.CurrentId);
            Assert.AreEqual(SceneFlow.AnimTransfer, h.SceneFlow.LastAnimation);
            Assert.AreEqual(Location.Pracownia, h.SceneFlow.Current);
            Assert.AreEqual(StateId.S9, h.Save.CheckpointState, "Checkpoint przy wejsciu do stanu rozgrywki");

            h.Step(h.Settings.TransferDurationSeconds - 0.5f);
            Assert.AreEqual(StateId.S9, h.Machine.CurrentId, "P16 dopiero po animacji");
            h.Step(0.6f); // P16: koniec animacji
            Assert.AreEqual(StateId.S10, h.Machine.CurrentId);
            Assert.AreEqual(Location.Piecownia, h.SceneFlow.Current);
            CollectionAssert.Contains(h.Loader.Loaded, "Piecownia");
            Assert.AreEqual(StateId.S10, h.Save.CheckpointState);

            h.Confirm(); // A (tap) nie startuje wypalu
            Assert.AreEqual(0, h.Craft.StartFiringCalls);
            h.Act(GameAction.HoldConfirm); // A przytrzymane 2 s
            Assert.AreEqual(1, h.Craft.StartFiringCalls);
            h.Act(GameAction.HoldConfirm); // powtorne przytrzymanie nie startuje drugi raz
            Assert.AreEqual(1, h.Craft.StartFiringCalls);
            h.Craft.RaiseFiringProgress(0.5f);
            h.Craft.RaiseFiringFinished(); // P17
            Assert.AreEqual(StateId.S11, h.Machine.CurrentId);
            Assert.AreEqual(Location.StanowiskoMalarskie, h.SceneFlow.Current);
            CollectionAssert.Contains(h.Loader.Loaded, "StanowiskoMalarskie");
            Assert.AreEqual(StateId.S11, h.Save.CheckpointState);

            h.Craft.SetPaintingSatisfied(true); // warunek P19
            h.Confirm(); // P19
            Assert.AreEqual(StateId.S12, h.Machine.CurrentId);
            Assert.AreEqual(SceneFlow.AnimResultsBoard, h.SceneFlow.LastAnimation);
            Assert.AreEqual(1, h.Craft.EvaluateCalls);
            Assert.AreEqual(1, h.Save.Results.Count);
            Assert.AreEqual(h.Craft.EvaluateResult, h.Save.Results[0].Score);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, h.Save.Results[0].Thumbnail);
            Assert.IsFalse(h.Session.IsRunning, "Timer zatrzymany na ekranie wynikow");
        }

        [Test]
        public void Scenes_AreLoadedInOrder_Pracownia_Piecownia_Malowanie()
        {
            using var h = new TestHarness();
            h.ReachResults();
            CollectionAssert.AreEqual(new[] { "Pracownia", "Piecownia", "StanowiskoMalarskie" }, h.Loader.Loaded);
            // P20: Nowa sesja (S12 -> S5) wraca do pracowni
            h.Confirm();
            Assert.AreEqual(StateId.S5, h.Machine.CurrentId);
            Assert.AreEqual(Location.Pracownia, h.SceneFlow.Current);
            CollectionAssert.AreEqual(new[] { "Pracownia", "Piecownia", "StanowiskoMalarskie", "Pracownia" }, h.Loader.Loaded);
        }

        [Test]
        public void P07_Continue_RestoresCheckpointAndSession()
        {
            string dir = Path.Combine(Path.GetTempPath(), "glinianka_p07_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                float savedElapsed;
                var h1 = new TestHarness(dir);
                h1.ReachDecorating(); // S8 -> checkpoint S8, poprzedni S7
                h1.Step(2f);
                savedElapsed = h1.Session.Timer;
                h1.Session.SetConfig(new ToolConfig { Tool = ToolType.Rylec, Size = 0.8f, Color = 4, Pattern = 2 });
                // zapis konfiguracji w checkpoincie S8 (ponowne wejscie z aktualna sesja)
                h1.Save.SaveCheckpoint(StateId.S8, h1.Session.Session);
                Assert.AreEqual(StateId.S8, h1.Save.CheckpointState);
                Assert.AreEqual(StateId.S7, h1.Save.PreviousCheckpointState);

                var h2 = new TestHarness(dir);
                h2.Start();
                h2.Xr.Complete();
                h2.Link.RaiseDevicesConnected();
                Assert.AreEqual(StateId.S3, h2.Machine.CurrentId);
                Assert.IsTrue(h2.Save.HasCheckpoint);
                Assert.AreEqual(h2.Loc.Get("s3.opt.continue"), h2.Hud.Panel.Options[0]);
                Assert.AreEqual(0, h2.Hud.Panel.SelectedIndex);

                h2.Confirm(); // P07: Kontynuuj
                Assert.AreEqual(StateId.S8, h2.Machine.CurrentId);
                Assert.That(h2.Session.Timer, Is.EqualTo(savedElapsed).Within(0.05f));
                Assert.IsTrue(h2.Session.IsRunning);
                Assert.AreEqual(4, h2.Session.Session.Config.Color);
                Assert.AreEqual(ToolType.Rylec, h2.Session.Session.Config.Tool);
                Assert.AreEqual(StateId.S7, h2.Save.PreviousCheckpointState, "P14 po kontynuacji nadal wraca do S7");
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }

        [Test]
        public void P14_RestoreCheckpoint_FromFormingStates()
        {
            using var h = new TestHarness();
            h.ReachDecorating(); // S8
            h.Act(GameAction.HoldBack);
            Assert.AreEqual("A", h.Hud.ActionPrompt!.Button);
            Assert.AreEqual(h.Loc.Get("restore.confirm"), h.Hud.CaptionText);
            h.Confirm(); // P14: S8 -> S7 (checkpoint S6? poprzedni stan S7)
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);

            // Przytrzymanie B, ale anulowanie B: Confirm dziala zgodnie ze stanem (ksztalt gotowy -> S8)
            h.Act(GameAction.HoldBack);
            h.Back();
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
            Assert.AreEqual("", h.Hud.CaptionText);
            h.Confirm(); // ShapeAccepted (S7 -> S8), a nie powrot do S6
            Assert.AreEqual(StateId.S8, h.Machine.CurrentId);

            h.Act(GameAction.HoldBack);
            h.Confirm(); // P14: S8 -> S7
            Assert.AreEqual(StateId.S7, h.Machine.CurrentId);

            h.Act(GameAction.HoldBack);
            h.Confirm(); // P14: S7 -> S6
            Assert.AreEqual(StateId.S6, h.Machine.CurrentId);

            h.Act(GameAction.HoldBack);
            h.Confirm(); // P14: S6 -> S6 (restart centrowania)
            Assert.AreEqual(StateId.S6, h.Machine.CurrentId);
            Assert.AreEqual(StateId.S6, h.Save.CheckpointState);
            Assert.GreaterOrEqual(h.Craft.ResetClayCount, 3);
        }

        [Test]
        public void P20_NewSession_AdvancesTaskResetsTimerAndKeepsConfig()
        {
            using var h = new TestHarness();
            h.ReachResults(); // S12, zadanie 1
            var config = new ToolConfig { Tool = ToolType.Gladzik, Size = 0.3f, Color = 7, Pattern = 1 };
            h.Session.SetConfig(config);
            h.Step(3f);
            Assert.AreEqual(1, h.Session.TaskIndex);

            h.Confirm(); // P20: Nowa sesja
            Assert.AreEqual(StateId.S5, h.Machine.CurrentId);
            Assert.AreEqual(2, h.Session.TaskIndex);
            Assert.AreEqual(0f, h.Session.Timer);
            Assert.IsFalse(h.Session.IsRunning);
            Assert.AreEqual(7, h.Session.Session.Config.Color);
            Assert.AreEqual(ToolType.Gladzik, h.Session.Session.Config.Tool);
            Assert.AreEqual(h.Loc.Get("s3.opt.new"), h.Loc.Get("s3.opt.new")); // sanity
        }

        [Test]
        public void P21_MainMenu_FromResults()
        {
            using var h = new TestHarness();
            h.ReachResults();
            h.NavDown(); // Menu glowne
            h.Confirm();
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.IsFalse(h.Session.IsRunning);
            Assert.AreEqual(1, h.Save.Results.Count);
            Assert.AreEqual(h.Loc.Get("s3.opt.continue"), h.Hud.Panel.Options[0], "Zapis istnieje, wiec Kontynuuj jest na liscie");
        }

        [Test]
        public void P22_P28_QuitFromResults_DeclineReturnsToResults_WithoutDuplicatingScore()
        {
            using var h = new TestHarness();
            h.ReachResults();
            h.NavDown();
            h.NavDown(); // Zakoncz
            h.Confirm(); // P22
            Assert.AreEqual(StateId.S15, h.Machine.CurrentId);
            Assert.AreEqual(StateId.S12, h.Machine.QuitReturnTo);
            Assert.AreEqual(1, h.Save.Results.Count);

            h.Back(); // P28: B: Nie
            Assert.AreEqual(StateId.S12, h.Machine.CurrentId);
            Assert.AreEqual(1, h.Save.Results.Count, "P28 nie powtarza oceny");
            Assert.AreEqual(1, h.Craft.EvaluateCalls);
            Assert.AreEqual(StateId.S12, h.Machine.CurrentId);

            h.NavDown();
            h.NavDown();
            h.Confirm(); // P22 ponownie
            Assert.AreEqual(StateId.S15, h.Machine.CurrentId);
            h.Confirm(); // A: Tak -> P09
            Assert.IsTrue(h.ExternalExitRequested);
        }

        [Test]
        public void P08_P09_QuitFromMenu_ConfirmRaisesExitRequest()
        {
            using var h = new TestHarness();
            h.ReachMainMenu(); // S3: opcje [Nowa sesja, Samouczek, Ustawienia, O aplikacji, Zakoncz]
            Assert.AreEqual(5, h.Hud.Panel.Options.Count);
            h.NavUp(); // zawija na Zakoncz
            Assert.AreEqual(4, h.Hud.Panel.SelectedIndex);
            Assert.AreEqual(h.Loc.Get("s3.opt.quit"), h.Hud.Panel.Options[4]);
            h.Confirm(); // P08
            Assert.AreEqual(StateId.S15, h.Machine.CurrentId);
            Assert.AreEqual(StateId.S3, h.Machine.QuitReturnTo);

            h.Back(); // P28
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);

            h.NavUp();
            h.Confirm(); // P08
            Assert.AreEqual(StateId.S15, h.Machine.CurrentId);
            h.NavDown(); // Nie
            h.Confirm(); // P28
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);

            h.NavUp();
            h.Confirm(); // P08
            h.Confirm(); // Tak -> P09
            Assert.AreEqual(StateId.S15, h.Machine.CurrentId, "P09 konczy aplikacje (ExitRequested)");
            Assert.IsTrue(h.ExternalExitRequested);
        }

        [Test]
        public void P04_P05_Tutorial_CompletesAndSavesFlag()
        {
            using var h = new TestHarness();
            h.ReachMainMenu();
            h.NavDown(); // Samouczek
            h.Confirm(); // P04
            Assert.AreEqual(StateId.S4, h.Machine.CurrentId);
            Assert.AreEqual(0, h.Tutorial.StepIndex);

            h.Act(GameAction.Help); // Y: powtorz
            Assert.AreEqual(0, h.Tutorial.StepIndex);
            Assert.AreEqual(h.Loc.Get("s4.caption.repeat"), h.Hud.CaptionText);

            for (int i = 0; i < 5; i++)
            {
                h.Confirm();
                Assert.AreEqual(StateId.S4, h.Machine.CurrentId, "Po " + (i + 1) + " krokach samouczek trwa");
            }
            Assert.AreEqual(5, h.Tutorial.StepIndex);
            h.Confirm(); // 6. krok -> P05
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.IsTrue(h.Save.TutorialCompleted);
            Assert.IsTrue(new SaveGameService(h.Save.Path).TutorialCompleted, "Flaga ukonczenia zapisana na dysku");
        }

        [Test]
        public void P05_Tutorial_CanBeSkippedWithHoldB()
        {
            using var h = new TestHarness();
            h.ReachMainMenu();
            h.NavDown();
            h.Confirm(); // S4
            h.Act(GameAction.HoldBack); // B (2 s) pomin
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.IsTrue(h.Save.TutorialCompleted);
        }

        [Test]
        public void P15_Tutorial_MenuOpensPauseOverlay()
        {
            using var h = new TestHarness();
            h.ReachMainMenu();
            h.NavDown();
            h.Confirm(); // S4
            h.Menu(); // Menu pauza w S4 (tabela 3)
            Assert.AreEqual(StateId.S13, h.Machine.OverlayId);
            Assert.AreEqual(StateId.S4, ((OverlayState)h.Machine.Overlay!).ReturnTo);
        }

        [Test]
        public void P10_P16_SkipTransferAnimationWithA()
        {
            using var h = new TestHarness();
            h.ReachTransfer(); // S9
            Assert.AreEqual(StateId.S9, h.Machine.CurrentId);
            h.Confirm(); // A: pomin animacje -> P16
            Assert.AreEqual(StateId.S10, h.Machine.CurrentId);
            Assert.AreEqual(Location.Piecownia, h.SceneFlow.Current);
        }

        [Test]
        public void S6_ConfirmWithoutCentering_StaysInState()
        {
            using var h = new TestHarness();
            h.ReachCentering(); // S6
            h.Confirm();
            Assert.AreEqual(StateId.S6, h.Machine.CurrentId);
            Assert.AreEqual(h.Loc.Get("s6.caption.waiting"), h.Hud.CaptionText);
        }

        [Test]
        public void Conditions_NotMet_ConfirmStaysInShapingDecoratingPainting()
        {
            using (var h = new TestHarness())
            {
                h.ReachShaping(); // S7
                h.Confirm();
                Assert.AreEqual(StateId.S7, h.Machine.CurrentId);
                Assert.AreEqual(h.Loc.Get("s7.caption.notready"), h.Hud.CaptionText);
                h.Craft.SetShapeAcceptable(true);
                Assert.AreEqual("A", h.Hud.ActionPrompt!.Button);
                h.Confirm();
                Assert.AreEqual(StateId.S8, h.Machine.CurrentId);

                h.Confirm();
                Assert.AreEqual(StateId.S8, h.Machine.CurrentId);
                Assert.AreEqual(h.Loc.Get("s8.caption.notready"), h.Hud.CaptionText);
                h.Craft.SetDecorationsSatisfied(true);
                Assert.AreEqual("A", h.Hud.ActionPrompt!.Button);
            }
            using (var h = new TestHarness())
            {
                h.ReachPainting(); // S11
                h.Confirm();
                Assert.AreEqual(StateId.S11, h.Machine.CurrentId);
                Assert.AreEqual(h.Loc.Get("s11.caption.notready"), h.Hud.CaptionText);
                h.Craft.SetPaintingSatisfied(true);
                Assert.AreEqual("A", h.Hud.ActionPrompt!.Button);
                h.Confirm();
                Assert.AreEqual(StateId.S12, h.Machine.CurrentId);
            }
        }

        [Test]
        public void GameplayActions_UndoHelpHoldHelp_AreForwarded()
        {
            using var h = new TestHarness();
            h.ReachShaping(); // S7
            h.Act(GameAction.Undo);
            Assert.AreEqual(1, h.Craft.UndoCalls);
            Assert.AreEqual(h.Loc.Get("hud.undo"), h.Hud.CaptionText);
            h.Act(GameAction.HoldHelp);
            Assert.AreEqual(1, h.RecenterRequests);
            Assert.AreEqual(h.Loc.Get("hud.recentered"), h.Hud.CaptionText);
            h.Act(GameAction.Help);
            Assert.AreEqual(h.Loc.Get("s7.help"), h.Hud.CaptionText);
        }

        [Test]
        public void WallCollapsed_ShowsWarningWithoutLeavingState()
        {
            using var h = new TestHarness();
            h.ReachCentering(); // S6
            h.Craft.RaiseWallCollapsed();
            Assert.AreEqual(StateId.S6, h.Machine.CurrentId);
            Assert.AreEqual(h.Loc.Get("s8.caption.collapse"), h.Hud.CaptionText);
        }

        [Test]
        public void S5_Back_ReturnsToMainMenu()
        {
            using var h = new TestHarness();
            h.ReachBriefing();
            Assert.AreEqual(StateId.S5, h.Machine.CurrentId);
            h.Back(); // UI-01
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);

            h.Confirm(); // Nowa sesja -> S5
            h.NavDown(); // Wroc
            h.Confirm();
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
        }

        [Test]
        public void S1_SkipLogoWithA_AndXrErrorExitWithB()
        {
            using (var h = new TestHarness())
            {
                h.Start();
                h.Confirm(); // A: pomin logo
                Assert.AreEqual(StateId.S2, h.Machine.CurrentId);
            }
            using (var h = new TestHarness())
            {
                h.Xr.Fail("Brak gogli");
                h.Start();
                Assert.AreEqual(StateId.S1, h.Machine.CurrentId);
                h.Back(); // B zamyka tylko przy bledzie XR
                Assert.IsTrue(h.ExternalExitRequested);
                Assert.AreEqual(StateId.S1, h.Machine.CurrentId, "Zamkniecie przez zdarzenie ExitRequested");
            }
            using (var h = new TestHarness())
            {
                h.Start();
                h.Back(); // bez bledu XR: B nie ma akcji
                Assert.IsFalse(h.ExternalExitRequested);
                Assert.AreEqual(StateId.S1, h.Machine.CurrentId);
            }
        }

        [Test]
        public void S3_SettingsAndAbout_ToggleInfoWithoutLeavingMenu()
        {
            using var h = new TestHarness();
            h.ReachMainMenu();
            int baseLines = h.Hud.Panel.Lines.Count;
            h.NavDown(); // Samouczek
            h.NavDown(); // Ustawienia
            Assert.AreEqual(h.Loc.Get("s3.opt.settings"), h.Hud.Panel.Options[h.Hud.Panel.SelectedIndex]);
            h.Confirm();
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.AreEqual(baseLines + 1, h.Hud.Panel.Lines.Count);
            h.Back();
            Assert.AreEqual(baseLines, h.Hud.Panel.Lines.Count);
            h.NavDown(); // O aplikacji
            h.Confirm();
            Assert.AreEqual(baseLines + 1, h.Hud.Panel.Lines.Count);
            Assert.AreEqual(h.Loc.Get("s3.about.body"), h.Hud.Panel.Lines[baseLines]);
        }

        [Test]
        public void S2_Panel_ShowsCodeAndDeviceStatus_AndRetryCallsLink()
        {
            using var h = new TestHarness();
            h.Start();
            h.Xr.Complete(); // S2
            h.Step(0.3f);
            string lines = string.Join("\n", h.Hud.Panel.Lines);
            StringAssert.Contains("1234", lines);
            StringAssert.Contains(h.Loc.Get("s2.status.ok"), lines); // gogle
            h.Confirm(); // A: ponow
            Assert.AreEqual(1, h.Link.RetryPairingCalls);
        }

        [Test]
        public void S2_ContinueWithoutPhone_OnlyWithSavedConfig()
        {
            using var h = new TestHarness();
            h.Start(); // S1
            h.Link.HasSavedConfig = false;
            h.Link.ContinueWithoutPhoneResult = false;
            h.Xr.Complete(); // S2
            h.Back();
            Assert.AreEqual(StateId.S2, h.Machine.CurrentId);
            Assert.AreEqual(h.Loc.Get("s2.caption.nosavedconfig"), h.Hud.CaptionText);

            h.Link.HasSavedConfig = true;
            h.Link.ContinueWithoutPhoneResult = true;
            h.Back(); // B: kontynuuj bez telefonu (z zapisem)
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.AreEqual(2, h.Link.ContinueWithoutPhoneCalls);
        }

        [Test]
        public void P03_SynchronizesConfigFromPhone()
        {
            using var h = new TestHarness();
            h.Start(); // S1
            h.Xr.Complete(); // S2
            var config = new ToolConfig { Tool = ToolType.Pedzel, Size = 0.7f, Color = 3, Pattern = 1 };
            h.Link.CurrentConfig = config;
            h.Link.RaiseDevicesConnected(); // P03
            Assert.AreEqual(StateId.S3, h.Machine.CurrentId);
            Assert.AreEqual(config, h.Session.Session.Config);
            h.Confirm(); // Nowa sesja uzywa konfiguracji z telefonu
            Assert.AreEqual(config, h.Session.Session.Config);
        }
    }
}
