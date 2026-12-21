#nullable enable
using Glinianka.Shared;

namespace Glinianka.Core.States
{
    /// <summary>
    /// S9 · Przeniesienie do pieca. Animacja wazonu do pieca, pasek postepu. Telefon P5: przygotowanie wypalu.
    /// Kontrolery: A pomin animacje; Menu pauza.
    /// P13 (wejscie): finalizacja siatki i animacja przeniesienia.
    /// P16: S9 -&gt; S10 (koniec animacji lub A).
    /// </summary>
    public sealed class S9TransferState : AppState
    {
        private float _elapsed;

        public S9TransferState() : base(StateId.S9) { }

        public override void Enter()
        {
            S.SceneFlow.Go(Location.Pracownia);
            S.Craft.BeginPhase(StateId.S9);
            S.SceneFlow.PlayTransition(SceneFlow.AnimTransfer);
            _elapsed = 0f;
            RefreshTaskBar("phase.S9");
            S.Hud.SetHints(Tr("s9.hint1"), Tr("s9.hint2"));
            S.Hud.SetPanel(Tr("s9.title"), new[] { Tr("s9.line.body"), ProgressLine(0f) });
            S.Hud.ShowPrompt("A", 0f);
        }

        public override void Tick(float dt)
        {
            _elapsed += dt;
            float total = S.Settings.TransferDurationSeconds;
            float progress = total <= 0f ? 1f : (_elapsed / total);
            if (progress > 1f) progress = 1f;
            S.Hud.SetPanelLines(new[] { Tr("s9.line.body"), ProgressLine(progress) });
            if (_elapsed >= total) Fire(GameEvent.TransferFinished);
        }

        private string ProgressLine(float progress)
        {
            int pct = (int)(progress * 100f + 0.5f);
            return Tr("s9.line.progress") + ": " + pct + "%";
        }

        public override void OnAction(GameAction action)
        {
            switch (action)
            {
                case GameAction.Confirm:
                    Fire(GameEvent.TransferFinished);
                    break;
                case GameAction.Menu:
                    Fire(GameEvent.MenuPressed);
                    break;
                case GameAction.HoldHelp:
                    Machine.RequestRecenter();
                    break;
            }
        }
    }
}
