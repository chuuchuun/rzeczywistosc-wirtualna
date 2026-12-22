#nullable enable
using System;
using System.IO;
using Glinianka.Core;
using Glinianka.Core.States;
using Glinianka.Craft;
using Glinianka.CraftView;
using Glinianka.Input;
using Glinianka.Link;
using Glinianka.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Glinianka.Unity
{
    /// <summary>
    /// Punkt startowy aplikacji w Unity: sklada modul Core (AppStateMachine + SessionManager +
    /// SaveGameService + SceneFlow + HudController), modul Input (InputRouter z klawiatura w edytorze)
    /// oraz zastepstwa Link/Craft/XR. Tworzy sie automatycznie w kazdej scenie (RuntimeInitializeOnLoadMethod),
    /// wiec wystarczy uruchomic dowolna z trzech scen.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap? Instance { get; private set; }

        public CoreServices Services { get; private set; } = null!;
        public AppStateMachine Machine { get; private set; } = null!;
        public XrStub Xr { get; private set; } = null!;
        public LinkStub Link { get; private set; } = null!;
        /// <summary>Modul Craft w petli klatki: CraftModule w grze, CraftStub w tescie dymnym.</summary>
        public ICraftDriver Craft { get; private set; } = null!;

        /// <summary>Zastepstwo Craft: caly modul w smoke tescie, w grze - fazy jeszcze bez prawdziwej implementacji (S8-S12).</summary>
        public CraftStub CraftStub { get; private set; } = null!;

        /// <summary>Prawdziwy modul Craft (null w smoke tescie).</summary>
        public CraftModule? CraftModule { get; private set; }

        /// <summary>Widok gliny i narzedzia w scenie (null w smoke tescie).</summary>
        public CraftPresenter? CraftPresenter { get; private set; }

        private ToolConfig? _lastToolConfig;
        public InputRouter InputRouter { get; private set; } = null!;
        public LocalizationService Localization { get; private set; } = null!;

        private UnitySceneLoader _sceneLoader = null!;
        private HudView _hudView = null!;

        public UnitySceneLoader SceneLoader => _sceneLoader;
        private SmokeTestDriver? _smoke;
        private bool _started;

        /// <summary>Automatyczny test dymny wlaczany argumentem wiersza polecen <c>-gliniankaSmoke</c>.</summary>
        public static bool IsSmokeTestRequested()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "-gliniankaSmoke", StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (FindAnyObjectByType<GameBootstrap>() != null) return;
            var go = new GameObject("Glinianka.Core");
            DontDestroyOnLoad(go);
            go.AddComponent<GameBootstrap>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            // Optymalizacja (60 FPS, stale tempo): docelowa liczba klatek na Meta Quest.
            Application.targetFrameRate = CoreSettings.Default.TargetFrameRate;
            QualitySettings.vSyncCount = 1;

            Build();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            LocationStage.Built -= OnStageBuilt;
            if (Instance == this) Instance = null;
        }

        /// <summary>Nowa scena lokacji jest aktywna - budujemy srodowisko (LocationStage) w tej scenie.</summary>
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Services == null || _sceneLoader == null) return;
            SceneFlow flow = Services.SceneFlow;
            Location target = flow.Current;
            if ((int)target < 0) return;
            if (flow.SceneName(target) != scene.name) return;
            Scene previousActive = SceneManager.GetActiveScene();
            if (previousActive != scene) SceneManager.SetActiveScene(scene);
            Debug.Log("[Glinianka] Scena zaladowana: '" + scene.name + "' (aktywna byla '" + previousActive.name + "') -> LocationStage " + target);
            LocationStage.Build(target, scene);
        }

        private void Build()
        {
            var settings = CoreSettings.Default;
            Localization = LoadLocalization();

            var table = new TransitionTable();
            table.LoadFromJson(LoadText("transitions"));

            TaskCatalog tasks;
            string? patternsJson = TryLoadText("patterns");
            tasks = patternsJson != null ? TaskCatalog.FromJson(patternsJson) : TaskCatalog.Default();

            _sceneLoader = new UnitySceneLoader();
            var sceneFlow = new SceneFlow(_sceneLoader);
            // Scena juz aktywna (start w Pracowni / pominiecie ladowania) - budujemy od razu.
            // Inaczej zrobi to OnSceneLoaded, gdy nowa scena stanie sie aktywna.
            sceneFlow.LocationChanged += (location, sceneName) =>
            {
                if (SceneManager.GetActiveScene().name == sceneName) LocationStage.Build(location);
            };
            SceneManager.sceneLoaded += OnSceneLoaded;

            string saveDir = Application.persistentDataPath;
            if (IsSmokeTestRequested())
            {
                // Smoke startuje z czystym zapisem w katalogu tymczasowym (nie rusza zapisu gracza).
                saveDir = Path.Combine(Application.temporaryCachePath, "smoke");
                try
                {
                    if (Directory.Exists(saveDir)) Directory.Delete(saveDir, true);
                }
                catch (IOException) { }
            }
            var savePath = Path.Combine(saveDir, "savegame.json");
            var save = new SaveGameService(savePath);

            Xr = new XrStub { InitDelaySeconds = 0.8f };
            Xr.Begin();
            Link = new LinkStub(save.LastConfig, randomSeed: 0);
            CraftStub = new CraftStub();
            if (IsSmokeTestRequested())
            {
                // Smoke przechodzi S6-S8 samym RT (bez pozy narzedzia) - zostaje przy zastepstwie.
                Craft = CraftStub;
            }
            else
            {
                CraftModule = new CraftModule(legacy: CraftStub);
                Craft = CraftModule;
                var craftGo = new GameObject("Glinianka.Craft");
                DontDestroyOnLoad(craftGo);
                CraftPresenter = craftGo.AddComponent<CraftPresenter>();
                CraftPresenter.Bind(CraftModule);
                LocationStage.Built += OnStageBuilt;
            }

            var session = new SessionManager(settings);
            var hud = new HudController();
            var tutorial = new TutorialController();
            InputRouter = new InputRouter(new KeyboardInputProvider());

            Services = new CoreServices(settings, session, save, hud, sceneFlow, Craft, Link, Xr, tutorial, tasks, Localization, InputRouter);
            Machine = new AppStateMachine(table, Services, CoreStates.CreateAll());
            Machine.StateChanged += OnStateChanged;
            Machine.ExitRequested += OnExitRequested;
            Machine.RecenterRequested += OnRecenterRequested;
            Machine.TransitionFired += (ev, ruleId) => Debug.Log("[Glinianka] " + ruleId + " <- " + ev + " => " + Machine.CurrentId + (Machine.OverlayId.HasValue ? " (nakladka " + Machine.OverlayId.Value + ")" : ""));
            InputRouter.OnAction += Machine.HandleAction;

            var hudGo = new GameObject("Glinianka.Hud");
            DontDestroyOnLoad(hudGo);
            _hudView = hudGo.AddComponent<HudView>();
            _hudView.Bind(hud, Localization, sceneFlow);

        }

        private void Start()
        {
            if (_started || Machine == null) return;
            _started = true;

            // Start automatu dopiero w Start() (po zakonczeniu startowej ladunki sceny przez Unity):
            // S1.Enter -> SceneFlow.Go(Pracownia) moze bezpiecznie przeladowac scene i zbudowac LocationStage.
            Machine.Start();
            UpdateConnectionStatus();

            if (IsSmokeTestRequested())
            {
                _smoke = gameObject.AddComponent<SmokeTestDriver>();
                _smoke.Begin(this);
            }
        }

        private void OnStateChanged(StateId from, StateId to)
        {
            // Wzor biezacego zadania - kryteria P12 w S7 (profil, grubosc scianek).
            if (CraftModule != null && (to == StateId.S6 || to == StateId.S7))
                CraftModule.SetTaskPattern(Services.Tasks.Get(Services.Session.TaskIndex));
            UpdateConnectionStatus();
            Debug.Log("[Glinianka] Stan " + from + " -> " + to);
        }

        private void Update()
        {
            if (Machine == null || !_started) return;
            float dt = Time.deltaTime;

            InputFrame frame = InputRouter.Poll(dt);
            CraftInput craftInput = CraftInputMapper.Map(frame, _smoke?.ForcedTrigger);
            if (CraftModule != null && CraftPresenter != null)
            {
                Vec3 p = frame.RightPose.Position;
                craftInput = CraftPresenter.ApplyPose(craftInput, new Vector3(p.X, p.Y, p.Z));
                SyncToolConfig();
            }
            Craft.SetInput(craftInput);
            Xr.Tick(dt);
            Link.Tick(dt);
            Craft.Tick(dt, Machine.IsPaused);
            Machine.Update(dt);

            UpdateConnectionStatus();
            HandleDebugKeys();
        }

        /// <summary>LocationStage zbudowal lokacje - w pracowni widok Craft stawia glina na kole.</summary>
        private void OnStageBuilt(LocationStage stage)
        {
            CraftPresenter?.AttachToStage(stage.transform, stage.CurrentLocation);
        }

        /// <summary>Narzedzie i rozmiar z telefonu (CONFIG) - przekazywane do Craft tylko przy zmianie.</summary>
        private void SyncToolConfig()
        {
            if (CraftModule == null) return;
            ToolConfig current = Link.CurrentConfig;
            if (current == null || current.Equals(_lastToolConfig)) return;
            _lastToolConfig = current.Clone();
            CraftModule.SetToolConfig(current);
        }

        private void UpdateConnectionStatus()
        {
            Services.Hud.SetConnection(Xr.IsInitialized, Link.ControllersConnected, Link.PhoneConnected);
        }

        private void HandleDebugKeys()
        {
            try
            {
                // F9 w podgladzie: symulacja utraty / powrotu telefonu (S14, P25/P26).
                if (UnityEngine.Input.GetKeyDown(KeyCode.F9))
                {
                    if (Link.PhoneConnected) Link.SimulateConnectionDrop();
                    else Link.SimulateConnectionRestore();
                }
            }
            catch (InvalidOperationException)
            {
                // Legacy Input Manager wylaczony.
            }
        }

        private void OnExitRequested()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnRecenterRequested()
        {
            // Recentrowanie widoku (Y 2 s): w wersji VR ustawia rig przed soba; w podgladzie kamera juz patrzy na stanowisko.
        }

        private static string LoadText(string resourceName)
        {
            string? text = TryLoadText(resourceName);
            if (text == null) throw new FileNotFoundException("Missing Resources/Data/" + resourceName + ".json");
            return text;
        }

        private static string? TryLoadText(string resourceName)
        {
            var asset = Resources.Load<TextAsset>("Data/" + resourceName);
            if (asset != null) return asset.text;
            string fallback = Path.Combine(Application.dataPath, "Resources", "Data", resourceName + ".json");
            return File.Exists(fallback) ? File.ReadAllText(fallback) : null;
        }

        private static LocalizationService LoadLocalization()
        {
            var loc = new LocalizationService();
            string? json = TryLoadText("localization_pl");
            if (json != null) loc.LoadFromJson(json, "pl");
            return loc;
        }
    }
}
