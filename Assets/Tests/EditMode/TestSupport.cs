#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using Glinianka.Core;
using Glinianka.Core.States;
using Glinianka.Link;
using Glinianka.Shared;
using Glinianka.Shared.Contracts;

namespace Glinianka.Tests
{
    /// <summary>Wyszukiwanie plikow danych (Resources/Data) w EditMode i w dotnet test.</summary>
    public static class TestData
    {
        public static string Locate(string fileName)
        {
            var candidates = new List<string>
            {
                Path.Combine(AppContext.BaseDirectory, "Data", fileName),
                Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Resources", "Data", fileName)
            };
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                candidates.Add(Path.Combine(dir.FullName, "Assets", "Resources", "Data", fileName));
                dir = dir.Parent;
            }
            foreach (string c in candidates)
            {
                if (File.Exists(c)) return c;
            }
            throw new FileNotFoundException("Test data not found: " + fileName);
        }

        public static string Read(string fileName) => File.ReadAllText(Locate(fileName));
    }

    public sealed class RecordingSceneLoader : ISceneLoader
    {
        public readonly List<string> Loaded = new List<string>();
        public void LoadScene(string sceneName) => Loaded.Add(sceneName);
    }

    public sealed class FakeXr : IXrModule
    {
        public event Action? Initialized;
        public bool IsInitialized { get; private set; }
        public bool HasError { get; private set; }
        public string? ErrorMessage { get; private set; }

        public void Complete()
        {
            IsInitialized = true;
            Initialized?.Invoke();
        }

        public void Fail(string message)
        {
            HasError = true;
            ErrorMessage = message;
        }
    }

    public sealed class FakeLink : ILinkModule
    {
        public event Action? DevicesConnected;
        public event Action? PairingFailed;
        public event Action? ConnectionLost;
        public event Action? ConnectionRestored;
        public event Action? ControllersLostTimeout;

        public ToolConfig CurrentConfig { get; set; } = ToolConfig.Default;
        public bool HasSavedConfig { get; set; }
        public bool ControllersConnected { get; set; } = true;
        public bool PhoneConnected { get; set; } = true;
        public string PairingCode { get; set; } = "1234";
        public float PairingCodeSecondsLeft { get; set; } = 300f;
        public bool ContinueWithoutPhoneResult { get; set; }
        public int StartPairingCalls { get; private set; }
        public int RetryPairingCalls { get; private set; }
        public int ContinueWithoutPhoneCalls { get; private set; }

        public void StartPairing() => StartPairingCalls++;
        public void RetryPairing() => RetryPairingCalls++;
        public bool ContinueWithoutPhone()
        {
            ContinueWithoutPhoneCalls++;
            return ContinueWithoutPhoneResult;
        }

        public void RaiseDevicesConnected() => DevicesConnected?.Invoke();
        public void RaisePairingFailed() => PairingFailed?.Invoke();
        public void RaiseConnectionLost() => ConnectionLost?.Invoke();
        public void RaiseConnectionRestored() => ConnectionRestored?.Invoke();
        public void RaiseControllersLostTimeout() => ControllersLostTimeout?.Invoke();
    }

    public sealed class FakeCraft : ICraftModule
    {
        public event Action? ClayCentered;
        public event Action? FiringFinished;
        public event Action? WallCollapsed;
        public event Action<float>? FiringProgressChanged;
        public event Action<float>? PaintCoverageChanged;
        public event Action<bool>? ShapeAcceptabilityChanged;
        public event Action<bool>? DecorationsSatisfiedChanged;
        public event Action<bool>? PaintingSatisfiedChanged;

        public bool ShapeAcceptable { get; private set; }
        public bool DecorationsSatisfied { get; private set; }
        public bool PaintingSatisfied { get; private set; }
        public TelemetryData Telemetry { get; set; } = TelemetryData.Empty;
        public ScoreResult EvaluateResult { get; set; } = ScoreResult.Create(0.92f, 0.90f, 0.88f);
        public byte[]? Thumbnail { get; set; } = new byte[] { 1, 2, 3 };

        public readonly List<StateId> Phases = new List<StateId>();
        public int ResetClayCount { get; private set; }
        public int UndoCalls { get; private set; }
        public int StartFiringCalls { get; private set; }
        public int EvaluateCalls { get; private set; }

        public void BeginPhase(StateId phase) => Phases.Add(phase);
        public void ResetClay() => ResetClayCount++;
        public void Undo() => UndoCalls++;
        public void StartFiring() => StartFiringCalls++;

        public ScoreResult Evaluate(TaskPattern pattern)
        {
            EvaluateCalls++;
            return EvaluateResult;
        }

        public byte[]? CaptureThumbnail() => Thumbnail;

        public void RaiseClayCentered() => ClayCentered?.Invoke();
        public void RaiseFiringFinished() => FiringFinished?.Invoke();
        public void RaiseFiringProgress(float progress) => FiringProgressChanged?.Invoke(progress);
        public void RaiseWallCollapsed() => WallCollapsed?.Invoke();
        public void RaisePaintCoverage(float coverage) => PaintCoverageChanged?.Invoke(coverage);

        public void SetShapeAcceptable(bool value)
        {
            ShapeAcceptable = value;
            ShapeAcceptabilityChanged?.Invoke(value);
        }

        public void SetDecorationsSatisfied(bool value)
        {
            DecorationsSatisfied = value;
            DecorationsSatisfiedChanged?.Invoke(value);
        }

        public void SetPaintingSatisfied(bool value)
        {
            PaintingSatisfied = value;
            PaintingSatisfiedChanged?.Invoke(value);
        }
    }

    /// <summary>Uklad testowy: prawdziwe TransitionTable z JSON + prawdziwe Core + falszywe moduly.</summary>
    public sealed class TestHarness : IDisposable
    {
        public CoreSettings Settings { get; }
        public TransitionTable Table { get; }
        public SessionManager Session { get; }
        public SaveGameService Save { get; }
        public HudController Hud { get; }
        public SceneFlow SceneFlow { get; }
        public RecordingSceneLoader Loader { get; }
        public FakeCraft Craft { get; }
        public FakeLink Link { get; }
        public FakeXr Xr { get; }
        public TutorialController Tutorial { get; }
        public LocalizationService Loc { get; }
        public TaskCatalog Tasks { get; }
        public CoreServices Services { get; }
        public AppStateMachine Machine { get; }
        public string SaveDir { get; }
        public bool ExternalExitRequested { get; private set; }
        public int RecenterRequests { get; private set; }

        public TestHarness(string? saveDir = null, Action<CoreSettings>? configure = null)
        {
            Settings = CoreSettings.Default;
            configure?.Invoke(Settings);

            Table = new TransitionTable();
            Table.LoadFromJson(TestData.Read("transitions.json"));

            SaveDir = saveDir ?? Path.Combine(Path.GetTempPath(), "glinianka_tests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(SaveDir);
            Save = new SaveGameService(Path.Combine(SaveDir, "savegame.json"));

            Loc = new LocalizationService();
            Loc.LoadFromJson(TestData.Read("localization_pl.json"), "pl");
            Tasks = TaskCatalog.FromJson(TestData.Read("patterns.json"));

            Loader = new RecordingSceneLoader();
            SceneFlow = new SceneFlow(Loader);
            Craft = new FakeCraft();
            Link = new FakeLink();
            Xr = new FakeXr();
            Tutorial = new TutorialController();
            Session = new SessionManager(Settings);
            Hud = new HudController();

            Services = new CoreServices(Settings, Session, Save, Hud, SceneFlow, Craft, Link, Xr, Tutorial, Tasks, Loc);
            Machine = new AppStateMachine(Table, Services, CoreStates.CreateAll());
            Machine.ExitRequested += () => ExternalExitRequested = true;
            Machine.RecenterRequested += () => RecenterRequests++;
        }

        public void Start() => Machine.Start();

        public void Step(float seconds, float dt = 1f / 60f)
        {
            int n = (int)Math.Round(seconds / dt);
            if (n < 1) n = 1;
            for (int i = 0; i < n; i++) Machine.Update(dt);
        }

        public void Act(GameAction action) => Machine.HandleAction(action);
        public void Confirm() => Act(GameAction.Confirm);
        public void Back() => Act(GameAction.Back);
        public void Menu() => Act(GameAction.Menu);
        public void NavDown() => Act(GameAction.NavigateDown);
        public void NavUp() => Act(GameAction.NavigateUp);

        // --- skroty do stanow (szczesliwa sciezka) ---

        public void ReachMainMenu()
        {
            Start();
            Xr.Complete();
            Link.RaiseDevicesConnected();
        }

        public void ReachBriefing()
        {
            ReachMainMenu();
            Confirm(); // S3: Nowa sesja (P06)
        }

        public void ReachCentering()
        {
            ReachBriefing();
            Confirm(); // S5: Start (P10)
        }

        public void ReachShaping()
        {
            ReachCentering();
            Craft.RaiseClayCentered();
            Confirm(); // P11
        }

        public void ReachDecorating()
        {
            ReachShaping();
            Craft.SetShapeAcceptable(true);
            Confirm(); // P12
        }

        public void ReachTransfer()
        {
            ReachDecorating();
            Craft.SetDecorationsSatisfied(true);
            Confirm(); // P13
        }

        public void ReachFiring()
        {
            ReachTransfer();
            Step(Settings.TransferDurationSeconds + 0.1f); // P16 po animacji
        }

        public void ReachPainting()
        {
            ReachFiring();
            Act(GameAction.HoldConfirm);
            Craft.RaiseFiringFinished(); // P17
        }

        public void ReachResults()
        {
            ReachPainting();
            Craft.SetPaintingSatisfied(true);
            Confirm(); // P19
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(SaveDir)) Directory.Delete(SaveDir, true);
            }
            catch (IOException)
            {
                // katalog tymczasowy - moze zostac
            }
        }
    }
}
