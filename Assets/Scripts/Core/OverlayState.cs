#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core
{
    /// <summary>
    /// Modul Core: OverlayState (Etap III, rysunek 2) - nakladki S13 (pauza) i S14 (utrata polaczenia).
    /// # returnTo: StateId - stan, do ktorego wracamy; + Resume().
    /// Nakladki zatrzymuja timer i animacje (AppStateMachine nie tyka stanu pod nakladka).
    /// </summary>
    public abstract class OverlayState : AppState
    {
        /// <summary># returnTo: StateId</summary>
        public StateId ReturnTo { get; internal set; } = StateId.None;

        protected OverlayState(StateId id) : base(id) { }

        /// <summary>Wznowienie: zdjecie nakladki i powrot do stanu ReturnTo.</summary>
        public virtual void Resume()
        {
            Machine.PopOverlay();
        }
    }
}
