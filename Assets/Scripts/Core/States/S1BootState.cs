#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S1 · Uruchomienie (Boot). Ekran: logo i pasek postepu; komunikat o bledzie XR.
    /// Kontrolery: A pomija logo; B zamyka tylko przy bledzie. Telefon P1: "Szukam gogli...".
    /// P01: S1 -&gt; S2 po inicjalizacji XR.
    /// </summary>
    public sealed class S1BootState : AppState
    {
        public S1BootState() : base(StateId.S1) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.Pracownia);
            RefreshTaskBar("phase.S1");
            S.Hud.SetHints(Tr("s1.hint1"));
            S.Hud.SetPanel(Tr("s1.title"), new[] { Tr(S.Xr.HasError ? "s1.line.xr_error" : "s1.line.loading") });
            S.Xr.Initialized += OnXrInitialized;
        }

        public override void Exit()
        {
            S.Xr.Initialized -= OnXrInitialized;
        }

        public override void Tick(float dt)
        {
            // Inicjalizacja XR mogla zakonczyc sie zanim stan S1 sie zaczal.
            if (S.Xr.IsInitialized) Fire(GameEvent.XrInitCompleted);
        }

        private void OnXrInitialized()
        {
            Fire(GameEvent.XrInitCompleted);
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Confirm:
                    // A: pomin logo
                    Fire(GameEvent.XrInitCompleted);
                    break;
                case GameAction.Back:
                    // B: zamknij tylko przy bledzie XR
                    if (S.Xr.HasError) Machine.RequestExit();
                    break;
            }
        }
    }
}
