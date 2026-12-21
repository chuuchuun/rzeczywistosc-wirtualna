#nullable enable
using System;
using System.IO;
using Glinianka.Core;
using Glinianka.Shared;
using NUnit.Framework;

namespace Glinianka.Tests
{
    public sealed class SessionManagerTests
    {
        [Test]
        public void NewSession_ResetsTaskAndTimer()
        {
            var s = new SessionManager();
            var config = new ToolConfig { Tool = ToolType.Pedzel, Color = 5, Size = 0.9f, Pattern = 2 };
            s.NewSession(config);
            Assert.AreEqual(1, s.TaskIndex);
            Assert.AreEqual(0f, s.Timer);
            Assert.IsFalse(s.IsRunning);
            Assert.AreEqual(5, s.Session.Config.Color);
            Assert.AreEqual(StateId.S5, s.Session.StateId);
        }

        [Test]
        public void AdvanceTask_CyclesThrough1To4()
        {
            var s = new SessionManager();
            s.NewSession();
            Assert.AreEqual(1, s.TaskIndex);
            s.AdvanceTask();
            Assert.AreEqual(2, s.TaskIndex);
            s.AdvanceTask();
            Assert.AreEqual(3, s.TaskIndex);
            s.AdvanceTask();
            Assert.AreEqual(4, s.TaskIndex);
            s.AdvanceTask();
            Assert.AreEqual(1, s.TaskIndex, "Po 4 zadaniu sesja wraca do 1");
        }

        [Test]
        public void Tick_AdvancesOnlyWhenRunningAndNotPaused()
        {
            var s = new SessionManager();
            s.NewSession();
            s.Tick(5f);
            Assert.AreEqual(0f, s.Timer, "Timer nie startuje przed P10");

            s.StartTimer();
            s.Tick(1.5f);
            Assert.That(s.Timer, Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(s.Session.Elapsed, Is.EqualTo(1.5f).Within(1e-4f));

            s.Pause();
            s.Tick(2f);
            Assert.That(s.Timer, Is.EqualTo(1.5f).Within(1e-4f), "Pauza zatrzymuje timer");

            s.Resume();
            s.Tick(0.5f);
            Assert.That(s.Timer, Is.EqualTo(2.0f).Within(1e-4f));

            s.Stop();
            s.Tick(1f);
            Assert.That(s.Timer, Is.EqualTo(2.0f).Within(1e-4f));
        }

        [Test]
        public void RestoreFromCheckpoint_RestoresElapsedTaskAndConfig()
        {
            var s = new SessionManager();
            s.RestoreFromCheckpoint(StateId.S8, 42.5f, 3, new ToolConfig { Tool = ToolType.Walek, Color = 11 });
            Assert.AreEqual(StateId.S8, s.Session.StateId);
            Assert.AreEqual(3, s.TaskIndex);
            Assert.AreEqual(42.5f, s.Timer);
            Assert.IsTrue(s.IsRunning);
            Assert.AreEqual(ToolType.Walek, s.Session.Config.Tool);
        }

        [Test]
        public void ResetKeepingConfig_ClearsProgressKeepsConfigAndTask()
        {
            var s = new SessionManager();
            s.NewSession(new ToolConfig { Tool = ToolType.Rylec, Color = 6, Size = 0.4f, Pattern = 3 });
            s.StartTimer();
            s.Tick(10f);
            s.AdvanceTask();
            s.Session.ClaySnapshot = new byte[] { 9 };
            s.Session.PaintSnapshot = new byte[] { 8 };

            s.ResetKeepingConfig();
            Assert.AreEqual(0f, s.Timer);
            Assert.AreEqual(0f, s.Session.Elapsed);
            Assert.AreEqual(2, s.TaskIndex);
            Assert.IsNull(s.Session.ClaySnapshot);
            Assert.IsNull(s.Session.PaintSnapshot);
            Assert.AreEqual(6, s.Session.Config.Color);
            Assert.AreEqual(StateId.S5, s.Session.StateId);
            Assert.IsFalse(s.IsRunning);
        }

        [Test]
        public void SetConfig_ClampsColorToPaletteRange()
        {
            var s = new SessionManager();
            s.NewSession();
            s.SetConfig(new ToolConfig { Color = 99, Size = 5f });
            Assert.AreEqual(11, s.Session.Config.Color);
            Assert.AreEqual(1f, s.Session.Config.Size);
        }
    }

    public sealed class SaveGameServiceTests : IDisposable
    {
        private string _dir = "";
        private string _path = "";

        [SetUp]
        public void SetUpPaths()
        {
            // NUnit domyslnie wspoldzieli instancje fixture miedzy testami - katalog na test.
            _dir = Path.Combine(Path.GetTempPath(), "glinianka_save_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _path = Path.Combine(_dir, "savegame.json");
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); } catch (IOException) { }
        }

        [Test]
        public void SaveCheckpoint_RejectsNonGameplayStates()
        {
            var save = new SaveGameService(_path);
            Assert.Throws<ArgumentOutOfRangeException>(() => save.SaveCheckpoint(StateId.S3));
            Assert.Throws<ArgumentOutOfRangeException>(() => save.SaveCheckpoint(StateId.S12));
        }

        [Test]
        public void SaveCheckpoint_PersistsAndLoadCheckpointRestores()
        {
            var save = new SaveGameService(_path);
            Assert.IsFalse(save.LoadCheckpoint());
            Assert.IsFalse(save.HasCheckpoint);

            var session = new SessionData
            {
                TaskIndex = 2,
                Elapsed = 12.5f,
                Config = new ToolConfig { Tool = ToolType.Gladzik, Size = 0.6f, Color = 8, Pattern = 1 },
                ClaySnapshot = new byte[] { 1, 2 },
                PaintSnapshot = new byte[] { 3, 4 }
            };
            save.SaveCheckpoint(StateId.S6, session);
            Assert.AreEqual(StateId.S6, session.StateId);

            var reloaded = new SaveGameService(_path);
            Assert.IsTrue(reloaded.LoadCheckpoint());
            Assert.AreEqual(StateId.S6, reloaded.CheckpointState);
            Assert.AreEqual(12.5f, reloaded.CheckpointElapsed);
            Assert.AreEqual(2, reloaded.CheckpointTaskIndex);
            Assert.AreEqual(8, reloaded.CheckpointConfig!.Color);
            Assert.AreEqual(ToolType.Gladzik, reloaded.CheckpointConfig.Tool);
        }

        [Test]
        public void PreviousCheckpoint_IsKeptForRestoreP14()
        {
            var save = new SaveGameService(_path);
            save.SaveCheckpoint(StateId.S6);
            Assert.IsNull(save.PreviousCheckpointState);
            save.SaveCheckpoint(StateId.S7);
            Assert.AreEqual(StateId.S6, save.PreviousCheckpointState);
            save.SaveCheckpoint(StateId.S8);
            Assert.AreEqual(StateId.S7, save.PreviousCheckpointState);
            save.SaveCheckpoint(StateId.S8); // ponowny zapis tego samego stanu nie nadpisuje poprzedniego
            Assert.AreEqual(StateId.S7, save.PreviousCheckpointState);
            Assert.AreEqual(StateId.S8, save.CheckpointState);

            var reloaded = new SaveGameService(_path);
            reloaded.LoadCheckpoint();
            Assert.AreEqual(StateId.S8, reloaded.CheckpointState);
            Assert.AreEqual(StateId.S7, reloaded.PreviousCheckpointState);
        }

        [Test]
        public void SaveResult_AddsToGalleryAndPersistsThumbnail()
        {
            var save = new SaveGameService(_path);
            save.SaveCheckpoint(StateId.S11, new SessionData { TaskIndex = 3 });
            save.SaveResult(ScoreResult.Create(0.92f, 0.90f, 0.88f), new byte[] { 7, 7, 7 });
            save.SaveResult(ScoreResult.Create(0.50f, 0.50f, 0.50f));

            Assert.AreEqual(2, save.Results.Count);
            Assert.AreEqual(3, save.Results[0].Score.Stars);
            Assert.AreEqual(1, save.Results[1].Score.Stars);
            Assert.AreEqual(3, save.Results[0].TaskIndex);
            CollectionAssert.AreEqual(new byte[] { 7, 7, 7 }, save.Results[0].Thumbnail);
            Assert.IsNull(save.Results[1].Thumbnail);

            var reloaded = new SaveGameService(_path);
            Assert.AreEqual(2, reloaded.Results.Count);
            Assert.AreEqual(0.92f, reloaded.Results[0].Score.Symmetry, 1e-4f);
            CollectionAssert.AreEqual(new byte[] { 7, 7, 7 }, reloaded.Results[0].Thumbnail);
        }

        [Test]
        public void TutorialFlagAndPreferences_PersistAfterSavePreferences()
        {
            var save = new SaveGameService(_path);
            Assert.IsFalse(save.TutorialCompleted);
            save.SetTutorialCompleted(true);
            save.SetLastConfig(new ToolConfig { Tool = ToolType.Gabka, Color = 2, Size = 0.25f });
            save.SetPreference("language", "pl");
            save.SavePreferences();

            var reloaded = new SaveGameService(_path);
            Assert.IsTrue(reloaded.TutorialCompleted);
            Assert.AreEqual(ToolType.Gabka, reloaded.LastConfig!.Tool);
            Assert.AreEqual("pl", reloaded.GetPreference("language"));
        }

        [Test]
        public void ClearCheckpoint_RemovesSavedCheckpoint()
        {
            var save = new SaveGameService(_path);
            save.SaveCheckpoint(StateId.S7);
            save.ClearCheckpoint();
            Assert.IsFalse(save.HasCheckpoint);
            Assert.IsFalse(new SaveGameService(_path).LoadCheckpoint());
        }

        [Test]
        public void CorruptedFile_DoesNotThrow_StartsWithCleanState()
        {
            File.WriteAllText(_path, "{ to nie jest json ");
            SaveGameService save = null!;
            Assert.DoesNotThrow(() => save = new SaveGameService(_path));
            Assert.IsFalse(save.HasCheckpoint);
            Assert.IsFalse(save.LoadCheckpoint());
        }
    }

    public sealed class HudControllerTests
    {
        [Test]
        public void SetHints_KeepsAtMostTwoLines()
        {
            var hud = new HudController();
            hud.SetHints("linia 1", "linia 2", "linia 3");
            Assert.AreEqual(2, hud.Hints.Count);
            Assert.AreEqual("linia 1", hud.Hints[0]);
            Assert.AreEqual("linia 2", hud.Hints[1]);
            hud.SetHints("", null!, "tylko jedna");
            Assert.AreEqual(1, hud.Hints.Count);
            Assert.AreEqual("tylko jedna", hud.Hints[0]);
        }

        [Test]
        public void ShowPrompt_AndClearPrompt()
        {
            var hud = new HudController();
            Assert.IsNull(hud.ActionPrompt);
            hud.ShowPrompt("A", 2f);
            Assert.AreEqual("A", hud.ActionPrompt!.Button);
            Assert.AreEqual(2f, hud.ActionPrompt.HoldSeconds);
            hud.ShowPrompt("B");
            Assert.AreEqual(0f, hud.ActionPrompt!.HoldSeconds);
            hud.ClearPrompt();
            Assert.IsNull(hud.ActionPrompt);
        }

        [Test]
        public void Caption_WithDuration_ClearsAfterTick()
        {
            var hud = new HudController();
            hud.Caption("Komunikat", 1.5f);
            Assert.AreEqual("Komunikat", hud.CaptionText);
            hud.Tick(1.0f);
            Assert.AreEqual("Komunikat", hud.CaptionText);
            hud.Tick(0.6f);
            Assert.AreEqual("", hud.CaptionText);

            hud.Caption("Staly");
            hud.Tick(100f);
            Assert.AreEqual("Staly", hud.CaptionText, "Napis bez czasu trwania zostaje");
        }

        [Test]
        public void SetTelemetry_DoesNotRaiseChangedForSameData()
        {
            var hud = new HudController();
            int changes = 0;
            hud.Changed += () => changes++;
            var t = new TelemetryData { WheelRpm = 120f, Pressure = 0.5f, WallThicknessMm = 9f };
            hud.SetTelemetry(t);
            hud.SetTelemetry(new TelemetryData { WheelRpm = 120f, Pressure = 0.5f, WallThicknessMm = 9f });
            Assert.AreEqual(1, changes);
            hud.SetTelemetry(new TelemetryData { WheelRpm = 121f, Pressure = 0.5f, WallThicknessMm = 9f });
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void SetTaskBar_AndElapsed()
        {
            var hud = new HudController();
            var phases = new System.Collections.Generic.List<string>();
            hud.Changed += () => phases.Add(hud.TaskBar.Phase);
            hud.SetTaskBar(2, 4, "Ksztaltowanie", 10f);
            Assert.AreEqual(2, hud.TaskBar.TaskIndex);
            Assert.AreEqual(4, hud.TaskBar.TaskTotal);
            Assert.AreEqual("Ksztaltowanie", hud.TaskBar.Phase);
            hud.SetElapsed(11f);
            Assert.AreEqual(11f, hud.TaskBar.Elapsed);
            Assert.AreEqual(1, phases.Count, "SetElapsed nie emituje Changed");
        }

        [Test]
        public void Clear_ResetsTransientHud_ButKeepsTaskBarAndConnections()
        {
            var hud = new HudController();
            hud.SetTaskBar(3, 4, "Faza", 5f);
            hud.SetConnection(true, true, false);
            hud.SetHints("a", "b");
            hud.ShowPrompt("A", 2f);
            hud.SetTelemetry(new TelemetryData { PaintCoverage = 0.5f });
            hud.Caption("napis");
            hud.SetPanel("Tytul", new[] { "x" }, new[] { "opt" }, 0);

            hud.Clear();
            Assert.AreEqual(0, hud.Hints.Count);
            Assert.IsNull(hud.ActionPrompt);
            Assert.AreEqual("", hud.CaptionText);
            Assert.AreEqual("", hud.Panel.Title);
            Assert.AreEqual(0, hud.Panel.Lines.Count);
            Assert.AreEqual(3, hud.TaskBar.TaskIndex);
            Assert.IsTrue(hud.ConnStatus.Goggles);
            Assert.IsFalse(hud.ConnStatus.Phone);
        }

        [Test]
        public void SetPanel_Selection()
        {
            var hud = new HudController();
            hud.SetPanel("Menu", new[] { "l1" }, new[] { "a", "b", "c" }, 0);
            hud.SetSelection(2);
            Assert.AreEqual(2, hud.Panel.SelectedIndex);
            Assert.AreEqual(3, hud.Panel.Options.Count);
        }
    }
}
