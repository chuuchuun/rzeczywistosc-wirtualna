#nullable enable
using Glinianka.Shared;
using Glinianka.Shared.Contracts;

namespace Glinianka.Core
{
    /// <summary>
    /// Zaleznosci modulu Core przekazywane stanom. Dzieki temu stany nie odwoluja sie do
    /// konkretnych klas innych modulow, tylko do interfejsow z Shared.Contracts.
    /// </summary>
    public sealed class CoreServices
    {
        public CoreSettings Settings { get; }
        public SessionManager Session { get; }
        public SaveGameService Save { get; }
        public HudController Hud { get; }
        public SceneFlow SceneFlow { get; }
        public ICraftModule Craft { get; }
        public ILinkModule Link { get; }
        public IXrModule Xr { get; }
        public IInputSource? Input { get; }
        public ILocalization Loc { get; }
        public ITutorialController Tutorial { get; }
        public TaskCatalog Tasks { get; }
        public AppStateMachine Machine { get; internal set; } = null!;

        public CoreServices(
            CoreSettings settings,
            SessionManager session,
            SaveGameService save,
            HudController hud,
            SceneFlow sceneFlow,
            ICraftModule craft,
            ILinkModule link,
            IXrModule xr,
            ITutorialController tutorial,
            TaskCatalog tasks,
            ILocalization? localization = null,
            IInputSource? input = null)
        {
            Settings = settings;
            Session = session;
            Save = save;
            Hud = hud;
            SceneFlow = sceneFlow;
            Craft = craft;
            Link = link;
            Xr = xr;
            Tutorial = tutorial;
            Tasks = tasks;
            Loc = localization ?? new KeyLocalization();
            Input = input;
        }

        /// <summary>Awaryjna lokalizacja: zwraca klucz, gdy nie podano slownika.</summary>
        private sealed class KeyLocalization : ILocalization
        {
            public string Get(string key) => key ?? "";
        }
    }
}
